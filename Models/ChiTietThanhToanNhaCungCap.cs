using System;
using System.Text;
using ShopHoa.Helpers;

namespace ShopHoa.Models;

/// <summary>
/// Chi tiết một giao dịch thanh toán công nợ nhà cung cấp dùng cho biên nhận.
/// Không chứa danh sách phiếu nhập được phân bổ tiền (Issue #131).
/// </summary>
public sealed class ChiTietThanhToanNhaCungCap
{
    public ThanhToanCongNoNhaCungCap GiaoDich { get; set; } = new();
    public string MaNhaCungCap { get; set; } = "";
    public string TenNhaCungCap { get; set; } = "";
    public string SoDienThoai { get; set; } = "";
    public ThongTinTiem? ThongTinTiem { get; set; }

    public decimal? SnapshotCongNoTruoc { get; set; }
    public decimal? SnapshotCongNoSau { get; set; }
    public decimal? SnapshotSoDuTraTruocSau { get; set; }

    public string MaGiaoDich => GiaoDich.MaGiaoDich;
    public string DonViNhan => HienThi(GiaoDich.DonViNhan);
    public DateTime ThoiGian => GiaoDich.ThoiGian;
    public string ThoiGianText => GiaoDich.ThoiGianText;
    public string PhuongThucHienThi => GiaoDich.PhuongThucHienThi;
    public string NguonQuyHienThi => GiaoDich.PhuongThuc == "CAN_TRU"
        ? "Cấn trừ khoản trả trước"
        : "Sổ quỹ / phiếu chi " + MaGiaoDich;
    public string MaThamChieuHienThi => GiaoDich.MaThamChieuHienThi;
    public string TrangThaiHienThi => GiaoDich.TrangThaiHienThi;
    public bool DaHuy => GiaoDich.DaHuy;
    public string NguoiThucHien => GiaoDich.NguoiThucHien;
    public string NguoiHuy => HienThi(GiaoDich.NguoiHuy);
    public string ThoiGianHuyText => GiaoDich.ThoiGianHuyText;
    public string LyDoHuy => HienThi(GiaoDich.LyDoHuy);
    public string GhiChuHienThi => GiaoDich.GhiChuHienThi;
    public string TenCuaHang => ThongTinTiem?.TenTiem?.Trim() ?? "";

    public decimal CongNoTruoc => SnapshotCongNoTruoc ?? GiaoDich.CongNoTruoc;
    public decimal SoTien => GiaoDich.SoTien;
    public decimal CongNoSau => SnapshotCongNoSau ?? GiaoDich.CongNoSau;
    public decimal TienCanTru => Math.Min(SoTien, Math.Max(0m, CongNoTruoc));
    public decimal TienDu => Math.Max(0m, SoTien - TienCanTru);
    public decimal SoDuTraTruocSau => Math.Max(0m, SnapshotSoDuTraTruocSau ?? 0m);
    public bool DaTraHet => CongNoSau <= 0;

    public string CongNoTruocText => $"{MoneyInput.Format(CongNoTruoc)} đ";
    public string SoTienText => $"{MoneyInput.Format(SoTien)} đ";
    public string CongNoSauText => $"{MoneyInput.Format(CongNoSau)} đ";
    public string TienCanTruText => $"{MoneyInput.Format(TienCanTru)} đ";
    public string TienDuText => $"{MoneyInput.Format(TienDu)} đ";
    public string SoDuTraTruocSauText => $"{MoneyInput.Format(SoDuTraTruocSau)} đ";

    public static ChiTietThanhToanNhaCungCap Tao(
        ThanhToanCongNoNhaCungCap record,
        SnapshotCongNo? snapshot = null)
    {
        return new ChiTietThanhToanNhaCungCap
        {
            GiaoDich = record,
            MaNhaCungCap = record.MaNhaCungCap,
            TenNhaCungCap = record.TenNhaCungCap,
            SnapshotCongNoTruoc = snapshot?.CongNoTruoc,
            SnapshotCongNoSau = snapshot?.CongNoSau,
            SnapshotSoDuTraTruocSau = snapshot?.SoDuTraTruocSau
        };
    }

    public string TaoNoiDungSaoChep()
    {
        var sb = new StringBuilder();
        sb.AppendLine("BIÊN NHẬN THANH TOÁN CÔNG NỢ NHÀ CUNG CẤP");
        if (!string.IsNullOrWhiteSpace(TenCuaHang))
            sb.AppendLine($"Đơn vị: {TenCuaHang}");
        ThemMotDong(sb, "Mã phiếu chi", MaGiaoDich);
        ThemMotDong(sb, "Thời gian", ThoiGianText);
        ThemMotDong(sb, "Nhà cung cấp", string.IsNullOrWhiteSpace(MaNhaCungCap)
            ? TenNhaCungCap
            : $"{MaNhaCungCap} - {TenNhaCungCap}");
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
            sb.AppendLine($"Trạng thái: Phiếu đã hủy ({ThoiGianHuyText}).");

        var loiCamOn = ThongTinTiem?.LoiCamOnHienThi;
        if (!string.IsNullOrWhiteSpace(loiCamOn))
            sb.AppendLine(loiCamOn);

        return sb.ToString().TrimEnd();
    }

    private static string HienThi(string? giaTri)
        => string.IsNullOrWhiteSpace(giaTri) ? "—" : giaTri.Trim();

    private static void ThemMotDong(StringBuilder sb, string nhan, string? giaTri)
    {
        if (!string.IsNullOrWhiteSpace(giaTri) && giaTri.Trim() != "—")
            sb.AppendLine($"{nhan}: {giaTri.Trim()}");
    }
}
