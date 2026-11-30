using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace ShopHoa.Controls;

public partial class DateCalendarView : UserControl
{
    public static readonly string[] TenThang =
    [
        "Tháng 1", "Tháng 2", "Tháng 3", "Tháng 4", "Tháng 5", "Tháng 6",
        "Tháng 7", "Tháng 8", "Tháng 9", "Tháng 10", "Tháng 11", "Tháng 12"
    ];

    public static readonly string[] TenThu =
    [
        "Thứ Hai", "Thứ Ba", "Thứ Tư", "Thứ Năm", "Thứ Sáu", "Thứ Bảy", "Chủ Nhật"
    ];

    public static readonly StyledProperty<DateTime?> SelectedDateProperty =
        AvaloniaProperty.Register<DateCalendarView, DateTime?>(
            nameof(SelectedDate), defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);

    public static readonly StyledProperty<DateTime?> DisplayDateProperty =
        AvaloniaProperty.Register<DateCalendarView, DateTime?>(
            nameof(DisplayDate), defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);

    public static readonly StyledProperty<DateTime?> MinDateProperty =
        AvaloniaProperty.Register<DateCalendarView, DateTime?>(nameof(MinDate));

    public static readonly StyledProperty<DateTime?> MaxDateProperty =
        AvaloniaProperty.Register<DateCalendarView, DateTime?>(nameof(MaxDate));

    public DateTime? SelectedDate
    {
        get => GetValue(SelectedDateProperty);
        set => SetValue(SelectedDateProperty, value);
    }

    public DateTime? DisplayDate
    {
        get => GetValue(DisplayDateProperty);
        set => SetValue(DisplayDateProperty, value);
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

    public event EventHandler? SelectedDateChanged;
    public event EventHandler? CloseRequested;

    private readonly List<Button> _dayButtons = [];
    private int _yearStart;
    private int _yearEnd;
    private bool _syncing;

    public DateCalendarView()
    {
        InitializeComponent();

        SelectedDateProperty.Changed.AddClassHandler<DateCalendarView>(
            static (control, _) => control.OnSelectedDateChanged());
        DisplayDateProperty.Changed.AddClassHandler<DateCalendarView>(
            static (control, _) => control.OnDisplayDateChanged());
        MinDateProperty.Changed.AddClassHandler<DateCalendarView>(
            static (control, _) => control.UpdateYearItems());
        MaxDateProperty.Changed.AddClassHandler<DateCalendarView>(
            static (control, _) => control.UpdateYearItems());

        for (var i = 0; i < 42; i++)
        {
            var button = new Button { Classes = { "dayButton" } };
            Grid.SetRow(button, i / 7);
            Grid.SetColumn(button, i % 7);
            button.Click += OnDayClick;
            _dayButtons.Add(button);
            DaysGrid.Children.Add(button);
        }

        MonthComboBox.ItemsSource = TenThang;
        MonthComboBox.SelectionChanged += OnMonthSelectionChanged;
        YearComboBox.SelectionChanged += OnYearSelectionChanged;

        UpdateYearItems();
        if (!DisplayDate.HasValue)
            DisplayDate = DateTime.Today;
        UpdateControls();
    }

    private void OnSelectedDateChanged()
    {
        if (_syncing)
            return;

        if (SelectedDate.HasValue)
            DisplayDate = new DateTime(SelectedDate.Value.Year, SelectedDate.Value.Month, 1);
        UpdateDays();
    }

    private void OnDisplayDateChanged()
    {
        if (_syncing)
            return;

        UpdateControls();
    }

    private void UpdateYearItems()
    {
        var namHienTai = DateTime.Today.Year;
        _yearStart = MinDate?.Year ?? namHienTai - 80;
        _yearEnd = MaxDate?.Year ?? namHienTai + 10;
        if (_yearStart > _yearEnd)
            (_yearStart, _yearEnd) = (_yearEnd, _yearStart);

        _syncing = true;
        try
        {
            YearComboBox.ItemsSource = Enumerable.Range(_yearStart, _yearEnd - _yearStart + 1).ToList();
        }
        finally
        {
            _syncing = false;
        }

        UpdateControls();
    }

    private void UpdateControls()
    {
        var display = DisplayDate?.Date ?? DateTime.Today;
        _syncing = true;
        try
        {
            MonthComboBox.SelectedIndex = display.Month - 1;
            YearComboBox.SelectedItem = display.Year;
        }
        finally
        {
            _syncing = false;
        }

        UpdateDays();
    }

    private void UpdateDays()
    {
        var display = DisplayDate?.Date ?? DateTime.Today;
        var firstDay = new DateTime(display.Year, display.Month, 1);
        var offset = ((int)firstDay.DayOfWeek + 6) % 7;
        var start = firstDay.AddDays(-offset);
        var homNay = DateTime.Today;

        for (var i = 0; i < _dayButtons.Count; i++)
        {
            var date = start.AddDays(i);
            var button = _dayButtons[i];
            button.Content = date.Day.ToString();
            button.Tag = date;
            button.Classes.Clear();
            button.Classes.Add("dayButton");

            if (date.Month != display.Month)
                button.Classes.Add("outside");
            if (date.Date == homNay)
                button.Classes.Add("today");
            if (SelectedDate.HasValue && date.Date == SelectedDate.Value.Date)
                button.Classes.Add("selected");

            button.IsEnabled = (!MinDate.HasValue || date.Date >= MinDate.Value.Date)
                && (!MaxDate.HasValue || date.Date <= MaxDate.Value.Date);
            if (!button.IsEnabled)
                button.Classes.Add("disabled");

            ToolTip.SetTip(button, date.ToString("dd/MM/yyyy"));
        }
    }

    private void OnDayClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: DateTime date })
            return;

        _syncing = true;
        try
        {
            SetCurrentValue(SelectedDateProperty, DateTime.SpecifyKind(date.Date, DateTimeKind.Unspecified));
            SetCurrentValue(DisplayDateProperty, date.Date);
        }
        finally
        {
            _syncing = false;
        }

        UpdateControls();
        SelectedDateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnPrevMonthClick(object? sender, RoutedEventArgs e)
    {
        var display = DisplayDate?.Date ?? DateTime.Today;
        DisplayDate = new DateTime(display.Year, display.Month, 1).AddMonths(-1);
        e.Handled = true;
    }

    private void OnNextMonthClick(object? sender, RoutedEventArgs e)
    {
        var display = DisplayDate?.Date ?? DateTime.Today;
        DisplayDate = new DateTime(display.Year, display.Month, 1).AddMonths(1);
        e.Handled = true;
    }

    private void OnMonthSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_syncing || MonthComboBox.SelectedIndex is < 0 or > 11)
            return;

        var display = DisplayDate?.Date ?? DateTime.Today;
        var year = Math.Clamp(display.Year, _yearStart, _yearEnd);
        DisplayDate = new DateTime(year, MonthComboBox.SelectedIndex + 1, 1);
    }

    private void OnYearSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_syncing || YearComboBox.SelectedItem is not int year)
            return;

        var display = DisplayDate?.Date ?? DateTime.Today;
        DisplayDate = new DateTime(year, display.Month, 1);
    }

    private void OnTodayClick(object? sender, RoutedEventArgs e)
    {
        var today = DateTime.Today;
        if (MinDate.HasValue && today < MinDate.Value.Date)
            today = MinDate.Value.Date;
        if (MaxDate.HasValue && today > MaxDate.Value.Date)
            today = MaxDate.Value.Date;

        _syncing = true;
        try
        {
            SetCurrentValue(SelectedDateProperty, DateTime.SpecifyKind(today, DateTimeKind.Unspecified));
            SetCurrentValue(DisplayDateProperty, today);
        }
        finally
        {
            _syncing = false;
        }

        UpdateControls();
        SelectedDateChanged?.Invoke(this, EventArgs.Empty);
        e.Handled = true;
    }

    private void OnClearClick(object? sender, RoutedEventArgs e)
    {
        SetCurrentValue(SelectedDateProperty, null);
        UpdateDays();
        SelectedDateChanged?.Invoke(this, EventArgs.Empty);
        e.Handled = true;
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e)
    {
        CloseRequested?.Invoke(this, EventArgs.Empty);
        e.Handled = true;
    }
}
