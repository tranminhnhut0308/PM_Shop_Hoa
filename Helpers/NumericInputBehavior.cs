using System;
using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace ShopHoa.Helpers;

/// <summary>
/// Cơ chế nhập số dùng chung cho toàn bộ ShopHoa (tiền, số lượng, tồn kho...).
/// Mọi ô nhập số đều đi qua một bộ format/parse duy nhất ở <see cref="MoneyInput"/>
/// và <see cref="SoLuongFormat"/>, không phụ thuộc CultureInfo hay bộ gõ của Windows.
///
/// - Khi đang gõ: tự chèn dấu phân cách hàng nghìn ngay lập tức nhưng giữ nguyên
///   vị trí con trỏ, bỏ qua chuỗi tạm của IME tiếng Việt (Telex/VNI).
/// - Khi rời ô / Enter: parse một lần sang decimal, format lại để hiển thị.
/// - Khi focus lần đầu: bôi đen toàn bộ nội dung cũ; những lần click sau vẫn cho
///   phép đặt con trỏ để sửa một phần.
/// </summary>
public static class NumericInputBehavior
{
    private static readonly ConditionalWeakTable<TextBox, TrangThai> TrangThais = new();

    public static NumericInputOptions Money(decimal maximum, string tenTruong) =>
        new(maximum, true, MoneyInput.Format, tenTruong);

    public static NumericInputOptions Quantity(decimal maximum, string tenTruong) =>
        new(maximum, true, SoLuongFormat.HienThi, tenTruong, DotIsDecimal: true);

    /// <summary>Cập nhật chuỗi đang gõ: chèn dấu chấm hàng nghìn mà không nhảy con trỏ.</summary>
    public static bool FormatLive(TextBox box, NumericInputOptions options)
    {
        var state = TrangThais.GetValue(box, static _ => new TrangThai());
        if (state.Updating)
            return false;

        if (!MoneyInput.TryFormatEditingText(
                box.Text,
                box.CaretIndex,
                options.Maximum,
                out var formatted,
                out var caret,
                options.AllowDecimal,
                options.DotIsDecimal))
            return false;

        if (formatted != box.Text)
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

        if (box.CaretIndex != caret)
            box.CaretIndex = caret;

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
            loi = $"{options.TenTruong} không được để trống.";
            return false;
        }

        if (!options.AllowDecimal && raw.Contains(','))
        {
            loi = $"{options.TenTruong} chỉ được nhập số nguyên.";
            return false;
        }

        if (!MoneyInput.TryParse(raw, false, out value, out loi, options.TenTruong) || value > options.Maximum)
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

        ShowError(box, string.Empty);
        return true;
    }

    public static void ShowError(TextBox box, string message) => ToolTip.SetTip(box, message);

    /// <summary>
    /// Tự bôi đen nội dung cũ đúng một lần khi ô nhận focus (click, Tab hoặc điều hướng
    /// bằng bàn phím). Click lần sau không bôi đen lại người dùng vẫn sửa được một phần.
    /// </summary>
    public static void AttachSelectAll(TextBox box)
    {
        var state = TrangThais.GetValue(box, static _ => new TrangThai());

        box.GotFocus += (_, _) =>
        {
            state.SelectPending = true;
            var textAtFocus = box.Text;
            Dispatcher.UIThread.Post(() =>
            {
                if (!state.SelectPending || !box.IsFocused || box.Text != textAtFocus)
                    return;
                SelectAllIfNotEmpty(box);
                state.SelectPending = false;
            }, DispatcherPriority.Input);
        };

        box.AddHandler(
            InputElement.PointerReleasedEvent,
            (_, e) =>
            {
                if (e.InitialPressMouseButton != MouseButton.Left)
                    return;
                if (state.SelectPending && box.IsFocused)
                {
                    SelectAllIfNotEmpty(box);
                    state.SelectPending = false;
                }
            },
            RoutingStrategies.Tunnel | RoutingStrategies.Bubble,
            handledEventsToo: true);
    }

    /// <summary>Gắn toàn bộ hành vi nhập số cho một TextBox thuần (không có Value riêng).</summary>
    public static void Attach(
        TextBox box,
        NumericInputOptions options,
        Action<string>? onTextChanged = null,
        Action? onCommit = null)
    {
        AttachSelectAll(box);

        box.TextChanged += (_, _) =>
        {
            if (TrangThais.GetValue(box, static _ => new TrangThai()).Updating)
                return;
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

    private static void SelectAllIfNotEmpty(TextBox box)
    {
        if (!string.IsNullOrEmpty(box.Text))
            box.SelectAll();
    }

    private sealed class TrangThai
    {
        public bool Updating;
        public bool SelectPending;
    }
}

/// <summary>Quy tắc định dạng cho một ô nhập số: trần, thập phân, hàm format và tên trường báo lỗi.</summary>
public sealed record NumericInputOptions(
    decimal Maximum,
    bool AllowDecimal,
    Func<decimal, string> Format,
    string TenTruong,
    bool DotIsDecimal = false);
