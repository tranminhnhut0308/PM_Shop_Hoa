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
    private const int PageSize = 25;
    private readonly DatabaseService _database;
    private readonly uint _customerId;
    private readonly string _customerCode;
    private readonly string _customerName;
    private readonly Func<HoaDon, Task> _openInvoice;
    private readonly Func<ThanhToanCongNoKhachHang, Task> _openReceipt;
    private int _page = 1;
    private int _totalCount;
    private bool _loading;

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
        Loaded += async (_, _) => await LoadAsync();
    }

    private DateTime? Start => StartDate.SelectedDate?.Date.Date;
    private DateTime? EndExclusive => EndDate.SelectedDate?.Date.Date.AddDays(1);

    private async Task LoadAsync()
    {
        if (_loading)
            return;

        if (Start.HasValue && EndExclusive.HasValue && Start.Value >= EndExclusive.Value)
        {
            StatusText.Text = "Khoảng thời gian không hợp lệ.";
            return;
        }

        _loading = true;
        StatusText.Text = "Đang tải toàn bộ lịch sử giao dịch từ cơ sở dữ liệu…";
        try
        {
            var result = await _database.GetCustomerDebtTimelineAsync(
                _customerId,
                Start,
                EndExclusive,
                SearchBox.Text?.Trim(),
                _page,
                PageSize);

            _totalCount = result.TotalCount;
            var rows = result.Rows.ToList();
            var firstIndex = (_page - 1) * PageSize;
            for (var i = 0; i < rows.Count; i++)
                rows[i].DisplayIndex = firstIndex + i + 1;

            TimelineGrid.ItemsSource = rows;
            TotalPurchased.Text = $"{result.Summary.TongTienDaMua:N0} đ";
            TotalPaid.Text = $"{result.Summary.TongTienDaThanhToan:N0} đ";
            CurrentDebt.Text = $"{result.Summary.CongNoHienTai:N0} đ";
            PrepaidBalance.Text = $"{result.Summary.SoDuTraTruoc:N0} đ";
            var pages = Math.Max(1, (int)Math.Ceiling(_totalCount / (double)PageSize));
            PageText.Text = $"Trang {_page:N0}/{pages:N0} • {_totalCount:N0} giao dịch";
            StatusText.Text = "Mặc định sắp xếp từ cũ đến mới; các giao dịch cùng thời điểm được sắp xếp ổn định theo ID nguồn.";
        }
        catch (Exception ex)
        {
            StatusText.Text = "Không tải được lịch sử công nợ: " + ex.Message;
        }
        finally
        {
            _loading = false;
        }
    }

    private async void OnFilterClick(object? sender, RoutedEventArgs e)
    {
        _page = 1;
        await LoadAsync();
    }

    private async void OnPreviousPage(object? sender, RoutedEventArgs e)
    {
        if (_page <= 1)
            return;
        _page--;
        await LoadAsync();
    }

    private async void OnNextPage(object? sender, RoutedEventArgs e)
    {
        if (_page * PageSize >= _totalCount)
            return;
        _page++;
        await LoadAsync();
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
