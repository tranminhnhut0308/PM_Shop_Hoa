using System;
using System.Globalization;

namespace ShopHoa.Models;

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
    public string MaChungTu { get; set; } = string.Empty;
    public LoaiGiaoDichCongNo Loai { get; set; }
    public DateTime ThoiGian { get; set; }
    public decimal TongTienHoaDon { get; set; }
    public decimal SoTienThanhToan { get; set; }

    public decimal? SoDuTraTruocTaiThoiDiem { get; set; }

    public bool LaHoaDon => Loai is LoaiGiaoDichCongNo.BanHang or LoaiGiaoDichCongNo.NhapHang;
}

public sealed class SnapshotCongNo
{
    public string MaChungTu { get; set; } = string.Empty;
    public LoaiGiaoDichCongNo Loai { get; set; }
    public DateTime ThoiGian { get; set; }
    public decimal TongTienHoaDon { get; set; }
    public decimal SoTienThanhToan { get; set; }
    public string NguonTienThanhToan { get; set; } = string.Empty;
    public decimal CongNoTruoc { get; set; }
    public decimal CongNoSau { get; set; }
    public decimal SoDuTraTruocSau { get; set; }
    public string GhiChu { get; set; } = string.Empty;

    public bool LaHoaDon => Loai is LoaiGiaoDichCongNo.BanHang or LoaiGiaoDichCongNo.NhapHang;

    public string LoaiGiaoDichHienThi => Loai switch
    {
        LoaiGiaoDichCongNo.BanHang => "Bán hàng",
        LoaiGiaoDichCongNo.ThuNo => "Phiếu Thu",
        LoaiGiaoDichCongNo.NhapHang => "Phiếu nhập",
        LoaiGiaoDichCongNo.ThanhToan => "Thanh toán",
        _ => string.Empty
    };

    public string NguonTienHienThi => NguonTienThanhToan switch
    {
        "SO_DU_TRA_TRUOC" => "Số dư trả trước",
        "KHACH_HANG" => "Khách hàng",
        "NHA_CUNG_CAP" => "Nhà cung cấp",
        _ => "—"
    };

    public string ThoiGianHienThi => ThoiGian.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
    public string TongTienHoaDonText => LaHoaDon ? $"{TongTienHoaDon:N0} đ" : "—";
    public string SoTienThanhToanText => $"{SoTienThanhToan:N0} đ";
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
    public decimal CongNoHienTai { get; set; }
    public decimal SoDuTraTruoc { get; set; }
}
