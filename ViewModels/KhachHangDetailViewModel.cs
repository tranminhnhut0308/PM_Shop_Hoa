using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShopHoa.Helpers;
using ShopHoa.Models;

namespace ShopHoa.ViewModels;

/// <summary>
/// Vùng "Chi tiết khách hàng" mở rộng ngay dưới dòng khách hàng được chọn.
///
/// Ba tab: Thông tin / Lịch sử mua hàng / Công nợ.
/// Mọi số liệu đều lấy từ database, trường chưa có dữ liệu hiển thị "Chưa có".
/// </summary>
public sealed partial class KhachHangDetailViewModel : ObservableObject
{
    /// <summary>Giá trị hiển thị khi trường dữ liệu chưa có.</summary>
    public const string ChuaCo = "Chưa có";

    /// <summary>Trạng thái khi khách hàng chưa phát sinh giao dịch nào.</summary>
    public const string ChuaCoGiaoDich = "Chưa có giao dịch";

    /// <summary>Trạng thái khi hệ thống chưa có dữ liệu công nợ cho khách hàng.</summary>
    public const string ChuaCoDuLieuCongNo = "Chưa có dữ liệu";

    private static readonly CultureInfo VietnameseCulture =
        CultureInfo.GetCultureInfo("vi-VN");

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MaKhachHang))]
    [NotifyPropertyChangedFor(nameof(TenKhachHang))]
    [NotifyPropertyChangedFor(nameof(SoDienThoai))]
    [NotifyPropertyChangedFor(nameof(Email))]
    [NotifyPropertyChangedFor(nameof(DiaChiDayDu))]
    [NotifyPropertyChangedFor(nameof(NhomKhachHang))]
    [NotifyPropertyChangedFor(nameof(NgayTaoText))]
    [NotifyPropertyChangedFor(nameof(GioiTinh))]
    [NotifyPropertyChangedFor(nameof(NgaySinhText))]
    [NotifyPropertyChangedFor(nameof(GhiChu))]
    [NotifyPropertyChangedFor(nameof(MaSoThue))]
    [NotifyPropertyChangedFor(nameof(TenCongTy))]
    [NotifyPropertyChangedFor(nameof(TenNguoiMuaHoaDon))]
    [NotifyPropertyChangedFor(nameof(DiaChiXuatHoaDon))]
    [NotifyPropertyChangedFor(nameof(ChuCaiDau))]
    [NotifyPropertyChangedFor(nameof(LoaiKhachHangHienThi))]
    [NotifyPropertyChangedFor(nameof(IsNgungHoatDong))]
    [NotifyPropertyChangedFor(nameof(TrangThaiHienThi))]
    private KhachHang? customer;

    [ObservableProperty] private bool isLoading;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsTabThongTin))]
    [NotifyPropertyChangedFor(nameof(IsTabLichSuMuaHang))]
    [NotifyPropertyChangedFor(nameof(IsTabCongNo))]
    private string selectedTab = "thongtin";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCongNoData))]
    [NotifyPropertyChangedFor(nameof(TongTienDaMuaText))]
    [NotifyPropertyChangedFor(nameof(TongDaThanhToanText))]
    [NotifyPropertyChangedFor(nameof(TongCongNoText))]
    [NotifyPropertyChangedFor(nameof(TongCongNoForeground))]
    [NotifyPropertyChangedFor(nameof(TongBanTruTraHangText))]
    [NotifyPropertyChangedFor(nameof(SoDuTraTruocText))]
    [NotifyPropertyChangedFor(nameof(NguonCongNoText))]
    [NotifyPropertyChangedFor(nameof(SoHoaDonText))]
    [NotifyPropertyChangedFor(nameof(LanGhiCongNoText))]
    [NotifyPropertyChangedFor(nameof(SoLanGhiCongNoText))]
    private ThongKeMuaHangKhachHang? thongKe;

    public ObservableCollection<HoaDon> HoaDons { get; } = new();

    public ObservableCollection<HoaDon> HoaDonConNos { get; } = new();

    public bool HasHoaDonConNo => HoaDonConNos.Count > 0;

    public ObservableCollection<LichSuTraTruocItem> LichSuTraTruocs { get; } = new();

    public bool HasLichSuTraTruoc => LichSuTraTruocs.Count > 0;

    public ObservableCollection<SnapshotCongNo> SnapshotCongNos { get; } = new();

    public ObservableCollection<LichSuCongNoKhachHangRow> TimelineRows { get; } = new();

    public bool HasTimelineRows => TimelineRows.Count > 0;

    public bool HasSnapshotCongNo => SnapshotCongNos.Count > 0;

    public int SnapshotPage { get; private set; } = 1;

    public int SnapshotPageSize { get; private set; } = 20;

    public IReadOnlyList<int> SnapshotPageSizeOptions { get; } = [20, 50, 100];

    public int SnapshotTotalCount { get; private set; }

    /// <summary>
    /// Mặc định sắp xếp giảm dần theo thời gian (Mới → Cũ) để hiển thị
    /// các hóa đơn, phiếu thu và biến động công nợ mới nhất lên đầu.
    /// </summary>
    public bool SnapshotSapXepTangDan { get; private set; } = false;

    public string SnapshotSortButtonText => SnapshotSapXepTangDan
        ? "↑ Thời gian: Cũ → Mới"
        : "↓ Thời gian: Mới → Cũ";

    public string SnapshotLoaiFilter { get; private set; } = "TAT_CA";

    public string SnapshotPeriodFilter { get; private set; } = "TAT_CA";

    public DateTime? SnapshotTuNgay { get; private set; }

    public DateTime? SnapshotDenNgay { get; private set; }

    public bool IsFilterTatCaThoiGian => SnapshotPeriodFilter == "TAT_CA";

    public bool IsFilterThangNay => SnapshotPeriodFilter == "THANG_NAY";

    public bool IsFilterQuyNay => SnapshotPeriodFilter == "QUY_NAY";

    public bool IsFilterNamNay => SnapshotPeriodFilter == "NAM_NAY";

    public string SnapshotPeriodText => SnapshotPeriodFilter switch
    {
        "THANG_NAY" => "Tháng này",
        "QUY_NAY" => "Quý này",
        "NAM_NAY" => "Năm nay",
        _ => "Tất cả thời gian"
    };

    public string SnapshotPeriodRangeText => SnapshotTuNgay is null || SnapshotDenNgay is null
        ? "Tất cả thời gian"
        : $"{SnapshotTuNgay:dd/MM/yyyy} - {SnapshotDenNgay.Value.AddDays(-1):dd/MM/yyyy}";

    public string TongTienDaMuaLabelText => SnapshotPeriodFilter == "TAT_CA"
        ? "Tổng tiền đã mua"
        : $"Tổng tiền đã mua ({SnapshotPeriodText})";

    public bool IsFilterTatCa => SnapshotLoaiFilter == "TAT_CA";

    public bool IsFilterHoaDon => SnapshotLoaiFilter == "HOA_DON";

    public bool IsFilterPhieuThu => SnapshotLoaiFilter == "PHIEU_THU";

    public string SnapshotRongText => SnapshotLoaiFilter switch
    {
        "HOA_DON" => "Khách hàng chưa có hóa đơn bán hàng nào.",
        "PHIEU_THU" => "Khách hàng chưa có phiếu thu công nợ nào.",
        _ => "Chưa có giao dịch công nợ nào được ghi nhận."
    };

    public int SnapshotTotalPages =>
        Math.Max(1, (int)Math.Ceiling(SnapshotTotalCount / (double)Math.Max(1, SnapshotPageSize)));

    public bool CanSnapshotTrangTruoc => SnapshotPage > 1;

    public bool CanSnapshotTrangSau => SnapshotPage < SnapshotTotalPages;

    public string SnapshotPageText => $"Trang {SnapshotPage:N0} / {SnapshotTotalPages:N0}";

    public string SnapshotRangeText
    {
        get
        {
            var nhanLoai = SnapshotLoaiFilter switch
            {
                "HOA_DON" => "hóa đơn",
                "PHIEU_THU" => "phiếu thu",
                _ => "giao dịch (Hóa đơn & Phiếu thu)"
            };
            var visibleCount = TimelineRows.Count > 0 ? TimelineRows.Count : SnapshotCongNos.Count;
            if (SnapshotTotalCount == 0 || visibleCount == 0)
                return $"Hiển thị 0–0 / {SnapshotTotalCount:N0} {nhanLoai}";

            var batDau = (SnapshotPage - 1) * SnapshotPageSize + 1;
            var ketThuc = Math.Min(batDau + visibleCount - 1, SnapshotTotalCount);
            return $"Hiển thị {batDau:N0}–{ketThuc:N0} / {SnapshotTotalCount:N0} {nhanLoai}";
        }
    }

    public void DaoChieuSapXepSnapshot()
    {
        SnapshotSapXepTangDan = !SnapshotSapXepTangDan;
        OnPropertyChanged(nameof(SnapshotSapXepTangDan));
        OnPropertyChanged(nameof(SnapshotSortButtonText));
    }

    public void DatLocLoaiSnapshot(string? loai)
    {
        var normalized = (loai ?? "TAT_CA").Trim().ToUpperInvariant() switch
        {
            "HOA_DON" => "HOA_DON",
            "PHIEU_THU" => "PHIEU_THU",
            _ => "TAT_CA"
        };

        if (SnapshotLoaiFilter == normalized)
            return;

        SnapshotLoaiFilter = normalized;
        OnPropertyChanged(nameof(SnapshotLoaiFilter));
        OnPropertyChanged(nameof(IsFilterTatCa));
        OnPropertyChanged(nameof(IsFilterHoaDon));
        OnPropertyChanged(nameof(IsFilterPhieuThu));
        OnPropertyChanged(nameof(SnapshotRongText));
        OnPropertyChanged(nameof(SnapshotRangeText));
    }

    public void DatLocThoiGianSnapshot(string? period)
    {
        var normalized = (period ?? "TAT_CA").Trim().ToUpperInvariant() switch
        {
            "THANG_NAY" => "THANG_NAY",
            "QUY_NAY" => "QUY_NAY",
            "NAM_NAY" => "NAM_NAY",
            _ => "TAT_CA"
        };

        if (SnapshotPeriodFilter == normalized)
            return;

        var today = VietnameseCalendar.Today().Date;
        SnapshotPeriodFilter = normalized;
        SnapshotTuNgay = normalized switch
        {
            "THANG_NAY" => new DateTime(today.Year, today.Month, 1),
            "QUY_NAY" => new DateTime(today.Year, ((today.Month - 1) / 3) * 3 + 1, 1),
            "NAM_NAY" => new DateTime(today.Year, 1, 1),
            _ => null
        };
        SnapshotDenNgay = normalized switch
        {
            "THANG_NAY" => SnapshotTuNgay?.AddMonths(1),
            "QUY_NAY" => SnapshotTuNgay?.AddMonths(3),
            "NAM_NAY" => SnapshotTuNgay?.AddYears(1),
            _ => null
        };

        OnPropertyChanged(nameof(SnapshotPeriodFilter));
        OnPropertyChanged(nameof(SnapshotTuNgay));
        OnPropertyChanged(nameof(SnapshotDenNgay));
        OnPropertyChanged(nameof(IsFilterTatCaThoiGian));
        OnPropertyChanged(nameof(IsFilterThangNay));
        OnPropertyChanged(nameof(IsFilterQuyNay));
        OnPropertyChanged(nameof(IsFilterNamNay));
        OnPropertyChanged(nameof(SnapshotPeriodText));
        OnPropertyChanged(nameof(SnapshotPeriodRangeText));
        OnPropertyChanged(nameof(TongTienDaMuaLabelText));
    }

    public TongHopSnapshotCongNo? SnapshotTongHop { get; private set; }

    public void NapSnapshotCongNo(
        IReadOnlyList<SnapshotCongNo> items,
        int totalCount,
        int page,
        int pageSize,
        TongHopSnapshotCongNo? tongHop = null)
    {
        SnapshotCongNos.Clear();
        foreach (var item in items)
            SnapshotCongNos.Add(item);

        SnapshotPageSize = Math.Max(1, pageSize);
        SnapshotTotalCount = Math.Max(0, totalCount);
        SnapshotPage = Math.Clamp(page, 1, SnapshotTotalPages);
        if (tongHop is not null)
            SnapshotTongHop = tongHop;

        OnPropertyChanged(nameof(HasSnapshotCongNo));
        OnPropertyChanged(nameof(SnapshotPage));
        OnPropertyChanged(nameof(SnapshotPageSize));
        OnPropertyChanged(nameof(SnapshotTotalCount));
        OnPropertyChanged(nameof(SnapshotTotalPages));
        OnPropertyChanged(nameof(CanSnapshotTrangTruoc));
        OnPropertyChanged(nameof(CanSnapshotTrangSau));
        OnPropertyChanged(nameof(SnapshotPageText));
        OnPropertyChanged(nameof(SnapshotRangeText));
        OnPropertyChanged(nameof(HasCongNoData));
        OnPropertyChanged(nameof(TongTienDaMuaText));
        OnPropertyChanged(nameof(TongDaThanhToanText));
        OnPropertyChanged(nameof(TongCongNoText));
        OnPropertyChanged(nameof(TongCongNoForeground));
        OnPropertyChanged(nameof(SoDuTraTruocText));
        OnPropertyChanged(nameof(NguonCongNoText));
        OnPropertyChanged(nameof(CongNoDuong));
        OnPropertyChanged(nameof(TongTienDaMuaLabelText));
    }

    public void NapTimeline(
        IReadOnlyList<LichSuCongNoKhachHangRow> items,
        int totalCount,
        int page,
        int pageSize,
        TongHopSnapshotCongNo? summary)
    {
        SnapshotPageSize = Math.Max(1, pageSize);
        SnapshotTotalCount = Math.Max(0, totalCount);
        SnapshotPage = Math.Clamp(page, 1, SnapshotTotalPages);

        TimelineRows.Clear();
        var firstIndex = (SnapshotPage - 1) * SnapshotPageSize;
        for (var i = 0; i < items.Count; i++)
        {
            items[i].DisplayIndex = firstIndex + i + 1;
            TimelineRows.Add(items[i]);
        }

        SnapshotTongHop = summary;
        OnPropertyChanged(nameof(HasTimelineRows));
        OnPropertyChanged(nameof(SnapshotPage));
        OnPropertyChanged(nameof(SnapshotPageSize));
        OnPropertyChanged(nameof(SnapshotTotalCount));
        OnPropertyChanged(nameof(SnapshotTotalPages));
        OnPropertyChanged(nameof(CanSnapshotTrangTruoc));
        OnPropertyChanged(nameof(CanSnapshotTrangSau));
        OnPropertyChanged(nameof(SnapshotPageText));
        OnPropertyChanged(nameof(SnapshotRangeText));
        OnPropertyChanged(nameof(HasCongNoData));
        OnPropertyChanged(nameof(TongTienDaMuaText));
        OnPropertyChanged(nameof(TongDaThanhToanText));
        OnPropertyChanged(nameof(TongCongNoText));
        OnPropertyChanged(nameof(TongCongNoForeground));
        OnPropertyChanged(nameof(SoDuTraTruocText));
        OnPropertyChanged(nameof(NguonCongNoText));
        OnPropertyChanged(nameof(CongNoDuong));
        OnPropertyChanged(nameof(TongTienDaMuaLabelText));
    }

    public void NapLichSuTraTruoc(IReadOnlyList<LichSuTraTruocItem> items)
    {
        LichSuTraTruocs.Clear();
        foreach (var item in items)
            LichSuTraTruocs.Add(item);
        OnPropertyChanged(nameof(HasLichSuTraTruoc));
    }

    public string SoDuTraTruocText =>
        SnapshotTongHop is { TongSoGiaoDich: > 0 }
            ? FormatTien(SnapshotTongHop.SoDuTraTruoc)
            : ThongKe is null ? ChuaCo : FormatTien(ThongKe.SoDuTraTruoc);

    // ============================================================
    // TRẠNG THÁI TAB
    // ============================================================

    public bool IsTabThongTin => SelectedTab == "thongtin";

    public bool IsTabLichSuMuaHang => SelectedTab == "lichsu";

    public bool IsTabCongNo => SelectedTab == "congno";

    [RelayCommand]
    private void ChonTab(string? tab)
    {
        if (string.IsNullOrWhiteSpace(tab))
            return;

        SelectedTab = tab;
    }

    // ============================================================
    // THÔNG TIN CÁ NHÂN
    // ============================================================

    public string MaKhachHang => HienThi(Customer?.MaKhachHang);

    public string TenKhachHang => HienThi(Customer?.TenKhachHang);

    public string SoDienThoai => HienThi(Customer?.SoDienThoai);

    public string Email => HienThi(Customer?.Email);

    public string NhomKhachHang => HienThi(Customer?.NhomKhachHang);

    public string GioiTinh => HienThi(Customer?.GioiTinh);

    public string NgaySinhText => Customer?.NgaySinh?.ToString("dd/MM/yyyy") ?? ChuaCo;

    public string NgayTaoText => Customer?.NgayTao?.ToString("dd/MM/yyyy HH:mm") ?? ChuaCo;


    public string GhiChu => HienThi(Customer?.GhiChu);

    public string MaSoThue => HienThi(Customer?.MaSoThue);

    public string TenCongTy => HienThi(Customer?.TenCongTy);

    public string TenNguoiMuaHoaDon => HienThi(Customer?.TenNguoiMuaHoaDon);

    public string DiaChiXuatHoaDon => HienThi(Customer?.DiaChiXuatHoaDon);

    public string LoaiKhachHangHienThi =>
        Customer?.LoaiKhachHang == "DOANH_NGHIEP" ? "Khách doanh nghiệp" : "Khách cá nhân";

    public bool IsNgungHoatDong => (Customer?.TrangThai ?? true) == false;

    public string TrangThaiHienThi =>
        IsNgungHoatDong ? "Ngừng hoạt động" : "Đang hoạt động";

    /// <summary>Gộp địa chỉ + phường/xã + quận/huyện + tỉnh/thành thành một chuỗi.</summary>
    public string DiaChiDayDu
    {
        get
        {
            var parts = new[]
                {
                    Customer?.DiaChi,
                    Customer?.PhuongXa,
                    Customer?.QuanHuyen,
                    Customer?.TinhThanh
                }
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Select(value => value!.Trim())
                .ToList();

            return parts.Count == 0 ? ChuaCo : string.Join(", ", parts);
        }
    }

    public string ChuCaiDau
    {
        get
        {
            var ten = (Customer?.TenKhachHang ?? "").Trim();

            if (ten.Length == 0)
                return "?";

            return ten[..1].ToUpperInvariant();
        }
    }

    // ============================================================
    // LỊCH SỬ MUA HÀNG
    // ============================================================

    public bool HasLichSuMuaHang => HoaDons.Count > 0;

    public string LichSuMuaHangRongText => ChuaCoGiaoDich;

    public void NapLichSuMuaHang(IReadOnlyList<HoaDon> hoaDons)
    {
        HoaDons.Clear();
        HoaDonConNos.Clear();

        foreach (var hoaDon in hoaDons)
        {
            HoaDons.Add(hoaDon);
            if (hoaDon.ConNoDuong)
                HoaDonConNos.Add(hoaDon);
        }

        OnPropertyChanged(nameof(HasLichSuMuaHang));
        OnPropertyChanged(nameof(HasHoaDonConNo));
    }

    // ============================================================
    // CÔNG NỢ
    // ============================================================

    public bool HasCongNoData =>
        SnapshotTongHop is { TongSoGiaoDich: > 0 } || ThongKe?.CoDuLieu == true;

    public string CongNoRongText => ChuaCoDuLieuCongNo;

    public string TongTienDaMuaText =>
        SnapshotTongHop is { TongSoGiaoDich: > 0 }
            ? FormatTien(SnapshotTongHop.TongTienDaMua)
            : ThongKe is null ? ChuaCo : FormatTien(ThongKe.TongTienDaMua);

    /// <summary>
    /// Tổng tiền đã thanh toán thực tế đồng bộ từ bộ tính snapshot công nợ
    /// (KHÔNG cộng trùng khoản phân bổ số dư trả trước lần thứ hai).
    /// </summary>
    public string TongDaThanhToanText =>
        SnapshotTongHop is { TongSoGiaoDich: > 0 }
            ? FormatTien(SnapshotTongHop.TongTienDaThanhToan)
            : ThongKe is null || ThongKe.SoHoaDon == 0
                ? ChuaCo
                : FormatTien(ThongKe.TongDaThanhToan);

    public string TongBanTruTraHangText =>
        ThongKe is null ? ChuaCo : FormatTien(ThongKe.TongBanTruTraHang);

    public string TongCongNoText =>
        SnapshotTongHop is { TongSoGiaoDich: > 0 }
            ? FormatTien(SnapshotTongHop.CongNoHienTai)
            : ThongKe is null ? ChuaCo : FormatTien(ThongKe.TongConNoHienTai);

    public IBrush TongCongNoForeground
    {
        get
        {
            var value = SnapshotTongHop is { TongSoGiaoDich: > 0 }
                ? SnapshotTongHop.CongNoHienTai
                : ThongKe?.TongConNoHienTai ?? 0m;
            return Brush.Parse(value > 0m ? "#D64545" : value < 0m ? "#15803D" : "#163F38");
        }
    }

    public string SoHoaDonText =>
        ThongKe is null ? ChuaCo : $"{ThongKe.SoHoaDon:N0} hóa đơn";

    public string SoLanGhiCongNoText =>
        ThongKe is null ? ChuaCo : $"{ThongKe.SoLanGhiCongNo:N0} lần ghi công nợ";

    public string LanGhiCongNoText =>
        ThongKe?.LanGhiCongNoGanNhat?.ToString("dd/MM/yyyy HH:mm") ?? ChuaCo;

    /// <summary>Nguồn dữ liệu đang dùng để tính công nợ, nói rõ với người dùng.</summary>
    public string NguonCongNoText
    {
        get
        {
            if (SnapshotTongHop is { TongSoGiaoDich: > 0 })
                return "Đồng bộ theo lịch sử snapshot công nợ theo dòng thời gian";

            if (ThongKe is null)
                return ChuaCoDuLieuCongNo;

            if (ThongKe.SoLanGhiCongNo > 0)
                return "Theo sổ cái công nợ khách hàng (ghi nợ - ghi có)";

            if (ThongKe.SoHoaDon > 0)
                return "Theo tổng công nợ còn lại trên hóa đơn bán hàng";

            // Số tiền lấy từ dữ liệu tổng hợp nhập từ file KiotViet
            if (ThongKe.CoDuLieuKiotViet && ThongKe.CoDuLieu)
                return "Theo số tiền tổng hợp đã nhập từ file KiotViet";

            return ChuaCoDuLieuCongNo;
        }
    }

    public bool CongNoDuong =>
        SnapshotTongHop is { TongSoGiaoDich: > 0 }
            ? SnapshotTongHop.CongNoHienTai > 0m
            : (ThongKe?.TongConNoHienTai ?? 0) > 0;

    private static string HienThi(string? value)
        => string.IsNullOrWhiteSpace(value) ? ChuaCo : value.Trim();

    private static string FormatTien(decimal value)
        => $"{value.ToString("N0", VietnameseCulture)} đ";
}
