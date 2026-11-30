using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using ShopHoa.Helpers;

namespace ShopHoa.Controls;

/// <summary>
/// Ô nhập số tiền với trạng thái nhập liệu tách biệt khỏi giá trị đã xác nhận:
/// - Khi đang focus: chỉ chèn dấu chấm hàng nghìn (issue #121), không đẩy Value
///   xuống binding rồi binding lại ghi đè (nguyên nhân làm mất chữ số ở issue #140).
/// - Khi rời ô / nhấn Enter: parse một lần, cập nhật Value và định dạng lại để hiển thị.
/// - Khi Value đổi từ ViewModel lúc không focus: đồng bộ nội dung hiển thị.
/// </summary>
public partial class MoneyTextBox : UserControl
{
    public static readonly StyledProperty<decimal> ValueProperty =
        AvaloniaProperty.Register<MoneyTextBox, decimal>(nameof(Value));

    public static readonly StyledProperty<decimal> MaximumProperty =
        AvaloniaProperty.Register<MoneyTextBox, decimal>(
            nameof(Maximum),
            MoneyInput.GiaTienToiDa);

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

    public MoneyTextBox()
    {
        InitializeComponent();

        AddHandler(InputElement.PointerPressedEvent, (_, e) =>
        {
            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed && Input is not null && !Input.IsFocused)
                Input.Focus();
        }, RoutingStrategies.Tunnel);

        Input.GotFocus += OnInputGotFocus;
        Input.LostFocus += OnInputLostFocus;
        Input.TextChanged += OnInputTextChanged;
        Input.KeyDown += OnInputKeyDown;
        Input.IsReadOnly = IsReadOnly;

        SyncFromValue();
    }

    public void FocusInput()
    {
        Input.Focus();
        SelectAllIfUntouched(Input.Text);
    }

    public void CommitInput()
    {
        WindowsImeTextInputFix.CommitComposition(Input);
        CommitFromInputText();
    }

    private void OnInputGotFocus(object? sender, RoutedEventArgs e)
    {
        _isEditing = true;
        SelectAllIfUntouched(Input.Text);
    }

    private void SelectAllIfUntouched(string? textAtFocus)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (Input is not null && Input.IsFocused && Input.Text == textAtFocus
                && !string.IsNullOrEmpty(Input.Text))
            {
                Input.SelectAll();
            }
        }, DispatcherPriority.Input);
    }

    private void OnInputKeyDown(object? sender, KeyEventArgs e)
    {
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
        WindowsImeTextInputFix.CommitComposition(Input);
        CommitFromInputText();
    }

    private void OnInputTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (_updatingText)
            return;

        if (_isEditing)
        {
            // Issue #121: thêm dấu chấm hàng nghìn ngay khi gõ (mọi loại bàn phím).
            // TryFormatEditingText tự bỏ qua chuỗi đang compose của bộ gõ tiếng Việt
            // nên không làm mất dữ liệu; Value vẫn được cập nhật sau mỗi ký tự.
            NumericTextEdit.FormatLive(Input, Maximum, allowDecimal: true);

            var raw = (Input.Text ?? string.Empty).Trim();
            if (raw.Length == 0)
                Value = 0m;
            else if (MoneyInput.TryParse(raw, false, out var value, out _) && value <= Maximum)
                Value = value;
            return;
        }

        // Thay đổi từ code/binding khi không có focus: coi như giá trị mới cần xác nhận.
        CommitFromInputText();
    }

    private void CommitFromInputText()
    {
        var raw = (Input.Text ?? string.Empty).Trim();
        if (MoneyInput.TryParse(raw, false, out var parsed, out var loi)
            && parsed <= Maximum)
        {
            Value = parsed;
            var formatted = MoneyInput.Format(Value);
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
            ToolTip.SetTip(Input, null);
            return;
        }

        // Không âm thầm xóa dữ liệu người dùng đang có: giữ nguyên nội dung,
        // hiện thông báo và để Value ở giá trị đã xác nhận gần nhất.
        Input.CaretIndex = Input.Text?.Length ?? 0;
        ToolTip.SetTip(Input, string.IsNullOrWhiteSpace(loi)
            ? $"Số tiền không được vượt quá {MoneyInput.Format(Maximum)} đ."
            : loi);
    }

    private void SyncFromValue()
    {
        if (_isEditing)
            return;

        var formatted = MoneyInput.Format(Value);
        _updatingText = true;
        try
        {
            if (Input is not null && Input.Text != formatted)
                Input.Text = formatted;
        }
        finally
        {
            _updatingText = false;
        }
    }

    protected override void OnGotFocus(GotFocusEventArgs e)
    {
        base.OnGotFocus(e);
        if (!Input.IsFocused)
            Input.Focus();
    }
}
