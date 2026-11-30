using System;
using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using ShopHoa.Helpers;

namespace ShopHoa.Helpers;

/// <summary>
/// Cơ chế nhập số dùng chung cho các TextBox số thuần:
/// - Khi đang focus: thêm dấu chấm hàng nghìn ngay sau mỗi 3 chữ số (issue #121),
///   đồng thời giữ nguyên chữ số và vị trí con trỏ người dùng đang gõ.
/// - Khi rời ô hoặc nhấn Enter: parse/định dạng lại và báo lỗi nếu sai.
/// Dùng cho các ô không có StyledProperty Value riêng (tồn kho, số lượng nhanh,
/// số tiền thu/thanh toán...). MoneyTextBox dùng chung hàm FormatLive bên dưới.
/// </summary>
public static class NumericTextEdit
{
    private static readonly ConditionalWeakTable<TextBox, TrangThaiNhap> TrangThai = new();

    private sealed class TrangThaiNhap
    {
        public bool DangCapNhat;
        public bool DangSoanThao;
    }

    public static void ApDung(
        TextBox textBox,
        decimal maximum = 999999999m,
        bool allowDecimal = true,
        string? tenTruong = null,
        Action? onCommit = null)
    {
        var ten = string.IsNullOrWhiteSpace(tenTruong) ? "Số liệu" : tenTruong;
        var trangThai = TrangThai.GetValue(textBox, static _ => new TrangThaiNhap());

        textBox.GotFocus += (_, _) =>
        {
            trangThai.DangSoanThao = true;
            SelectAllIfUntouched(textBox, textBox.Text);
        };
        textBox.TextChanged += (_, _) =>
        {
            if (trangThai.DangSoanThao)
                FormatLive(textBox, maximum, allowDecimal);
        };
        textBox.AddHandler(
            InputElement.PointerReleasedEvent,
            (_, e) =>
            {
                if (e.InitialPressMouseButton == MouseButton.Left)
                    SelectAllIfUntouched(textBox, textBox.Text);
            },
            RoutingStrategies.Tunnel | RoutingStrategies.Bubble,
            handledEventsToo: true);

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
            trangThai.DangSoanThao = false;
            if (Commit(textBox, maximum, allowDecimal, ten))
                onCommit?.Invoke();
        };
    }

    /// <summary>
    /// Thêm dấu chấm hàng nghìn ngay khi gõ, không đợi Enter hoặc rời ô.
    /// Dùng chung cho TextBox số thuần và cho MoneyTextBox.
    /// Trả về false nếu đang gõ dở (IME, âm, thập phân không hợp lệ) và giữ nguyên text.
    /// </summary>
    public static bool FormatLive(TextBox textBox, decimal maximum, bool allowDecimal = true)
    {
        var trangThai = TrangThai.GetValue(textBox, static _ => new TrangThaiNhap());
        if (trangThai.DangCapNhat)
            return false;

        var text = textBox.Text ?? string.Empty;
        var caret = textBox.CaretIndex;
        if (!MoneyInput.TryFormatEditingText(
                text, caret, maximum, out var formatted, out var formattedCaret, allowDecimal))
            return false;

        if (formatted == text)
            return true;

        trangThai.DangCapNhat = true;
        try
        {
            var selectionStart = Math.Clamp(textBox.SelectionStart, 0, formatted.Length);
            var selectionEnd = Math.Clamp(textBox.SelectionEnd, 0, formatted.Length);
            textBox.SetCurrentValue(TextBox.TextProperty, formatted);
            textBox.CaretIndex = Math.Clamp(formattedCaret, 0, formatted.Length);
            if (selectionStart != selectionEnd)
            {
                textBox.SelectionStart = selectionStart;
                textBox.SelectionEnd = selectionEnd;
            }
        }
        finally
        {
            trangThai.DangCapNhat = false;
        }

        return true;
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

    private static void SelectAllIfUntouched(TextBox textBox, string? textAtFocus)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (textBox.IsFocused && textBox.Text == textAtFocus && !string.IsNullOrEmpty(textBox.Text))
                textBox.SelectAll();
        }, DispatcherPriority.Input);
    }
}
