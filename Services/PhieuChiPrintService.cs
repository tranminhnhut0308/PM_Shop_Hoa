using System.Globalization;
using System.Text;
using ShopHoa.Helpers;
using ShopHoa.Models;

namespace ShopHoa.Services;

/// <summary>
/// Biên nhận thanh toán công nợ nhà cung cấp (phiếu chi). Dùng chung cơ chế in PDF
/// headless của <see cref="PhieuThuPrintService"/> nhưng không trình bày danh sách
/// phiếu nhập được phân bổ tiền (Issue #131).
/// </summary>
public static class PhieuChiPrintService
{
    private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");

    public static string LuuFileTam(ChiTietThanhToanNhaCungCap chiTiet)
    {
        var ten = PhieuThuPrintService.MaAnToan(chiTiet.MaGiaoDich);
        var thuMuc = Path.Combine(Path.GetTempPath(), "ShopHoa", "PhieuChi");
        Directory.CreateDirectory(thuMuc);

        var duongDan = Path.Combine(thuMuc, $"phieuchi-{ten}.html");
        File.WriteAllText(duongDan, TaoHtml(chiTiet), new UTF8Encoding(false));
        return duongDan;
    }

    public static async Task<(bool ThanhCong, string? DuongDan, string? Loi)> XuatPdfAsync(
        ChiTietThanhToanNhaCungCap chiTiet,
        string duongDanPdf)
    {
        var duongDanHtml = LuuFileTam(chiTiet);
        var filePdfTam = Path.Combine(
            Path.GetTempPath(),
            $"phieuchi-{PhieuThuPrintService.MaAnToan(chiTiet.MaGiaoDich)}-{Guid.NewGuid():N}.pdf");

        try
        {
            var trinhDuyet = PhieuThuPrintService.TimTrinhDuyetCoSan();
            if (string.IsNullOrWhiteSpace(trinhDuyet))
                return (false, null, "Không tìm thấy Chrome/Edge để xuất PDF.");

            var thuMucProfile = Path.Combine(Path.GetTempPath(), "ShopHoa", "edge-pdf", Guid.NewGuid().ToString("N"));
            var thanhCong = await PhieuThuPrintService.ChayLenhInAsync(
                trinhDuyet, "--headless=new", new Uri(duongDanHtml).AbsoluteUri, filePdfTam, thuMucProfile);
            if (!thanhCong)
                thanhCong = await PhieuThuPrintService.ChayLenhInAsync(
                    trinhDuyet, "--headless", new Uri(duongDanHtml).AbsoluteUri, filePdfTam, thuMucProfile);

            if (!thanhCong || !PhieuThuPrintService.LaFilePdf(filePdfTam))
                return (false, null, "Trình duyệt không tạo được file PDF.");

            var thuMucDich = Path.GetDirectoryName(duongDanPdf);
            if (!string.IsNullOrWhiteSpace(thuMucDich))
                Directory.CreateDirectory(thuMucDich);
            File.Move(filePdfTam, duongDanPdf, overwrite: true);
            return (true, duongDanPdf, null);
        }
        catch (Exception ex)
        {
            return (false, null, ex.Message);
        }
        finally
        {
            try { if (File.Exists(filePdfTam)) File.Delete(filePdfTam); } catch { }
        }
    }

    public static string TaoTenFilePdf(string maGiaoDich)
        => $"PhieuChi_{PhieuThuPrintService.MaAnToan(maGiaoDich)}.pdf";

    public static string TaoHtml(ChiTietThanhToanNhaCungCap chiTiet)
    {
        var tiem = chiTiet.ThongTinTiem ?? new ThongTinTiem();
        var lopKho = PhieuThuPrintService.CssPageSize(tiem.KhoGiayIn);
        var sb = new StringBuilder();

        sb.Append("<!doctype html><html lang=\"vi\"><head><meta charset=\"utf-8\">");
        sb.Append("<title>Biên nhận thanh toán công nợ nhà cung cấp</title><style>");
        sb.Append("@page{margin:7mm 6mm;}");
        sb.Append("body{font-family:'DejaVu Sans',Arial,sans-serif;color:#111;margin:0;padding:3mm 2mm;font-size:12px;}");
        sb.Append(".wrap{max-width:180mm;margin:0 auto;}");
        sb.Append(".store{text-align:center;margin-bottom:2mm;}");
        sb.Append(".logo{max-height:18mm;max-width:34mm;display:block;margin:0 auto 1mm;}");
        sb.Append(".store-name{font-size:16px;font-weight:700;text-transform:uppercase;}");
        sb.Append(".store-line{font-size:11px;color:#333;margin-top:.5mm;}");
        sb.Append(".sep{border:0;border-top:1px solid #333;margin:2mm 0;}");
        sb.Append(".title{text-align:center;font-size:16px;font-weight:700;letter-spacing:.3mm;}");
        sb.Append(".subtitle{text-align:center;font-size:11px;color:#444;margin-top:1mm;}");
        sb.Append("table.info{width:100%;border-collapse:collapse;margin-top:1mm;}");
        sb.Append("table.info td{padding:1mm 0;vertical-align:top;}");
        sb.Append("table.info td.lbl{width:38%;color:#444;}");
        sb.Append("table.info td.val{font-weight:600;word-wrap:break-word;}");
        sb.Append(".sum{margin-top:1mm;font-size:12.5px;}");
        sb.Append(".sum .row{display:flex;justify-content:space-between;gap:3mm;padding:.7mm 0;}");
        sb.Append(".sum .row .val{white-space:nowrap;font-weight:600;}");
        sb.Append(".sum .row.pay{font-size:15.5px;font-weight:700;color:#0a6b5c;");
        sb.Append("border-top:1px solid #999;margin-top:1mm;padding-top:1.4mm;}");
        sb.Append(".sum .row.debt{color:#c0392b;font-weight:700;}");
        sb.Append(".sum .row.paidoff{color:#0a6b5c;font-weight:700;}");
        sb.Append(".note{margin-top:2mm;padding:1.5mm 2mm;border:1px solid #d8d8d8;");
        sb.Append("border-radius:1.5mm;font-size:11.5px;word-wrap:break-word;}");
        sb.Append(".cancelled{margin:2mm 0;padding:2mm;border:1.5px solid #d64545;");
        sb.Append("border-radius:1.5mm;color:#a32020;font-size:11.5px;}");
        sb.Append(".sign{margin-top:6mm;width:100%;}");
        sb.Append(".sign td{width:50%;text-align:center;vertical-align:top;font-size:11.5px;padding:0 3mm;}");
        sb.Append(".sign .role{font-weight:700;}");
        sb.Append(".sign .space{height:18mm;}");
        sb.Append(".thanks{margin-top:3mm;text-align:center;font-style:italic;color:#333;font-size:12px;}");
        sb.Append(".noprint{text-align:center;margin-top:6mm;}");
        sb.Append("@media print{body{padding:0;}.wrap{padding:3mm 2mm;}.noprint{display:none;}}");
        sb.Append("</style></head><body><div class=\"wrap ").Append(lopKho).Append("\">");

        sb.Append("<div class=\"store\">");
        var logo = tiem.HienThiLogo ? PhieuThuPrintService.AnhDataUri(tiem.DuongDanLogo) : "";
        if (logo.Length > 0)
            sb.Append("<img class=\"logo\" src=\"").Append(logo).Append("\" alt=\"Logo\">");
        if (!string.IsNullOrWhiteSpace(tiem.TenTiem))
            sb.Append("<div class=\"store-name\">").Append(PhieuThuPrintService.Enc(tiem.TenTiem.Trim())).Append("</div>");
        DongThongTin(sb, tiem.DiaChiHienThi);
        DongThongTin(sb, tiem.SoDienThoaiHienThi);
        sb.Append("</div>");

        sb.Append("<hr class=\"sep\">");
        sb.Append("<div class=\"title\">BIÊN NHẬN THANH TOÁN CÔNG NỢ</div>");
        sb.Append("<div class=\"subtitle\">PHIẾU CHI / THANH TOÁN NHÀ CUNG CẤP</div>");

        if (chiTiet.DaHuy)
        {
            sb.Append("<div class=\"cancelled\">");
            sb.Append("<div><b>PHIẾU CHI ĐÃ HỦY — số tiền đã được hoàn tác công nợ.</b></div>");
            sb.Append("<div><b>Lý do:</b> ").Append(PhieuThuPrintService.Enc(chiTiet.LyDoHuy)).Append("</div>");
            sb.Append("<div><b>Người hủy:</b> ").Append(PhieuThuPrintService.Enc(chiTiet.NguoiHuy))
              .Append(" — ").Append(PhieuThuPrintService.Enc(chiTiet.ThoiGianHuyText)).Append("</div>");
            sb.Append("</div>");
        }

        sb.Append("<table class=\"info\">");
        DongInfo(sb, "Mã phiếu chi", chiTiet.MaGiaoDich);
        DongInfo(sb, "Ngày giờ thanh toán", chiTiet.ThoiGianText);
        DongInfo(sb, "Mã nhà cung cấp", chiTiet.MaNhaCungCap);
        DongInfo(sb, "Tên nhà cung cấp", chiTiet.TenNhaCungCap);
        DongInfo(sb, "Đơn vị nhận", chiTiet.DonViNhan);
        DongInfo(sb, "Số điện thoại", chiTiet.SoDienThoai);
        DongInfo(sb, "Phương thức thanh toán", chiTiet.PhuongThucHienThi);
        DongInfo(sb, "Nguồn quỹ", chiTiet.NguonQuyHienThi);
        DongInfo(sb, "Mã tham chiếu", chiTiet.MaThamChieuHienThi);
        DongInfo(sb, "Trạng thái", chiTiet.TrangThaiHienThi);
        DongInfo(sb, "Người thực hiện", chiTiet.NguoiThucHien);
        sb.Append("</table>");

        sb.Append("<hr class=\"sep\"><div class=\"sum\">");
        DongTien(sb, "Công nợ trước thanh toán", chiTiet.CongNoTruoc);
        sb.Append("<div class=\"row pay\"><span>SỐ TIỀN THANH TOÁN ĐỢT NÀY</span>")
          .Append("<span class=\"val\">").Append(Tien(chiTiet.SoTien)).Append("</span></div>");
        DongTien(sb, "Công nợ được thanh toán", chiTiet.TienCanTru);
        DongTien(sb, "Công nợ còn lại", chiTiet.CongNoSau, chiTiet.DaTraHet ? "paidoff" : "debt");
        if (chiTiet.TienDu > 0m)
            DongTien(sb, "Tiền thanh toán dư", chiTiet.TienDu);
        if (chiTiet.SoDuTraTruocSau > 0m)
            DongTien(sb, "Số dư trả trước", chiTiet.SoDuTraTruocSau);
        sb.Append("</div>");

        if (!string.IsNullOrWhiteSpace(chiTiet.GiaoDich.GhiChu))
            sb.Append("<div class=\"note\"><b>Nội dung thanh toán:</b> ")
              .Append(PhieuThuPrintService.Enc(chiTiet.GiaoDich.GhiChu.Trim())).Append("</div>");

        sb.Append("<table class=\"sign\"><tr><td><div class=\"role\">Người lập phiếu</div>")
          .Append("<div class=\"space\"></div><div>").Append(PhieuThuPrintService.Enc(chiTiet.NguoiThucHien)).Append("</div></td>")
          .Append("<td><div class=\"role\">Người nhận tiền</div><div class=\"space\"></div><div>")
          .Append(PhieuThuPrintService.Enc(chiTiet.TenNhaCungCap)).Append("</div></td></tr></table>");

        var loiCamOn = tiem.LoiCamOnHienThi;
        if (!string.IsNullOrWhiteSpace(loiCamOn))
            sb.Append("<div class=\"thanks\">").Append(PhieuThuPrintService.Enc(loiCamOn)).Append("</div>");

        sb.Append("<div class=\"noprint\"><button onclick=\"window.print()\">In biên nhận</button></div>");
        sb.Append("</div></body></html>");
        return sb.ToString();
    }

    private static void DongThongTin(StringBuilder sb, string? noiDung)
    {
        if (!string.IsNullOrWhiteSpace(noiDung))
            sb.Append("<div class=\"store-line\">").Append(PhieuThuPrintService.Enc(noiDung.Trim())).Append("</div>");
    }

    private static void DongInfo(StringBuilder sb, string nhan, string? giaTri)
    {
        if (string.IsNullOrWhiteSpace(giaTri))
            return;
        sb.Append("<tr><td class=\"lbl\">").Append(PhieuThuPrintService.Enc(nhan))
          .Append("</td><td class=\"val\">").Append(PhieuThuPrintService.Enc(giaTri.Trim())).Append("</td></tr>");
    }

    private static void DongTien(StringBuilder sb, string nhan, decimal soTien, string lop = "")
    {
        sb.Append("<div class=\"row ").Append(lop).Append("\"><span>").Append(PhieuThuPrintService.Enc(nhan))
          .Append("</span><span class=\"val\">").Append(Tien(soTien)).Append("</span></div>");
    }

    private static string Tien(decimal soTien)
        => PhieuThuPrintService.Enc(soTien.ToString("N0", Vi) + " đ");
}
