using System;
using System.Collections.Generic;

namespace ShopHoa.Models;

public sealed class BaoCaoCongNoKhachHang
{
    public uint KhachHangId { get; set; }
    public string MaKhachHang { get; set; } = "";
    public string TenKhachHang { get; set; } = "";
    public string SoDienThoai { get; set; } = "";
    public string ChiNhanh { get; set; } = "";
    public DateTime TuNgay { get; set; }
    public DateTime DenNgay { get; set; }
    public decimal NoDauKy { get; set; }
    public decimal PhatSinhNo { get; set; }
    public decimal PhatSinhCo { get; set; }
    public decimal NoCuoiKy => NoDauKy + PhatSinhNo - PhatSinhCo;
    public List<BaoCaoCongNoKhachHangDong> GiaoDich { get; set; } = [];
}

public sealed class BaoCaoCongNoKhachHangDong
{
    public DateTime? ThoiGian { get; set; }
    public string MaChungTu { get; set; } = "";
    /// <summary>Mã sản phẩm trên dòng chi tiết hóa đơn; để trống với dòng chứng từ.</summary>
    public string MaSanPham { get; set; } = "";
    public string DienGiai { get; set; } = "";
    public string DonViTinh { get; set; } = "";
    public decimal SoLuong { get; set; }
    public decimal DonGia { get; set; }
    public decimal GiamGia { get; set; }
    /// <summary>Null vì schema hiện tại chưa lưu VAT riêng cho dòng hàng.</summary>
    public decimal? Vat { get; set; }
    public decimal GiaBanTra { get; set; }
    public decimal ThanhTien { get; set; }
    public decimal GhiNo { get; set; }
    public decimal GhiCo { get; set; }
    public bool LaDongChungTu { get; set; }
}
