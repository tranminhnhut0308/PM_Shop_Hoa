using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using ClosedXML.Excel;
using ShopHoa.Models;
using ShopHoa.Services;
using ShopHoa.Views;

namespace ShopHoa.Tests;

/// <summary>Kiểm thử issue #131: biên nhận KH/NCC có đủ chức năng tương đương.</summary>
internal static class Issue131Verifier
{
    public static int Run()
    {
        Console.WriteLine("\n==========================================================================================");
        Console.WriteLine("  KIỂM THỬ ISSUE #131: IN / SAO CHÉP / EXCEL BIÊN NHẬN CÔNG NỢ");
        Console.WriteLine("==========================================================================================");

        EnsureApp();
        try
        {
            KiemTraExcelNhaCungCap();
            KiemTraKhongCoDanhSachPhanBo();
            KiemTraCongNoTrongBienNhan();
            KiemTraNutExcelTrenGiaoDien();
            Console.WriteLine("\n>>> KIỂM THỬ ISSUE #131 ĐÃ ĐẠT 100% THÀNH CÔNG! <<<");
            return 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[THẤT BẠI] {ex.GetType().Name}: {ex.Message}");
            return 1;
        }
    }

    private static void KiemTra(bool dieuKien, string thongDiep)
    {
        if (!dieuKien)
            throw new InvalidOperationException(thongDiep);
    }

    private static void EnsureApp()
    {
        if (Application.Current is not null)
            return;
        AppBuilder.Configure<App>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions())
            .SetupWithoutStarting();
    }

    private static ChiTietThanhToanNhaCungCap TaoChiTietNcc() => ChiTietThanhToanNhaCungCap.Tao(
        new ThanhToanCongNoNhaCungCap
        {
            MaGiaoDich = "PC0077",
            MaNhaCungCap = "NCC09",
            TenNhaCungCap = "Hoa Đà Lạt",
            CongNoTruoc = 5_000_000m,
            SoTien = 6_000_000m,
            CongNoSau = 0m,
            GhiChu = "Thanh toán đợt 7"
        });

    private static ChiTietThanhToanKhachHang TaoChiTietKh() => ChiTietThanhToanKhachHang.Tao(
        new ThanhToanCongNoKhachHang
        {
            MaGiaoDich = "PT0077",
            CongNoTruoc = 5_000_000m,
            SoTien = 6_000_000m,
            CongNoSau = 0m
        },
        "KH01",
        "Khách A",
        Array.Empty<PhanBoThanhToanKhachHang>());

    private static void KiemTraExcelNhaCungCap()
    {
        Console.Write("[131-1/4] Excel biên nhận NCC tương đương phiếu thu... ");
        var chiTiet = TaoChiTietNcc();
        using var wb = PhieuChiExcel.TaoWorkbook(chiTiet, "VỰA HOA NHÀ HUY", "Nhân viên A");
        var sheet = wb.Worksheet("Phiếu chi");
        KiemTra(sheet is not null, "Phải có sheet 'Phiếu chi'.");

        var dongTieuDe = Enumerable.Range(1, 20)
            .FirstOrDefault(d => sheet!.Cell(d, 1).GetString() == "Mã phiếu chi");
        KiemTra(dongTieuDe > 0, "Phải có hàng tiêu đề của biên nhận.");

        var tieuDe = PhieuChiExcel.TieuDeCot();
        for (var cot = 0; cot < tieuDe.Length; cot++)
            KiemTra(sheet!.Cell(dongTieuDe, cot + 1).GetString() == tieuDe[cot],
                $"Thiếu cột '{tieuDe[cot]}' trong file Excel.");

        var dong = dongTieuDe + 1;
        KiemTra(sheet!.Cell(dong, 1).GetString() == "PC0077", "Mã phiếu chi sai.");
        KiemTra(sheet.Cell(dong, 4).GetString() == "Hoa Đà Lạt", "Tên NCC sai.");
        KiemTra(sheet.Cell(dong, 7).GetValue<decimal>() == 5_000_000m, "Công nợ trước sai.");
        KiemTra(sheet.Cell(dong, 8).GetValue<decimal>() == 6_000_000m, "Số tiền thanh toán sai.");
        KiemTra(sheet.Cell(dong, 11).GetValue<decimal>() == 1_000_000m, "Tiền thanh toán dư sai.");
        KiemTra(sheet.Cell(dong, 14).GetString() == "Thanh toán đợt 7", "Ghi chú sai.");
        Console.WriteLine("PASSED");
    }

    private static void KiemTraKhongCoDanhSachPhanBo()
    {
        Console.Write("[131-2/4] In/sao chép/Excel không liệt kê hóa đơn phân bổ... ");
        var ncc = TaoChiTietNcc();
        var htmlChi = PhieuChiPrintService.TaoHtml(ncc);
        var htmlThu = PhieuThuPrintService.TaoHtml(TaoChiTietKh());
        var copyNcc = ncc.TaoNoiDungSaoChep();
        var copyKh = TaoChiTietKh().TaoNoiDungSaoChep();

        foreach (var noiDung in new[] { htmlChi, htmlThu, copyNcc, copyKh })
        {
            KiemTra(!noiDung.Contains("Phân bổ", StringComparison.OrdinalIgnoreCase),
                "Không được liệt kê danh sách phân bổ.");
            KiemTra(!noiDung.Contains("table class=\"items\"", StringComparison.OrdinalIgnoreCase),
                "Không được in bảng hóa đơn thanh toán.");
        }
        Console.WriteLine("PASSED");
    }

    private static void KiemTraCongNoTrongBienNhan()
    {
        Console.Write("[131-3/4] Biên nhận có công nợ trước/sau, tiền dư và số dư trả trước... ");
        var ncc = TaoChiTietNcc();
        var copy = ncc.TaoNoiDungSaoChep();
        var html = PhieuChiPrintService.TaoHtml(ncc);

        foreach (var noiDung in new[] { copy, html })
        {
            KiemTra(noiDung.Contains("Công nợ trước", StringComparison.Ordinal), "Thiếu công nợ trước.");
            KiemTra(noiDung.Contains("Công nợ còn lại", StringComparison.Ordinal), "Thiếu công nợ sau.");
            KiemTra(noiDung.Contains("1.000.000", StringComparison.Ordinal), "Thiếu tiền thanh toán dư.");
        }
        Console.WriteLine("PASSED");
    }

    private static void KiemTraNutExcelTrenGiaoDien()
    {
        Console.Write("[131-4/4] Cửa sổ chi tiết NCC có nút Excel như bên KH... ");
        var db = new DatabaseService();
        var khWindow = new ChiTietThanhToanKhachHangWindow(db, new ChiTietThanhToanKhachHang());
        var nccWindow = new ChiTietThanhToanNhaCungCapWindow(db, new ChiTietThanhToanNhaCungCap());
        KiemTra(khWindow.FindControl<Button>("BtnExcel") is not null, "Cửa sổ KH phải có nút Excel.");
        KiemTra(nccWindow.FindControl<Button>("BtnExcel") is not null, "Cửa sổ NCC phải có nút Excel.");
        var method = typeof(ChiTietThanhToanNhaCungCapWindow)
            .GetMethod("OnExcelClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        KiemTra(method is not null, "Cửa sổ NCC phải có handler OnExcelClick.");
        Console.WriteLine("PASSED");
    }
}
