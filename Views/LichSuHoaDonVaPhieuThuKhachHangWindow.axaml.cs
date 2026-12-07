using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using ShopHoa.Models;
using ShopHoa.Services;

namespace ShopHoa.Views;

public partial class LichSuHoaDonVaPhieuThuKhachHangWindow : Window
{
    private int _pageSize = 20;
    private readonly DatabaseService _database;
    private readonly uint _customerId;
    private readonly string _customerCode;
    private readonly string _customerName;
    private readonly Func<HoaDon, Task> _openInvoice;
    private readonly Func<ThanhToanCongNoKhachHang, Task> _openReceipt;
    private int _page = 1;
    private int _totalCount;
    private int _loadVersion;
    private bool _initializingPageSize;

    public LichSuHoaDonVaPhieuThuKhachHangWindow()
        : this(new DatabaseService(), 0, "", "Khách hàng", _ => Task.CompletedTask, _ => Task.CompletedTask)
    {
    }

    public LichSuHoaDonVaPhieuThuKhachHangWindow(
        DatabaseService database,
        uint customerId,
        string customerCode,
        string customerName,
        Func<HoaDon, Task> openInvoice,
        Func<ThanhToanCongNoKhachHang, Task> openReceipt)
    {
        _database = database;
        _customerId = customerId;
        _customerCode = customerCode;
        _customerName = customerName;
        _openInvoice = openInvoice;
        _openReceipt = openReceipt;
        InitializeComponent();
        CustomerLabel.Text = $"{customerCode} — {customerName}";
        _initializingPageSize = true;
        PageSizeCombo.ItemsSource = new[] { 20, 50, 100 };
        PageSizeCombo.SelectedItem = _pageSize;
        _initializingPageSize = false;
        Loaded += async (_, _) => await LoadAsync(allowSyncCheck: true);
    }

    private DateTime? Start => StartDate.SelectedDate?.Date.Date;
    private DateTime? EndExclusive => EndDate.SelectedDate?.Date.Date.AddDays(1);
    private int TotalPages => Math.Max(1, (int)Math.Ceiling(_totalCount / (double)Math.Max(1, _pageSize)));

    private async Task LoadAsync(bool allowSyncCheck = false)
    {
        if (Start.HasValue && EndExclusive.HasValue && Start.Value >= EndExclusive.Value)
        {
            StatusText.Text = "Khoảng thời gian không hợp lệ.";
            return;
        }

        var loadVersion = ++_loadVersion;
        StatusText.Text = "Đang tải lịch sử giao dịch từ cơ sở dữ liệu…";
        try
        {
            var result = await _database.GetCustomerDebtTimelineAsync(
                _customerId,
                Start,
                EndExclusive,
                SearchBox.Text?.Trim(),
                _page,
                _pageSize,
                allowSyncCheck: allowSyncCheck);

            if (loadVersion != _loadVersion)
                return;

            _totalCount = result.TotalCount;
            _page = Math.Clamp(_page, 1, TotalPages);
            var rows = result.Rows.ToList();
            if (_page > 1 && rows.Count == 0 && _totalCount > 0)
            {
                _page = TotalPages;
                result = await _database.GetCustomerDebtTimelineAsync(
                    _customerId,
                    Start,
                    EndExclusive,
                    SearchBox.Text?.Trim(),
                    _page,
                    _pageSize,
                    allowSyncCheck: false);
                if (loadVersion != _loadVersion)
                    return;
                rows = result.Rows.ToList();
            }

            var firstIndex = (_page - 1) * _pageSize;
            for (var i = 0; i < rows.Count; i++)
                rows[i].DisplayIndex = firstIndex + i + 1;

            TimelineGrid.ItemsSource = rows;
            TotalPurchased.Text = $"{result.Summary.TongTienDaMua:N0} đ";
            TotalPaid.Text = $"{result.Summary.TongTienDaThanhToan:N0} đ";
            CurrentDebt.Text = $"{result.Summary.CongNoHienTai:N0} đ";
            PrepaidBalance.Text = $"{result.Summary.SoDuTraTruoc:N0} đ";

            var firstDisplay = _totalCount == 0 || rows.Count == 0 ? 0 : firstIndex + 1;
            var lastDisplay = _totalCount == 0 || rows.Count == 0 ? 0 : Math.Min(firstIndex + rows.Count, _totalCount);
            RangeText.Text = $"Hiển thị {firstDisplay:N0}–{lastDisplay:N0} / {_totalCount:N0} giao dịch";
            PageText.Text = $"Trang {_page:N0} / {TotalPages:N0}";
            BtnFirstPage.IsEnabled = _page > 1;
            BtnPrevPage.IsEnabled = _page > 1;
            BtnNextPage.IsEnabled = _page < TotalPages;
            BtnLastPage.IsEnabled = _page < TotalPages;
            StatusText.Text = "Mặc định sắp xếp từ mới đến cũ; các giao dịch cùng thời điểm được sắp xếp ổn định theo thứ tự phát sinh.";
        }
        catch (Exception ex)
        {
            if (loadVersion == _loadVersion)
                StatusText.Text = "Không tải được lịch sử công nợ: " + ex.Message;
        }
    }

    private async void OnFilterClick(object? sender, RoutedEventArgs e)
    {
        _page = 1;
        await LoadAsync(allowSyncCheck: true);
    }

    private async void OnPageSizeChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_initializingPageSize || PageSizeCombo.SelectedItem is not int size || size == _pageSize)
            return;

        _pageSize = size;
        _page = 1;
        await LoadAsync(allowSyncCheck: false);
    }

    private async void OnFirstPage(object? sender, RoutedEventArgs e)
    {
        if (_page <= 1)
            return;
        _page = 1;
        await LoadAsync(allowSyncCheck: false);
    }

    private async void OnPreviousPage(object? sender, RoutedEventArgs e)
    {
        if (_page <= 1)
            return;
        _page--;
        await LoadAsync(allowSyncCheck: false);
    }

    private async void OnNextPage(object? sender, RoutedEventArgs e)
    {
        if (_page >= TotalPages)
            return;
        _page++;
        await LoadAsync(allowSyncCheck: false);
    }

    private async void OnLastPage(object? sender, RoutedEventArgs e)
    {
        if (_page >= TotalPages)
            return;
        _page = TotalPages;
        await LoadAsync(allowSyncCheck: false);
    }

    private async void OnDetailClick(object? sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.DataContext is LichSuCongNoKhachHangRow row)
            await OpenDetailAsync(row);
    }

    private async void OnRowDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (TimelineGrid.SelectedItem is LichSuCongNoKhachHangRow row)
            await OpenDetailAsync(row);
    }

    private async Task OpenDetailAsync(LichSuCongNoKhachHangRow row)
    {
        if (!row.CoTheMoChiTiet)
            return;

        if (row.LaHoaDon)
        {
            await _openInvoice(new HoaDon { MaHoaDon = row.MaGiaoDich });
            return;
        }

        var receipt = await _database.GetChiTietThanhToanKhachHangTheoMaAsync(
            row.MaGiaoDich, _customerId);
        if (receipt?.GiaoDich is not null)
            await _openReceipt(receipt.GiaoDich);
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();
}
