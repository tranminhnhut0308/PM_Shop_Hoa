using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using ShopHoa.Controls;
using ShopHoa.Models;
using ShopHoa.ViewModels;
using ShopHoa.Views;

namespace ShopHoa.Tests;

internal static class ExportDialogLayoutVerifier
{
    private const string Huy = "Hủy";
    private const string XacNhan = "Xác nhận xuất file";

    public static bool Run()
    {
        if (Application.Current is null)
        {
            AppBuilder.Configure<App>()
                .UseHeadless(new AvaloniaHeadlessPlatformOptions())
                .SetupWithoutStarting();
        }

        var doiTuongVm = new XuatBaoCaoDoiTuongViewModel();
        doiTuongVm.KhoiTao(LoaiXuatDoiTuong.CongNoKhachHang, "Khách hàng kiểm thử");
        if (!doiTuongVm.IsDayDu || doiTuongVm.HienThiTuyChonNoiDung)
            return Fail("Cửa sổ xuất không được mặc định ở chế độ đầy đủ.");
        if (!KiemTra(new XuatBaoCaoDoiTuongWindow { DataContext = doiTuongVm }, "Đối tượng", 0,
                soRadio: 1))
            return false;

        var excelVm = new XuatExcelDialogViewModel();
        excelVm.KhoiTao("Xuất file", "Hóa đơn", null, null, "none");
        return KiemTra(new XuatExcelDialogWindow { DataContext = excelVm }, "Excel", 0);
    }

    private static bool KiemTra(
        Window window,
        string ten,
        int soCheckBox,
        int soRadio = 0,
        bool yeuCauKhongHienThiNoiDung = false)
    {
        window.Show();
        ChayJobs();
        if (!KiemTraTaiChieuCao(window, ten, $"mặc định {window.Bounds.Height:F0}px", soCheckBox))
        {
            window.Close();
            return false;
        }

        window.Height = 480;
        window.MinHeight = 480;
        window.MaxHeight = 480;
        ChayJobs();
        var nho = KiemTraTaiChieuCao(window, ten, "màn hình thấp 480px", soCheckBox,
            yeuCauKhongHienThiNoiDung);
        window.Close();
        return nho;
    }

    private static bool KiemTraTaiChieuCao(
        Window window,
        string ten,
        string muc,
        int soCheckBox,
        bool yeuCauKhongHienThiNoiDung = false)
    {
        var nutHuy = Mot(window, Huy);
        var nutXacNhan = Mot(window, XacNhan);
        if (nutHuy is null || nutXacNhan is null)
            return Fail($"{ten} @{muc}: thiếu nút Hủy / Xác nhận xuất file.");

        foreach (var nut in new[] { nutHuy, nutXacNhan })
        {
            if (!nut.IsEffectivelyVisible || nut.Command is null)
                return Fail($"{ten} @{muc}: nút '{nut.Content}' bị ẩn hoặc chưa gắn lệnh.");
            if (nut.FindAncestorOfType<ScrollViewer>() is not null)
                return Fail($"{ten} @{muc}: nút '{nut.Content}' nằm trong vùng cuộn.");

            var p = nut.TranslatePoint(new Avalonia.Point(0, 0), window);
            if (p is null || p.Value.Y < 0 || p.Value.Y + nut.Bounds.Height > window.Bounds.Height + 0.5)
                return Fail($"{ten} @{muc}: nút '{nut.Content}' nằm ngoài cửa sổ (y={p?.Y:F0}).");
        }

        var scroll = window.GetVisualDescendants().OfType<ScrollViewer>()
            .FirstOrDefault(s => s.Extent.Height > 100);
        if (scroll is null)
            return Fail($"{ten} @{muc}: không tìm thấy vùng nội dung cuộn.");
        if (scroll.Extent.Height <= scroll.Viewport.Height + 0.5)
            return Fail($"{ten} @{muc}: nội dung không cuộn được.");

        var dateBoxes = window.GetVisualDescendants().OfType<DateEntryBox>().Count();
        var radios = window.GetVisualDescendants().OfType<RadioButton>().Count();
        var checks = window.GetVisualDescendants().OfType<CheckBox>().Count();
        if (yeuCauKhongHienThiNoiDung
            && (window.GetVisualDescendants().OfType<RadioButton>().Any(x => x.IsEffectivelyVisible)
                || window.GetVisualDescendants().OfType<CheckBox>().Any(x => x.IsEffectivelyVisible)))
            return Fail($"{ten} @{muc}: vẫn hiển thị lựa chọn nội dung xuất công nợ.");
        var expectedRadio = ten.Contains("D?i tu?ng", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        if (dateBoxes < 2 || radios != expectedRadio || checks < soCheckBox)
            return Fail($"{ten} @{muc}: m?t n?i dung c?u h�nh (date={dateBoxes}, radio={radios}, check={checks}).");

        Console.WriteLine($"[Xuất file/{ten}] @{muc}: nút cố định dưới cùng, nội dung cuộn ({scroll.Viewport.Height:F0}/{scroll.Extent.Height:F0}px).");
        return true;
    }

    private static Button? Mot(Window window, string noiDung)
    {
        var tim = window.GetVisualDescendants().OfType<Button>()
            .Where(b => (b.Content as string) == noiDung).ToList();
        return tim.Count == 1 ? tim[0] : null;
    }

    private static void ChayJobs(int ms = 200)
    {
        for (var i = 0; i < Math.Max(1, ms / 40); i++)
        {
            System.Threading.Thread.Sleep(40);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        }
    }

    private static bool Fail(string message)
    {
        Console.WriteLine("[THẤT BẠI] " + message);
        return false;
    }
}
