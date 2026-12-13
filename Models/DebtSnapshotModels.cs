using System;
using System.Collections.Generic;
using System.Globalization;

namespace ShopHoa.Models;

public enum LoaiDoiTacCongNo
{
    KhachHang,
    NhaCungCap
}

public enum LoaiGiaoDichCongNo
{
    BanHang,
    ThuNo,
    NhapHang,
    ThanhToan
}

public sealed class GiaoDichCongNo
{
    public ulong Id { get; set; }
    public string NguonGiaoDich { get; set; } = string.Empty;
    public string MaChungTu { get; set; } = string.Empty;
    public LoaiGiaoDichCongNo Loai { get; set; }
    public DateTime ThoiGian { get; set; }
    public decimal TongTienHoaDon { get; set; }

    /// <summary>
    /// Số tiền thanh toán thực tế bằng tiền mặt/chuyển khoản của đối tác gắn với chứng từ này
    /// (KHÔNG bao gồm phần tự động phân bổ từ số dư trả trước).
    /// </summary>
    public decimal SoTienThanhToan { get; set; }

    /// <summary>
    /// Tùy chọn: số dư trả trước xác định sẵn từ sự kiện hoàn trả/điều chỉnh đặc biệt (nếu có).
    /// Mặc định null để bộ tính timeline tự tính liên tục công nợ và số dư trả trước theo thời gian.
    /// </summary>
    public decimal? SoDuTraTruocTaiThoiDiem { get; set; }

    /// <summary>
    /// Ảnh công nợ chính thức được lưu trên hóa đơn (nợ cũ / tổng nợ sau).
    /// Khi có giá trị, snapshot phải giữ đúng ảnh này thay vì suy lại từ dữ liệu cũ.
    /// </summary>
    public decimal? CongNoTruocDacBiet { get; set; }
    public decimal? CongNoSauDacBiet { get; set; }

    public string GhiChu { get; set; } = string.Empty;

    public bool LaHoaDon => Loai is LoaiGiaoDichCongNo.BanHang or LoaiGiaoDichCongNo.NhapHang;
}

/// <summary>
/// Một biến động số dư trả trước (thanh toán dư, cấn trừ hóa đơn, hoàn trả, điều chỉnh).
/// ThayDoi là chiều phát sinh thực tế của biến động, không suy ra từ loại chứng từ.
/// </summary>
public sealed class SuKienTraTruoc
{
    public ulong Id { get; set; }
    public string MaGiaoDich { get; set; } = string.Empty;
    public string LoaiGiaoDich { get; set; } = string.Empty;
    public string? LoaiChungTu { get; set; }
    public string? MaChungTu { get; set; }
    public decimal SoTien { get; set; }
    public decimal SoDuTruoc { get; set; }
    public decimal SoDuSau { get; set; }
    public DateTime ThoiGian { get; set; }

    public decimal ThayDoi => SoDuSau - SoDuTruoc;
}

/// <summary>
/// Bản ghi truy vết khoản phân bổ số dư trả trước vào từng hóa đơn / phiếu nhập cụ thể.
/// Không phát sinh phiếu thu/chi tiền mặt trong Sổ quỹ.
/// </summary>
public sealed class PhanBoTraTruocCongNo
{
    public LoaiDoiTacCongNo LoaiDoiTac { get; set; }
    public uint DoiTacId { get; set; }
    public string MaChungTuHoaDon { get; set; } = string.Empty;
    public ulong GiaoDichId { get; set; }
    public DateTime ThoiGian { get; set; }
    public decimal SoTienPhanBo { get; set; }
    public decimal SoDuTruoc { get; set; }
    public decimal SoDuSau { get; set; }
}

public sealed class SnapshotCongNo
{
    private static readonly CultureInfo VietnameseCulture = CultureInfo.GetCultureInfo("vi-VN");

    public int ThuTuTinh { get; set; }
    public ulong GiaoDichId { get; set; }
    public string NguonGiaoDich { get; set; } = string.Empty;
    public string MaChungTu { get; set; } = string.Empty;
    public LoaiGiaoDichCongNo Loai { get; set; }
    public DateTime ThoiGian { get; set; }
    public decimal TongTienHoaDon { get; set; }

    /// <summary>
    /// Tổng số tiền thanh toán hiển thị trên dòng (= Tiền thanh toán thực tế + Tiền sử dụng số dư trả trước).
    /// Ví dụ: HD005 trị giá 300.000 được cấn trừ 300.000 từ số dư trả trước → hiển thị 300.000 đ.
    /// </summary>
    public decimal SoTienThanhToan { get; set; }
    public decimal GhiNo { get; set; }
    public decimal GhiCo { get; set; }

    /// <summary>Tiền thanh toán thực tế bằng tiền mặt/ngân hàng của KH hoặc NCC (không gồm trả trước).</summary>
    public decimal TienThanhToanThucTe { get; set; }

    /// <summary>Số tiền được tự động phân bổ từ số dư trả trước cho hóa đơn/phiếu nhập này.</summary>
    public decimal TienTraTruocSuDung { get; set; }

    public string NguonTienThanhToan { get; set; } = string.Empty;
    public decimal CongNoTruoc { get; set; }
    public decimal CongNoSau { get; set; }
    public decimal SoDuTraTruocTruoc { get; set; }
    public decimal SoDuTraTruocSau { get; set; }
    public bool CoSoDuTraTruocSnapshot { get; set; } = true;
    public string GhiChu { get; set; } = string.Empty;
    public string? LoaiGiaoDichMoTa { get; set; }
    public bool? LaHoaDonOverride { get; set; }

    public bool LaHoaDon => LaHoaDonOverride ?? (Loai is LoaiGiaoDichCongNo.BanHang or LoaiGiaoDichCongNo.NhapHang);

    public bool LaPhieuThu => !LaHoaDon && Loai is LoaiGiaoDichCongNo.ThuNo or LoaiGiaoDichCongNo.ThanhToan;

    public bool CoGhiNo => GhiNo > 0m;

    public bool CoGhiCo => GhiCo > 0m;

    public bool CoCongNoSau => CongNoSau > 0m;

    public string LoaiChungTuHienThi => LoaiGiaoDichMoTa ?? (Loai switch
    {
        LoaiGiaoDichCongNo.BanHang => "Hóa đơn",
        LoaiGiaoDichCongNo.ThuNo => "Phiếu thu",
        LoaiGiaoDichCongNo.NhapHang => "Phiếu nhập",
        LoaiGiaoDichCongNo.ThanhToan => "Phiếu chi",
        _ => string.Empty
    });

    public string LoaiGiaoDichHienThi => LoaiGiaoDichMoTa ?? (Loai switch
    {
        LoaiGiaoDichCongNo.BanHang => "Bán hàng",
        LoaiGiaoDichCongNo.ThuNo => "Phiếu thu",
        LoaiGiaoDichCongNo.NhapHang => "Phiếu nhập",
        LoaiGiaoDichCongNo.ThanhToan => "Thanh toán",
        _ => string.Empty
    });

    public string NguonTienHienThi => NguonTienThanhToan switch
    {
        "SO_DU_TRA_TRUOC" => "Số dư trả trước",
        "KHACH_HANG" => "KH",
        "NHA_CUNG_CAP" => "NCC",
        "KET_HOP" => Loai is LoaiGiaoDichCongNo.NhapHang or LoaiGiaoDichCongNo.ThanhToan
            ? "NCC + Số dư trả trước"
            : "KH + Số dư trả trước",
        _ => "—"
    };

    public string ThoiGianHienThi => ThoiGian.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
    public string TongTienHoaDonText => LaHoaDon ? FormatTien(TongTienHoaDon) : "—";
    public string SoTienThanhToanText => FormatTien(SoTienThanhToan);
    public string GhiNoText => FormatTien(GhiNo);
    public string GhiCoText => FormatTien(GhiCo);
    public string CongNoSauText => FormatTien(CongNoSau);
    public string SoDuTraTruocSauText =>
        NguonGiaoDich == "SO_CAI_CONG_NO" && !CoSoDuTraTruocSnapshot
            ? "—"
            : FormatTien(SoDuTraTruocSau);

    public string GiaTriKiotText
    {
        get
        {
            if (LaHoaDon)
                return FormatSoKiot(GhiNo - GhiCo);
            if (LaPhieuThu)
                return FormatSoKiot(-(SoTienThanhToan > 0 ? SoTienThanhToan : GhiCo));
            if (GhiNo > 0)
                return FormatSoKiot(GhiNo);
            if (GhiCo > 0)
                return FormatSoKiot(-GhiCo);
            if (SoTienThanhToan > 0)
                return FormatSoKiot(-SoTienThanhToan);
            return "0";
        }
    }

    public string NoHienTaiKiotText => FormatSoKiot(CongNoSau);

    public string SoDuTraTruocKiotText =>
        NguonGiaoDich == "SO_CAI_CONG_NO" && !CoSoDuTraTruocSnapshot
            ? "—"
            : FormatSoKiot(SoDuTraTruocSau);

    private static string FormatSoKiot(decimal value)
    {
        return value == decimal.Truncate(value)
            ? value.ToString("N0", CultureInfo.InvariantCulture)
            : value.ToString("N2", CultureInfo.InvariantCulture);
    }

    private static string FormatTien(decimal value)
    {
        return value == decimal.Truncate(value)
            ? $"{value.ToString("N0", VietnameseCulture)} đ"
            : $"{value.ToString("N2", VietnameseCulture)} đ";
    }
}

/// <summary>
/// Một dòng lịch sử công nợ hợp nhất của khách hàng. Dòng này dùng chung cho
/// hóa đơn, phiếu thu, hoàn tác, điều chỉnh và biến động tiền trả trước.
/// </summary>
public sealed class LichSuCongNoKhachHangRow
{
    public int DisplayIndex { get; set; }
    public ulong Id { get; set; }
    public string MaGiaoDich { get; set; } = string.Empty;
    public DateTime ThoiGian { get; set; }
    public string LoaiGiaoDich { get; set; } = string.Empty;
    public string NoiDung { get; set; } = string.Empty;
    public decimal TongTienHoaDon { get; set; }
    public decimal SoTienThanhToan { get; set; }
    public decimal NoPhatSinh { get; set; }
    public decimal NoGiam { get; set; }
    public decimal CongNoSau { get; set; }
    public decimal SoDuTraTruocSau { get; set; }
    public string NguonTien { get; set; } = string.Empty;
    public string TrangThai { get; set; } = "HOAN_THANH";
    public string NguonGiaoDich { get; set; } = string.Empty;
    public bool CoTheMoChiTiet { get; set; }
    public bool LaHoaDon { get; set; }
    public bool LaPhieuThu { get; set; }

    public string ThoiGianText => ThoiGian.ToString("dd/MM/yyyy HH:mm");
    public string TongTienHoaDonText => TongTienHoaDon > 0 ? $"{TongTienHoaDon:N0} đ" : "—";
    public string SoTienThanhToanText => SoTienThanhToan > 0 ? $"{SoTienThanhToan:N0} đ" : "—";
    public string NoPhatSinhText => NoPhatSinh > 0 ? $"{NoPhatSinh:N0} đ" : "—";
    public string NoGiamText => NoGiam > 0 ? $"{NoGiam:N0} đ" : "—";
    public string CongNoSauText => $"{CongNoSau:N0} đ";
    public string DuNoKhachHangText => $"{CongNoSau:N0}";
    public string SoDuTraTruocKiotText => $"{SoDuTraTruocSau:N0}";
    public string LoaiHienThiKiot => LaPhieuThu
        ? "Thanh toán"
        : (LaHoaDon ? "Bán hàng" : LoaiGiaoDich);
    public string GiaTriText
    {
        get
        {
            if (LaHoaDon)
                return $"{(NoPhatSinh - NoGiam):N0}";
            if (LaPhieuThu)
                return $"{-(SoTienThanhToan > 0 ? SoTienThanhToan : NoGiam):N0}";
            if (NoPhatSinh > 0)
                return $"{NoPhatSinh:N0}";
            if (NoGiam > 0)
                return $"{-NoGiam:N0}";
            if (SoTienThanhToan > 0)
                return $"{-SoTienThanhToan:N0}";
            return "0";
        }
    }
    public string SoDuTraTruocSauText => $"{SoDuTraTruocSau:N0} đ";
    public string TrangThaiHienThi => TrangThai.Equals("HUY", StringComparison.OrdinalIgnoreCase)
        ? "Đã hủy"
        : "Hoàn thành";
}

public sealed class LichSuCongNoKhachHangPage
{
    public IReadOnlyList<LichSuCongNoKhachHangRow> Rows { get; init; } = [];
    public int TotalCount { get; init; }
    public TongHopSnapshotCongNo Summary { get; init; } = new();
}

public sealed class KetQuaTinhSnapshotCongNo
{
    public decimal SoDuNoDauKy { get; set; }
    public decimal SoDuTraTruocDauKy { get; set; }

    public IReadOnlyList<SnapshotCongNo> TatCaSnapshot { get; set; } =
        Array.Empty<SnapshotCongNo>();

    public IReadOnlyList<SnapshotCongNo> SnapshotCanCapNhat { get; set; } =
        Array.Empty<SnapshotCongNo>();

    public IReadOnlyList<PhanBoTraTruocCongNo> PhanBoTraTruocs { get; set; } =
        Array.Empty<PhanBoTraTruocCongNo>();

    public decimal CongNoCuoi { get; set; }
    public decimal SoDuTraTruocCuoi { get; set; }
    public decimal TongTienDaMua { get; set; }
    public decimal TongTienDaThanhToanThucTe { get; set; }
    public decimal TongTienSuDungTraTruoc { get; set; }
}

public sealed class TongHopSnapshotCongNo
{
    public int TongSoGiaoDich { get; set; }
    public decimal SoDuNoDauKy { get; set; }
    public decimal SoDuTraTruocDauKy { get; set; }
    public decimal TongTienDaMua { get; set; }

    /// <summary>Tổng tiền đã thanh toán thực tế (KHÔNG cộng trùng khoản phân bổ từ số dư trả trước).</summary>
    public decimal TongTienDaThanhToan { get; set; }

    /// <summary>Tổng tiền đã sử dụng từ số dư trả trước để thanh toán các hóa đơn/phiếu nhập.</summary>
    public decimal TongTienSuDungTraTruoc { get; set; }

    public decimal CongNoHienTai { get; set; }
    public decimal SoDuTraTruoc { get; set; }
}

public sealed class KetQuaDoiChieuMigrationCongNo
{
    public int SoKhachHangDaXuLy { get; set; }
    public int SoNhaCungCapDaXuLy { get; set; }
    public int SoDoiTacCoChenhLech { get; set; }
    public bool LaChayThu { get; set; }
    public List<string> ChiTietChenhLech { get; } = new();
}
