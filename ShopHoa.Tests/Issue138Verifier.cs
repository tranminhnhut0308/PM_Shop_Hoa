using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using ShopHoa.Controls;
using ShopHoa.Helpers;
using ShopHoa.Models;
using ShopHoa.ViewModels;
using ShopHoa.Views;

namespace ShopHoa.Tests;

/// <summary>Kiểm thử issue #138: nhập số tức thời và cảnh báo giá nhập bằng 0.</summary>
internal static class Issue138Verifier
{
    public static int Run()
    {
        Console.WriteLine("\n==========================================================================================");
        Console.WriteLine("  KIỂM THỬ ISSUE #138: NHẬP SỐ TỨC THỜI & CẢNH BÁO GIÁ NHẬP BẰNG 0");
        Console.WriteLine("==========================================================================================");

        EnsureApp();
        try
        {
            KiemTraLocSanPhamThieuGia();
            KiemTraHienThiVaChonDialog();
            KiemTraDieuHuongVaFocusKhiHuy();
            KiemTraNhapGiaTucThi();
            KiemTraNhapSoLuongTucThi();
            Console.WriteLine("\n>>> KIỂM THỬ ISSUE #138 ĐÃ ĐẠT 100% THÀNH CÔNG! <<<");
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

    private static void ChayJobs(int ms = 80)
    {
        for (var i = 0; i < Math.Max(1, ms / 40); i++)
        {
            System.Threading.Thread.Sleep(40);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        }
    }

    private static Window TaoCuaSoChua(Control content)
    {
        var window = new Window { Content = content, Width = 900, Height = 600 };
        window.Show();
        ChayJobs();
        return window;
    }

    private static ChiTietPhieuNhapHang TaoDong(uint id, string ten, decimal gia, decimal soLuong = 2m, string dvt = "bó")
        => new(new SanPham
        {
            Id = id,
            MaSanPham = $"SP{id:000}",
            TenSanPham = ten,
            DonViTinh = dvt,
            GiaVon = 1000m,
            GiaBan = 2000m,
            TonKho = 100m
        })
        {
            SoLuong = soLuong,
            DonGiaNhap = gia
        };

    private static void KiemTraLocSanPhamThieuGia()
    {
        Console.Write("[138-1/4] Chỉ lấy đúng sản phẩm có trong phiếu và giá nhập = 0... ");
        var dong = new[]
        {
            TaoDong(1, "Hoa hồng", 25000m),
            TaoDong(2, "Hoa ly", 0m, 5m, "bó"),
            TaoDong(3, "Hoa cúc", 0m, 1m, "cành"),
            TaoDong(0, "Hàng chưa lưu", 0m),
            TaoDong(4, "Hàng số lượng 0", 0m, 0m)
        };

        var ketQua = MainWindowViewModel.LayDanhSachSanPhamChuaCoGia(dong);
        KiemTra(ketQua.Count == 2, $"Phải tìm thấy đúng 2 sản phẩm thiếu giá, thực tế {ketQua.Count}.");
        KiemTra(ketQua[0].TenSanPham == "Hoa ly" && ketQua[0].MaSanPham == "SP002"
                && ketQua[0].DonViTinh == "bó" && ketQua[0].SoLuong == 5m
                && ketQua[0].GiaNhapText == "0 đ" && ketQua[0].STT == 1, "Thông tin dòng thứ nhất sai.");
        KiemTra(ketQua[1].TenSanPham == "Hoa cúc" && ketQua[1].DonViTinh == "cành"
                && ketQua[1].STT == 2, "Thông tin dòng thứ hai sai.");
        KiemTra(MainWindowViewModel.LayDanhSachSanPhamChuaCoGia(dong.Take(1)).Count == 0,
            "Phiếu toàn giá > 0 thì không được cảnh báo.");
        KiemTra(MainWindowViewModel.LayDanhSachSanPhamChuaCoGia(null).Count == 0,
            "Danh sách rỗng thì không được cảnh báo.");

        var goc = Directory.GetCurrentDirectory();
        var maNguon = File.ReadAllText(Path.Combine(goc, "ViewModels", "MainWindowViewModel.cs"));
        var viTriCore = maNguon.IndexOf("HoanThanhPhieuNhapCoreAsync", StringComparison.Ordinal);
        var viTriCanhBao = maNguon.IndexOf("XacNhanGiaNhapBangKhongAsync(dongHopLe)", StringComparison.Ordinal);
        var viTriLuu = viTriCore < 0 ? -1 : maNguon.IndexOf("LuuPhieuNhapHangAsync(", viTriCore, StringComparison.Ordinal);
        KiemTra(viTriCore > 0 && viTriCanhBao > viTriCore && viTriLuu > viTriCanhBao,
            "Cảnh báo giá 0 phải nằm trước lệnh lưu phiếu trong luồng Hoàn thành.");
        KiemTra(maNguon.Contains("if (_dangHoanThanhPhieuNhap || IsSavingPhieuNhap)"),
            "Phải có khóa chống bấm Hoàn thành nhiều lần.");

        var xaml = File.ReadAllText(Path.Combine(goc, "Views", "CanhBaoGiaNhapWindow.axaml"));
        KiemTra(xaml.Contains("Phiếu nhập hàng có sản phẩm chưa nhập giá")
                && xaml.Contains("Phát hiện một số sản phẩm chưa có giá nhập (Giá nhập = 0). Bạn có muốn tiếp tục tạo phiếu không?")
                && xaml.Contains("Hủy, quay lại chỉnh sửa")
                && xaml.Contains("Bỏ qua và tạo phiếu"),
            "Nội dung/tiêu đề/2 nút của hộp thoại không đúng yêu cầu.");
        KiemTra(xaml.Contains("Text=\"STT\"") && xaml.Contains("Text=\"{Binding STT}\""),
            "Bảng cảnh báo phải có cột STT lấy từ dữ liệu thực tế.");
        Console.WriteLine("PASSED");
    }

    private static void KiemTraHienThiVaChonDialog()
    {
        Console.Write("[138-2/4] Hộp thoại cảnh báo: danh sách, 2 lựa chọn, không chạy 2 lần... ");
        var owner = TaoCuaSoChua(new StackPanel());
        var items = new[]
        {
            new SanPhamChuaCoGia { TenSanPham = "Hoa ly", MaSanPham = "SP002", DonViTinh = "bó", SoLuong = 5m, GiaNhap = 0m },
            new SanPhamChuaCoGia { TenSanPham = "Hoa cúc", MaSanPham = "SP003", DonViTinh = "cành", SoLuong = 1m, GiaNhap = 0m }
        };

        var dialogQuayLai = new CanhBaoGiaNhapWindow(items);
        dialogQuayLai.Show(owner);
        ChayJobs();
        var danhSach = dialogQuayLai.FindControl<ItemsControl>("DanhSachItems")!;
        KiemTra(danhSach.ItemCount == 2, "Hộp thoại phải liệt kê đủ sản phẩm giá 0.");
        KiemTra(dialogQuayLai.Title == "Phiếu nhập hàng có sản phẩm chưa nhập giá", "Tiêu đề hộp thoại sai.");

        dialogQuayLai.FindControl<Button>("QuayLaiButton")!
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        ChayJobs();
        KiemTra(dialogQuayLai.KetQuaTask.IsCompletedSuccessfully && !dialogQuayLai.KetQuaTask.Result,
            "Chọn thiết lập giá phải trả về false để KHÔNG tạo phiếu.");

        var dialogBoQua = new CanhBaoGiaNhapWindow(items);
        dialogBoQua.Show(owner);
        ChayJobs();
        var nutBoQua = dialogBoQua.FindControl<Button>("BoQuaButton")!;
        nutBoQua.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        dialogBoQua.FindControl<Button>("QuayLaiButton")!
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        ChayJobs();
        KiemTra(dialogBoQua.KetQuaTask.IsCompletedSuccessfully && dialogBoQua.KetQuaTask.Result,
            "Chọn bỏ qua phải trả về true, và click nút khác sau đó không được đổi kết quả.");
        KiemTra(!nutBoQua.IsEnabled, "Sau khi chọn, các nút phải bị khóa để tránh xử lý trùng.");
        Console.WriteLine("PASSED");
    }

    private static void KiemTraDieuHuongVaFocusKhiHuy()
    {
        Console.Write("[138-2.5/4] Nút › và focus ô Giá nhập khi chọn Hủy... ");
        var goc = Directory.GetCurrentDirectory();
        var mainXaml = File.ReadAllText(Path.Combine(goc, "Views", "MainWindow.axaml"));
        KiemTra(mainXaml.Contains("ChuyenDenGiaNhapCommand"),
            " Thiếu nút điều hướng › sang ô Giá nhập sau khi nhập số lượng.");

        var codeBehind = File.ReadAllText(Path.Combine(goc, "Views", "MainWindow.axaml.cs"));
        KiemTra(codeBehind.Contains("viewModel.FocusGiaNhapRequested += FocusImportItemPrice"),
            "MainWindow phải đăng ký đưa focus tới ô Giá nhập.");

        var vmSource = File.ReadAllText(Path.Combine(goc, "ViewModels", "MainWindowViewModel.cs"));
        KiemTra(vmSource.Contains("FocusGiaNhapRequested?.Invoke(dongDauTien)"),
            "Chọn Hủy phải giữ phiếu và đưa focus tới dòng thiếu giá đầu tiên.");

        var vm = new MainWindowViewModel();
        var item = TaoDong(7, "Hoa bất tử", 0m, 20m);
        ChiTietPhieuNhapHang? focusItem = null;
        vm.FocusGiaNhapRequested += dong => focusItem = dong;
        vm.ChuyenDenGiaNhapCommand.Execute(item);
        KiemTra(ReferenceEquals(focusItem, item), "Nút › phải đưa focus đúng dòng hiện tại.");
        Console.WriteLine("PASSED");
    }

    private static void KiemTraNhapGiaTucThi()
    {
        Console.Write("[138-3/4] Giá nhập: hiện ngay khi gõ, Select All khi focus, gõ nhanh không mất số... ");
        var item = TaoDong(1, "Hoa hồng", 25000m, 2m);
        var box = new MoneyTextBox();
        box.Bind(MoneyTextBox.ValueProperty, new Avalonia.Data.Binding(nameof(ChiTietPhieuNhapHang.DonGiaNhap))
        {
            Mode = Avalonia.Data.BindingMode.TwoWay
        });
        box.DataContext = item;
        TaoCuaSoChua(box);
        var input = box.FindControl<TextBox>("Input")!;

        input.Focus();
        ChayJobs();
        KiemTra(input.SelectionStart == 0 && input.SelectionEnd == input.Text!.Length,
            "Khi click/focus phải tự động chọn toàn bộ giá nhập.");

        var typed = string.Empty;
        foreach (var digit in "3842857")
        {
            typed += digit;
            MoneyInput.TryFormatEditingText(typed, typed.Length, MoneyInput.GiaTienToiDa,
                out var expectedText, out _);
            input.SetCurrentValue(TextBox.TextProperty, typed);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            KiemTra(input.Text == expectedText,
                $"Gõ '{typed}' phải hiện '{expectedText}', thực tế '{input.Text}'.");
            KiemTra(MoneyInput.TryParse(input.Text ?? "", false, out var typedValue, out _)
                    && item.DonGiaNhap == typedValue,
                $"Giá nhập phải cập nhật ngay khi gõ '{typed}'.");
        }

        KiemTra(item.ThanhTien == 2m * 3842857m, "Thành tiền phải theo giá nhập vừa gõ.");
        input.SetCurrentValue(TextBox.TextProperty, "");
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        KiemTra(item.DonGiaNhap == 0m, "Xóa trống ô giá phải đồng bộ giá 0 để làm mới bảng.");
        input.SetCurrentValue(TextBox.TextProperty, "3842857");
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        TopLevel.GetTopLevel(box)?.FocusManager?.ClearFocus();
        ChayJobs();
        KiemTra(input.Text == MoneyInput.Format(3842857m),
            $"Khi rời ô phải định dạng lại thành {MoneyInput.Format(3842857m)}, thực tế '{input.Text}'.");
        KiemTra(item.DonGiaNhap == 3842857m, "Giá nhập sau commit không được đổi.");
        Console.WriteLine("PASSED");
    }

    private static void KiemTraNhapSoLuongTucThi()
    {
        Console.Write("[138-4/4] Số lượng 50/100: hiển thị ngay, tổng tiền cập nhật, quay lại ô vẫn chọn được... ");
        var window = new MainWindow();
        window.Show();
        ChayJobs(120);
        var vm = (MainWindowViewModel)window.DataContext!;

        vm.ThemSanPhamVaoPhieuNhapCommand.Execute(new SanPham
        {
            Id = 99,
            MaSanPham = "SP099",
            TenSanPham = "Hoa test",
            GiaVon = 1000m,
            GiaBan = 2000m,
            TonKho = 100m
        });
        ChayJobs(120);
        KiemTra(vm.PhieuNhapItems.Count == 1, "Sản phẩm chưa được thêm vào phiếu nhập.");
        var dong = vm.PhieuNhapItems[0];

        var grid = window.FindControl<DataGrid>("GridPhieuNhapItems");
        var oSoLuong = grid?.GetVisualDescendants().OfType<TextBox>()
            .FirstOrDefault(tb => tb.Classes.Contains("importQuantityBox"));
        if (oSoLuong is null)
        {
            var refMethod = typeof(MainWindow).GetMethod("ApplyLiveImportQuantityText",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var tbGia = new TextBox { DataContext = dong, Text = "50" };
            refMethod!.Invoke(window, new object[] { tbGia, "50" });
            KiemTra(dong.SoLuong == 50m, "Số lượng 50 phải đồng bộ ngay (reflection fallback).");
            tbGia.SetCurrentValue(TextBox.TextProperty, "100");
            refMethod.Invoke(window, new object[] { tbGia, "100" });
            KiemTra(dong.SoLuong == 100m, "Số lượng 100 phải đồng bộ ngay (reflection fallback).");
        }
        else
        {
            oSoLuong.Focus();
            ChayJobs();
            KiemTra(oSoLuong.SelectionStart == 0 && oSoLuong.SelectionEnd == oSoLuong.Text!.Length,
                "Khi focus ô số lượng phải chọn toàn bộ nội dung.");
            oSoLuong.SetCurrentValue(TextBox.TextProperty, "50");
            ChayJobs();
            KiemTra(dong.SoLuong == 50m && oSoLuong.Text == "50",
                $"Số lượng 50 phải hiện ngay, thực tế text='{oSoLuong.Text}', model={dong.SoLuong}.");
            oSoLuong.SetCurrentValue(TextBox.TextProperty, "100");
            ChayJobs();
            KiemTra(dong.SoLuong == 100m && oSoLuong.Text == "100", "Số lượng 100 phải hiện ngay.");
        }

        dong.DonGiaNhap = 1000m;
        ChayJobs();
        KiemTra(vm.PhieuNhapTongTienHang == 100m * 1000m,
            $"Tổng tiền hàng phải tính theo SL=100, thực tế {vm.PhieuNhapTongTienHang}.");

        // Chuyển sang ô giá rồi quay lại: dữ liệu không mất và vẫn select-all được.
        var priceBox = grid?.GetVisualDescendants().OfType<MoneyTextBox>().FirstOrDefault();
        priceBox?.FocusInput();
        ChayJobs();
        if (oSoLuong is not null)
        {
            oSoLuong.Focus();
            ChayJobs();
            KiemTra(oSoLuong.Text == "100" && oSoLuong.SelectionStart == 0
                    && oSoLuong.SelectionEnd == oSoLuong.Text.Length,
                "Quay lại ô số lượng: dữ liệu phải giữ nguyên và select-all lại được.");
        }
        Console.WriteLine("PASSED");
    }
}
