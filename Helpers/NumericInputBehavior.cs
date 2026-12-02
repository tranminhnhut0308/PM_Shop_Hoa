using System;
using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace ShopHoa.Helpers;

/// <summary>
/// Cơ chế nhập số dùng chung cho toàn bộ ShopHoa (tiền, số lượng, tồn kho, bộ lọc...).
/// Mọi ô nhập số đều đi qua một bộ format/parse duy nhất ở <see cref="MoneyInput"/>
/// và <see cref="SoLuongFormat"/>, không phụ thuộc CultureInfo hay bộ gõ của Windows.
///
/// - Tắt IME composition trên ô nhập số và chuẩn hóa phím số hàng trên (D0..D9) lẫn Numpad,
///   nên bàn phím tiếng Việt (Telex/VNI/Vietnamese layout), tiếng Anh (US), UniKey, EVKey
///   đều cho cùng kết quả ngay từng ký tự.
/// - Khi đang gõ: tự chèn dấu chấm phân cách hàng nghìn ngay lập tức, giữ nguyên vị trí
///   con trỏ và cho phép Backspace/Delete trơn tru qua dấu chấm.
/// - Khi focus lần đầu (click, Tab, điều hướng phím): bôi đen toàn bộ nội dung cũ đúng một lần
///   để người dùng gõ thay thế nhanh; click lần sau vẫn đặt con trỏ sửa một phần bình thường.
/// - Khi rời ô / Enter: parse sang decimal, format lại chuẩn vi-VN.
/// </summary>
public static class NumericInputBehavior
{
    private const long DigitKeyWindowMs = 80;
    private static readonly ConditionalWeakTable<TextBox, TrangThai> TrangThais = new();

    public static NumericInputOptions Money(decimal maximum, string tenTruong, bool allowDecimal = true) =>
        new(maximum, allowDecimal, MoneyInput.Format, tenTruong);

    public static NumericInputOptions OptionalMoney(decimal maximum, string tenTruong, bool allowDecimal = true) =>
        new(maximum, allowDecimal, MoneyInput.Format, tenTruong, DotIsDecimal: false, AllowEmpty: true);

    public static NumericInputOptions Quantity(decimal maximum, string tenTruong) =>
        new(maximum, true, SoLuongFormat.HienThi, tenTruong, DotIsDecimal: true);

    /// <summary>
    /// Cấu hình bàn phím số thống nhất cho một TextBox:
    /// tắt IME composition, chuẩn hóa hàng phím số D0..D9 (kể cả layout Vietnamese 0000042a),
    /// hỗ trợ Numpad và cho phép Backspace/Delete qua dấu chấm hàng nghìn không bị kẹt con trỏ.
    /// </summary>
    public static void ConfigureNumericKeyboard(TextBox box, NumericInputOptions options)
    {
        var state = TrangThais.GetValue(box, static _ => new TrangThai());
        state.Options = options;
        InputMethod.SetIsInputMethodEnabled(box, false);

        if (state.KeyboardConfigured)
            return;

        state.KeyboardConfigured = true;

        box.AddHandler(
            InputElement.KeyDownEvent,
            (_, e) => HandleNumericKeyDown(box, state, e),
            RoutingStrategies.Tunnel,
            handledEventsToo: false);

        box.AddHandler(
            InputElement.TextInputEvent,
            (_, e) => HandleNumericTextInput(box, state, e),
            RoutingStrategies.Tunnel,
            handledEventsToo: false);
    }

    /// <summary>Cập nhật chuỗi đang gõ: chèn dấu chấm hàng nghìn mà không nhảy con trỏ.</summary>
    public static bool FormatLive(TextBox box, NumericInputOptions options)
    {
        var state = TrangThais.GetValue(box, static _ => new TrangThai());
        if (state.Updating)
            return false;

        var currentText = box.Text ?? string.Empty;
        var effectiveCaret = state.PendingCaretOverride ?? box.CaretIndex;
        state.PendingCaretOverride = null;
        var dotIsDecimal = options.DotIsDecimal
            && !IsDeletionFromGroupedInteger(state.LastFormattedText, currentText);

        if (!MoneyInput.TryFormatEditingText(
                currentText,
                effectiveCaret,
                options.Maximum,
                out var formatted,
                out var caret,
                options.AllowDecimal,
                dotIsDecimal))
            return false;

        if (formatted != currentText)
        {
            state.Updating = true;
            try
            {
                box.SetCurrentValue(TextBox.TextProperty, formatted);
            }
            finally
            {
                state.Updating = false;
            }
        }

        if (box.CaretIndex != caret || box.SelectionStart != caret || box.SelectionEnd != caret)
        {
            box.CaretIndex = caret;
            box.SelectionStart = caret;
            box.SelectionEnd = caret;
        }

        state.LastFormattedText = formatted;
        return true;
    }

    /// <summary>Đọc giá trị số thực tế từ chuỗi hiển thị, không dùng chuỗi đã format để tính toán.</summary>
    public static bool TryCommit(
        string? text,
        NumericInputOptions options,
        out decimal value,
        out string formatted,
        out string loi)
    {
        value = 0m;
        formatted = text ?? string.Empty;
        loi = string.Empty;

        var raw = (text ?? string.Empty).Trim();
        if (raw.Length == 0)
        {
            if (options.AllowEmpty)
            {
                formatted = string.Empty;
                return true;
            }

            loi = $"{options.TenTruong} không được để trống.";
            return false;
        }

        if (!options.AllowDecimal && raw.Contains(','))
        {
            loi = $"{options.TenTruong} chỉ được nhập số nguyên.";
            return false;
        }

        if (options.DotIsDecimal)
        {
            if (!SoLuongFormat.TryParse(raw, out value))
            {
                loi = $"{options.TenTruong} chỉ được nhập bằng số, không nhập chữ.";
                return false;
            }

            if (value < 0m)
            {
                loi = $"{options.TenTruong} không được âm.";
                return false;
            }

            if (value > options.Maximum)
            {
                loi = $"{options.TenTruong} không được vượt quá {options.Format(options.Maximum)}.";
                return false;
            }
        }
        else if (!MoneyInput.TryParse(raw, false, out value, out loi, options.TenTruong) || value > options.Maximum)
        {
            if (string.IsNullOrWhiteSpace(loi))
                loi = $"{options.TenTruong} không được vượt quá {options.Format(options.Maximum)}.";
            return false;
        }

        formatted = options.Format(value);
        return true;
    }

    /// <summary>Chốt nội dung ô nhập: parse sang decimal rồi format lại chuỗi hiển thị.</summary>
    public static bool Commit(TextBox box, NumericInputOptions options)
    {
        WindowsImeTextInputFix.CommitComposition(box);

        if (!TryCommit(box.Text, options, out _, out var formatted, out var loi))
        {
            box.CaretIndex = box.Text?.Length ?? 0;
            ShowError(box, loi);
            return false;
        }

        var state = TrangThais.GetValue(box, static _ => new TrangThai());
        state.Updating = true;
        try
        {
            if (box.Text != formatted)
                box.SetCurrentValue(TextBox.TextProperty, formatted);
        }
        finally
        {
            state.Updating = false;
        }

        state.LastFormattedText = formatted;
        ShowError(box, string.Empty);
        return true;
    }

    public static void ShowError(TextBox box, string message) =>
        ToolTip.SetTip(box, string.IsNullOrEmpty(message) ? null : message);

    /// <summary>
    /// Tự bôi đen nội dung cũ đúng một lần khi ô nhận focus (click, Tab hoặc điều hướng
    /// bằng bàn phím). Click lần sau khi đã focus vẫn đặt con trỏ để sửa một phần nội dung.
    /// </summary>
    public static void AttachSelectAll(TextBox box)
    {
        var state = TrangThais.GetValue(box, static _ => new TrangThai());
        if (state.SelectAllAttached)
            return;

        state.SelectAllAttached = true;

        box.AddHandler(
            InputElement.PointerPressedEvent,
            (_, e) =>
            {
                if (e.GetCurrentPoint(box).Properties.IsLeftButtonPressed && !box.IsFocused)
                {
                    state.SelectOnMouseUp = true;
                    state.MouseDownAcquiringFocus = true;
                }
            },
            RoutingStrategies.Tunnel,
            handledEventsToo: true);

        box.GotFocus += (_, _) =>
        {
            state.UserInteractedSinceFocus = false;
            state.LastFormattedText = box.Text ?? string.Empty;

            if (state.MouseDownAcquiringFocus)
                return;

            // Focus bằng Tab, phím điều hướng hoặc code: bôi đen ngay lập tức
            // để người dùng gõ nhanh sau Tab thay thế ngay giá trị cũ.
            SelectAllIfNotEmpty(box);
            var textAtFocus = box.Text;
            Dispatcher.UIThread.Post(() =>
            {
                if (!box.IsFocused
                    || state.UserInteractedSinceFocus
                    || box.Text != textAtFocus
                    || box.SelectionStart != box.SelectionEnd)
                    return;

                SelectAllIfNotEmpty(box);
            }, DispatcherPriority.Input);
        };

        box.AddHandler(
            InputElement.PointerReleasedEvent,
            (_, e) =>
            {
                if (e.InitialPressMouseButton != MouseButton.Left || !state.SelectOnMouseUp)
                    return;

                state.SelectOnMouseUp = false;
                state.MouseDownAcquiringFocus = false;

                // Chỉ bôi đen khi click đơn (không kéo chọn một đoạn) và chưa gõ gì.
                if (box.IsFocused && !state.UserInteractedSinceFocus && box.SelectionStart == box.SelectionEnd)
                    SelectAllIfNotEmpty(box);
            },
            RoutingStrategies.Tunnel | RoutingStrategies.Bubble,
            handledEventsToo: true);

        box.LostFocus += (_, _) =>
        {
            state.SelectOnMouseUp = false;
            state.MouseDownAcquiringFocus = false;
            state.UserInteractedSinceFocus = false;
        };
    }

    /// <summary>Gắn toàn bộ hành vi nhập số cho một TextBox thuần (không có Value riêng).</summary>
    public static void Attach(
        TextBox box,
        NumericInputOptions options,
        Action<string>? onTextChanged = null,
        Action? onCommit = null)
    {
        ConfigureNumericKeyboard(box, options);
        AttachSelectAll(box);

        box.TextChanged += (_, _) =>
        {
            var state = TrangThais.GetValue(box, static _ => new TrangThai());
            if (state.Updating)
                return;
            state.UserInteractedSinceFocus = true;
            FormatLive(box, options);
            onTextChanged?.Invoke(box.Text ?? string.Empty);
        };

        box.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter)
                return;
            e.Handled = true;
            if (Commit(box, options))
                onCommit?.Invoke();
        };

        box.LostFocus += (_, _) =>
        {
            if (Commit(box, options))
                onCommit?.Invoke();
        };
    }

    private static void HandleNumericKeyDown(TextBox box, TrangThai state, KeyEventArgs e)
    {
        if (box.IsReadOnly || !box.IsEnabled)
            return;

        if (e.KeyModifiers == KeyModifiers.None && TryMapDigitKey(e.Key, out var digit))
        {
            state.LastUnshiftedDigit = digit;
            state.LastUnshiftedDigitTick = Environment.TickCount64;
            state.UserInteractedSinceFocus = true;
            return;
        }

        if (e.Key is Key.Back or Key.Delete or Key.Left or Key.Right or Key.Home or Key.End
            or Key.Decimal or Key.OemComma or Key.OemPeriod)
        {
            state.UserInteractedSinceFocus = true;
        }

        // Tránh kẹt con trỏ khi nhấn Backspace/Delete sát dấu chấm hàng nghìn (vd "200|.000").
        var text = box.Text ?? string.Empty;
        if (text.Length == 0 || box.SelectionStart != box.SelectionEnd)
            return;

        var caret = Math.Clamp(box.CaretIndex, 0, text.Length);
        if (e.Key == Key.Back && caret > 0 && text[caret - 1] == '.')
        {
            var nextCaret = caret - 1;
            box.CaretIndex = nextCaret;
            box.SelectionStart = nextCaret;
            box.SelectionEnd = nextCaret;
        }
        else if (e.Key == Key.Delete && caret < text.Length && text[caret] == '.')
        {
            var nextCaret = caret + 1;
            box.CaretIndex = nextCaret;
            box.SelectionStart = nextCaret;
            box.SelectionEnd = nextCaret;
        }
    }

    private static void HandleNumericTextInput(TextBox box, TrangThai state, TextInputEventArgs e)
    {
        if (box.IsReadOnly || !box.IsEnabled || string.IsNullOrEmpty(e.Text))
            return;

        state.UserInteractedSinceFocus = true;
        var options = state.Options;
        var incoming = e.Text;

        // Bàn phím Vietnamese chuẩn của Windows (layout 0000042a) biến hàng phím số 1..0
        // thành ă, â, ê, ô, dấu thanh, đ. Nếu vừa nhấn phím D0..D9 không giữ Shift,
        // đổi thẳng thành chữ số tương ứng để nhập giống hệt bàn phím English (US).
        if (state.TryConsumeUnshiftedDigit(out var mappedDigit)
            && !ContainsAsciiDigit(incoming)
            && incoming is not "," and not ".")
        {
            ReplaceSelection(box, state, mappedDigit.ToString());
            e.Handled = true;
            return;
        }

        if (incoming == ".")
        {
            if (options is not null && options.DotIsDecimal && options.AllowDecimal)
            {
                if (!RemainingTextContainsComma(box))
                    ReplaceSelection(box, state, ",");
                e.Handled = true;
                return;
            }

            // Ở ô tiền tệ, dấu chấm là dấu phân cách hàng nghìn tự động chèn;
            // bỏ qua khi người dùng gõ tay để tránh nhảy con trỏ.
            e.Handled = true;
            return;
        }

        if (incoming == ",")
        {
            if (options is not null && (!options.AllowDecimal || RemainingTextContainsComma(box)))
                e.Handled = true;
            return;
        }

        // Chặn chữ cái/ký tự đặc biệt gõ nhầm vào ô số (dán từ Clipboard không đi qua TextInput).
        if (!ContainsOnlyAllowedNumericInput(incoming, options?.AllowDecimal ?? true))
            e.Handled = true;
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

    private static bool ContainsOnlyAllowedNumericInput(string text, bool allowDecimal)
    {
        foreach (var ch in text)
        {
            if (ch is >= '0' and <= '9')
                continue;
            if (allowDecimal && ch == ',')
                continue;
            return false;
        }

        return text.Length > 0;
    }

    private static bool RemainingTextContainsComma(TextBox box)
    {
        var current = box.Text ?? string.Empty;
        var start = Math.Clamp(Math.Min(box.SelectionStart, box.SelectionEnd), 0, current.Length);
        var end = Math.Clamp(Math.Max(box.SelectionStart, box.SelectionEnd), start, current.Length);
        var remaining = current.Remove(start, end - start);
        return remaining.Contains(',');
    }

    private static void ReplaceSelection(TextBox box, TrangThai state, string insertText)
    {
        var current = box.Text ?? string.Empty;
        var start = Math.Clamp(Math.Min(box.SelectionStart, box.SelectionEnd), 0, current.Length);
        var end = Math.Clamp(Math.Max(box.SelectionStart, box.SelectionEnd), start, current.Length);
        var updated = current.Remove(start, end - start).Insert(start, insertText);
        var nextCaret = start + insertText.Length;

        state.PendingCaretOverride = nextCaret;
        box.SetCurrentValue(TextBox.TextProperty, updated);

        // Nếu TextBox chưa gắn FormatLive qua TextChanged (vd cartQuantityBox),
        // bảo đảm con trỏ vẫn đặt đúng sau ký tự vừa chèn.
        if (state.PendingCaretOverride.HasValue)
        {
            var clamped = Math.Clamp(state.PendingCaretOverride.Value, 0, (box.Text ?? string.Empty).Length);
            state.PendingCaretOverride = null;
            box.CaretIndex = clamped;
            box.SelectionStart = clamped;
            box.SelectionEnd = clamped;
        }
    }

    private static bool IsDeletionFromGroupedInteger(string previousFormatted, string currentText)
    {
        if (string.IsNullOrEmpty(previousFormatted)
            || previousFormatted.Contains(',')
            || !previousFormatted.Contains('.')
            || currentText.Contains(',')
            || !currentText.Contains('.')
            || currentText.Length >= previousFormatted.Length)
            return false;

        var prevDot = previousFormatted.IndexOf('.');
        var currDot = currentText.IndexOf('.');
        return prevDot > 0 && currDot == prevDot;
    }

    private static void SelectAllIfNotEmpty(TextBox box)
    {
        if (!string.IsNullOrEmpty(box.Text))
            box.SelectAll();
    }

    private sealed class TrangThai
    {
        public bool Updating;
        public bool SelectAllAttached;
        public bool KeyboardConfigured;
        public bool SelectOnMouseUp;
        public bool MouseDownAcquiringFocus;
        public bool UserInteractedSinceFocus;
        public char LastUnshiftedDigit;
        public long LastUnshiftedDigitTick;
        public int? PendingCaretOverride;
        public string LastFormattedText = string.Empty;
        public NumericInputOptions? Options;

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

/// <summary>Quy tắc định dạng cho một ô nhập số: trần, thập phân, hàm format và tên trường báo lỗi.</summary>
public sealed record NumericInputOptions(
    decimal Maximum,
    bool AllowDecimal,
    Func<decimal, string> Format,
    string TenTruong,
    bool DotIsDecimal = false,
    bool AllowEmpty = false);
