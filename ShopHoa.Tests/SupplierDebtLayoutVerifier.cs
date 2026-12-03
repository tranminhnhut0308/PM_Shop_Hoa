using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using ShopHoa.Models;
using ShopHoa.Services;
using ShopHoa.ViewModels;
using ShopHoa.Views;

namespace ShopHoa.Tests;

internal static class SupplierDebtLayoutVerifier
{
    private const string ThanhToan = "Thanh toán công nợ";
    private const string LichSu = "Lịch sử thanh toán";
    private const string XuatFile = "⇩ Xuất file công nợ";
    private const string TabThongTin = "Thông tin";
    private const string TabLichSuNhap = "Lịch sử nhập hàng";
    private const string TabCongNo = "Công nợ";

    public static bool Run()
    {
        if (Application.Current is null)
        {
            AppBuilder.Configure<App>()
                .UseHeadless(new AvaloniaHeadlessPlatformOptions())
                .SetupWithoutStarting();
        }

        var nguoiDungCu = Session.CurrentUser;
        Session.SetCurrentUser(new NguoiDung
        {
            Id = 1,
            TenDangNhap = "kiem-thu-giao-dien",
            HoTen = "Kiểm thử giao diện",
            MaVaiTro = Quyen.QuanTri
        });

        try
        {
            return KiemTraKichThuoc(1500, 900)
                   && KiemTraKichThuoc(900, 600)
                   && KiemTraKichThuoc(820, 600);
        }
        finally
        {
            if (nguoiDungCu is not null)
                Session.SetCurrentUser(nguoiDungCu);
        }
    }

    private static bool KiemTraKichThuoc(double width, double height)
    {
        var window = new MainWindow { Width = width, Height = height };
        window.Show();
        ChayJobs();

        var vm = (MainWindowViewModel)window.DataContext!;
        vm.SelectedMenu = "Nhà cung cấp";
        ChayJobs(400);
        for (var i = 0; i < 50 && vm.IsLoadingSuppliers; i++)
            ChayJobs(100);

        var detail = new NhaCungCapDetailViewModel
        {
            Supplier = new NhaCungCap
            {
                Id = 1,
                MaNhaCungCap = "NCC001",
                TenNhaCungCap = "Nhà cung cấp kiểm thử giao diện",
                SoDienThoai = "0900000000",
                TrangThai = true
            },
            ThongKe = new ThongKeTaiChinhNhaCungCap
            {
                SoPhieuNhap = 1,
                SoDuTraTruoc = 0m
            },
            SelectedTab = "congno"
        };

        var row = new NhaCungCapRowViewModel(detail.Supplier!)
        {
            Detail = detail,
            IsExpanded = true
        };

        vm.SupplierRows.Clear();
        vm.SupplierRows.Add(row);
        vm.SupplierTotalCount = 1;
        vm.ExpandedSupplierRow = row;
        ChayJobs();

        var buttons = window.GetVisualDescendants().OfType<Button>().ToList();
        var nutThanhToan = Mot(buttons, ThanhToan);
        var nutLichSu = Mot(buttons, LichSu);
        var nutXuatFile = Mot(buttons, XuatFile);
        if (nutThanhToan is null || nutLichSu is null || nutXuatFile is null)
            return Fail($"@{width:F0}: thiếu nút ({ThanhToan}/{LichSu}/{XuatFile}).");

        var baNut = new[] { nutThanhToan, nutLichSu, nutXuatFile };
        foreach (var nut in baNut)
        {
            if (!nut.IsVisible || !nut.IsEffectivelyVisible)
                return Fail($"@{width:F0}: nút '{nut.Content}' bị ẩn.");
            if (nut.Command is null)
                return Fail($"@{width:F0}: nút '{nut.Content}' chưa gắn lệnh.");
            if (!ReferenceEquals(nut.CommandParameter, row))
                return Fail($"@{width:F0}: nút '{nut.Content}' truyền sai nhà cung cấp.");
        }

        var nhom = nutThanhToan.Parent as StackPanel;
        if (nhom is null)
            return Fail($"@{width:F0}: ba nút không nằm trong nhóm ngang.");

        var tabThongTin = MotTab(buttons, TabThongTin);
        var tabLichSuNhap = MotTab(buttons, TabLichSuNhap);
        var tabCongNo = MotTab(buttons, TabCongNo);
        if (tabThongTin is null || tabLichSuNhap is null || tabCongNo is null)
            return Fail($"@{width:F0}: thiếu nhóm tab ({TabThongTin}/{TabLichSuNhap}/{TabCongNo}).");

        var gridNgang = tabThongTin.FindAncestorOfType<Grid>();
        var gridNut = nutThanhToan.FindAncestorOfType<ScrollViewer>()?.Parent as Grid;
        if (gridNgang is null || gridNut is null || !ReferenceEquals(gridNgang, gridNut))
            return Fail($"@{width:F0}: nhóm tab và 3 nút không chung một hàng ngang.");

        var tamTab = tabThongTin.TranslatePoint(
            new Point(tabThongTin.Bounds.Width / 2, tabThongTin.Bounds.Height / 2), window);
        var tamNut = nutThanhToan.TranslatePoint(
            new Point(nutThanhToan.Bounds.Width / 2, nutThanhToan.Bounds.Height / 2), window);
        if (tamTab is null || tamNut is null || Math.Abs(tamTab.Value.Y - tamNut.Value.Y) > 2)
            return Fail($"@{width:F0}: nhóm tab và 3 nút chưa căn giữa theo chiều dọc.");

        var phaiTab = tabCongNo.TranslatePoint(new Point(tabCongNo.Bounds.Width, 0), window);
        var traiNut = nutThanhToan.TranslatePoint(new Point(0, 0), window);
        if (phaiTab is null || traiNut is null || traiNut.Value.X <= phaiTab.Value.X)
            return Fail($"@{width:F0}: 3 nút chưa nằm bên phải nhóm tab.");

        for (var i = 0; i < baNut.Length - 1; i++)
        {
            var trai = baNut[i];
            var phai = baNut[i + 1];
            if (trai.Bounds.Right > phai.Bounds.Left + 0.5)
                return Fail($"@{width:F0}: nút '{trai.Content}' chồng lấn '{phai.Content}'.");
            if (trai.Bounds.Top >= phai.Bounds.Bottom || phai.Bounds.Top >= trai.Bounds.Bottom)
                return Fail($"@{width:F0}: nút '{trai.Content}' và '{phai.Content}' không cùng hàng.");
            if (phai.Bounds.Left - trai.Bounds.Right < 5.5)
                return Fail($"@{width:F0}: khoảng cách nút '{trai.Content}' và '{phai.Content}' không đều.");
        }

        var nhanCongNo = window.GetVisualDescendants().OfType<TextBlock>()
            .FirstOrDefault(t => t.Text == "Số dư trả trước");
        if (nhanCongNo is null || !nhanCongNo.IsEffectivelyVisible)
            return Fail($"@{width:F0}: không thấy nhóm thông tin công nợ bên trái.");

        var diemNhan = nhanCongNo.TranslatePoint(new Point(0, 0), window);
        var diemNut = nutThanhToan.TranslatePoint(new Point(0, 0), window);
        if (diemNhan is null || diemNut is null || diemNut.Value.X <= diemNhan.Value.X)
            return Fail($"@{width:F0}: ba nút chưa nằm bên phải nhóm thông tin công nợ.");

        var scroll = nutThanhToan.FindAncestorOfType<ScrollViewer>();
        if (scroll is null)
            return Fail($"@{width:F0}: thiếu vùng cuộn ngang cho nhóm nút.");
        if (scroll.HorizontalScrollBarVisibility != Avalonia.Controls.Primitives.ScrollBarVisibility.Auto)
            return Fail($"@{width:F0}: vùng nút chưa bật cuộn ngang tự động.");

        detail.SelectedTab = "thongtin";
        ChayJobs();
        if (nutThanhToan.IsEffectivelyVisible || nutLichSu.IsEffectivelyVisible
            || nutXuatFile.IsEffectivelyVisible)
            return Fail($"@{width:F0}: nút công nợ vẫn hiện ở tab Thông tin.");

        detail.SelectedTab = "lichsu";
        ChayJobs();
        if (nutThanhToan.IsEffectivelyVisible || nutLichSu.IsEffectivelyVisible
            || nutXuatFile.IsEffectivelyVisible)
            return Fail($"@{width:F0}: nút công nợ vẫn hiện ở tab Lịch sử nhập hàng.");

        detail.SelectedTab = "congno";
        ChayJobs();
        if (!nutThanhToan.IsEffectivelyVisible || !nutLichSu.IsEffectivelyVisible
            || !nutXuatFile.IsEffectivelyVisible)
            return Fail($"@{width:F0}: nút công nợ không hiện lại ở tab Công nợ.");

        window.Close();
        Console.WriteLine(
            $"[Nhà cung cấp/Công nợ] @{width:F0}x{height:F0}: 3 nút cùng hàng bên phải, không chồng lấn, đúng tab "
            + $"(vùng nút {scroll.Viewport.Width:F0}/{scroll.Extent.Width:F0}px).");
        return true;
    }

    private static Button? MotTab(List<Button> buttons, string noiDung)
    {
        var tim = buttons.Where(b => (b.Content as TextBlock)?.Text == noiDung).ToList();
        return tim.Count == 1 ? tim[0] : null;
    }

    private static Button? Mot(List<Button> buttons, string noiDung)
    {
        var tim = buttons.Where(b => (b.Content as string) == noiDung).ToList();
        return tim.Count == 1 ? tim[0] : null;
    }

    private static void ChayJobs(int ms = 120)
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
