namespace ShopHoa.Helpers;

/// <summary>
/// Tính một lần các giá trị cốt lõi của giao dịch bán hàng theo công nợ ký hiệu.
/// Công nợ dương là khách còn nợ; công nợ âm là cửa hàng còn nợ khách.
/// </summary>
public static class ThanhToanBanHangCalculator
{
    public static KetQua Tinh(decimal congNoCu, decimal tongHoaDon, decimal tienKhachDua)
    {
        var hoaDon = Math.Max(0m, tongHoaDon);
        var khachDua = Math.Max(0m, tienKhachDua);
        var tongNghiaVu = congNoCu + hoaDon;
        var congNoSau = tongNghiaVu - khachDua;

        return new KetQua(
            tongNghiaVu,
            congNoSau,
            Math.Min(Math.Max(0m, khachDua - hoaDon), Math.Max(0m, congNoCu)),
            Math.Min(Math.Max(0m, -congNoCu), hoaDon),
            congNoSau >= 0m ? Math.Max(0m, khachDua - tongNghiaVu) : 0m);
    }

    public readonly record struct KetQua(
        decimal TongNghiaVu,
        decimal CongNoSau,
        decimal TienCanTruCongNoCu,
        decimal TienTraTruocSuDung,
        decimal TienThoi);
}
