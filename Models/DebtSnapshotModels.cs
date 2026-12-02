using System;
using System.Globalization;

namespace ShopHoa.Models;

public enum LoaiGiaoDichCongNo
{
    BanHang,
    ThuNo,
    NhapHang,
    ThanhToan,
    HoanTien,
    TraHang,
    DieuChinh
}

public sealed class GiaoDichCongNo
{
    public ulong Id { get; set; }
    public string MaChungTu { get; set; } = string.Empty;
    public LoaiGiaoDichCongNo Loai { get; set; }
    public DateTime ThoiGian { get; set; }
    public decimal TongTienHoaDon { get; set; }
    public decimal SoTienThanhToan { get; set; }
    public decimal SoTienDieuChinh { get; set; }
    public string NguonGiaoDich { get; set; } = string.Empty;
    public string GhiChu { get; set; } = string.Empty;

    public decimal? SoDuTraTruocTaiThoiDiem { get; set; }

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

public sealed class SnapshotCongNo
{
    public string MaChungTu { get; set; } = string.Empty;
    public LoaiGiaoDichCongNo Loai { get; set; }
    public DateTime ThoiGian { get; set; }
    public decimal TongTienHoaDon { get; set; }
    public decimal SoTienThanhToan { get; set; }
    public string NguonTienThanhToan { get; set; } = string.Empty;
    public string NguonGiaoDich { get; set; } = string.Empty;
    public decimal CongNoTruoc { get; set; }
    public decimal CongNoSau { get; set; }
    public decimal SoDuTraTruocSau { get; set; }
    public string GhiChu { get; set; } = string.Empty;

    public bool LaHoaDon => Loai is LoaiGiaoDichCongNo.BanHang or LoaiGiaoDichCongNo.NhapHang;

    public decimal PhatSinhCongNo => CongNoSau - CongNoTruoc;

    public string LoaiGiaoDichHienThi => Loai switch
    {
        LoaiGiaoDichCongNo.BanHang => "Bán hàng",
        LoaiGiaoDichCongNo.ThuNo => "Phiếu Thu",
        LoaiGiaoDichCongNo.NhapHang => "Phiếu nhập",
        LoaiGiaoDichCongNo.ThanhToan => "Thanh toán",
        LoaiGiaoDichCongNo.HoanTien => "Hoàn tiền",
        LoaiGiaoDichCongNo.TraHang => "Trả hàng",
        LoaiGiaoDichCongNo.DieuChinh => "Điều chỉnh",
        _ => string.Empty
    };

    public string NguonTienHienThi => NguonTienThanhToan switch
    {
        "SO_DU_TRA_TRUOC" => "Số dư trả trước",
        "KHACH_HANG" => "Khách hàng",
        "NHA_CUNG_CAP" => "Nhà cung cấp",
        _ => "—"
    };

    public string NguonGiaoDichHienThi => (NguonGiaoDich ?? string.Empty).Trim().ToUpperInvariant() switch
    {
        "HOA_DON" => "Hóa đơn",
        "PHIEU_NHAP" => "Phiếu nhập",
        "THU_CONG_NO" => "Thu công nợ",
        "SO_QUY" => "Sổ quỹ",
        "IMPORT" => "Import",
        "TRA_HANG" => "Trả hàng",
        "HOAN_TIEN" => "Hoàn tiền",
        "DIEU_CHINH" => "Điều chỉnh",
        _ => Loai switch
        {
            LoaiGiaoDichCongNo.BanHang => "Hóa đơn",
            LoaiGiaoDichCongNo.NhapHang => "Phiếu nhập",
            LoaiGiaoDichCongNo.ThuNo => "Sổ quỹ",
            LoaiGiaoDichCongNo.ThanhToan => "Sổ quỹ",
            LoaiGiaoDichCongNo.TraHang => "Trả hàng",
            LoaiGiaoDichCongNo.HoanTien => "Sổ quỹ",
            LoaiGiaoDichCongNo.DieuChinh => "Điều chỉnh",
            _ => "—"
        }
    };

    public string ThoiGianHienThi => ThoiGian.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
    public string TongTienHoaDonText => LaHoaDon ? $"{TongTienHoaDon:N0} đ" : "—";
    public string SoTienThanhToanText => $"{SoTienThanhToan:N0} đ";
    public string PhatSinhCongNoText => PhatSinhCongNo switch
    {
        > 0m => $"+{PhatSinhCongNo:N0} đ",
        < 0m => $"-{Math.Abs(PhatSinhCongNo):N0} đ",
        _ => "0 đ"
    };
    public string CongNoSauText => $"{CongNoSau:N0} đ";
    public string SoDuTraTruocSauText => $"{SoDuTraTruocSau:N0} đ";
}

public sealed class KetQuaTinhSnapshotCongNo
{
    public System.Collections.Generic.IReadOnlyList<SnapshotCongNo> TatCaSnapshot { get; set; } =
        Array.Empty<SnapshotCongNo>();

    public System.Collections.Generic.IReadOnlyList<SnapshotCongNo> SnapshotCanCapNhat { get; set; } =
        Array.Empty<SnapshotCongNo>();

    public decimal CongNoCuoi { get; set; }
    public decimal SoDuTraTruocCuoi { get; set; }
}

public sealed class TongHopSnapshotCongNo
{
    public int TongSoGiaoDich { get; set; }
    public decimal TongTienDaMua { get; set; }
    public decimal TongTienDaThanhToan { get; set; }
    public decimal TongPhatSinhTang { get; set; }
    public decimal TongPhatSinhGiam { get; set; }
    public decimal CongNoHienTai { get; set; }
    public decimal SoDuTraTruoc { get; set; }
}
