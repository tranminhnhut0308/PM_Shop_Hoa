using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using ShopHoa.Models;
using ShopHoa.Services;

namespace ShopHoa.Views;

public partial class LichSuHoaDonVaPhieuThuKhachHangWindow : Window
{
    private const int PageSize = 20;
    private readonly DatabaseService _database;
    private readonly uint _customerId;
    private readonly Func<HoaDon, Task> _openInvoice;
    private readonly Func<ThanhToanCongNoKhachHang, Task> _openReceipt;
    private string _keyword = "";
    private int _invoicePage = 1;
    private int _receiptPage = 1;
    private int _invoiceCount;
    private int _receiptCount;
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
        _openInvoice = openInvoice;
        _openReceipt = openReceipt;
        InitializeComponent();
        CustomerLabel.Text = $"{customerCode} — {customerName}";
        Loaded += async (_, _) => await LoadAsync();
    }

    private DateTime? Start => StartDate.SelectedDate?.Date;
    private DateTime? EndExclusive => EndDate.SelectedDate?.Date.AddDays(1);

    private async Task LoadAsync()
    {
        if (_loading) return;
        _loading = true;
        StatusText.Text = "Đang tải dữ liệu từ cơ sở dữ liệu…";
        try
        {
            var from = Start;
            var to = EndExclusive;
            var keyword = _keyword;
            var invoiceTask = _database.GetLichSuMuaHangCuaKhachHangAsync(
                _customerId, PageSize, (_invoicePage - 1) * PageSize, from, to, keyword);
            var invoiceCountTask = _database.CountLichSuMuaHangCuaKhachHangAsync(
                _customerId, from, to, keyword);
            var receiptSummaryTask = _database.GetThongKeLichSuThanhToanCongNoKhachHangAsync(_customerId);
            var receiptPageTask = _database.GetLichSuThanhToanCongNoKhachHangAsync(
                _customerId, from, to, keyword, PageSize, (_receiptPage - 1) * PageSize);
            var receiptSummaryFilteredTask = _database.GetThongKeLichSuThanhToanCongNoKhachHangAsync(
                _customerId, from, to, keyword);
            var statsTask = _database.GetThongKeMuaHangCuaKhachHangAsync(_customerId);
            await Task.WhenAll(invoiceTask, invoiceCountTask, receiptSummaryTask,
                receiptPageTask, receiptSummaryFilteredTask, statsTask);

            var invoices = await invoiceTask;
            var receipts = await receiptPageTask;
            _invoiceCount = await invoiceCountTask;
            _receiptCount = (await receiptSummaryFilteredTask).TongSoGiaoDich;
            InvoiceGrid.ItemsSource = invoices;
            ReceiptGrid.ItemsSource = receipts;
            InvoiceEmpty.IsVisible = invoices.Count == 0;
            ReceiptEmpty.IsVisible = receipts.Count == 0;
            InvoicePageText.Text = PageLabel(_invoicePage, _invoiceCount);
            ReceiptPageText.Text = PageLabel(_receiptPage, _receiptCount);
            StatusText.Text = $"Hóa đơn: {_invoiceCount:N0} • Phiếu thu: {_receiptCount:N0} • Trang hiển thị tối đa {PageSize} dòng.";

            var stats = await statsTask;
            var receiptSummary = await receiptSummaryTask;
            TotalInvoices.Text = $"{stats.TongTienDaMua:N0} đ";
            TotalPaid.Text = $"{stats.TongDaThanhToan:N0} đ";
            // Chỉ dùng lịch sử thu nợ (không cộng khoản trả ngay đã nằm trong hóa đơn).
            TotalReceipts.Text = $"{receiptSummary.TongTienDaThanhToan:N0} đ";
            CurrentDebt.Text = $"{receiptSummary.CongNoHienTai:N0} đ";
        }
        catch (Exception ex)
        {
            StatusText.Text = "Không tải được lịch sử: " + ex.Message;
        }
        finally { _loading = false; }
    }

    private static string PageLabel(int page, int count)
    {
        var pages = Math.Max(1, (int)Math.Ceiling(count / (double)PageSize));
        return $"Trang {page:N0}/{pages:N0} • {count:N0} dòng";
    }

    private async void OnFilterClick(object? sender, RoutedEventArgs e)
    {
        if (Start.HasValue && EndExclusive.HasValue && Start.Value >= EndExclusive.Value)
        {
            StatusText.Text = "Khoảng ngày không hợp lệ.";
            return;
        }
        _keyword = SearchBox.Text?.Trim() ?? "";
        _invoicePage = _receiptPage = 1;
        await LoadAsync();
    }

    private async void OnPreviousPage(object? sender, RoutedEventArgs e)
    {
        if (HistoryTabs.SelectedIndex == 0 && _invoicePage > 1) _invoicePage--;
        else if (HistoryTabs.SelectedIndex == 1 && _receiptPage > 1) _receiptPage--;
        await LoadAsync();
    }

    private async void OnNextPage(object? sender, RoutedEventArgs e)
    {
        if (HistoryTabs.SelectedIndex == 0 && _invoicePage * PageSize < _invoiceCount) _invoicePage++;
        else if (HistoryTabs.SelectedIndex == 1 && _receiptPage * PageSize < _receiptCount) _receiptPage++;
        await LoadAsync();
    }

    private async void OnTabChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded && !_loading) await LoadAsync();
    }

    private async void OnInvoiceDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (InvoiceGrid.SelectedItem is HoaDon invoice) await _openInvoice(invoice);
    }

    private async void OnReceiptDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (ReceiptGrid.SelectedItem is ThanhToanCongNoKhachHang receipt) await _openReceipt(receipt);
    }
}
