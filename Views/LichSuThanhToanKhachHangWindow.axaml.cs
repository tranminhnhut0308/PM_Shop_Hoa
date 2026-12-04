using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using ShopHoa.Models;
using ShopHoa.Services;

namespace ShopHoa.Views;

public partial class LichSuThanhToanKhachHangWindow : Window
{
    private readonly DatabaseService _database;
    private readonly uint _customerId;
    private readonly string _customerCode;
    private readonly string _customerName;
    private IReadOnlyList<ThanhToanCongNoKhachHang> _visibleRecords = [];
    private ThanhToanCongNoLichSuThongKe _summary = new();
    private string _appliedKeyword = "";
    private int _totalCount;
    private int _currentPage = 1;
    private int _pageSize = 20;
    private bool _initializingPageSize;
    private bool _updatingDateRange;
    private int _loadVersion;

    public bool CoThayDoi { get; private set; }

    public LichSuThanhToanKhachHangWindow()
        : this(new DatabaseService(), 0, "", "Khách hàng")
    {
    }

    public LichSuThanhToanKhachHangWindow(
        DatabaseService database,
        uint customerId,
        string customerCode,
        string customerName)
    {
        _database = database;
        _customerId = customerId;
        _customerCode = customerCode;
        _customerName = customerName;

        InitializeComponent();
        TxtKhachHang.Text = $"{customerCode} - {customerName}";
        LichSuGrid.ItemsSource = Array.Empty<ThanhToanCongNoKhachHang>();
        _initializingPageSize = true;
        CboPageSize.ItemsSource = new[] { 10, 20, 50, 100 };
        CboPageSize.SelectedItem = _pageSize;
        _initializingPageSize = false;
        Loaded += async (_, _) => await NapDuLieuAsync();
        TuNgayPicker.SelectedDateChanged += (_, _) => OnStartDateChanged();
        DenNgayPicker.SelectedDateChanged += (_, _) => OnEndDateChanged();
    }

    private async Task NapDuLieuAsync()
    {
        var loadVersion = ++_loadVersion;
        BatDauTaiDuLieu();
        try
        {
            await TaiTrangHienTaiAsync(loadVersion);
        }
        catch (Exception ex)
        {
            if (loadVersion != _loadVersion)
                return;

            HienThiLoiTaiDuLieu(ex);
        }
        finally
        {
            if (loadVersion == _loadVersion)
                KetThucTaiDuLieu();
        }
    }

    private void BatDauTaiDuLieu()
    {
        TxtDateError.IsVisible = false;
        EmptyState.IsVisible = false;
        LoadingIndicator.IsVisible = true;
        LoadingState.IsVisible = true;
        LichSuGrid.IsEnabled = false;
    }

    private async Task TaiTrangHienTaiAsync(int loadVersion)
    {
        var tuNgay = TuNgayPicker.SelectedDate?.Date;
        var denNgay = DenNgayPicker.SelectedDate?.Date.AddDays(1);
        var (summary, records) = await TaiTrangAsync(
            tuNgay, denNgay, _appliedKeyword, _currentPage, _pageSize);
        if (loadVersion == _loadVersion)
            HienThiTrang(summary, records);
    }

    private void HienThiLoiTaiDuLieu(Exception exception)
    {
        XoaDuLieuTrang();
        TxtDateError.Text = "Không tải được lịch sử: " + exception.Message;
        TxtDateError.IsVisible = true;
    }

    private void KetThucTaiDuLieu()
    {
        LoadingIndicator.IsVisible = false;
        LoadingState.IsVisible = false;
        LichSuGrid.IsEnabled = true;
        EmptyState.IsVisible = _totalCount == 0 && !TxtDateError.IsVisible;
    }

    private async Task<(ThanhToanCongNoLichSuThongKe Summary, IReadOnlyList<ThanhToanCongNoKhachHang> Records)> TaiTrangAsync(
            DateTime? tuNgay,
            DateTime? denNgay,
            string keyword,
            int page,
            int pageSize)
    {
        var summaryTask = _database.GetThongKeLichSuThanhToanCongNoKhachHangAsync(
            _customerId, tuNgay, denNgay, keyword);
        var recordsTask = _database.GetLichSuThanhToanCongNoKhachHangAsync(
            _customerId, tuNgay, denNgay, keyword, pageSize, (page - 1) * pageSize);
        await Task.WhenAll(summaryTask, recordsTask);
        return (await summaryTask, await recordsTask);
    }

    private void HienThiTrang(
            ThanhToanCongNoLichSuThongKe summary,
            IReadOnlyList<ThanhToanCongNoKhachHang> records)
    {
        _summary = summary;
        _totalCount = summary.TongSoGiaoDich;
        _currentPage = Math.Clamp(_currentPage, 1, TongSoTrang);
        _visibleRecords = records;
        var firstIndex = (_currentPage - 1) * _pageSize;
        for (var index = 0; index < records.Count; index++)
            records[index].SoThuTuHienThi = firstIndex + index + 1;
        CapNhatThongKe();
        CapNhatTrangHienTai();
    }

    private void XoaDuLieuTrang()
    {
        _visibleRecords = [];
        _totalCount = 0;
        _summary = new ThanhToanCongNoLichSuThongKe();
        CapNhatThongKe();
        CapNhatTrangHienTai();
    }

    private async void OnFilterClick(object? sender, RoutedEventArgs e)
    {
        if (!KiemTraKhoangNgay())
            return;

        _appliedKeyword = TimKiemBox.Text?.Trim() ?? "";
        _currentPage = 1;
        await NapDuLieuAsync();
    }

    private async void OnLamMoiClick(object? sender, RoutedEventArgs e)
    {
        _updatingDateRange = true;
        TuNgayPicker.SelectedDate = null;
        DenNgayPicker.SelectedDate = null;
        _updatingDateRange = false;
        TimKiemBox.Text = "";
        TxtDateError.IsVisible = false;
        _appliedKeyword = "";
        _currentPage = 1;
        await NapDuLieuAsync();
    }

    private void CapNhatThongKe()
    {
        TxtTongTien.Text = $"{_summary.TongTienDaThanhToan:N0} đ";
        TxtTongGiaoDich.Text = $"{_summary.TongSoGiaoDich:N0}";
        TxtCongNoTruoc.Text = $"{_summary.CongNoTruocThanhToan:N0} đ";
        TxtCongNoSau.Text = $"{_summary.CongNoSauThanhToan:N0} đ";
        TxtCongNoHienTai.Text = $"{_summary.CongNoHienTai:N0} đ";
        var traTruocStr = _summary.SoDuTraTruoc > 0 ? $" • Trả trước: {_summary.SoDuTraTruoc:N0} đ" : "";
        TxtKhachHang.Text = $"{_customerCode} - {_customerName} • Công nợ hiện tại: {_summary.CongNoHienTai:N0} đ{traTruocStr}";
    }

    private bool KiemTraKhoangNgay()
    {
        var from = TuNgayPicker.SelectedDate?.Date;
        var to = DenNgayPicker.SelectedDate?.Date;
        if ((!string.IsNullOrWhiteSpace(TuNgayPicker.Text) && from is null)
            || (!string.IsNullOrWhiteSpace(DenNgayPicker.Text) && to is null))
        {
            TxtDateError.Text = "Ngày nhập không hợp lệ. Hãy chọn ngày trên lịch hoặc nhập theo DD/MM/YYYY.";
            TxtDateError.IsVisible = true;
            return false;
        }

        if (from is not null && to is not null && from > to)
        {
            TxtDateError.Text = "Ngày bắt đầu không được lớn hơn ngày kết thúc.";
            TxtDateError.IsVisible = true;
            return false;
        }

        TxtDateError.IsVisible = false;
        return true;
    }

    private async void OnQuickDateClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string preset })
            return;

        if (preset == "custom")
        {
            TuNgayPicker.Focus();
            TuNgayPicker.IsDropDownOpen = true;
            return;
        }

        var today = DateTime.Today;
        var (from, to) = preset switch
        {
            "today" => (today, today),
            "yesterday" => (today.AddDays(-1), today.AddDays(-1)),
            "last7" => (today.AddDays(-6), today),
            "last30" => (today.AddDays(-29), today),
            "thisMonth" => (new DateTime(today.Year, today.Month, 1), today),
            "lastMonth" => (
                new DateTime(today.Year, today.Month, 1).AddMonths(-1),
                new DateTime(today.Year, today.Month, 1).AddDays(-1)),
            _ => (today, today)
        };

        _updatingDateRange = true;
        TuNgayPicker.SelectedDate = from;
        DenNgayPicker.SelectedDate = to;
        _updatingDateRange = false;
        _appliedKeyword = TimKiemBox.Text?.Trim() ?? "";
        _currentPage = 1;
        await NapDuLieuAsync();
    }

    private void OnStartDateChanged()
    {
        if (_updatingDateRange)
            return;

        if (TuNgayPicker.SelectedDate is { } from
            && DenNgayPicker.SelectedDate is { } to
            && from.Date > to.Date)
        {
            _updatingDateRange = true;
            DenNgayPicker.SelectedDate = from.Date;
            _updatingDateRange = false;
        }

        TxtDateError.IsVisible = false;
    }

    private void OnEndDateChanged()
    {
        if (_updatingDateRange)
            return;

        if (TuNgayPicker.SelectedDate is { } from
            && DenNgayPicker.SelectedDate is { } to
            && to.Date < from.Date)
        {
            _updatingDateRange = true;
            TuNgayPicker.SelectedDate = to.Date;
            _updatingDateRange = false;
        }

        TxtDateError.IsVisible = false;
    }

    private async void OnSearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;

        if (KiemTraKhoangNgay())
        {
            _appliedKeyword = TimKiemBox.Text?.Trim() ?? "";
            _currentPage = 1;
            await NapDuLieuAsync();
        }
        e.Handled = true;
    }

    private async void OnTimKiemTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (string.IsNullOrEmpty(TimKiemBox.Text) && !string.IsNullOrEmpty(_appliedKeyword))
        {
            _appliedKeyword = "";
            _currentPage = 1;
            await NapDuLieuAsync();
        }
    }

    private void OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        var selected = LichSuGrid.SelectedItem as ThanhToanCongNoKhachHang;
        BtnDetail.IsEnabled = selected is not null;
        BtnHuy.IsEnabled = selected is { CoTheHuy: true };
    }

    private void OnRowDetailClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: ThanhToanCongNoKhachHang record })
        {
            LichSuGrid.SelectedItem = record;
            OnDetailClick(sender, e);
        }
    }

    private void OnRowHuyClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: ThanhToanCongNoKhachHang record })
        {
            LichSuGrid.SelectedItem = record;
            OnHuyClick(sender, e);
        }
    }

    private async void OnHuyClick(object? sender, RoutedEventArgs e)
    {
        if (LichSuGrid.SelectedItem is not ThanhToanCongNoKhachHang record)
            return;

        if (record.DaHuy)
        {
            var dialogBao = new ConfirmationWindow(
                "Không thể hủy phiếu",
                $"Phiếu thanh toán {record.MaGiaoDich} đã được hủy trước đó vào lúc {record.ThoiGianHuyText}.",
                "Đóng");
            await dialogBao.ShowDialog<bool>(this);
            return;
        }

        if (record.LaPhieuQuyDocLap)
        {
            var dialogBao = new ConfirmationWindow(
                "Không thể hủy trực tiếp tại đây",
                $"Phiếu thu {record.MaGiaoDich} được đồng bộ từ Sổ quỹ / import. Vui lòng thao tác trong màn hình Sổ quỹ.",
                "Đóng");
            await dialogBao.ShowDialog<bool>(this);
            return;
        }

        var huyWindow = new HuyThanhToanCongNoWindow(record, $"{_customerCode} - {_customerName}");
        var lyDo = await huyWindow.ShowDialog<string?>(this);

        if (string.IsNullOrWhiteSpace(lyDo))
            return;

        await ThucHienHuyPhieuAsync(record, lyDo);
    }

    private async Task ThucHienHuyPhieuAsync(ThanhToanCongNoKhachHang record, string lyDo)
    {
        try
        {
            var ketQua = await _database.HuyThanhToanCongNoKhachHangAsync(
                record.MaGiaoDich,
                lyDo,
                Session.CurrentUser?.Id,
                Session.CurrentUser?.HoTen ?? Session.CurrentUser?.TenDangNhap);

            CoThayDoi = true;

            var noiDungThanhCong = new StringBuilder();
            noiDungThanhCong.AppendLine($"Đã hủy thành công phiếu thanh toán {record.MaGiaoDich}.");
            noiDungThanhCong.AppendLine($"Số tiền hoàn tác: {ketQua.TienHoanTacCongNo:N0} đ");
            noiDungThanhCong.AppendLine($"Công nợ mới của khách hàng: {ketQua.CongNoSauKhiHuy:N0} đ");
            if (ketQua.SoHoaDonHoanTac > 0)
                noiDungThanhCong.AppendLine($"Số hóa đơn khôi phục nợ: {ketQua.SoHoaDonHoanTac}");
            if (ketQua.TienHoanTacTraTruoc > 0)
                noiDungThanhCong.AppendLine($"Số dư trả trước đã trừ lại: {ketQua.TienHoanTacTraTruoc:N0} đ");
            noiDungThanhCong.AppendLine("Phiếu thu trong sổ quỹ đã được chuyển sang trạng thái Đã hủy.");

            var successDialog = new ConfirmationWindow(
                "Hủy phiếu thanh toán thành công",
                noiDungThanhCong.ToString().TrimEnd(),
                "Đồng ý");
            await successDialog.ShowDialog<bool>(this);

            await NapDuLieuAsync();
        }
        catch (Exception ex)
        {
            var errDialog = new ConfirmationWindow(
                "Lỗi khi hủy phiếu thanh toán",
                "Đã xảy ra lỗi: " + ex.Message,
                "Đóng");
            await errDialog.ShowDialog<bool>(this);
        }
    }

    private async void OnPageSizeChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_initializingPageSize || CboPageSize.SelectedItem is not int pageSize)
            return;

        _pageSize = pageSize;
        _currentPage = 1;
        await NapDuLieuAsync();
    }

    private async void OnFirstPageClick(object? sender, RoutedEventArgs e) => await ChuyenTrangAsync(1);

    private async void OnPreviousPageClick(object? sender, RoutedEventArgs e) => await ChuyenTrangAsync(_currentPage - 1);

    private async void OnNextPageClick(object? sender, RoutedEventArgs e) => await ChuyenTrangAsync(_currentPage + 1);

    private async void OnLastPageClick(object? sender, RoutedEventArgs e) =>
        await ChuyenTrangAsync(TongSoTrang);

    private int TongSoTrang => Math.Max(1, (int)Math.Ceiling(_totalCount / (double)_pageSize));

    private async Task ChuyenTrangAsync(int page)
    {
        _currentPage = Math.Clamp(page, 1, TongSoTrang);
        await NapDuLieuAsync();
    }

    private void CapNhatTrangHienTai()
    {
        var skip = (_currentPage - 1) * _pageSize;
        LichSuGrid.ItemsSource = _visibleRecords;
        LichSuGrid.SelectedItem = null;
        BtnDetail.IsEnabled = false;
        BtnHuy.IsEnabled = false;
        TxtPage.Text = $"Trang {_currentPage:N0} / {TongSoTrang:N0}";
        var first = _totalCount == 0 ? 0 : skip + 1;
        var last = Math.Min(skip + _visibleRecords.Count, _totalCount);
        TxtResultRange.Text = $"Hiển thị {first:N0}–{last:N0} / {_totalCount:N0} giao dịch";
    }

    private void OnGridDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (LichSuGrid.SelectedItem is not null)
            OnDetailClick(sender, e);
    }

    private async void OnDetailClick(object? sender, RoutedEventArgs e)
    {
        if (LichSuGrid.SelectedItem is not ThanhToanCongNoKhachHang record)
        {
            return;
        }

        try
        {
            // Công nợ trước/sau và số dư trả trước lấy từ snapshot Issue #142.
            // Dữ liệu phân bổ vẫn được đọc để phục vụ đối chiếu nhưng không hiển
            // thị trên biên nhận (Issue #131).
            var allocations = await _database.GetPhanBoThanhToanKhachHangAsync(record.MaGiaoDich);
            var snapshot = _customerId > 0
                ? await _database.GetDebtSnapshotByCodeAsync(true, _customerId, record.MaGiaoDich)
                : null;
            var khachHang = _customerId > 0
                ? await _database.GetKhachHangByIdAsync(_customerId)
                : null;
            var chiTiet = ChiTietThanhToanKhachHang.Tao(
                record,
                string.IsNullOrWhiteSpace(record.MaKhachHang) ? _customerCode : record.MaKhachHang,
                _customerName,
                allocations,
                record.MaThamChieu,
                snapshot);
            chiTiet.SoDienThoai = khachHang?.SoDienThoai ?? "";

            var dialog = new ChiTietThanhToanKhachHangWindow(_database, chiTiet);
            await dialog.ShowDialog(this);
        }
        catch (Exception ex)
        {
            TxtDateError.Text = "Không đọc được chi tiết giao dịch: " + ex.Message;
            TxtDateError.Foreground = Avalonia.Media.Brushes.Firebrick;
            TxtDateError.IsVisible = true;
        }
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();
}
