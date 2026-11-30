using System;
using ClosedXML.Excel;
using ShopHoa.Helpers;
using ShopHoa.Models;

namespace ShopHoa.Services;

/// <summary>
/// Xuất chi tiết một giao dịch thanh toán công nợ khách hàng ra Excel (Issue #102).
/// Không đưa danh sách hóa đơn phân bổ vào biên nhận (Issue #131).
/// </summary>
public static class PhieuThuExcel
{
    public static string[] TieuDeCot() =>
    [
        "Mã phiếu thu", "Ngày giờ", "Mã khách hàng", "Tên khách hàng",
        "Phương thức thanh toán", "Công nợ trước", "Số tiền thanh toán",
        "Công nợ được thanh toán", "Công nợ sau", "Tiền thanh toán dư",
        "Số dư trả trước", "Người thực hiện", "Nội dung / Ghi chú"
    ];

    public static XLWorkbook TaoWorkbook(
        ChiTietThanhToanKhachHang chiTiet,
        string? tenCuaHang = null,
        string? nguoiXuat = null)
    {
        var wb = new XLWorkbook();
        var sheet = wb.Worksheets.Add("Phiếu thu");

        var dong = ExcelHelper.GhiHeaderBaoCao(
            sheet,
            "CHI TIẾT THANH TOÁN CÔNG NỢ KHÁCH HÀNG",
            $"Mã phiếu thu: {chiTiet.MaPhieuThu} — {chiTiet.ThoiGianText}",
            DateTime.Now,
            tenCuaHang,
            nguoiXuat,
            tongSoCot: TieuDeCot().Length);

        var tieuDe = TieuDeCot();
        ExcelHelper.GhiTieuDeCot(sheet, dong, tieuDe);
        dong++;

        var row = dong;
        ExcelHelper.GhiO_Chu(sheet.Cell(row, 1), chiTiet.MaPhieuThu);
        ExcelHelper.GhiO_NgayGio(sheet.Cell(row, 2), chiTiet.ThoiGian);
        ExcelHelper.GhiO_Chu(sheet.Cell(row, 3), chiTiet.MaKhachHang);
        ExcelHelper.GhiO_Chu(sheet.Cell(row, 4), chiTiet.TenKhachHang);
        ExcelHelper.GhiO_Chu(sheet.Cell(row, 5), chiTiet.PhuongThucHienThi);
        ExcelHelper.GhiO_Tien(sheet.Cell(row, 6), chiTiet.CongNoTruoc);
        ExcelHelper.GhiO_Tien(sheet.Cell(row, 7), chiTiet.SoTien);
        ExcelHelper.GhiO_Tien(sheet.Cell(row, 8), chiTiet.TienCanTru);
        ExcelHelper.GhiO_Tien(sheet.Cell(row, 9), chiTiet.CongNoSau);
        ExcelHelper.GhiO_Tien(sheet.Cell(row, 10), chiTiet.TienDu);
        ExcelHelper.GhiO_Tien(sheet.Cell(row, 11), chiTiet.SoDuTraTruocSau);
        ExcelHelper.GhiO_Chu(sheet.Cell(row, 12), chiTiet.NguoiThucHien);
        ExcelHelper.GhiO_Chu(sheet.Cell(row, 13), chiTiet.GiaoDich.GhiChu ?? "");

        sheet.Cell(row, 7).Style.Font.FontColor = XLColor.FromHtml(ExcelHelper.MauTichCuc);
        sheet.Cell(row, 7).Style.Font.Bold = true;
        if (!chiTiet.DaTraHet)
        {
            sheet.Cell(row, 9).Style.Font.FontColor = XLColor.FromHtml(ExcelHelper.MauNguyHiem);
            sheet.Cell(row, 9).Style.Font.Bold = true;
        }

        sheet.Row(row).Height = 22;

        ExcelHelper.HoanThienTrang(sheet, dong, row, tieuDe.Length, batAutoFilter: false);
        ExcelHelper.ThietLapTrangIn(sheet);

        return wb;
    }
}
