using System;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using ShopHoa.Helpers;

namespace ShopHoa.Helpers;

/// <summary>
/// Cơ chế nhập số dùng chung cho các TextBox số thuần:
/// - Khi đang focus giữ nguyên chuỗi người dùng gõ, không format lại từng ký tự.
/// - Khi rời ô hoặc nhấn Enter mới parse/định dạng và báo lỗi nếu sai.
/// Dùng cho các ô không có StyledProperty Value riêng (tồn kho, số lượng nhanh,
/// số tiền thu/thanh toán...). MoneyTextBox dùng cùng nguyên tắc này.
/// </summary>
public static class NumericTextEdit
{
    public static void ApDung(
        TextBox textBox,
        decimal maximum = 999999999m,
        bool allowDecimal = true,
        string? tenTruong = null,
        Action? onCommit = null)
    {
        var ten = string.IsNullOrWhiteSpace(tenTruong) ? "Số liệu" : tenTruong;

        textBox.GotFocus += (_, _) => SelectAllIfUntouched(textBox, textBox.Text);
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
            if (Commit(textBox, maximum, allowDecimal, ten))
                onCommit?.Invoke();
        };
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
