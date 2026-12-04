using System;
using System.Linq;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ShopHoa.Helpers;

namespace ShopHoa.Controls;

/// <summary>
/// Ô nhập số tiền dùng chung:
/// - Dùng chung cấu hình bàn phím số và SelectAll khi focus tại <see cref="NumericTextEdit"/>,
///   giữ đường nhập IME native của hệ điều hành và chỉ lọc dữ liệu số ở lớp nhập liệu.
/// - Khi đang focus: tự chèn dấu phân cách hàng nghìn ngay lập tức, giữ đúng vị trí con trỏ
///   và đồng bộ Value về ViewModel theo thời gian thực.
/// - Khi rời ô / nhấn Enter: parse một lần, cập nhật Value và định dạng lại để hiển thị.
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

    public static readonly StyledProperty<string?> WatermarkProperty =
        AvaloniaProperty.Register<MoneyTextBox, string?>(nameof(Watermark), "0");

    public static readonly StyledProperty<bool> IsReadOnlyProperty =
        AvaloniaProperty.Register<MoneyTextBox, bool>(nameof(IsReadOnly));

    private static readonly ConditionalWeakTable<TextBox, MoneyTextBox> Owners = new();

    static MoneyTextBox()
    {
        WindowsImeTextInputFix.CompositionEnded += static input =>
        {
            if (Owners.TryGetValue(input, out var owner))
                owner.OnImeCompositionEnded();
        };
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
    private bool _compositionEndPending;

    public MoneyTextBox()
    {
        InitializeComponent();
        Owners.Add(Input, this);

        AddHandler(InputElement.PointerPressedEvent, (_, e) =>
        {
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || Input is null || Input.IsFocused)
                return;

            // Chỉ tự chuyển focus khi click vào vùng viền ngoài Input;
            // nếu click trực tiếp vào Input, để AttachSelectAllOnFocus xử lý focus + SelectAll đúng lần click đầu.
            var clickedInsideInput = e.Source is Visual visual
                && (ReferenceEquals(visual, Input) || visual.GetVisualAncestors().Any(a => ReferenceEquals(a, Input)));
            if (!clickedInsideInput)
                Input.Focus();
        }, RoutingStrategies.Tunnel);

        NumericTextEdit.ConfigureNumericKeyboard(Input, allowDecimal: true, dotIsDecimal: false);
        NumericTextEdit.AttachSelectAllOnFocus(Input);

        Input.GotFocus += OnInputGotFocus;
        Input.LostFocus += OnInputLostFocus;
        // Routed TextChanged với handledEventsToo bảo đảm nhận được thay đổi
        // từ pipeline bàn phím native/IME và binding của Avalonia 11 ngay ở
        // lượt thay đổi hiện tại, không phụ thuộc Enter hoặc LostFocus.
        Input.AddHandler(
            TextBox.TextChangedEvent,
            (_, e) => OnInputTextChanged(Input, e),
            RoutingStrategies.Bubble,
            handledEventsToo: true);
        Input.KeyDown += OnInputKeyDown;
        Input.IsReadOnly = IsReadOnly;

        SyncFromValue();
    }

    public void FocusInput()
    {
        if (WindowsImeTextInputFix.IsComposing(Input))
            return;

        Input.Focus();
        if (Input.IsFocused && !string.IsNullOrEmpty(Input.Text))
            Input.SelectAll();
    }

    public void CommitInput()
    {
        WindowsImeTextInputFix.CommitComposition(Input);
        CommitFromInputText();
    }

    private void OnInputGotFocus(object? sender, RoutedEventArgs e)
    {
        _isEditing = true;
    }

    private void OnInputKeyDown(object? sender, KeyEventArgs e)
    {
        // IME đang dùng Enter/phím số để tạo tổ hợp: không nuốt phím, không commit.
        if (WindowsImeTextInputFix.IsComposing(Input))
            return;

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
        WindowsImeTextInputFix.CommitComposition(Input);
        CommitFromInputText();
    }

    private void OnInputTextChanged(object? sender, TextChangedEventArgs e)
    {
        // Avalonia xóa preedit ngay khi Text/CaretIndex đổi. Để nguyên ô nhập
        // trong suốt phiên IME, chỉ chuẩn hóa khi CompositionEnded phát ra.
        if (WindowsImeTextInputFix.IsComposing(Input) || _updatingText)
            return;

        NumericTextEdit.MarkUserInteracted(Input);

        // IsFocused có thể đã đúng trước GotFocus trong pipeline nhập native;
        // không để thứ tự event làm trì hoãn format đến Enter/LostFocus.
        if (_isEditing || Input.IsFocused)
        {
            FormatEditingText();
            return;
        }

        // Thay đổi từ code/binding khi không có focus: coi như giá trị mới cần xác nhận.
        CommitFromInputText();
    }

    private void OnImeCompositionEnded()
    {
        if (_compositionEndPending)
            return;

        // Không sửa Text/CaretIndex ngay trong WndProc/TextInput của IME.
        _compositionEndPending = true;
        Dispatcher.UIThread.Post(() =>
        {
            _compositionEndPending = false;
            NumericTextEdit.RecoverDigitAfterComposition(Input);
            if (_isEditing || Input.IsFocused)
                FormatEditingText();
        }, DispatcherPriority.Input);
    }

    private void FormatEditingText()
    {
        if (WindowsImeTextInputFix.IsComposing(Input) || _updatingText)
            return;

        var currentText = Input.Text ?? string.Empty;
        var effectiveCaret = Input.CaretIndex;

        var cleaned = new System.Text.StringBuilder(currentText.Length);
        var cleanedCaret = 0;
        for (var i = 0; i < currentText.Length; i++)
        {
            var ch = currentText[i];
            if (ch is >= '0' and <= '9' or '.' or ',')
            {
                cleaned.Append(ch);
                if (i < effectiveCaret) cleanedCaret++;
            }
        }
        if (cleaned.Length != currentText.Length)
        {
            currentText = cleaned.ToString();
            effectiveCaret = cleanedCaret;
        }

        if (MoneyInput.TryFormatEditingText(
                currentText,
                effectiveCaret,
                Maximum,
                out var formatted,
                out var nextCaret,
                allowDecimal: true))
        {
            if (formatted != (Input.Text ?? string.Empty))
            {
                _updatingText = true;
                try
                {
                    Input.SetCurrentValue(TextBox.TextProperty, formatted);
                }
                finally
                {
                    _updatingText = false;
                }
            }

            if (Input.CaretIndex != nextCaret || Input.SelectionStart != nextCaret || Input.SelectionEnd != nextCaret)
            {
                Input.CaretIndex = nextCaret;
                Input.SelectionStart = nextCaret;
                Input.SelectionEnd = nextCaret;
            }
        }
        else if (currentText != (Input.Text ?? string.Empty))
        {
            _updatingText = true;
            try
            {
                Input.SetCurrentValue(TextBox.TextProperty, currentText);
                Input.CaretIndex = Math.Clamp(effectiveCaret, 0, currentText.Length);
                Input.SelectionStart = Input.CaretIndex;
                Input.SelectionEnd = Input.CaretIndex;
            }
            finally
            {
                _updatingText = false;
            }
        }

        var raw = (Input.Text ?? string.Empty).Trim();
        if (raw.Length == 0)
            GanValue(0m);
        else if (MoneyInput.TryParse(raw, false, out var value, out _) && value <= Maximum)
            GanValue(value);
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
        if (MoneyInput.TryParse(raw, false, out var parsed, out var loi)
            && parsed <= Maximum)
        {
            GanValue(parsed);
            var formatted = MoneyInput.Format(Value);
            _updatingText = true;
            try
            {
                if (Input.Text != formatted)
                    Input.SetCurrentValue(TextBox.TextProperty, formatted);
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
        // Không ghi đè nội dung người dùng đang gõ, kể cả khi cờ GotFocus chưa kịp chạy.
        if (_isEditing || Input.IsFocused)
            return;

        var formatted = MoneyInput.Format(Value);
        _updatingText = true;
        try
        {
            if (Input is not null && Input.Text != formatted)
                Input.SetCurrentValue(TextBox.TextProperty, formatted);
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
