using System;
using System.Collections.Generic;
using System.Linq;
using ShopHoa.Models;

namespace ShopHoa.Models;

/// <summary>Loại báo cáo xuất theo từng khách hàng / nhà cung cấp (Issue #146).</summary>
public enum LoaiXuatDoiTuong
{
    HoaDon = 1,
    PhieuNhap = 2,
    CongNoKhachHang = 3,
    CongNoNhaCungCap = 4
}

/// <summary>Yêu cầu xuất file được trả về từ cửa sổ thiết lập của Issue #146.</summary>
public sealed class YeuCauXuatDoiTuong
{
    public LoaiXuatDoiTuong Loai { get; set; } = LoaiXuatDoiTuong.HoaDon;
    public LoaiBaoCaoXuat LoaiBaoCao { get; set; } = LoaiBaoCaoXuat.DayDu;
    public DateTime TuNgay { get; set; }
    public DateTime DenNgay { get; set; }
    public bool BaoGomGhiChu { get; set; } = true;
    public string MoTaKhoangThoiGian { get; set; } = "";

    /// <summary>Các cột chi tiết có thể bật/tắt trong cửa sổ thiết lập xuất file.</summary>
    public bool HienThiDienGiai { get; set; } = true;
    public bool HienThiDonViTinh { get; set; } = true;
    public bool HienThiSoLuong { get; set; } = true;
    public bool HienThiDonGia { get; set; } = true;
    public bool HienThiGiamGia { get; set; } = true;
    public bool HienThiVat { get; set; } = true;
    public bool HienThiGiaBanTra { get; set; } = true;
    public bool HienThiThanhTien { get; set; } = true;
}

/// <summary>Thông tin đối tượng (khách hàng / nhà cung cấp) được ghi vào đầu file công nợ.</summary>
public sealed class ThongTinDoiTuongXuat
{
    public uint Id { get; set; }
    public string Ten { get; set; } = "";
    public string Ma { get; set; } = "";
    public string SoDienThoai { get; set; } = "";
    public string DiaChi { get; set; } = "";
    public bool LaKhachHang { get; set; }

    public string TieuDeDoiTuong => LaKhachHang ? "Khách hàng" : "Nhà cung cấp";
}

/// <summary>Tổng hợp công nợ theo kỳ, suy trực tiếp từ snapshot của Issue #142.</summary>
public sealed class TongHopCongNoKy
{
    public decimal NoDauKy { get; set; }
    public decimal PhatSinhTang { get; set; }
    public decimal PhatSinhGiam { get; set; }
    public decimal TongThanhToan { get; set; }
    public decimal DieuChinh { get; set; }
    public decimal NoCuoiKy { get; set; }
    public decimal SoDuTraTruoc { get; set; }
    public int SoGiaoDich { get; set; }

    /// <summary>
    /// Dựng tổng hợp từ danh sách snapshot đã được sắp xếp theo thời gian.
    /// Không tự tính lại công nợ: các số liệu lấy trực tiếp từ snapshot, riêng
    /// phát sinh giảm được suy từ phần chênh để đảm bảo
    /// Nợ đầu + Tăng - Giảm = Nợ cuối (kể cả khi dùng số dư trả trước).
    /// </summary>
    public static TongHopCongNoKy TuSnapshot(IEnumerable<SnapshotCongNo>? snapshots)
    {
        var danhSach = (snapshots ?? Enumerable.Empty<SnapshotCongNo>())
            .OrderBy(x => x.ThoiGian)
            .ThenBy(x => x.LaHoaDon ? 0 : 1)
            .ThenBy(x => x.MaChungTu, StringComparer.Ordinal)
            .ToList();

        var dau = danhSach.FirstOrDefault();
        var cuoi = danhSach.LastOrDefault();
        var tang = danhSach.Sum(x => x.TongTienHoaDon);
        var daThanhToan = danhSach.Sum(x => x.SoTienThanhToan);
        var noDauKy = dau?.CongNoTruoc ?? 0m;
        var noCuoiKy = cuoi?.CongNoSau ?? 0m;
        var giam = noDauKy + tang - noCuoiKy;

        return new TongHopCongNoKy
        {
            NoDauKy = noDauKy,
            PhatSinhTang = tang,
            PhatSinhGiam = giam,
            TongThanhToan = daThanhToan,
            DieuChinh = giam - daThanhToan,
            NoCuoiKy = noCuoiKy,
            SoDuTraTruoc = cuoi?.SoDuTraTruocSau ?? 0m,
            SoGiaoDich = danhSach.Count
        };
    }
}
