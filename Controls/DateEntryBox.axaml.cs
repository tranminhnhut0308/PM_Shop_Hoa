using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using ShopHoa.Helpers;

namespace ShopHoa.Controls;

public partial class DateEntryBox : UserControl
{
    public static readonly StyledProperty<DateTime?> ValueProperty =
        AvaloniaProperty.Register<DateEntryBox, DateTime?>(
            nameof(Value),
            defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<DateTimeOffset?> SelectedDateProperty =
        AvaloniaProperty.Register<DateEntryBox, DateTimeOffset?>(
            nameof(SelectedDate),
            defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<bool> ShowTimeProperty =
        AvaloniaProperty.Register<DateEntryBox, bool>(nameof(ShowTime));

    public static readonly StyledProperty<bool> AllowNullProperty =
        AvaloniaProperty.Register<DateEntryBox, bool>(nameof(AllowNull), true);

    public static readonly StyledProperty<string?> WatermarkProperty =
        AvaloniaProperty.Register<DateEntryBox, string?>(nameof(Watermark));

    public static readonly StyledProperty<DateTime?> MinDateProperty =
        AvaloniaProperty.Register<DateEntryBox, DateTime?>(nameof(MinDate));

    public static readonly StyledProperty<DateTime?> MaxDateProperty =
        AvaloniaProperty.Register<DateEntryBox, DateTime?>(nameof(MaxDate));

    public static readonly StyledProperty<bool> IsReadOnlyProperty =
        AvaloniaProperty.Register<DateEntryBox, bool>(nameof(IsReadOnly));

    public DateTime? Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public DateTimeOffset? SelectedDate
    {
        get => GetValue(SelectedDateProperty);
        set => SetValue(SelectedDateProperty, value);
    }

    public bool ShowTime
    {
        get => GetValue(ShowTimeProperty);
        set => SetValue(ShowTimeProperty, value);
    }

    public bool AllowNull
    {
        get => GetValue(AllowNullProperty);
        set => SetValue(AllowNullProperty, value);
    }

    public string? Watermark
    {
        get => GetValue(WatermarkProperty);
        set => SetValue(WatermarkProperty, value);
    }

    public DateTime? MinDate
    {
        get => GetValue(MinDateProperty);
        set => SetValue(MinDateProperty, value);
    }

    public DateTime? MaxDate
    {
        get => GetValue(MaxDateProperty);
        set => SetValue(MaxDateProperty, value);
    }

    public bool IsReadOnly
    {
        get => GetValue(IsReadOnlyProperty);
        set => SetValue(IsReadOnlyProperty, value);
    }

    public event EventHandler? SelectedDateChanged;

    public bool HasError => _errorMessage is not null;

    public string? ErrorMessage => _errorMessage;

    public string Text
    {
        get => InputTextBox.Text ?? string.Empty;
        set
        {
            InputTextBox.Text = value ?? string.Empty;
            CommitText();
        }
    }

    public bool IsDropDownOpen
    {
        get => CalendarPopup.IsOpen;
        set
        {
            if (value)
                OpenCalendar();
            else
                CalendarPopup.IsOpen = false;
        }
    }

    private bool _syncing;
    private bool _isEditing;
    private DateTime? _lastValidValue;
    private string? _errorMessage;

    public DateEntryBox()
    {
        InitializeComponent();

        ValueProperty.Changed.AddClassHandler<DateEntryBox>(
            static (control, args) => control.OnValuePropertyChanged(args));
        SelectedDateProperty.Changed.AddClassHandler<DateEntryBox>(
            static (control, args) => control.OnSelectedDatePropertyChanged(args));
        ShowTimeProperty.Changed.AddClassHandler<DateEntryBox>(
            static (control, _) => control.OnShowTimeChanged());
        WatermarkProperty.Changed.AddClassHandler<DateEntryBox>(
            static (control, _) => control.UpdateWatermark());
        IsReadOnlyProperty.Changed.AddClassHandler<DateEntryBox>(
            static (control, _) => control.UpdateReadOnly());
        MinDateProperty.Changed.AddClassHandler<DateEntryBox>(
            static (control, _) => control.UpdateCalendarLimits());
        MaxDateProperty.Changed.AddClassHandler<DateEntryBox>(
            static (control, _) => control.UpdateCalendarLimits());

        InputTextBox.TextChanged += OnInputTextChanged;
        InputTextBox.GotFocus += OnInputGotFocus;
        InputTextBox.LostFocus += OnInputLostFocus;
        InputTextBox.KeyDown += OnInputKeyDown;

        DateCalendar.SelectedDateChanged += OnCalendarSelectedDateChanged;
        DateCalendar.CloseRequested += OnCalendarCloseRequested;
        CalendarButton.Click += OnCalendarButtonClick;
        CalendarPopup.Closed += OnCalendarClosed;

        _lastValidValue = Value;
        UpdateWatermark();
        UpdateReadOnly();
        UpdateText(Value, force: true);
        UpdateBorder();
    }

    public bool CommitText()
    {
        if (IsReadOnly)
        {
            UpdateText(Value, force: true);
            ClearError();
            return true;
        }

        var raw = InputTextBox.Text?.Trim() ?? string.Empty;
        if (raw.Length == 0)
        {
            if (AllowNull)
            {
                ApplyUserNull();
                return true;
            }

            RejectInput("Vui lòng nhập ngày.");
            return false;
        }

        if (!DateInputParser.TryParse(
                raw,
                ShowTime,
                Value ?? _lastValidValue,
                out var parsed,
                out var parseError))
        {
            RejectInput(parseError ?? "Ngày không hợp lệ.");
            return false;
        }

        if (!KiemTraGioiHan(parsed, out var rangeError))
        {
            RejectInput(rangeError ?? "Ngày nằm ngoài khoảng cho phép.");
            return false;
        }

        ApplyUserValue(parsed);
        return true;
    }

    public void OpenCalendar()
    {
        if (IsReadOnly)
            return;

        CommitText();

        var displayDate = Value?.Date ?? _lastValidValue?.Date ?? DateTime.Today;
        UpdateCalendarLimits();
        DateCalendar.SelectedDate = Value?.Date;
        DateCalendar.DisplayDate = displayDate;

        CalendarPopup.IsOpen = true;
        UpdateBorder();
    }

    public void FocusInput()
    {
        InputTextBox.Focus();
    }

    private void OnValuePropertyChanged(AvaloniaPropertyChangedEventArgs args)
    {
        if (_syncing)
            return;

        var newValue = args.GetNewValue<DateTime?>();
        _syncing = true;
        try
        {
            SetCurrentValue(
                SelectedDateProperty,
                newValue.HasValue ? new DateTimeOffset(newValue.Value) : null);
            _lastValidValue = newValue;
            UpdateText(newValue);
            ClearError();
            SyncOpenCalendar(newValue);
        }
        finally
        {
            _syncing = false;
        }

        SelectedDateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void SyncOpenCalendar(DateTime? value)
    {
        if (!CalendarPopup.IsOpen)
            return;

        DateCalendar.SelectedDate = value?.Date;
        if (value.HasValue)
            DateCalendar.DisplayDate = value.Value.Date;
    }

    private void OnSelectedDatePropertyChanged(AvaloniaPropertyChangedEventArgs args)
    {
        if (_syncing)
            return;

        var selected = args.GetNewValue<DateTimeOffset?>();
        var newValue = selected?.DateTime;

        _syncing = true;
        try
        {
            SetCurrentValue(ValueProperty, newValue);
            _lastValidValue = newValue;
            UpdateText(newValue);
            ClearError();
            SyncOpenCalendar(newValue);
        }
        finally
        {
            _syncing = false;
        }

        SelectedDateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnShowTimeChanged()
    {
        UpdateWatermark();
        UpdateText(Value, force: true);
        UpdateBorder();
    }

    private void OnInputTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (_syncing)
            return;

        ClearError();
        UpdateBorder();
    }

    private void OnInputGotFocus(object? sender, GotFocusEventArgs e)
    {
        _isEditing = true;
        UpdateBorder();

        if (e.NavigationMethod != NavigationMethod.Pointer)
        {
            Dispatcher.UIThread.Post(
                () => InputTextBox.SelectAll(),
                DispatcherPriority.Input);
        }
    }

    private void OnInputLostFocus(object? sender, RoutedEventArgs e)
    {
        _isEditing = false;

        if (CalendarPopup.IsOpen || CalendarButton.IsFocused)
        {
            UpdateBorder();
            return;
        }

        CommitText();
        UpdateBorder();
    }

    private void OnInputKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            CommitText();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Escape)
        {
            UpdateText(Value, force: true);
            ClearError();
            UpdateBorder();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.F4 ||
            (e.Key == Key.Down && (e.KeyModifiers & KeyModifiers.Alt) != 0))
        {
            OpenCalendar();
            e.Handled = true;
        }
    }

    private void OnCalendarButtonClick(object? sender, RoutedEventArgs e)
    {
        OpenCalendar();
        e.Handled = true;
    }

    private void OnCalendarSelectedDateChanged(object? sender, EventArgs e)
    {
        var selectedDate = DateCalendar.SelectedDate;
        if (selectedDate.HasValue)
        {
            var time = ShowTime
                ? Value?.TimeOfDay ?? _lastValidValue?.TimeOfDay ?? DateTime.Now.TimeOfDay
                : TimeSpan.Zero;

            ApplyUserValue(DateTime.SpecifyKind(selectedDate.Value.Date + time, DateTimeKind.Unspecified));
        }
        else
        {
            ApplyUserNull();
        }

        CalendarPopup.IsOpen = false;
    }

    private void OnCalendarCloseRequested(object? sender, EventArgs e)
    {
        CalendarPopup.IsOpen = false;
    }

    private void UpdateCalendarLimits()
    {
        DateCalendar.MinDate = MinDate;
        DateCalendar.MaxDate = MaxDate;
    }

    private void OnCalendarClosed(object? sender, EventArgs e)
    {
        UpdateBorder();
    }

    private void ApplyUserValue(DateTime value)
    {
        _syncing = true;
        try
        {
            SetCurrentValue(ValueProperty, value);
            SetCurrentValue(SelectedDateProperty, new DateTimeOffset(value));
            _lastValidValue = value;
            UpdateText(value, force: true);
            ClearError();
        }
        finally
        {
            _syncing = false;
        }

        UpdateBorder();
        SelectedDateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void ApplyUserNull()
    {
        _syncing = true;
        try
        {
            SetCurrentValue(ValueProperty, null);
            SetCurrentValue(SelectedDateProperty, null);
            _lastValidValue = null;
            UpdateText(null, force: true);
            ClearError();
        }
        finally
        {
            _syncing = false;
        }

        UpdateBorder();
        SelectedDateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void RejectInput(string message)
    {
        _syncing = true;
        try
        {
            SetCurrentValue(ValueProperty, null);
            SetCurrentValue(SelectedDateProperty, null);
        }
        finally
        {
            _syncing = false;
        }

        ShowError(message);
    }

    private bool KiemTraGioiHan(DateTime value, out string? error)
    {
        error = null;
        var date = value.Date;

        if (MinDate.HasValue && date < MinDate.Value.Date)
        {
            error = $"Ngày phải từ {MinDate.Value:dd/MM/yyyy} trở đi.";
            return false;
        }

        if (MaxDate.HasValue && date > MaxDate.Value.Date)
        {
            error = $"Ngày không được sau {MaxDate.Value:dd/MM/yyyy}.";
            return false;
        }

        return true;
    }

    private void UpdateText(DateTime? value, bool force = false)
    {
        if (_isEditing && !force)
            return;

        var text = DateInputParser.Format(value, ShowTime);
        if (InputTextBox.Text == text)
            return;

        InputTextBox.Text = text;
        InputTextBox.CaretIndex = text.Length;
    }

    private void UpdateWatermark()
    {
        InputTextBox.Watermark = string.IsNullOrWhiteSpace(Watermark)
            ? ShowTime ? "dd/MM/yyyy HH:mm" : "dd/MM/yyyy"
            : Watermark;
    }

    private void UpdateReadOnly()
    {
        InputTextBox.IsReadOnly = IsReadOnly;
        CalendarButton.IsVisible = !IsReadOnly;
    }

    private void UpdateBorder()
    {
        if (_errorMessage is not null)
        {
            ContainerBorder.BorderBrush = Brush.Parse("#D64545");
            ContainerBorder.BorderThickness = new Thickness(1.5);
            return;
        }

        var focused = InputTextBox.IsFocused || CalendarButton.IsFocused;
        ContainerBorder.BorderBrush = Brush.Parse(focused ? "#087F6E" : "#D8E5E0");
        ContainerBorder.BorderThickness = new Thickness(1);
    }

    private void ShowError(string message)
    {
        _errorMessage = message;
        ErrorIcon.IsVisible = true;
        ToolTip.SetTip(ErrorIcon, message);
        ToolTip.SetTip(InputTextBox, message);
        UpdateBorder();
    }

    private void ClearError()
    {
        if (_errorMessage is null)
            return;

        _errorMessage = null;
        ErrorIcon.IsVisible = false;
        ToolTip.SetTip(ErrorIcon, null);
        ToolTip.SetTip(InputTextBox, null);
        UpdateBorder();
    }

    protected override void OnGotFocus(GotFocusEventArgs e)
    {
        base.OnGotFocus(e);

        if (!InputTextBox.IsFocused && !CalendarButton.IsFocused)
            InputTextBox.Focus();
    }
}
