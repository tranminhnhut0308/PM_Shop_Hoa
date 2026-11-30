using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using ShopHoa.Models;
using ShopHoa.Services;
using ShopHoa.Views;

namespace ShopHoa.Tests;

/// <summary>
/// Issue #131: kiểm tra nội dung biên nhận khách hàng / nhà cung cấp có đủ
/// số liệu công nợ và không chứa danh sách chứng từ phân bổ.
/// </summary>
internal static class ReceiptVerifier
{
    public static bool Run()
    {
        if (Application.Current is null)
            AppBuilder.Configure<App>()
                .UseHeadless(new AvaloniaHeadlessPlatformOptions())
                .SetupWithoutStarting();

        if (!VerifyCustomerOverpayment()
            || !VerifyCustomerPartial()
            || !VerifyCustomerNoDebtPrepaid()
            || !VerifyCustomerPrintAndCopy()
            || !VerifySupplierOverpayment()
            || !VerifySupplierPrintAndCopy()
            || !VerifyWindows())
        {
            return false;
        }

        Console.WriteLine("Issue #131: biên nhận KH/NCC đủ công nợ trước-sau, tiền dư, trả trước; không có danh sách phân bổ.");
        return true;
    }

    private static bool VerifyCustomerOverpayment()
    {
        var record = new ThanhToanCongNoKhachHang
        {
            MaGiaoDich = "PT0055",
            MaKhachHang = "KH001",
            ThoiGian = new DateTime(2026, 11, 16, 21, 38, 0),
            CongNoTruoc = 5_122_000m,
            SoTien = 6_000_000m,
            CongNoSau = 0m,
            PhuongThuc = "TIEN_MAT",
            NguoiThucHien = "Quản trị viên",
            GhiChu = "Thanh toán công nợ"
        };
        var chiTiet = ChiTietThanhToanKhachHang.Tao(
            record, "KH001", "A Hùng", [], null,
            new SnapshotCongNo { CongNoTruoc = 5_122_000m, CongNoSau = 0m, SoDuTraTruocSau = 878_000m });

        var ok = chiTiet.TienCanTru == 5_122_000m
            && chiTiet.TienDu == 878_000m
            && chiTiet.SoDuTraTruocSau == 878_000m;
        if (!ok)
            return KiemTra(false, "KH thanh toán dư: số tiền cấn trừ / tiền dư / trả trước sai.");

        var text = chiTiet.TaoNoiDungSaoChep();
        return KiemTra(text.Contains("Công nợ trước thanh toán: 5.122.000 đ")
                && text.Contains("Số tiền thanh toán đợt này: 6.000.000 đ")
                && text.Contains("Công nợ được thanh toán: 5.122.000 đ")
                && text.Contains("Công nợ còn lại: 0 đ")
                && text.Contains("Tiền thanh toán dư: 878.000 đ")
                && text.Contains("Số dư trả trước: 878.000 đ")
                && text.Contains("Nội dung: Thanh toán công nợ")
                && !text.Contains("Chứng từ liên quan", StringComparison.Ordinal),
            "Nội dung sao chép biên nhận khách hàng sai định dạng/còn danh sách chứng từ.");
    }

    private static bool VerifyCustomerPartial()
    {
        var record = new ThanhToanCongNoKhachHang
        {
            MaGiaoDich = "PT0056", CongNoTruoc = 5_000_000m,
            SoTien = 2_000_000m, CongNoSau = 3_000_000m
        };
        var chiTiet = ChiTietThanhToanKhachHang.Tao(record, "KH002", "B Lan", [], null);
        var text = chiTiet.TaoNoiDungSaoChep();
        return KiemTra(chiTiet.TienCanTru == 2_000_000m
                && chiTiet.TienDu == 0m
                && text.Contains("Công nợ còn lại: 3.000.000 đ")
                && !text.Contains("Tiền thanh toán dư", StringComparison.Ordinal)
                && !text.Contains("Số dư trả trước", StringComparison.Ordinal),
            "KH thanh toán một phần phải hiển thị công nợ còn lại, bỏ dòng tiền dư = 0.");
    }

    private static bool VerifyCustomerNoDebtPrepaid()
    {
        var record = new ThanhToanCongNoKhachHang
        {
            MaGiaoDich = "PT0057", CongNoTruoc = 0m,
            SoTien = 1_500_000m, CongNoSau = 0m
        };
        var chiTiet = ChiTietThanhToanKhachHang.Tao(
            record, "KH003", "C Minh", [], null,
            new SnapshotCongNo { CongNoTruoc = 0m, CongNoSau = 0m, SoDuTraTruocSau = 1_500_000m });
        var text = chiTiet.TaoNoiDungSaoChep();
        return KiemTra(chiTiet.TienCanTru == 0m && chiTiet.TienDu == 1_500_000m
                && text.Contains("Số dư trả trước: 1.500.000 đ"),
            "KH thanh toán khi không có nợ phải ghi toàn bộ vào trả trước.");
    }

    private static bool VerifyCustomerPrintAndCopy()
    {
        var record = new ThanhToanCongNoKhachHang
        {
            MaGiaoDich = "PT0055", CongNoTruoc = 5_122_000m,
            SoTien = 6_000_000m, CongNoSau = 0m, GhiChu = "Thanh toán công nợ"
        };
        var allocations = new[] { new PhanBoThanhToanKhachHang { MaHoaDon = "HD261116-001", SoTien = 5_122_000m } };
        var chiTiet = ChiTietThanhToanKhachHang.Tao(
            record, "KH001", "A Hùng", allocations, "HD261116-001",
            new SnapshotCongNo { CongNoTruoc = 5_122_000m, CongNoSau = 0m, SoDuTraTruocSau = 878_000m });

        var html = PhieuThuPrintService.TaoHtml(chiTiet);
        var text = chiTiet.TaoNoiDungSaoChep();
        return KiemTra(!html.Contains("table class=\"items\"", StringComparison.Ordinal)
                && !html.Contains("Chứng từ liên quan", StringComparison.Ordinal)
                && !html.Contains("HD261116-001", StringComparison.Ordinal)
                && html.Contains("Tiền thanh toán dư", StringComparison.Ordinal)
                && !text.Contains("HD261116-001", StringComparison.Ordinal)
                && !text.Contains("\n\n", StringComparison.Ordinal),
            "In/PDF/sao chép biên nhận khách hàng không được chứa mã hóa đơn phân bổ.");
    }

    private static bool VerifySupplierOverpayment()
    {
        var record = new ThanhToanCongNoNhaCungCap
        {
            MaGiaoDich = "PC0055", MaNhaCungCap = "NCC01",
            TenNhaCungCap = "Hoa Đà Lạt", DonViNhan = "Hoa Đà Lạt",
            CongNoTruoc = 5_122_000m, SoTien = 6_000_000m, CongNoSau = 0m,
            PhuongThuc = "TIEN_MAT", NguoiThucHien = "Quản trị viên",
            GhiChu = "Thanh toán công nợ NCC"
        };
        var chiTiet = ChiTietThanhToanNhaCungCap.Tao(
            record, new SnapshotCongNo { CongNoTruoc = 5_122_000m, CongNoSau = 0m, SoDuTraTruocSau = 878_000m });
        var text = chiTiet.TaoNoiDungSaoChep();

        return KiemTra(chiTiet.TienCanTru == 5_122_000m
                && chiTiet.TienDu == 878_000m
                && chiTiet.SoDuTraTruocSau == 878_000m
                && text.Contains("BIÊN NHẬN THANH TOÁN CÔNG NỢ NHÀ CUNG CẤP")
                && text.Contains("Mã phiếu chi: PC0055")
                && text.Contains("Tiền thanh toán dư: 878.000 đ")
                && text.Contains("Số dư trả trước: 878.000 đ")
                && !text.Contains("Phân bổ", StringComparison.Ordinal),
            "Biên nhận nhà cung cấp sai nội dung tiền dư/trả trước hoặc còn danh sách phân bổ.");
    }

    private static bool VerifySupplierPrintAndCopy()
    {
        var record = new ThanhToanCongNoNhaCungCap
        {
            MaGiaoDich = "PC0055", MaNhaCungCap = "NCC01", TenNhaCungCap = "Hoa Đà Lạt",
            CongNoTruoc = 5_122_000m, SoTien = 6_000_000m, CongNoSau = 0m
        };
        var chiTiet = ChiTietThanhToanNhaCungCap.Tao(record);
        var html = PhieuChiPrintService.TaoHtml(chiTiet);
        var text = chiTiet.TaoNoiDungSaoChep();

        return KiemTra(html.Contains("PHIẾU CHI", StringComparison.Ordinal)
                && !html.Contains("PHIẾU THU", StringComparison.Ordinal)
                && !html.Contains("table class=\"items\"", StringComparison.Ordinal)
                && !html.Contains("Phân bổ", StringComparison.Ordinal)
                && !text.Contains("Phân bổ", StringComparison.Ordinal),
            "PDF/in biên nhận NCC phải dùng ngữ cảnh phiếu chi và không có danh sách phân bổ.");
    }

    private static bool VerifyWindows()
    {
        try
        {
            var db = new DatabaseService();
            _ = new ChiTietThanhToanKhachHangWindow(db, new ChiTietThanhToanKhachHang());
            _ = new ChiTietThanhToanNhaCungCapWindow(db, new ChiTietThanhToanNhaCungCap());
            return true;
        }
        catch (Exception ex)
        {
            return KiemTra(false, "Không khởi tạo được cửa sổ chi tiết thanh toán: " + ex.Message);
        }
    }

    private static bool KiemTra(bool dieuKien, string thongBao)
    {
        if (!dieuKien)
            Console.WriteLine(thongBao);
        return dieuKien;
    }
}
