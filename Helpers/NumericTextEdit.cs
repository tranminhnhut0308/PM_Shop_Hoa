using System;
using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace ShopHoa.Helpers;

/// <summary>
/// Cơ chế nhập số dùng chung cho các TextBox số (số lượng, giá nhập, tồn kho, tiền...):
/// - Giữ IME native của hệ điều hành; TextBox tự nhận ký tự từ Windows/Linux, còn lớp này
///   chỉ định dạng lại chuỗi đã nhận và hỗ trợ Ctrl+A/C/V/X/Z, Backspace, Delete, dán.
/// - Khi focus lần đầu (chuột, Tab, Enter hoặc từ code): tự bôi đen toàn bộ giá trị cũ đúng
///   một lần để gõ thay thế nhanh; không bôi đen lại trong lúc đang gõ và không chặn đặt
///   con trỏ sửa một phần khi click lần sau.
/// - Sau mỗi TextChanged hợp lệ: định dạng theo chuẩn Việt Nam và giữ caret; khi rời ô
///   hoặc nhấn Enter: parse sang decimal, xác nhận giới hạn và báo lỗi nếu sai.
/// </summary>
public static class NumericTextEdit
{
    private const long DigitKeyWindowMs = 80;
    private static readonly ConditionalWeakTable<TextBox, InputState> States = new();

    static NumericTextEdit()
    {
        // IME đã chốt/hủy preedit: đây là thời điểm an toàn để định dạng lại số.
        WindowsImeTextInputFix.CompositionEnded += OnImeCompositionEnded;
    }

    private static void OnImeCompositionEnded(TextBox textBox)
    {
        if (!States.TryGetValue(textBox, out var state) || state.CompositionEndPending)
            return;

        // Sự kiện có thể phát ngay trong lúc Avalonia còn đang phát TextInput.
        // Đẩy sang chu kỳ dispatch sau đó mới sửa Text/CaretIndex để không cắn
        // vào preedit/đường nhập native của UniKey/EVKey.
        state.CompositionEndPending = true;
        Dispatcher.UIThread.Post(() =>
        {
            state.CompositionEndPending = false;
            RecoverDigitAfterComposition(textBox);
            if (state.TextFormattingAttached)
                FormatEditingText(textBox, state);
        }, DispatcherPriority.Input);
    }

    /// <summary>
    /// UniKey/EVKey có thể biến phím số thành dấu thanh trong lúc composing.
    /// Khi IME chốt xong, nếu không có chữ số nào được trả về thì chèn lại
    /// chữ số đã ghi nhận ở KeyDown. Không can thiệp vào Text lúc còn preedit.
    /// </summary>
    internal static void RecoverDigitAfterComposition(TextBox textBox)
    {
        if (textBox.IsReadOnly || !textBox.IsEnabled
            || !States.TryGetValue(textBox, out var state))
            return;

        var digitDelivered = state.DigitDeliveredDuringComposition;
        state.DigitDeliveredDuringComposition = false;
        var pending = state.PendingDigitForComposition;
        state.PendingDigitForComposition = '\0';

        if (digitDelivered || pending == '\0')
        {
            state.LastUnshiftedDigit = '\0';
            return;
        }

        state.LastUnshiftedDigit = '\0';
        var text = textBox.Text ?? string.Empty;
        var caret = Math.Clamp(textBox.CaretIndex, 0, text.Length);
        if (caret > 0 && char.IsAsciiDigit(text[caret - 1]))
            return;

        ReplaceSelection(textBox, state, pending.ToString());
    }

    public static void ApDung(
        TextBox textBox,
        decimal maximum = 999999999m,
        bool allowDecimal = true,
        string? tenTruong = null,
        Action? onCommit = null,
        Action? onChanged = null)
    {
        var ten = string.IsNullOrWhiteSpace(tenTruong) ? "Số liệu" : tenTruong;

        ConfigureNumericKeyboard(textBox, allowDecimal, dotIsDecimal: allowDecimal);
        AttachSelectAllOnFocus(textBox);

        var state = States.GetValue(textBox, static _ => new InputState());
        state.Maximum = maximum;
        state.OnChanged = onChanged;
        if (!state.TextFormattingAttached)
        {
            state.TextFormattingAttached = true;
            textBox.AddHandler(
                TextBox.TextChangedEvent,
                (_, _) => FormatEditingText(textBox, state),
                RoutingStrategies.Bubble,
                // Native Windows text input and bindings may mark the routed
                // event handled. Formatting must still observe the final Text.
                handledEventsToo: true);
        }

        if (!state.CommitHandlersAttached)
        {
            state.CommitHandlersAttached = true;
            textBox.KeyDown += (_, e) =>
            {
                if (e.Key != Key.Enter)
                    return;
                // Enter đang được IME dùng để chốt tổ hợp phím: không nuốt, không commit.
                if (WindowsImeTextInputFix.IsComposing(textBox))
                    return;
                e.Handled = true;
                if (Commit(textBox, state.Maximum, state.AllowDecimal, state.FieldName))
                    state.OnCommit?.Invoke();
            };
            textBox.LostFocus += (_, _) =>
            {
                if (Commit(textBox, state.Maximum, state.AllowDecimal, state.FieldName))
                    state.OnCommit?.Invoke();
            };
        }
        state.FieldName = ten;
        state.OnCommit = onCommit;
    }

    /// <summary>
    /// Cấu hình bàn phím số thống nhất cho một TextBox: giữ IME native của hệ điều hành.
    /// Không can thiệp Text/CaretIndex khi IME đang composing; chỉ chuẩn hóa sau khi kết thúc.
    /// </summary>
    public static void ConfigureNumericKeyboard(TextBox textBox, bool allowDecimal = true, bool dotIsDecimal = false)
    {
        var state = States.GetValue(textBox, static _ => new InputState());
        state.AllowDecimal = allowDecimal;
        state.DotIsDecimal = dotIsDecimal;

        // Các ô tiền tệ (dotIsDecimal == false) chỉ nhận chữ số và cần chèn dấu '.'
        // phân cách hàng nghìn theo thời gian thực. Tắt IME composition giúp bộ gõ
        // tiếng Việt (Windows Telex/VNI, Linux IBus/Fcitx) không giữ số trong preedit,
        // đồng thời tự bật lại tiếng Việt khi chuyển sang ô văn bản khác.
        if (!dotIsDecimal)
            InputMethod.SetIsInputMethodEnabled(textBox, false);

        if (state.KeyboardConfigured)
            return;

        state.KeyboardConfigured = true;

        textBox.AddHandler(
            InputElement.KeyDownEvent,
            (_, e) => HandleNumericKeyDown(textBox, state, e),
            RoutingStrategies.Tunnel,
            // Win32/IME có thể đánh dấu KeyDown trước khi event tới TextBox.
            // Vẫn phải nhận event ở đây để bàn phím hàng số và Numpad không bị nuốt.
            handledEventsToo: true);

        textBox.AddHandler(
            InputElement.TextInputEvent,
            (_, e) => HandleNumericTextInput(textBox, state, e),
            RoutingStrategies.Tunnel,
            handledEventsToo: true);

    }

    public static bool IsSelectAllAttached(TextBox textBox)
        => States.TryGetValue(textBox, out var state) && state.SelectAllAttached;

    public static bool IsNumericKeyboardAttached(TextBox textBox)
        => States.TryGetValue(textBox, out var state) && state.KeyboardConfigured;

    /// <summary>
    /// Kích hoạt SelectAll cho một lần nhận focus (dùng bởi handler GotFocus nội bộ
    /// hoặc khi gắn trễ ở tầng Bubble của Window cho lần focus đầu tiên).
    /// </summary>
    public static void TriggerSelectAllOnFocus(TextBox textBox)
    {
        if (WindowsImeTextInputFix.IsComposing(textBox))
            return;

        var state = States.GetValue(textBox, static _ => new InputState());
        state.UserInteractedSinceFocus = false;

        if (state.MouseDownAcquiringFocus)
            return;

        SelectAllIfNotEmpty(textBox);
        var textAtFocus = textBox.Text;
        Dispatcher.UIThread.Post(() =>
        {
            if (!textBox.IsFocused
                 || state.UserInteractedSinceFocus
                 || WindowsImeTextInputFix.IsComposing(textBox)
                 || textBox.Text != textAtFocus
                 || textBox.SelectionStart != textBox.SelectionEnd)
            {
                return;
            }

            SelectAllIfNotEmpty(textBox);
        }, DispatcherPriority.Input);
    }

    /// <summary>
    /// Tự bôi đen toàn bộ nội dung đúng một lần khi nhận focus (chuột, Tab, Enter hoặc code).
    /// Không tự chọn lại trong lúc gõ và giữ nguyên khả năng click đặt con trỏ sửa một phần.
    /// </summary>
    public static void AttachSelectAllOnFocus(TextBox textBox)
    {
        var state = States.GetValue(textBox, static _ => new InputState());
        if (state.SelectAllAttached)
            return;

        state.SelectAllAttached = true;

        textBox.AddHandler(
            InputElement.PointerPressedEvent,
            (_, e) =>
            {
                if (e.GetCurrentPoint(textBox).Properties.IsLeftButtonPressed && !textBox.IsFocused)
                {
                    state.MouseDownAcquiringFocus = true;
                    state.SelectOnMouseUp = true;
                }
            },
            RoutingStrategies.Tunnel,
            handledEventsToo: true);

        textBox.GotFocus += (_, _) => TriggerSelectAllOnFocus(textBox);

        textBox.AddHandler(
            InputElement.PointerReleasedEvent,
            (_, e) =>
            {
                if (e.InitialPressMouseButton != MouseButton.Left || !state.SelectOnMouseUp)
                    return;

                state.SelectOnMouseUp = false;
                state.MouseDownAcquiringFocus = false;

                // Chỉ bôi đen khi click đơn (không kéo chọn một đoạn) và người dùng chưa gõ.
                if (textBox.IsFocused
                    && !state.UserInteractedSinceFocus
                    && textBox.SelectionStart == textBox.SelectionEnd)
                {
                    SelectAllIfNotEmpty(textBox);
                }
            },
            RoutingStrategies.Tunnel | RoutingStrategies.Bubble,
            handledEventsToo: true);

        textBox.LostFocus += (_, _) =>
        {
            state.SelectOnMouseUp = false;
            state.MouseDownAcquiringFocus = false;
            state.UserInteractedSinceFocus = false;
        };
    }

    public static void MarkUserInteracted(TextBox textBox)
    {
        if (States.TryGetValue(textBox, out var state))
            state.UserInteractedSinceFocus = true;
    }

    public static int? ConsumePendingCaretOverride(TextBox textBox)
    {
        if (!States.TryGetValue(textBox, out var state))
            return null;

        var caret = state.PendingCaretOverride;
        state.PendingCaretOverride = null;
        return caret;
    }

    private static void FormatEditingText(TextBox textBox, InputState state)
    {
        // TextChanged can be raised by Avalonia's native Windows text-input
        // pipeline before IsFocused is observed as true. Formatting must not
        // depend on that timing; otherwise the user sees the raw value until
        // another event (Enter/LostFocus) happens.
        if (state.Formatting || textBox.IsReadOnly || !textBox.IsEnabled)
            return;

        // Đổi Text hoặc CaretIndex lúc này sẽ hủy preedit củaUniKey/EVKey/IME.
        if (WindowsImeTextInputFix.IsComposing(textBox))
            return;

        var current = textBox.Text ?? string.Empty;
        var caret = Math.Clamp(textBox.CaretIndex, 0, current.Length);

        // Let native text input/IME finish a transient composition first.
        // Filtering it here can consume Telex/Windows IME input before Avalonia
        // emits the final text, which is especially visible on Windows.
        if (MoneyInput.IsTransientComposition(current, caret))
            return;

        // Only clean up characters after TextChanged. We never synthesize input
        // from KeyDown/TextInput, so native keyboard and IME delivery remains
        // responsible for the actual characters.
        var cleaned = new System.Text.StringBuilder(current.Length);
        var cleanedCaret = 0;
        for (var index = 0; index < current.Length; index++)
        {
            var character = current[index];
            var allowed = character is >= '0' and <= '9'
                || character == ','
                || character == '.';
            if (!allowed)
                continue;

            cleaned.Append(character);
            if (index < caret)
                cleanedCaret++;
        }

        if (cleaned.Length != current.Length)
        {
            current = cleaned.ToString();
            caret = cleanedCaret;
        }

        // Ô số lượng dùng dấu chấm/phẩy thập phân, KHÔNG dùng dấu phân cách hàng nghìn
        // lúc đang gõ. Định dạng nghìn ở đây sẽ biến "1234" thành "1,234" (1,234 thay vì
        // 1234) và làm mất chữ số người dùng vừa nhập.
        if (state.DotIsDecimal)
        {
            var normalized = new System.Text.StringBuilder(current.Length);
            var hasDecimalSeparator = false;
            var normalizedCaret = 0;
            for (var index = 0; index < current.Length; index++)
            {
                var character = current[index];
                if (character == ',' || (character == '.' && !hasDecimalSeparator))
                {
                    normalized.Append(',');
                    hasDecimalSeparator = true;
                }
                else if (character is < '0' or > '9')
                {
                    continue;
                }
                else
                {
                    normalized.Append(character);
                }

                if (index < caret)
                    normalizedCaret++;
            }

            var normalizedText = normalized.ToString();
            if (normalizedText != textBox.Text)
            {
                state.Formatting = true;
                try
                {
                    textBox.SetCurrentValue(TextBox.TextProperty, normalizedText);
                    textBox.CaretIndex = Math.Clamp(normalizedCaret, 0, normalizedText.Length);
                    textBox.SelectionStart = textBox.CaretIndex;
                    textBox.SelectionEnd = textBox.CaretIndex;
                }
                finally
                {
                    state.Formatting = false;
                }
            }

            state.OnChanged?.Invoke();
            return;
        }

        if (!MoneyInput.TryFormatEditingText(
                current,
                caret,
                state.Maximum,
                out var formatted,
                out var nextCaret,
                state.AllowDecimal))
        {
            return;
        }

        var changed = formatted != textBox.Text;
        if (changed)
        {
            state.Formatting = true;
            try
            {
                textBox.SetCurrentValue(TextBox.TextProperty, formatted);
                textBox.CaretIndex = Math.Clamp(nextCaret, 0, formatted.Length);
                textBox.SelectionStart = textBox.CaretIndex;
                textBox.SelectionEnd = textBox.CaretIndex;
            }
            finally
            {
                state.Formatting = false;
            }
        }

        state.OnChanged?.Invoke();
    }

    public static bool Commit(
        TextBox textBox,
        decimal maximum = 999999999m,
        bool allowDecimal = true,
        string? tenTruong = null)
    {
        WindowsImeTextInputFix.CommitComposition(textBox);

        var raw = (textBox.Text ?? string.Empty).Trim();
        var ten = string.IsNullOrWhiteSpace(tenTruong) ? "Số liệu" : tenTruong;

        if (raw.Length == 0)
        {
            ToolTip.SetTip(textBox, $"{ten} không được để trống.");
            return false;
        }

        if (!allowDecimal && raw.Contains(','))
        {
            ToolTip.SetTip(textBox, $"{ten} chỉ được nhập số nguyên.");
            return false;
        }

        if (!MoneyInput.TryParse(raw, false, out var value, out var loi) || value > maximum)
        {
            ToolTip.SetTip(textBox, string.IsNullOrWhiteSpace(loi)
                ? $"{ten} không được vượt quá {MoneyInput.Format(maximum)}."
                : loi);
            return false;
        }

        var formatted = allowDecimal
            ? SoLuongFormat.HienThi(value)
            : MoneyInput.Format(value);
        textBox.SetCurrentValue(TextBox.TextProperty, formatted);
        ToolTip.SetTip(textBox, null);
        return true;
    }

    private static void HandleNumericKeyDown(TextBox textBox, InputState state, KeyEventArgs e)
    {
        if (textBox.IsReadOnly || !textBox.IsEnabled)
            return;

        if (e.Key is >= Key.A and <= Key.Z)
        {
            state.LastUnshiftedDigit = '\0';
            state.PendingDigitForComposition = '\0';
        }

        // Ghi nhận phím số để dùng làm phương án dự phòng khi bàn phím tiếng Việt
        // phát ra ký tự dấu thay vì chữ số ASCII. Không chèn ở KeyDown, không đánh dấu
        // Handled và không sửa Text/CaretIndex trong lúc IME đang composing.
        if (e.KeyModifiers == KeyModifiers.None && TryMapDigitKey(e.Key, out var digit))
        {
            state.LastUnshiftedDigit = digit;
            state.LastUnshiftedDigitTick = Environment.TickCount64;
            state.PendingDigitForComposition = digit;
            state.DigitDeliveredDuringComposition = false;
            state.UserInteractedSinceFocus = true;
            return;
        }

        if (e.Key is Key.Back or Key.Delete or Key.Left or Key.Right or Key.Home or Key.End
            or Key.Decimal or Key.OemComma or Key.OemPeriod)
        {
            state.UserInteractedSinceFocus = true;
        }

        // Cho phép toàn bộ phím tắt Ctrl+A/C/V/X/Z và phím điều hướng.
        if (e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.KeyModifiers.HasFlag(KeyModifiers.Meta))
            return;

        // Xóa mượt qua dấu chấm phân cách hàng nghìn (ví dụ 500.000) khi Backspace / Delete đứng sát dấu chấm.
        if (!state.DotIsDecimal && e.KeyModifiers == KeyModifiers.None && textBox.SelectionStart == textBox.SelectionEnd)
        {
            var current = textBox.Text ?? string.Empty;
            var caret = Math.Clamp(textBox.CaretIndex, 0, current.Length);

            if (e.Key == Key.Back && caret >= 2 && current[caret - 1] == '.')
            {
                e.Handled = true;
                var updated = current.Remove(caret - 2, 2);
                SetTextAndCaret(textBox, state, updated, caret - 2);
                return;
            }

            if (e.Key == Key.Delete && caret + 1 < current.Length && current[caret] == '.')
            {
                e.Handled = true;
                var updated = current.Remove(caret, 2);
                SetTextAndCaret(textBox, state, updated, caret);
                return;
            }
        }

    }

    private static void HandleNumericTextInput(TextBox textBox, InputState state, TextInputEventArgs e)
    {
        if (textBox.IsReadOnly || !textBox.IsEnabled || string.IsNullOrEmpty(e.Text))
            return;

        state.UserInteractedSinceFocus = true;

        // Đang có preedit thì toàn bộ ký tự thuộc về IME: không chèn, không nuốt.
        // Chỉ ghi nhận nếu IME trả về đúng chữ số để sau này không chèn thêm lần nữa.
        if (WindowsImeTextInputFix.IsComposing(textBox))
        {
            if (ContainsAsciiDigit(e.Text))
                state.DigitDeliveredDuringComposition = true;
            return;
        }

        if (!state.TryConsumeUnshiftedDigit(out var digit))
            return;

        // Bàn phím/IME phát đúng chữ số thì dùng nguyên dữ liệu native, không chèn thêm.
        if (ContainsAsciiDigit(e.Text))
        {
            state.PendingDigitForComposition = '\0';
            state.DigitDeliveredDuringComposition = false;
            return;
        }

        // Xử lý trường hợp phím số bị layout bàn phím tiếng Việt (0000042a) hoặc UniKey/EVKey
        // biến thành dấu thanh rời (D5..D9 -> \u0300..) hoặc chữ có dấu (D1..D4, D0 -> ă, â, ê, ô, đ).
        if (!IsCombiningMarkOnly(e.Text) && !IsVietnameseDigitLayoutChar(digit, e.Text))
            return;

        e.Handled = true;
        state.PendingDigitForComposition = '\0';
        state.DigitDeliveredDuringComposition = false;
        ReplaceSelection(textBox, state, digit.ToString());
    }

    private static bool IsVietnameseDigitLayoutChar(char digit, string text)
    {
        if (text.Length != 1)
            return false;

        var ch = char.ToLowerInvariant(text[0]);
        return (digit, ch) switch
        {
            ('1', 'ă') => true,
            ('2', 'â') => true,
            ('3', 'ê') => true,
            ('4', 'ô') => true,
            ('0', 'đ') => true,
            _ => false
        };
    }

    private static bool IsCombiningMarkOnly(string text)
    {
        foreach (var character in text)
        {
            if (char.GetUnicodeCategory(character) != System.Globalization.UnicodeCategory.NonSpacingMark
                && char.GetUnicodeCategory(character) != System.Globalization.UnicodeCategory.SpacingCombiningMark)
            {
                return false;
            }
        }

        return true;
    }

    private static bool TryMapDigitKey(Key key, out char digit)
    {
        if (key is >= Key.D0 and <= Key.D9)
        {
            digit = (char)('0' + (key - Key.D0));
            return true;
        }

        if (key is >= Key.NumPad0 and <= Key.NumPad9)
        {
            digit = (char)('0' + (key - Key.NumPad0));
            return true;
        }

        digit = '\0';
        return false;
    }

    private static bool ContainsAsciiDigit(string text)
    {
        foreach (var character in text)
        {
            if (character is >= '0' and <= '9')
                return true;
        }

        return false;
    }

    private static void ReplaceSelection(TextBox textBox, InputState state, string insertText)
    {
        var current = textBox.Text ?? string.Empty;
        var start = Math.Clamp(Math.Min(textBox.SelectionStart, textBox.SelectionEnd), 0, current.Length);
        var end = Math.Clamp(Math.Max(textBox.SelectionStart, textBox.SelectionEnd), start, current.Length);
        var updated = current.Remove(start, end - start).Insert(start, insertText);
        SetTextAndCaret(textBox, state, updated, start + insertText.Length);
    }

    private static void SetTextAndCaret(TextBox textBox, InputState state, string updated, int nextCaret)
    {
        state.PendingCaretOverride = nextCaret;
        textBox.SetCurrentValue(TextBox.TextProperty, updated);

        if (state.PendingCaretOverride.HasValue)
        {
            var clamped = Math.Clamp(state.PendingCaretOverride.Value, 0, (textBox.Text ?? string.Empty).Length);
            state.PendingCaretOverride = null;
            textBox.CaretIndex = clamped;
            textBox.SelectionStart = clamped;
            textBox.SelectionEnd = clamped;
        }
    }

    private static void SelectAllIfNotEmpty(TextBox textBox)
    {
        if (!string.IsNullOrEmpty(textBox.Text))
            textBox.SelectAll();
    }

    private sealed class InputState
    {
        public bool KeyboardConfigured;
        public bool SelectAllAttached;
        public bool AllowDecimal = true;
        public bool DotIsDecimal;
        public bool MouseDownAcquiringFocus;
        public bool SelectOnMouseUp;
        public bool UserInteractedSinceFocus;
        public char LastUnshiftedDigit;
        public long LastUnshiftedDigitTick;
        public char PendingDigitForComposition;
        public bool DigitDeliveredDuringComposition;
        public bool CompositionEndPending;
        public decimal Maximum = MoneyInput.GiaTienToiDa;
        public bool Formatting;
        public bool TextFormattingAttached;
        public bool CommitHandlersAttached;
        public int? PendingCaretOverride;
        public Action? OnChanged;
        public Action? OnCommit;
        public string FieldName = "Số liệu";

        public bool TryConsumeUnshiftedDigit(out char digit)
        {
            if (LastUnshiftedDigit != '\0'
                && Environment.TickCount64 - LastUnshiftedDigitTick <= DigitKeyWindowMs)
            {
                digit = LastUnshiftedDigit;
                LastUnshiftedDigit = '\0';
                return true;
            }

            LastUnshiftedDigit = '\0';
            digit = '\0';
            return false;
        }
    }
}
