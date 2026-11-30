using System;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using ShopHoa.Models;
using ShopHoa.ViewModels;

namespace ShopHoa.Tests;

/// <summary>Kiểm thử issue #130: tab Công nợ của chi tiết nhà cung cấp không lặp thống kê.</summary>
internal static class Issue130Verifier
{
    public static int Run()
    {
        Console.WriteLine("\n==========================================================================================");
        Console.WriteLine("  KIỂM THỬ ISSUE #130: BỎ THỐNG KÊ CÔNG NỢ TRÙNG TRONG CHI TIẾT NCC");
        Console.WriteLine("==========================================================================================");

        try
        {
            KiemTraCauTrucXaml();
            KiemTraSoDuTraTruoc();
            KiemTraGiaoDienLoad();
            Console.WriteLine("\n>>> KIỂM THỬ ISSUE #130 ĐÃ ĐẠT 100% THÀNH CÔNG! <<<");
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

    private static void KiemTraCauTrucXaml()
    {
        Console.Write("[130-1/3] Nhóm thống kê trên giữ nguyên, 3 chỉ số lặp đã biến mất... ");
        var goc = Directory.GetCurrentDirectory();
        var xaml = File.ReadAllText(Path.Combine(goc, "Views", "MainWindow.axaml"));

        var batDauNcc = xaml.IndexOf("TabItem Header=\"Nhà cung cấp\"", StringComparison.Ordinal);
        var dauBieuTuongTab = xaml.IndexOf("<!-- TAB 3: CÔNG NỢ -->", batDauNcc, StringComparison.Ordinal);
        var batDauTabCongNo = xaml.IndexOf("<!-- TAB 3: CÔNG NỢ -->", dauBieuTuongTab + 1, StringComparison.Ordinal);
        var ketThucTab = xaml.IndexOf("<!-- PHÂN TRANG -->", batDauTabCongNo, StringComparison.Ordinal);
        KiemTra(batDauNcc > 0 && batDauTabCongNo > batDauNcc && ketThucTab > batDauTabCongNo,
            "Không xác định được vùng chi tiết/tab công nợ của nhà cung cấp.");

        var thongKeTren = xaml[batDauNcc..batDauTabCongNo];
        foreach (var nhan in new[]
                 {
                     "Tổng tiền đã mua", "Đã thanh toán", "Công nợ hiện tại", "Số phiếu nhập",
                     "Detail.TongMuaText", "Detail.TongDaThanhToanText",
                     "Detail.TongCongNoText", "Detail.SoPhieuNhapText"
                 })
        {
            KiemTra(thongKeTren.Contains(nhan), $"Nhóm thống kê phía trên thiếu '{nhan}'.");
        }

        var tabCongNo = xaml[batDauTabCongNo..ketThucTab];
        foreach (var nhanLap in new[]
                 {
                     "<TextBlock Text=\"Tổng tiền đã mua\"",
                     "<TextBlock Text=\"Đã thanh toán\"",
                     "<TextBlock Text=\"Còn nợ\""
                 })
        {
            KiemTra(!tabCongNo.Contains(nhanLap), $"Tab Công nợ vẫn còn chỉ số lặp: {nhanLap}");
        }

        KiemTra(tabCongNo.Contains("<TextBlock Text=\"Số dư trả trước\"")
                && tabCongNo.Contains("{Binding Detail.SoDuTraTruocText}"),
            "Phải giữ lại Số dư trả trước trong tab Công nợ.");
        KiemTra(tabCongNo.Contains("{Binding Detail.NguonCongNoText}")
                && tabCongNo.Contains("{Binding Detail.SoLanGhiCongNoText")
                && tabCongNo.Contains("{Binding Detail.LanGhiCongNoText"),
            "Tab Công nợ phải còn nguồn số liệu và lịch sử ghi nợ.");
        KiemTra(tabCongNo.Contains("{Binding Detail.SnapshotCongNos}")
                && tabCongNo.Contains("{Binding Detail.HasSnapshotCongNo}")
                && tabCongNo.Contains("ThanhToanCongNoNhaCungCapCommand")
                && tabCongNo.Contains("XemLichSuThanhToanNhaCungCapCommand")
                && tabCongNo.Contains("XemChiTietSnapshotNhaCungCapCommand"),
            "Bảng lịch sử #142 và các nút thanh toan/xem chi tiết phải giữ nguyên.");
        KiemTra(!tabCongNo.Contains("ColumnDefinitions=\"*,*,*,*\"")
                && !tabCongNo.Contains("ColumnDefinitions=\"*\""),
            "Không được giữ lại grid 4 cột/column đơn đã dư sau khi bỏ nhóm thống kê.");
        Console.WriteLine("PASSED");
    }

    private static void KiemTraSoDuTraTruoc()
    {
        Console.Write("[130-2/3] Số dư trả trước theo dữ liệu nhà cung cấp... ");
        var detail = new NhaCungCapDetailViewModel();
        KiemTra(detail.SoDuTraTruocText == "Chưa có", "Chưa có dữ liệu thì hiển thị 'Chưa có'.");

        detail.ThongKe = new ThongKeTaiChinhNhaCungCap
        {
            SoPhieuNhap = 2,
            SoDuTraTruoc = 1_250_000m
        };
        KiemTra(detail.HasCongNoData && detail.SoDuTraTruocText == "1.250.000 đ",
            $"Số dư trả trước sai: {detail.SoDuTraTruocText}.");

        detail.ThongKe = new ThongKeTaiChinhNhaCungCap { SoPhieuNhap = 2, SoDuTraTruoc = 0m };
        KiemTra(detail.SoDuTraTruocText == "0 đ",
            $"NCC không có số dư trả trước vẫn phải hiển thị 0 đ, thực tế '{detail.SoDuTraTruocText}'.");
        Console.WriteLine("PASSED");
    }

    private static void KiemTraGiaoDienLoad()
    {
        Console.Write("[130-3/3] Load giao diện chính sau khi sửa XAML... ");
        if (Application.Current is null)
        {
            AppBuilder.Configure<App>()
                .UseHeadless(new AvaloniaHeadlessPlatformOptions())
                .SetupWithoutStarting();
        }

        var window = new ShopHoa.Views.MainWindow();
        window.Show();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        var vm = (MainWindowViewModel)window.DataContext!;
        foreach (var lenh in new[]
                 {
                     "ThanhToanCongNoNhaCungCapCommand",
                     "XemLichSuThanhToanNhaCungCapCommand",
                     "XemChiTietSnapshotNhaCungCapCommand"
                 })
        {
            KiemTra(vm.GetType().GetProperty(lenh)?.GetValue(vm) is not null, $"Thiếu lệnh {lenh}.");
        }
        Console.WriteLine("PASSED");
    }
}
