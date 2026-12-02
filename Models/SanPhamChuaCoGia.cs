using ShopHoa.Helpers;

namespace ShopHoa.Models;

/// <summary>Dòng sản phẩm có giá nhập bằng 0 được liệt kê trong hộp thoại cảnh báo (Issue #138).</summary>
public sealed class SanPhamChuaCoGia
{
    public int STT { get; set; }
    public uint SanPhamId { get; set; }
    public string TenSanPham { get; set; } = "";
    public string MaSanPham { get; set; } = "";
    public string DonViTinh { get; set; } = "";
    public decimal SoLuong { get; set; }
    public decimal GiaNhap { get; set; }

    public string SoLuongText => SoLuongFormat.HienThi(SoLuong);
    public string GiaNhapText => $"{MoneyInput.Format(GiaNhap)} đ";
}
