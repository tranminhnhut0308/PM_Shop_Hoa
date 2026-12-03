using System;
using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace ShopHoa.Helpers;

/// <summary>
/// Cơ chế nhập số dùng chung cho các TextBox số (số lượng, giá nhập, tồn kho, tiền...):
/// - Giữ IME native của hệ điều hành, chuẩn hóa phím số hàng trên (D0..D9, kể cả layout
///   tiếng Việt) và Numpad, cho phép Ctrl+A/C/V/X/Z, Backspace, Delete và dán Clipboard.
/// - Khi focus lần đầu (chuột, Tab, Enter hoặc từ code): tự bôi đen toàn bộ giá trị cũ đúng
///   một lần để gõ thay thế nhanh; không bôi đen lại trong lúc đang gõ và không chặn đặt
///   con trỏ sửa một phần khi click lần sau.
/// - Khi rời ô hoặc nhấn Enter: parse sang decimal, định dạng và báo lỗi nếu sai.
/// </summary>
public static class NumericTextEdit
{
    private const long DigitKeyWindowMs = 80;
    private static readonly ConditionalWeakTable<TextBox, InputState> States = new();

    public static void ApDung(
        TextBox textBox,
        decimal maximum = 999999999m,
        bool allowDecimal = true,
        string? tenTruong = null,
        Action? onCommit = null)
    {
        var ten = string.IsNullOrWhiteSpace(tenTruong) ? "Số liệu" : tenTruong;

        ConfigureNumericKeyboard(textBox, allowDecimal, dotIsDecimal: allowDecimal);
        AttachSelectAllOnFocus(textBox);

        textBox.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter)
                return;
            e.Handled = true;
            if (Commit(textBox, maximum, allowDecimal, ten))
                onCommit?.Invoke();
        };
        textBox.LostFocus += (_, _) =>
        {
            if (Commit(textBox, maximum, allowDecimal, ten))
                onCommit?.Invoke();
        };
    }

    /// <summary>
    /// Cấu hình bàn phím số thống nhất cho một TextBox: giữ IME native, chuẩn hóa hàng
    /// phím số D0..D9 (kể cả layout Vietnamese) lẫn Numpad và hỗ trợ xóa mượt qua dấu chấm.
    /// </summary>
    public static void ConfigureNumericKeyboard(TextBox textBox, bool allowDecimal = true, bool dotIsDecimal = false)
    {
        var state = States.GetValue(textBox, static _ => new InputState());
        state.AllowDecimal = allowDecimal;
        state.DotIsDecimal = dotIsDecimal;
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
            // Tương tự với TextInput: Windows có thể đã xử lý event ở lớp native.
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

        if (e.KeyModifiers == KeyModifiers.None && TryMapDigitKey(e.Key, out var digit))
        {
            state.LastUnshiftedDigit = digit;
            state.LastUnshiftedDigitTick = Environment.TickCount64;
            state.UserInteractedSinceFocus = true;

            e.Handled = true;
            ReplaceSelection(textBox, state, digit.ToString());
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

        // Phím dấu thập phân trên Numpad: đồng nhất với quy tắc thập phân của ô.
        if (e.Key == Key.Decimal && e.KeyModifiers == KeyModifiers.None)
        {
            e.Handled = true;
            if (!state.AllowDecimal)
                return;

            var separator = state.DotIsDecimal ? "." : ",";
            if (RemainingTextContainsDecimalSeparator(textBox, state.DotIsDecimal))
                return;

            ReplaceSelection(textBox, state, separator);
        }
    }

    private static void HandleNumericTextInput(TextBox textBox, InputState state, TextInputEventArgs e)
    {
        if (textBox.IsReadOnly || !textBox.IsEnabled)
            return;

        var incoming = e.Text;
        if (string.IsNullOrEmpty(incoming))
            return;

        state.UserInteractedSinceFocus = true;

        // KeyDown đã chèn số để hỗ trợ cả bàn phím số hàng trên/Numpad khi Windows
        // không phát TextInput. Nếu Windows/IME vẫn phát TextInput cho cùng phím,
        // phải nuốt sự kiện thứ hai; nếu không ENG sẽ thành "11" khi người dùng gõ 1.
        // Với layout Vietnamese, incoming có thể là ký tự tạm của IME, nhưng số từ
        // KeyDown vẫn là dữ liệu đúng và không được để IME ghi đè hoặc nhân đôi.
        if (state.TryConsumeUnshiftedDigit(out _))
        {
            e.Handled = true;
            return;
        }

        if (incoming is "." or ",")
        {
            if (!state.AllowDecimal)
            {
                e.Handled = true;
                return;
            }

            if (!state.DotIsDecimal && incoming == ".")
            {
                // Ở ô tiền tệ, dấu chấm là dấu phân cách hàng nghìn tự động; tránh gõ tay làm trùng dấu.
                e.Handled = true;
                return;
            }

            if (RemainingTextContainsDecimalSeparator(textBox, state.DotIsDecimal))
            {
                e.Handled = true;
                return;
            }

            // Tự chèn dấu thay vì phụ thuộc TextBox xử lý TextInput. Trên Win32,
            // event có thể đã bị native IME đánh dấu trước khi tới TextBox.
            e.Handled = true;
            ReplaceSelection(textBox, state, incoming);
            return;
        }

        if (!ContainsOnlyAllowedNumericInput(incoming, state.AllowDecimal, state.DotIsDecimal))
        {
            e.Handled = true;
            return;
        }

        // Sở hữu luôn đường TextInput giúp hành vi giống nhau trên Win32 và Linux,
        // kể cả khi TextInput đã bị đánh dấu Handled bởi IME/native platform.
        e.Handled = true;
        ReplaceSelection(textBox, state, incoming);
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
        foreach (var ch in text)
        {
            if (ch is >= '0' and <= '9')
                return true;
        }

        return false;
    }

    private static bool ContainsOnlyAllowedNumericInput(string text, bool allowDecimal, bool dotIsDecimal)
    {
        foreach (var ch in text)
        {
            if (ch is >= '0' and <= '9')
                continue;
            if (allowDecimal && (ch == ',' || (dotIsDecimal && ch == '.')))
                continue;
            return false;
        }

        return text.Length > 0;
    }

    private static bool RemainingTextContainsDecimalSeparator(TextBox textBox, bool dotIsDecimal)
    {
        var current = textBox.Text ?? string.Empty;
        var start = Math.Clamp(Math.Min(textBox.SelectionStart, textBox.SelectionEnd), 0, current.Length);
        var end = Math.Clamp(Math.Max(textBox.SelectionStart, textBox.SelectionEnd), start, current.Length);
        var remaining = current.Remove(start, end - start);
        return remaining.Contains(',') || (dotIsDecimal && remaining.Contains('.'));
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
        public int? PendingCaretOverride;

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
