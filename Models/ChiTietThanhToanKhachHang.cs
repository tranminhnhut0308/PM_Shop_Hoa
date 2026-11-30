using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ShopHoa.Helpers;

namespace ShopHoa.Models;

/// <summary>
/// Một chứng từ (hóa đơn bán hàng / phiếu nhập / mã tham chiếu khác) liên quan
/// đến phiếu thu thanh toán công nợ khách hàng đang xem.
/// </summary>
public sealed class ChungTuLienQuanItem
{
    public string MaChungTu { get; set; } = "";
    public bool LaHoaDon { get; set; }
    public bool LaPhieuNhap { get; set; }
    public decimal SoTienPhanBo { get; set; }

    public bool CoTheMo => LaHoaDon || LaPhieuNhap;

    public string LoaiHienThi => LaHoaDon
        ? "Hóa đơn"
        : LaPhieuNhap
            ? "Phiếu nhập"
            : "Tham chiếu";

    public string SoTienPhanBoHienThi =>
        SoTienPhanBo > 0 ? $"{MoneyInput.Format(SoTienPhanBo)} đ" : "—";
}

/// <summary>
/// Dữ liệu đầy đủ của một giao dịch thanh toán công nợ khách hàng dùng cho cửa
/// sổ chi tiết, biên bản in / PDF / Excel / sao chép nội dung (Issue #102).
/// <para>
/// Toàn bộ số tiền lấy nguyên vẹn từ bản ghi <c>lich_su_thanh_toan_cong_no_khach_hang</c>
/// do database trả về — model không tự tính lại công nợ để tránh lệch sổ cái.
/// </para>
/// </summary>
public sealed class ChiTietThanhToanKhachHang
{
    public ThanhToanCongNoKhachHang GiaoDich { get; set; } = new();
    public string MaKhachHang { get; set; } = "";
    public string TenKhachHang { get; set; } = "";
    public string SoDienThoai { get; set; } = "";
    public IReadOnlyList<ChungTuLienQuanItem> ChungTuLienQuans { get; set; } = [];
    public ThongTinTiem? ThongTinTiem { get; set; }

    // =========================================================
    // THÔNG TIN GIAO DỊCH
    // =========================================================

    public string MaPhieuThu => GiaoDich.MaGiaoDich;
    public string LoaiGiaoDich => "Thu tiền khách hàng";
    public string TrangThaiHienThi => GiaoDich.TrangThaiHienThi;
    public bool DaHuy => GiaoDich.DaHuy;
    public DateTime ThoiGian => GiaoDich.ThoiGian;
    public string ThoiGianText => GiaoDich.ThoiGianText;
    public string PhuongThucHienThi => GiaoDich.PhuongThucHienThi;
    public string NguoiThucHien => GiaoDich.NguoiThucHien;
    public string GhiChuHienThi => GiaoDich.GhiChuHienThi;
    public string MaThamChieuHienThi => GiaoDich.MaThamChieuHienThi;

    // =========================================================
    // CHI TIẾT CÔNG NỢ (số liệu gốc từ database, không tự tính lại)
    // =========================================================

    public decimal? SnapshotCongNoTruoc { get; set; }
    public decimal? SnapshotCongNoSau { get; set; }
    public decimal? SnapshotSoDuTraTruocSau { get; set; }

    public decimal CongNoTruoc => SnapshotCongNoTruoc ?? GiaoDich.CongNoTruoc;
    public decimal SoTien => GiaoDich.SoTien;
    public decimal CongNoSau => SnapshotCongNoSau ?? GiaoDich.CongNoSau;

    public decimal TienCanTru => Math.Min(SoTien, Math.Max(0m, CongNoTruoc));
    public decimal TienDu => Math.Max(0m, SoTien - TienCanTru);
    public decimal SoDuTraTruocSau => Math.Max(0m, SnapshotSoDuTraTruocSau ?? 0m);
    public string NguonQuyHienThi => PhuongThucHienThi;

    public string CongNoTruocText => $"{MoneyInput.Format(CongNoTruoc)} đ";
    public string SoTienText => $"{MoneyInput.Format(SoTien)} đ";
    public string CongNoSauText => $"{MoneyInput.Format(CongNoSau)} đ";
    public string TienCanTruText => $"{MoneyInput.Format(TienCanTru)} đ";
    public string TienDuText => $"{MoneyInput.Format(TienDu)} đ";
    public string SoDuTraTruocSauText => $"{MoneyInput.Format(SoDuTraTruocSau)} đ";

    public bool DaTraHet => CongNoSau <= 0;

    /// <summary>Chuỗi mã các chứng từ liên quan, phân cách bởi dấu phẩy.</summary>
    public string MaChungTuLienQuanText =>
        ChungTuLienQuans.Count == 0
            ? "—"
            : string.Join(", ", ChungTuLienQuans.Select(x => x.MaChungTu));

    /// <summary>Tổng tiền đã phân bổ vào các hóa đơn của phiếu thu này.</summary>
    public decimal TongTienPhanBo =>
        ChungTuLienQuans.Where(x => x.SoTienPhanBo > 0).Sum(x => x.SoTienPhanBo);

    /// <summary>Số tiền thanh toán chưa gắn với chứng từ nào.</summary>
    public decimal TienChuaPhanBo => Math.Max(0m, SoTien - TongTienPhanBo);

    public string TenCuaHang => ThongTinTiem?.TenTiem?.Trim() ?? "";

    // =========================================================
    // TẠO DỮ LIỆU CHI TIẾT
    // =========================================================

    /// <summary>
    /// Gộp danh sách phân bổ hóa đơn và mã tham chiếu thành danh sách chứng từ
    /// liên quan đầy đủ, không trùng lặp. Giao dịch phân bổ cho nhiều hóa đơn
    /// thì hiển thị đủ tất cả, không chỉ một mã.
    /// </summary>
    public static ChiTietThanhToanKhachHang Tao(
        ThanhToanCongNoKhachHang record,
        string maKhachHang,
        string tenKhachHang,
        IReadOnlyList<PhanBoThanhToanKhachHang> allocations,
        string? maThamChieu = null,
        SnapshotCongNo? snapshot = null)
    {
        var result = new ChiTietThanhToanKhachHang
        {
            GiaoDich = record,
            MaKhachHang = string.IsNullOrWhiteSpace(maKhachHang) ? record.MaKhachHang : maKhachHang.Trim(),
            TenKhachHang = tenKhachHang,
            SnapshotCongNoTruoc = snapshot?.CongNoTruoc,
            SnapshotCongNoSau = snapshot?.CongNoSau,
            SnapshotSoDuTraTruocSau = snapshot?.SoDuTraTruocSau
        };

        var danhSach = new List<ChungTuLienQuanItem>();

        foreach (var allocation in allocations)
        {
            if (string.IsNullOrWhiteSpace(allocation.MaHoaDon))
                continue;

            if (danhSach.Any(x => x.MaChungTu.Equals(allocation.MaHoaDon.Trim(), StringComparison.OrdinalIgnoreCase)))
                continue;

            danhSach.Add(new ChungTuLienQuanItem
            {
                MaChungTu = allocation.MaHoaDon.Trim(),
                LaHoaDon = true,
                SoTienPhanBo = allocation.SoTien
            });
        }

        foreach (var ma in TachMaThamChieu(maThamChieu))
        {
            if (danhSach.Any(x => x.MaChungTu.Equals(ma, StringComparison.OrdinalIgnoreCase)))
                continue;

            danhSach.Add(new ChungTuLienQuanItem
            {
                MaChungTu = ma,
                LaHoaDon = LaMaHoaDon(ma),
                LaPhieuNhap = LaMaPhieuNhap(ma)
            });
        }

        result.ChungTuLienQuans = danhSach;
        return result;
    }

    /// <summary>
    /// Tách mã tham chiếu: cho phép một chuỗi chứa nhiều mã cách nhau bởi
    /// dấu phẩy / chấm phẩy / khoảng trắng.
    /// </summary>
    public static IReadOnlyList<string> TachMaThamChieu(string? maThamChieu)
    {
        if (string.IsNullOrWhiteSpace(maThamChieu))
            return Array.Empty<string>();

        return maThamChieu
            .Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(x => x.Length > 0)
            .ToList();
    }

    /// <summary>Nhận diện mã hóa đơn bán hàng theo tiền tố HD (HD261111-001...).</summary>
    public static bool LaMaHoaDon(string ma) =>
        ma.StartsWith("HD", StringComparison.OrdinalIgnoreCase);

    /// <summary>Nhận diện mã phiếu nhập hàng theo tiền tố PN (PN000001...).</summary>
    public static bool LaMaPhieuNhap(string ma) =>
        ma.StartsWith("PN", StringComparison.OrdinalIgnoreCase);

    // =========================================================
    // SAO CHÉP NỘI DỤNG GỬI KHÁCH HÀNG (Zalo / Messenger / SMS)
    // =========================================================

    /// <summary>
    /// Dựng nội dung văn bản dễ đọc để nhân viên gửi cho khách hàng qua Zalo /
    /// Messenger / tin nhắn. Chỉ chứa thông tin nghiệp vụ cần thiết, không có
    /// dữ liệu kỹ thuật.
    /// </summary>
    public string TaoNoiDungSaoChep()
    {
        var sb = new StringBuilder();

        sb.AppendLine("BIÊN NHẬN THANH TOÁN CÔNG NỢ");
        if (!string.IsNullOrWhiteSpace(TenCuaHang))
            sb.AppendLine($"Đơn vị: {TenCuaHang}");
        ThemMotDong(sb, "Mã phiếu", MaPhieuThu);
        ThemMotDong(sb, "Thời gian", ThoiGianText);
        ThemMotDong(sb, "Khách hàng", string.IsNullOrWhiteSpace(MaKhachHang)
            ? TenKhachHang
            : $"{MaKhachHang} - {TenKhachHang}");
        ThemMotDong(sb, "Số điện thoại", SoDienThoai);
        ThemMotDong(sb, "Phương thức", PhuongThucHienThi);
        ThemMotDong(sb, "Nguồn quỹ", NguonQuyHienThi);
        ThemMotDong(sb, "Mã tham chiếu", MaThamChieuHienThi);
        ThemMotDong(sb, "Người thực hiện", NguoiThucHien);

        sb.AppendLine($"Công nợ trước thanh toán: {MoneyInput.Format(CongNoTruoc)} đ");
        sb.AppendLine($"Số tiền thanh toán đợt này: {MoneyInput.Format(SoTien)} đ");
        sb.AppendLine($"Công nợ được thanh toán: {MoneyInput.Format(TienCanTru)} đ");
        sb.AppendLine($"Công nợ còn lại: {MoneyInput.Format(CongNoSau)} đ");
        if (TienDu > 0m)
            sb.AppendLine($"Tiền thanh toán dư: {MoneyInput.Format(TienDu)} đ");
        if (SoDuTraTruocSau > 0m)
            sb.AppendLine($"Số dư trả trước: {MoneyInput.Format(SoDuTraTruocSau)} đ");

        ThemMotDong(sb, "Nội dung", GiaoDich.GhiChu);

        if (DaHuy)
            sb.AppendLine($"Trạng thái: Phiếu đã hủy ({GiaoDich.ThoiGianHuyText}).");

        var loiCamOn = ThongTinTiem?.LoiCamOnHienThi;
        if (!string.IsNullOrWhiteSpace(loiCamOn))
            sb.AppendLine(loiCamOn);

        return sb.ToString().TrimEnd();
    }

    private static void ThemMotDong(StringBuilder sb, string nhan, string? giaTri)
    {
        if (!string.IsNullOrWhiteSpace(giaTri) && giaTri.Trim() != "—")
            sb.AppendLine($"{nhan}: {giaTri.Trim()}");
    }
}
