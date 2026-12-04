using Avalonia;
using Avalonia.Controls;

namespace ShopHoa.Helpers;

/// <summary>
/// Gắn cơ chế nhập tiền dùng chung vào một TextBox hiện có.
/// Dùng cho các ô lọc dạng chuỗi; các giá trị tiền giao dịch vẫn dùng
/// <see cref="ShopHoa.Controls.MoneyTextBox"/> để binding trực tiếp về decimal.
/// </summary>
public static class MoneyTextBoxBehavior
{
    public static readonly AttachedProperty<bool> IsEnabledProperty =
        AvaloniaProperty.RegisterAttached<TextBox, bool>(
            "IsEnabled", typeof(MoneyTextBoxBehavior), false);

    public static readonly AttachedProperty<decimal> MaximumProperty =
        AvaloniaProperty.RegisterAttached<TextBox, decimal>(
            "Maximum", typeof(MoneyTextBoxBehavior), MoneyInput.GiaTienToiDa);

    public static readonly AttachedProperty<string?> FieldNameProperty =
        AvaloniaProperty.RegisterAttached<TextBox, string?>(
            "FieldName", typeof(MoneyTextBoxBehavior), null);

    static MoneyTextBoxBehavior()
    {
        IsEnabledProperty.Changed.AddClassHandler<TextBox>(static (textBox, change) =>
        {
            if (change.NewValue is true)
                Attach(textBox);
        });
        MaximumProperty.Changed.AddClassHandler<TextBox>(static (textBox, _) =>
        {
            if (GetIsEnabled(textBox))
                Attach(textBox);
        });
        FieldNameProperty.Changed.AddClassHandler<TextBox>(static (textBox, _) =>
        {
            if (GetIsEnabled(textBox))
                Attach(textBox);
        });
    }

    private static void Attach(TextBox textBox) => NumericTextEdit.ApDung(
        textBox,
        textBox.GetValue(MaximumProperty),
        allowDecimal: false,
        textBox.GetValue(FieldNameProperty) ?? "Số tiền");

    public static bool GetIsEnabled(TextBox element) => element.GetValue(IsEnabledProperty);
    public static void SetIsEnabled(TextBox element, bool value) => element.SetValue(IsEnabledProperty, value);

    public static decimal GetMaximum(TextBox element) => element.GetValue(MaximumProperty);
    public static void SetMaximum(TextBox element, decimal value) => element.SetValue(MaximumProperty, value);

    public static string? GetFieldName(TextBox element) => element.GetValue(FieldNameProperty);
    public static void SetFieldName(TextBox element, string? value) => element.SetValue(FieldNameProperty, value);
}
