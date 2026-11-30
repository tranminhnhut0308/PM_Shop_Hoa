using System;
using ShopHoa.Models;

namespace ShopHoa.Services;

/// <summary>
/// Tiện ích chung cho xuất báo cáo theo từng đối tượng (Issue #146).
/// Đảm bảo yêu cầu gửi xuống DatabaseService LUÔN dùng phạm vi lọc theo đối tượng,
/// vì các truy vấn EXPORT chỉ áp điều kiện id khi PhamViLoc = TheoBoLocHienTai.
/// </summary>
public static class BaoCaoDoiTuongExportHelper
{
    public static XuatExcelYeuCau TaoYeuCauXuatExcel(YeuCauXuatDoiTuong yeuCau)
        => new()
        {
            LoaiBaoCao = yeuCau.LoaiBaoCao,
            TuNgay = yeuCau.TuNgay.Date,
            DenNgay = yeuCau.DenNgay.Date,
            // Bắt buộc để DatabaseService áp điều kiện khach_hang_id / nha_cung_cap_id.
            PhamViLoc = PhamViLocXuat.TheoBoLocHienTai,
            MoTaKhoangThoiGian = yeuCau.MoTaKhoangThoiGian,
            MoTaBoLoc = "Chỉ dữ liệu của đối tượng đang chọn"
        };

    public static string TaoTenFile(string loai, uint doiTuongId, DateTime? thoiGian = null)
    {
        var dt = thoiGian ?? DateTime.Now;
        return $"{loai}_ID{doiTuongId}_{dt:yyyyMMdd_HHmmss}.xlsx";
    }

    public static string MoTaKhoangThoiGian(DateTime tuNgay, DateTime denNgay)
        => tuNgay.Date == denNgay.Date
            ? $"Ngày {tuNgay:dd/MM/yyyy}"
            : $"Từ {tuNgay:dd/MM/yyyy} đến {denNgay:dd/MM/yyyy}";
}
