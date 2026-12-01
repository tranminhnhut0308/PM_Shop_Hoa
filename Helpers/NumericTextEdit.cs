using System;
using Avalonia.Controls;
using ShopHoa.Helpers;

namespace ShopHoa.Helpers;

/// <summary>
/// Cổng tương thích cho các TextBox số thuần (tồn kho, khách đặt, quy đổi, số tiền
/// thu/thanh toán...). Toàn bộ logic nằm ở <see cref="NumericInputBehavior"/> để dùng
/// chung với MoneyTextBox, không có bộ format/parse riêng cho từng màn hình.
/// </summary>
public static class NumericTextEdit
{
    public static void ApDung(
        TextBox textBox,
        decimal maximum = 999999999m,
        bool allowDecimal = true,
        string? tenTruong = null,
        Action? onCommit = null,
        Action<string>? onTextChanged = null)
    {
        NumericInputBehavior.Attach(
            textBox,
            TaoTuyChon(maximum, allowDecimal, tenTruong),
            onTextChanged,
            onCommit);
    }

    public static bool Commit(
        TextBox textBox,
        decimal maximum = 999999999m,
        bool allowDecimal = true,
        string? tenTruong = null)
    {
        return NumericInputBehavior.Commit(textBox, TaoTuyChon(maximum, allowDecimal, tenTruong));
    }

    private static NumericInputOptions TaoTuyChon(decimal maximum, bool allowDecimal, string? tenTruong)
    {
        var ten = string.IsNullOrWhiteSpace(tenTruong) ? "Số liệu" : tenTruong.Trim();
        return new NumericInputOptions(
            maximum,
            allowDecimal,
            allowDecimal ? SoLuongFormat.HienThi : MoneyInput.Format,
            ten,
            allowDecimal);
    }
}
