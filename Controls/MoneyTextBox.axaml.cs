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
    private bool _userTypedDot;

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
        Input.AddHandler(
            InputElement.KeyDownEvent,
            OnInputTunnelKeyDown,
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
        Input.AddHandler(
            InputElement.TextInputEvent,
            OnInputTunnelTextInput,
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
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

    private void OnInputTunnelKeyDown(object? sender, KeyEventArgs e)
    {
        if (IsReadOnly || !Input.IsEnabled || WindowsImeTextInputFix.IsComposing(Input))
            return;

        if (e.KeyModifiers == KeyModifiers.None && e.Key is Key.OemPeriod or Key.Decimal)
        {
            if (HasActiveUserDotDecimal())
            {
                e.Handled = true;
                return;
            }

            _userTypedDot = true;
        }
    }

    private void OnInputTunnelTextInput(object? sender, TextInputEventArgs e)
    {
        if (IsReadOnly || !Input.IsEnabled || WindowsImeTextInputFix.IsComposing(Input))
            return;

        if (e.Text == ".")
        {
            if (HasActiveUserDotDecimal())
            {
                e.Handled = true;
                return;
            }

            _userTypedDot = true;
        }
    }

    private bool HasActiveUserDotDecimal()
    {
        if (!_userTypedDot)
            return false;

        // Nếu đang bôi đen vùng chứa dấu chấm thập phân thì cho phép gõ lại dấu chấm mới.
        var text = Input.Text ?? string.Empty;
        var selStart = Math.Min(Input.SelectionStart, Input.SelectionEnd);
        var selEnd = Math.Max(Input.SelectionStart, Input.SelectionEnd);
        var lastDot = text.LastIndexOf('.');
        if (lastDot < 0)
            return false;

        return !(selStart <= lastDot && lastDot < selEnd);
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
        _userTypedDot = false;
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

        if (_userTypedDot && TryFormatUserDotEditing(currentText, effectiveCaret))
            return;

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

    private bool TryFormatUserDotEditing(string currentText, int effectiveCaret)
    {
        if (currentText.Contains(','))
        {
            _userTypedDot = false;
            return false;
        }

        var lastDot = currentText.LastIndexOf('.');
        if (lastDot < 0)
        {
            _userTypedDot = false;
            return false;
        }

        var intPartRaw = currentText[..lastDot];
        var fracPartRaw = currentText[(lastDot + 1)..];

        var intDigits = new System.Text.StringBuilder(intPartRaw.Length);
        var intDigitsBeforeCaret = 0;
        for (var i = 0; i < intPartRaw.Length; i++)
        {
            if (char.IsAsciiDigit(intPartRaw[i]))
            {
                intDigits.Append(intPartRaw[i]);
                if (i < effectiveCaret)
                    intDigitsBeforeCaret++;
            }
        }

        var fracDigits = new System.Text.StringBuilder(fracPartRaw.Length);
        var fracDigitsBeforeCaret = 0;
        var caretInFraction = effectiveCaret > lastDot;
        for (var i = 0; i < fracPartRaw.Length; i++)
        {
            if (char.IsAsciiDigit(fracPartRaw[i]))
            {
                fracDigits.Append(fracPartRaw[i]);
                if (lastDot + 1 + i < effectiveCaret)
                    fracDigitsBeforeCaret++;
            }
        }

        var intNormalized = intDigits.Length == 0 ? "0" : intDigits.ToString().TrimStart('0');
        if (intNormalized.Length == 0)
            intNormalized = "0";

        // Nếu người dùng đã gõ đủ 3 chữ số sau dấu '.' và phần nguyên >= 1 (ví dụ 50.000, 1.500)
        // thì đây là số tiền phân cách hàng nghìn, trả về luồng định dạng chuẩn.
        if (fracDigits.Length >= 3 && intNormalized != "0")
        {
            _userTypedDot = false;
            return false;
        }

        var fracText = fracDigits.Length > 2 ? fracDigits.ToString(0, 2) : fracDigits.ToString();
        var groupedInt = intNormalized;
        if (MoneyInput.TryFormatEditingText(intNormalized, intNormalized.Length, Maximum, out var formattedInt, out _, allowDecimal: false)
            && formattedInt.Length > 0)
        {
            groupedInt = formattedInt;
        }

        var formatted = $"{groupedInt}.{fracText}";
        int nextCaret;
        if (caretInFraction)
        {
            nextCaret = groupedInt.Length + 1 + Math.Min(fracDigitsBeforeCaret, fracText.Length);
        }
        else if (intDigits.Length == 0)
        {
            nextCaret = groupedInt.Length;
        }
        else
        {
            var removedZeros = intDigits.Length - (intNormalized == "0" ? 1 : intNormalized.Length);
            var targetDigits = Math.Max(0, intDigitsBeforeCaret - removedZeros);
            var seen = 0;
            nextCaret = groupedInt.Length;
            for (var i = 0; i < groupedInt.Length; i++)
            {
                if (!char.IsDigit(groupedInt[i]))
                    continue;
                if (++seen == targetDigits)
                {
                    nextCaret = i + 1;
                    break;
                }
            }
            if (targetDigits == 0)
                nextCaret = 0;
        }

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

        nextCaret = Math.Clamp(nextCaret, 0, formatted.Length);
        if (Input.CaretIndex != nextCaret || Input.SelectionStart != nextCaret || Input.SelectionEnd != nextCaret)
        {
            Input.CaretIndex = nextCaret;
            Input.SelectionStart = nextCaret;
            Input.SelectionEnd = nextCaret;
        }

        var parseCandidate = $"{intNormalized}.{fracText}";
        if (decimal.TryParse(
                parseCandidate,
                System.Globalization.NumberStyles.AllowDecimalPoint,
                System.Globalization.CultureInfo.InvariantCulture,
                out var parsedValue)
            && parsedValue <= Maximum)
        {
            GanValue(Math.Round(parsedValue, 2, MidpointRounding.AwayFromZero));
        }

        return true;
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
        if (_userTypedDot && !raw.Contains(','))
        {
            var lastDot = raw.LastIndexOf('.');
            if (lastDot >= 0)
            {
                var afterDot = raw[(lastDot + 1)..];
                var intDigits = raw[..lastDot].TrimStart('0');
                var isZeroInt = intDigits.Length == 0 || !intDigits.Any(char.IsDigit);
                if (afterDot.Length <= 2 || isZeroInt)
                    raw = string.Concat(raw.AsSpan(0, lastDot), ",", afterDot);
            }
        }
        _userTypedDot = false;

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

        _userTypedDot = false;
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
