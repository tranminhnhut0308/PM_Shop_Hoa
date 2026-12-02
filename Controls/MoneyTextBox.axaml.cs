using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using ShopHoa.Helpers;

namespace ShopHoa.Controls;

/// <summary>
/// Ô nhập số dùng chung cho toàn bộ ShopHoa (tiền, số lượng, tồn kho...).
/// Mọi thao tác format/parse/focus/bàn phím đều đi qua <see cref="NumericInputBehavior"/> và
/// <see cref="MoneyInput"/> nên kết quả không đổi theo CultureInfo hay bộ gõ Windows.
///
/// - Tắt IME composition, chuẩn hóa phím số hàng trên và Numpad cho cả bàn phím VIE/ENG.
/// - Khi đang focus: tự chèn dấu phân cách hàng nghìn ngay từng ký tự, giữ nguyên
///   vị trí con trỏ.
/// - Khi focus lần đầu: bôi đen toàn bộ số cũ để nhập thay thế nhanh.
/// - Khi rời ô / Enter: parse sang decimal, gán vào Value rồi format lại để hiển thị.
/// - Khi Value đổi từ ViewModel lúc không focus: đồng bộ nội dung hiển thị.
/// </summary>
public partial class MoneyTextBox : UserControl
{
    public static readonly StyledProperty<decimal> ValueProperty =
        AvaloniaProperty.Register<MoneyTextBox, decimal>(
            nameof(Value),
            defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<decimal> MaximumProperty =
        AvaloniaProperty.Register<MoneyTextBox, decimal>(
            nameof(Maximum),
            MoneyInput.GiaTienToiDa);

    public static readonly StyledProperty<decimal> MinimumProperty =
        AvaloniaProperty.Register<MoneyTextBox, decimal>(nameof(Minimum));

    public static readonly StyledProperty<bool> AllowDecimalProperty =
        AvaloniaProperty.Register<MoneyTextBox, bool>(nameof(AllowDecimal), true);

    public static readonly StyledProperty<bool> DinhDangSoLuongProperty =
        AvaloniaProperty.Register<MoneyTextBox, bool>(nameof(DinhDangSoLuong));

    public static readonly StyledProperty<string?> WatermarkProperty =
        AvaloniaProperty.Register<MoneyTextBox, string?>(nameof(Watermark), "0");

    public static readonly StyledProperty<bool> IsReadOnlyProperty =
        AvaloniaProperty.Register<MoneyTextBox, bool>(nameof(IsReadOnly));

    static MoneyTextBox()
    {
        ValueProperty.Changed.AddClassHandler<MoneyTextBox>(static (control, _) =>
        {
            control.SyncFromValue();
            control.ValueChanged?.Invoke(control, EventArgs.Empty);
        });
        IsReadOnlyProperty.Changed.AddClassHandler<MoneyTextBox>(static (control, _) =>
        {
            if (control.Input is not null)
                control.Input.IsReadOnly = control.IsReadOnly;
        });
        MinimumProperty.Changed.AddClassHandler<MoneyTextBox>(static (control, _) => control.SyncFromValue());
        MaximumProperty.Changed.AddClassHandler<MoneyTextBox>(static (control, _) =>
        {
            control.RefreshKeyboardOptions();
            control.SyncFromValue();
        });
        AllowDecimalProperty.Changed.AddClassHandler<MoneyTextBox>(static (control, _) => control.RefreshKeyboardOptions());
        DinhDangSoLuongProperty.Changed.AddClassHandler<MoneyTextBox>(static (control, _) =>
        {
            control.RefreshKeyboardOptions();
            control.SyncFromValue();
        });
    }

    public decimal Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public decimal Maximum
    {
        get => GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    public decimal Minimum
    {
        get => GetValue(MinimumProperty);
        set => SetValue(MinimumProperty, value);
    }

    public bool AllowDecimal
    {
        get => GetValue(AllowDecimalProperty);
        set => SetValue(AllowDecimalProperty, value);
    }

    public bool DinhDangSoLuong
    {
        get => GetValue(DinhDangSoLuongProperty);
        set => SetValue(DinhDangSoLuongProperty, value);
    }

    public string? Watermark
    {
        get => GetValue(WatermarkProperty);
        set => SetValue(WatermarkProperty, value);
    }

    public bool IsReadOnly
    {
        get => GetValue(IsReadOnlyProperty);
        set => SetValue(IsReadOnlyProperty, value);
    }

    public event EventHandler? ValueChanged;

    private bool _updatingText;
    private bool _isEditing;

    private NumericInputOptions Options => DinhDangSoLuong
        ? NumericInputBehavior.Quantity(Maximum, "Số lượng")
        : new NumericInputOptions(Maximum, AllowDecimal, MoneyInput.Format, "Số tiền");

    public MoneyTextBox()
    {
        InitializeComponent();

        AddHandler(InputElement.PointerPressedEvent, (_, e) =>
        {
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || Input is null || Input.IsFocused)
                return;

            // Chỉ tự chuyển focus khi click vào vùng viền ngoài Input;
            // nếu click trực tiếp vào Input, để AttachSelectAll xử lý focus + SelectAll đúng lần click đầu.
            var clickedInsideInput = e.Source is Visual visual
                && (ReferenceEquals(visual, Input) || visual.GetVisualAncestors().Any(a => ReferenceEquals(a, Input)));
            if (!clickedInsideInput)
                Input.Focus();
        }, RoutingStrategies.Tunnel);

        NumericInputBehavior.ConfigureNumericKeyboard(Input, Options);
        NumericInputBehavior.AttachSelectAll(Input);
        Input.GotFocus += OnInputGotFocus;
        Input.LostFocus += OnInputLostFocus;
        Input.TextChanged += OnInputTextChanged;
        Input.KeyDown += OnInputKeyDown;
        Input.IsReadOnly = IsReadOnly;

        SyncFromValue();
    }

    private void RefreshKeyboardOptions()
    {
        if (Input is not null)
            NumericInputBehavior.ConfigureNumericKeyboard(Input, Options);
    }

    public void FocusInput() => Input.Focus();

    public void CommitInput()
    {
        WindowsImeTextInputFix.CommitComposition(Input);
        CommitFromInputText();
    }

    private void OnInputGotFocus(object? sender, RoutedEventArgs e) => _isEditing = true;

    private void OnInputKeyDown(object? sender, KeyEventArgs e)
    {
        // Enter đã được xử lý ở tầng điều hướng (MainWindow): không commit/xóa focus lần 2.
        if (e.Handled)
            return;

        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            CommitInput();
            TopLevel.GetTopLevel(this)?.FocusManager?.ClearFocus();
        }
    }

    private void OnInputLostFocus(object? sender, RoutedEventArgs e)
    {
        _isEditing = false;
        CommitInput();
    }

    private void OnInputTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (_updatingText)
            return;

        if (_isEditing)
        {
            // Vừa gõ vừa định dạng, nhưng MoneyInput giữ nguyên chuỗi tạm của IME
            // và khôi phục đúng vị trí con trỏ sau khi chèn dấu chấm.
            NumericInputBehavior.FormatLive(Input, Options);

            var raw = (Input.Text ?? string.Empty).Trim();
            if (raw.Length == 0)
                GanValue(0m);
            else if (DocGiaTri(raw, out var value))
                GanValue(value);
            return;
        }

        CommitFromInputText();
    }

    private bool DocGiaTri(string raw, out decimal value)
    {
        value = 0m;
        if (!AllowDecimal && raw.Contains(','))
            return false;

        var hopLe = DinhDangSoLuong
            ? SoLuongFormat.TryParse(raw, out value)
            : MoneyInput.TryParse(raw, false, out value, out _, "Số tiền");
        return hopLe && value >= Minimum && value <= Maximum;
    }

    private void GanValue(decimal value)
    {
        if (Value == value)
            return;
        Value = value;
    }

    private void CommitFromInputText()
    {
        var raw = (Input.Text ?? string.Empty).Trim();

        if (raw.Length == 0)
        {
            GanValue(0m);
            CapNhatText(Format(0m));
            ToolTip.SetTip(Input, null);
            return;
        }

        if (DocGiaTri(raw, out var parsed))
        {
            GanValue(parsed);
            CapNhatText(Format(parsed));
            ToolTip.SetTip(Input, null);
            return;
        }

        NumericInputBehavior.TryCommit(raw, Options, out _, out _, out var loi);
        Input.CaretIndex = Input.Text?.Length ?? 0;
        ToolTip.SetTip(Input, string.IsNullOrWhiteSpace(loi)
            ? $"{Options.TenTruong} phải từ {Format(Minimum)} đến {Format(Maximum)}."
            : loi);
    }

    private string Format(decimal value) => DinhDangSoLuong
        ? SoLuongFormat.HienThi(value)
        : MoneyInput.Format(value);

    private void CapNhatText(string formatted)
    {
        _updatingText = true;
        try
        {
            if (Input.Text != formatted)
                Input.Text = formatted;
        }
        finally
        {
            _updatingText = false;
        }
    }

    private void SyncFromValue()
    {
        if (_isEditing)
            return;
        CapNhatText(Format(Value));
    }

    protected override void OnGotFocus(GotFocusEventArgs e)
    {
        base.OnGotFocus(e);
        if (!Input.IsFocused)
            Input.Focus();
    }
}
