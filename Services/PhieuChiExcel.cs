using System;
using ClosedXML.Excel;
using ShopHoa.Helpers;
using ShopHoa.Models;

namespace ShopHoa.Services;

/// <summary>
/// Xuất chi tiết một giao dịch thanh toán công nợ nhà cung cấp ra Excel (Issue #131).
/// Tương đương phiếu thu bên khách hàng: chỉ thông tin giao dịch và công nợ,
/// KHÔNG đưa danh sách phiếu nhập được phân bổ tiền.
/// </summary>
public static class PhieuChiExcel
{
    public static string[] TieuDeCot() =>
    [
        "Mã phiếu chi", "Ngày giờ", "Mã nhà cung cấp", "Tên nhà cung cấp",
        "Phương thức thanh toán", "Nguồn quỹ", "Công nợ trước", "Số tiền thanh toán",
        "Công nợ được thanh toán", "Công nợ sau", "Tiền thanh toán dư",
        "Số dư trả trước", "Người thực hiện", "Nội dung / Ghi chú"
    ];

    public static XLWorkbook TaoWorkbook(
        ChiTietThanhToanNhaCungCap chiTiet,
        string? tenCuaHang = null,
        string? nguoiXuat = null)
    {
        var wb = new XLWorkbook();
        var sheet = wb.Worksheets.Add("Phiếu chi");

        var dong = ExcelHelper.GhiHeaderBaoCao(
            sheet,
            "CHI TIẾT THANH TOÁN CÔNG NỢ NHÀ CUNG CẤP",
            $"Mã phiếu chi: {chiTiet.MaGiaoDich} — {chiTiet.ThoiGianText}",
            DateTime.Now,
            tenCuaHang,
            nguoiXuat,
            tongSoCot: TieuDeCot().Length);

        var tieuDe = TieuDeCot();
        ExcelHelper.GhiTieuDeCot(sheet, dong, tieuDe);
        dong++;

        var row = dong;
        ExcelHelper.GhiO_Chu(sheet.Cell(row, 1), chiTiet.MaGiaoDich);
        ExcelHelper.GhiO_NgayGio(sheet.Cell(row, 2), chiTiet.ThoiGian);
        ExcelHelper.GhiO_Chu(sheet.Cell(row, 3), chiTiet.MaNhaCungCap);
        ExcelHelper.GhiO_Chu(sheet.Cell(row, 4), chiTiet.TenNhaCungCap);
        ExcelHelper.GhiO_Chu(sheet.Cell(row, 5), chiTiet.PhuongThucHienThi);
        ExcelHelper.GhiO_Chu(sheet.Cell(row, 6), chiTiet.NguonQuyHienThi);
        ExcelHelper.GhiO_Tien(sheet.Cell(row, 7), chiTiet.CongNoTruoc);
        ExcelHelper.GhiO_Tien(sheet.Cell(row, 8), chiTiet.SoTien);
        ExcelHelper.GhiO_Tien(sheet.Cell(row, 9), chiTiet.TienCanTru);
        ExcelHelper.GhiO_Tien(sheet.Cell(row, 10), chiTiet.CongNoSau);
        ExcelHelper.GhiO_Tien(sheet.Cell(row, 11), chiTiet.TienDu);
        ExcelHelper.GhiO_Tien(sheet.Cell(row, 12), chiTiet.SoDuTraTruocSau);
        ExcelHelper.GhiO_Chu(sheet.Cell(row, 13), chiTiet.NguoiThucHien);
        ExcelHelper.GhiO_Chu(sheet.Cell(row, 14), chiTiet.GiaoDich.GhiChu ?? "");

        sheet.Cell(row, 8).Style.Font.FontColor = XLColor.FromHtml(ExcelHelper.MauTichCuc);
        sheet.Cell(row, 8).Style.Font.Bold = true;
        if (!chiTiet.DaTraHet)
        {
            sheet.Cell(row, 10).Style.Font.FontColor = XLColor.FromHtml(ExcelHelper.MauNguyHiem);
            sheet.Cell(row, 10).Style.Font.Bold = true;
        }

        sheet.Row(row).Height = 22;

        ExcelHelper.HoanThienTrang(sheet, dong, row, tieuDe.Length, batAutoFilter: false);
        ExcelHelper.ThietLapTrangIn(sheet);

        return wb;
    }
}
