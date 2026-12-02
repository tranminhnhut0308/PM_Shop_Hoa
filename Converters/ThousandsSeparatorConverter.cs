using System.Globalization;
using Avalonia.Data.Converters;

namespace ShopHoa.Converters;

public sealed class ThousandsSeparatorConverter : IValueConverter
{
    private static readonly CultureInfo VietnameseCulture = CultureInfo.GetCultureInfo("vi-VN");

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is decimal number)
            return number.ToString("N0", VietnameseCulture);

        return "0";
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        // Dùng chung bộ parse của MoneyInput để không phụ thuộc CultureInfo và
        // không làm mất phần thập phân khi người dùng sửa ô hiển thị.
        return ShopHoa.Helpers.MoneyInput.Parse(value?.ToString());
    }
}
