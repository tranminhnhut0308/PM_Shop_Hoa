using System;
using System.Linq;
using ShopHoa.Helpers;
using ShopHoa.Models;

namespace ShopHoa.Services;

/// <summary>
/// Tiện ích chung cho xuất báo cáo theo từng đối tượng (Issue #146).
/// Cờ XuatTheoDoiTuong bắt buộc DatabaseService phải có Id hợp lệ và chỉ lấy
/// chứng từ của đúng đối tượng đang chọn; không bao giờ rơi về truy vấn xuất tất cả.
/// </summary>
public static class BaoCaoDoiTuongExportHelper
{
    public static XuatExcelYeuCau TaoYeuCauXuatExcel(YeuCauXuatDoiTuong yeuCau)
        => new()
        {
            LoaiBaoCao = yeuCau.LoaiBaoCao,
            TuNgay = yeuCau.TuNgay.Date,
            DenNgay = yeuCau.DenNgay.Date,
            PhamViLoc = PhamViLocXuat.TheoBoLocHienTai,
            XuatTheoDoiTuong = true,
            MoTaKhoangThoiGian = yeuCau.MoTaKhoangThoiGian,
            MoTaBoLoc = "Chỉ dữ liệu của đối tượng đang chọn"
        };

    public static string TaoTenFile(string loai, uint doiTuongId, DateTime? thoiGian = null)
    {
        var dt = thoiGian ?? VietnameseCalendar.Now();
        return $"{loai}_ID{doiTuongId}_{dt:yyyyMMdd_HHmmss}.xlsx";
    }

    /// <summary>
    /// Tên file dễ hiểu: loại báo cáo _ tên đối tượng _ khoảng thời gian _ thời điểm xuất.
    /// </summary>
    public static string TaoTenFile(
        string loai, string tenDoiTuong, DateTime tuNgay, DateTime denNgay, DateTime? thoiGian = null)
    {
        var ten = ChuanHoaTenFile(tenDoiTuong);
        var khoang = tuNgay.Date == denNgay.Date
            ? tuNgay.ToString("yyyyMMdd")
            : $"{tuNgay:yyyyMMdd}-{denNgay:yyyyMMdd}";
        var dt = thoiGian ?? VietnameseCalendar.Now();
        return $"{loai}_{ten}_{khoang}_{dt:yyyyMMdd_HHmmss}.xlsx";
    }

    /// <summary>
    /// Tên file theo đúng cấu trúc yêu cầu của Issue #146:
    /// BaoCao_KhachHang_TenKhachHang_TuNgay_DenNgay.xlsx (hoặc BaoCao_NhaCungCap_...).
    /// </summary>
    public static string TaoTenFileBaoCao(
        bool laKhachHang, string tenDoiTuong, DateTime tuNgay, DateTime denNgay)
    {
        var loai = laKhachHang ? "KhachHang" : "NhaCungCap";
        return $"BaoCao_{loai}_{ChuanHoaTenFile(tenDoiTuong)}_" +
               $"{tuNgay:yyyyMMdd}_{denNgay:yyyyMMdd}.xlsx";
    }

    private static string ChuanHoaTenFile(string? ten)
    {
        if (string.IsNullOrWhiteSpace(ten))
            return "DoiTuong";

        var kyTuHopLe = new string(ten
            .Where(c => !char.IsControl(c) && !System.IO.Path.GetInvalidFileNameChars().Contains(c))
            .Select(c => char.IsWhiteSpace(c) ? '_' : c)
            .ToArray())
            .Trim('_');

        if (kyTuHopLe.Length > 60)
            kyTuHopLe = kyTuHopLe[..60].TrimEnd('_');
        return string.IsNullOrWhiteSpace(kyTuHopLe) ? "DoiTuong" : kyTuHopLe;
    }

    public static string MoTaKhoangThoiGian(DateTime tuNgay, DateTime denNgay)
        => tuNgay.Date == denNgay.Date
            ? $"Ngày {tuNgay:dd/MM/yyyy}"
            : $"Từ {tuNgay:dd/MM/yyyy} đến {denNgay:dd/MM/yyyy}";
}
