using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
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

/// <summary>Kiểm thử issue #138: nhập số tức thời, Select All khi focus và cảnh báo giá nhập bằng 0.</summary>
internal static class Issue138Verifier
{
    public static int Run()
    {
        Console.WriteLine("\n==========================================================================================");
        Console.WriteLine("  KIỂM THỬ ISSUE #138: NHẬP SỐ TỨC THỜI, SELECT ALL & CẢNH BÁO GIÁ NHẬP BẰNG 0");
        Console.WriteLine("==========================================================================================");

        EnsureApp();
        try
        {
            KiemTraTestA_NhapSoTucThiVaBanPhim();
            KiemTraTestB_ThayTheSoCuVaGiaNhap();
            KiemTraTestC_ChuyenTuSoLuongSangGiaNhap();
            KiemTraTestD_CanhBaoGiaBangKhong();
            KiemTraTestE_HuyDeChinhSuaVaChanEnter();
            KiemTraTestF_BoQuaDeTaoPhieu();
            KiemTraTestG_KhongCoSanPhamGiaKhong();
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

    private static (MainWindow Window, MainWindowViewModel Vm) MoManLapPhieuNhap()
    {
        var window = new MainWindow();
        window.Show();
        ChayJobs(120);
        var vm = (MainWindowViewModel)window.DataContext!;
        vm.SelectedMenu = "Nhập hàng";
        vm.IsNhapHangFormVisible = true;
        ChayJobs(120);
        return (window, vm);
    }

    private static void GoKyTuThucTe(TextBox box, Key key, string text)
    {
        var keyArgs = new KeyEventArgs
        {
            Key = key,
            KeyModifiers = KeyModifiers.None,
            RoutedEvent = InputElement.KeyDownEvent
        };
        box.RaiseEvent(keyArgs);
        if (!keyArgs.Handled)
        {
            var textArgs = new TextInputEventArgs
            {
                Text = text,
                RoutedEvent = InputElement.TextInputEvent
            };
            box.RaiseEvent(textArgs);
        }

        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
    }

    private static ChiTietPhieuNhapHang TaoDong(uint id, string ten, decimal gia, decimal soLuong = 2m, string dvt = "bó")
        => new(new SanPham
        {
            Id = id,
            MaSanPham = $"SP{id:000}",
            TenSanPham = ten,
            DonViTinh = dvt,
            GiaVon = gia,
            GiaBan = 2000m,
            TonKho = 100m
        })
        {
            SoLuong = soLuong,
            DonGiaNhap = gia
        };

    private static void KiemTraTestA_NhapSoTucThiVaBanPhim()
    {
        Console.Write("[Test A] Nhập số lượng tức thời (5 -> 50, IME/VIE/Numpad, không cần mất focus)... ");
        var (window, vm) = MoManLapPhieuNhap();
        vm.ThemSanPhamVaoPhieuNhapCommand.Execute(new SanPham
        {
            Id = 99,
            MaSanPham = "SP099",
            TenSanPham = "Arapang",
            GiaVon = 3842857m,
            GiaBan = 4000000m,
            TonKho = 62m
        });
        ChayJobs(160);
        KiemTra(vm.PhieuNhapItems.Count == 1, "Sản phẩm chưa được thêm vào phiếu nhập.");
        var dong = vm.PhieuNhapItems[0];

        var grid = window.FindControl<DataGrid>("GridPhieuNhapItems");
        var oSoLuong = grid?.GetVisualDescendants().OfType<TextBox>()
            .FirstOrDefault(tb => tb.Classes.Contains("importQuantityBox"));
        KiemTra(oSoLuong is not null, "Không tìm thấy ô số lượng importQuantityBox trong GridPhieuNhapItems.");

        KiemTra(InputMethod.GetIsInputMethodEnabled(oSoLuong!),
            "Ô số lượng phải giữ IME native để Windows/UniKey không bị can thiệp.");

        oSoLuong!.Focus();
        ChayJobs();
        KiemTra(oSoLuong.IsFocused, "Ô số lượng phải nhận được focus.");
        KiemTra(oSoLuong.SelectionStart == 0 && oSoLuong.SelectionEnd == oSoLuong.Text!.Length,
            "Focus lần đầu ô số lượng phải tự động chọn toàn bộ.");

        // Gõ 5 rồi 0 ngay khi đang focus: phải hiện ngay 5 -> 50, không cần mất focus.
        GoKyTuThucTe(oSoLuong, Key.D5, "5");
        KiemTra(oSoLuong.Text == "5" && dong.SoLuong == 5m,
            $"Gõ '5' phải hiển thị ngay '5' và đồng bộ SL=5, thực tế text='{oSoLuong.Text}', SL={dong.SoLuong}.");

        GoKyTuThucTe(oSoLuong, Key.D0, "0");
        KiemTra(oSoLuong.Text == "50" && dong.SoLuong == 50m,
            $"Gõ tiếp '0' phải hiển thị ngay '50' và đồng bộ SL=50, thực tế text='{oSoLuong.Text}', SL={dong.SoLuong}.");
        KiemTra(oSoLuong.IsFocused, "Trong lúc nhập không được mất focus.");
        KiemTra(vm.PhieuNhapTongTienHang == 50m * 3842857m,
            $"Tổng tiền hàng phải cập nhật ngay theo SL=50, thực tế {vm.PhieuNhapTongTienHang}.");

        // Kiểm tra bàn phím tiếng Việt (layout 0000042a phát ký tự có dấu khi bấm hàng phím số D5/D0) và Numpad.
        oSoLuong.SelectAll();
        GoKyTuThucTe(oSoLuong, Key.D5, "̀");
        GoKyTuThucTe(oSoLuong, Key.NumPad0, "0");
        KiemTra(oSoLuong.Text == "50" && dong.SoLuong == 50m,
            $"Bàn phím tiếng Việt + Numpad phải nhập đúng '50', thực tế '{oSoLuong.Text}', SL={dong.SoLuong}.");

        // Kiểm tra lỗi hồi quy cũ: nếu IME đẩy effectiveText="50" khi tb.Text rỗng thì KHÔNG được xóa trắng tb.Text.
        var applyMethod = typeof(MainWindow).GetMethod("ApplyLiveImportQuantityText",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        KiemTra(applyMethod is not null, "Thiếu ApplyLiveImportQuantityText.");
        oSoLuong.SetCurrentValue(TextBox.TextProperty, "");
        applyMethod!.Invoke(window, new object[] { oSoLuong, "50" });
        KiemTra(oSoLuong.Text == "50" && dong.SoLuong == 50m,
            $"ApplyLiveImportQuantityText không được ghi đè ô số lượng về rỗng, thực tế text='{oSoLuong.Text}'.");
        KiemTra(oSoLuong.CaretIndex == 2,
            $"Sau khi ApplyLiveImportQuantityText cập nhật từ rỗng sang '50', CaretIndex phải là 2, thực tế {oSoLuong.CaretIndex}.");

        // Hồi quy: gõ '20' khi IME phát preedit '2' trước khi commit không được biến thành '202'.
        var presenter = oSoLuong.GetVisualDescendants().OfType<TextPresenter>().FirstOrDefault();
        KiemTra(presenter is not null, "Không tìm thấy TextPresenter của ô số lượng.");
        oSoLuong.SetCurrentValue(TextBox.TextProperty, "");
        oSoLuong.CaretIndex = 0;
        oSoLuong.SelectionStart = 0;
        oSoLuong.SelectionEnd = 0;
        ChayJobs(40);
        presenter!.SetValue(TextPresenter.PreeditTextProperty, "2");
        ChayJobs(40);
        presenter.SetValue(TextPresenter.PreeditTextProperty, null);
        GoKyTuThucTe(oSoLuong, Key.D2, "2");
        GoKyTuThucTe(oSoLuong, Key.D0, "0");
        ChayJobs(40);
        KiemTra(oSoLuong.Text == "20" && dong.SoLuong == 20m,
            $"Gõ '20' với IME preedit khi ô trống phải ra '20' (không phải '202'), thực tế text='{oSoLuong.Text}', SL={dong.SoLuong}.");

        // Gõ '20' khi ô đang chọn toàn bộ '1' và IME có preedit '2'.
        dong.SoLuong = 1m;
        ChayJobs(40);
        oSoLuong.SelectAll();
        presenter.SetValue(TextPresenter.PreeditTextProperty, "2");
        ChayJobs(40);
        presenter.SetValue(TextPresenter.PreeditTextProperty, null);
        GoKyTuThucTe(oSoLuong, Key.D2, "2");
        GoKyTuThucTe(oSoLuong, Key.D0, "0");
        ChayJobs(40);
        KiemTra(oSoLuong.Text == "20" && dong.SoLuong == 20m,
            $"Gõ '20' với IME preedit khi bôi đen '1' phải ra '20' (không phải '202'), thực tế text='{oSoLuong.Text}', SL={dong.SoLuong}.");

        Console.WriteLine("PASSED");
    }

    private static void KiemTraTestB_ThayTheSoCuVaGiaNhap()
    {
        Console.Write("[Test B] Thay thế số cũ khi focus (SL 20 -> 50, Giá 3.842.857 -> 500.000, không re-select)... ");
        var (window, vm) = MoManLapPhieuNhap();
        vm.ThemSanPhamVaoPhieuNhapCommand.Execute(new SanPham
        {
            Id = 100,
            MaSanPham = "SP100",
            TenSanPham = "Hoa B Test",
            GiaVon = 3842857m,
            GiaBan = 4000000m,
            TonKho = 100m
        });
        ChayJobs(160);
        var dong = vm.PhieuNhapItems[0];
        dong.SoLuong = 20m;
        ChayJobs();

        var grid = window.FindControl<DataGrid>("GridPhieuNhapItems")!;
        var oSoLuong = grid.GetVisualDescendants().OfType<TextBox>()
            .FirstOrDefault(tb => tb.Classes.Contains("importQuantityBox"))!;

        oSoLuong.Focus();
        ChayJobs();
        KiemTra(oSoLuong.Text == "20" && oSoLuong.SelectionStart == 0 && oSoLuong.SelectionEnd == 2,
            $"Focus ô SL=20 phải bôi đen toàn bộ '20', thực tế text='{oSoLuong.Text}', sel=({oSoLuong.SelectionStart},{oSoLuong.SelectionEnd}).");

        GoKyTuThucTe(oSoLuong, Key.D5, "5");
        GoKyTuThucTe(oSoLuong, Key.D0, "0");
        KiemTra(oSoLuong.Text == "50" && dong.SoLuong == 50m,
            $"Gõ 50 khi đang bôi đen 20 phải ra 50 (không phải 2050), thực tế '{oSoLuong.Text}', SL={dong.SoLuong}.");

        // Giá nhập 3.842.857 -> Focus -> tự bôi đen -> nhập 500000 -> hiển thị 500.000.
        var priceBox = grid.GetVisualDescendants().OfType<MoneyTextBox>()
            .FirstOrDefault(t => ReferenceEquals(t.DataContext, dong))!;
        var priceInput = priceBox.FindControl<TextBox>("Input")!;
        priceInput.Focus();
        ChayJobs();
        KiemTra(priceInput.Text == "3.842.857", $"Giá nhập ban đầu phải là '3.842.857', thực tế '{priceInput.Text}'.");
        KiemTra(priceInput.SelectionStart == 0 && priceInput.SelectionEnd == (priceInput.Text ?? "").Length,
            "Khi focus vào ô Giá nhập phải tự động bôi đen toàn bộ '3.842.857'.");

        foreach (var ch in "500000")
        {
            var key = ch == '0' ? Key.D0 : (Key)((int)Key.D0 + (ch - '0'));
            GoKyTuThucTe(priceInput, key, ch.ToString());
        }

        KiemTra(priceInput.Text == "500.000" && dong.DonGiaNhap == 500000m,
            $"Gõ 500000 vào ô Giá nhập phải hiển thị '500.000' và cập nhật 500000, thực tế text='{priceInput.Text}', DonGiaNhap={dong.DonGiaNhap}.");

        // Không tự chọn lại trong lúc đang gõ / sửa một phần: đặt con trỏ và gõ thêm không bôi đen lại.
        priceInput.CaretIndex = 3;
        priceInput.SelectionStart = 3;
        priceInput.SelectionEnd = 3;
        ChayJobs();
        KiemTra(priceInput.SelectionStart == 3 && priceInput.SelectionEnd == 3,
            "Khi đã focus không được tự bôi đen lại làm mất vị trí con trỏ sửa một phần.");

        Console.WriteLine("PASSED");
    }

    private static void KiemTraTestC_ChuyenTuSoLuongSangGiaNhap()
    {
        Console.Write("[Test C] Enter & Tab & nút › từ Số lượng sang Giá nhập (tự bôi đen giá cũ)... ");
        var (window, vm) = MoManLapPhieuNhap();
        vm.ThemSanPhamVaoPhieuNhapCommand.Execute(new SanPham
        {
            Id = 98,
            MaSanPham = "SP098",
            TenSanPham = "Hoa chuyển ô",
            GiaVon = 3842857m,
            GiaBan = 4000000m,
            TonKho = 100m
        });
        ChayJobs(160);
        var dong = vm.PhieuNhapItems[0];

        var grid = window.FindControl<DataGrid>("GridPhieuNhapItems")!;
        var oSoLuong = grid.GetVisualDescendants().OfType<TextBox>()
            .FirstOrDefault(tb => tb.Classes.Contains("importQuantityBox"))!;
        var priceBox = grid.GetVisualDescendants().OfType<MoneyTextBox>()
            .FirstOrDefault(t => ReferenceEquals(t.DataContext, dong))!;
        var priceInput = priceBox.FindControl<TextBox>("Input")!;

        // 1. Enter từ Số lượng -> sang Giá nhập và bôi đen giá cũ
        oSoLuong.Focus();
        ChayJobs();
        GoKyTuThucTe(oSoLuong, Key.D5, "5");
        GoKyTuThucTe(oSoLuong, Key.D0, "0");
        oSoLuong.RaiseEvent(new KeyEventArgs { Key = Key.Enter, RoutedEvent = InputElement.KeyDownEvent });
        ChayJobs(120);

        KiemTra(dong.SoLuong == 50m, $"Enter phải giữ SL=50, thực tế {dong.SoLuong}.");
        KiemTra(priceInput.IsFocused, "Enter từ ô Số lượng phải chuyển focus sang ô Giá nhập.");
        KiemTra(priceInput.SelectionStart == 0 && priceInput.SelectionEnd == priceInput.Text!.Length,
            "Khi Enter chuyển sang ô Giá nhập phải tự bôi đen giá cũ.");

        // 2. Tab từ Số lượng -> sang Giá nhập và bôi đen giá cũ
        oSoLuong.Focus();
        ChayJobs();
        GoKyTuThucTe(oSoLuong, Key.D3, "3");
        GoKyTuThucTe(oSoLuong, Key.D0, "0");
        oSoLuong.RaiseEvent(new KeyEventArgs { Key = Key.Tab, RoutedEvent = InputElement.KeyDownEvent });
        ChayJobs(120);

        KiemTra(dong.SoLuong == 30m, $"Tab phải giữ SL=30, thực tế {dong.SoLuong}.");
        KiemTra(priceInput.IsFocused, "Tab từ ô Số lượng phải chuyển focus sang ô Giá nhập.");
        KiemTra(priceInput.SelectionStart == 0 && priceInput.SelectionEnd == priceInput.Text!.Length,
            "Khi Tab chuyển sang ô Giá nhập phải tự bôi đen giá cũ.");

        // 3. Nút › (ChuyenDenGiaNhapCommand)
        oSoLuong.Focus();
        ChayJobs();
        vm.ChuyenDenGiaNhapCommand.Execute(dong);
        ChayJobs(120);
        KiemTra(priceInput.IsFocused, "Nút › phải chuyển focus sang ô Giá nhập.");

        Console.WriteLine("PASSED");
    }

    private static void KiemTraTestD_CanhBaoGiaBangKhong()
    {
        Console.Write("[Test D] Cảnh báo giá bằng 0: lọc đúng Hoa B, đúng tiêu đề/nội dung/bảng thực tế... ");
        var dong = new[]
        {
            TaoDong(1, "Hoa A", 500000m, 20m, "bó"),
            TaoDong(2, "Hoa B", 0m, 10m, "bó"),
            TaoDong(3, "Hoa C", 0m, 5m, "cành"),
            TaoDong(0, "Hàng chưa lưu", 0m),
            TaoDong(4, "Hàng số lượng 0", 0m, 0m)
        };

        // Test đúng kịch bản Hoa A (500.000) + Hoa B (0)
        var ketQuaHaiSp = MainWindowViewModel.LayDanhSachSanPhamChuaCoGia(dong.Take(2));
        KiemTra(ketQuaHaiSp.Count == 1, $"Phải chỉ cảnh báo đúng Hoa B (1 sản phẩm), thực tế {ketQuaHaiSp.Count}.");
        KiemTra(ketQuaHaiSp[0].STT == 1
                && ketQuaHaiSp[0].TenSanPham == "Hoa B"
                && ketQuaHaiSp[0].SoLuong == 10m
                && ketQuaHaiSp[0].SoLuongText == "10"
                && ketQuaHaiSp[0].GiaNhap == 0m
                && ketQuaHaiSp[0].GiaNhapText == "0 đ",
            "Thông tin dòng Hoa B trong danh sách cảnh báo không đúng.");

        // Nhiều sản phẩm giá 0 phải liệt kê đầy đủ theo đúng STT
        var ketQuaNhieuSp = MainWindowViewModel.LayDanhSachSanPhamChuaCoGia(dong);
        KiemTra(ketQuaNhieuSp.Count == 2
                && ketQuaNhieuSp[0].STT == 1 && ketQuaNhieuSp[0].TenSanPham == "Hoa B"
                && ketQuaNhieuSp[1].STT == 2 && ketQuaNhieuSp[1].TenSanPham == "Hoa C",
            "Nhiều sản phẩm giá 0 phải được liệt kê đầy đủ kèm STT tăng dần.");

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
        KiemTra(xaml.Contains("Cảnh báo: Sản phẩm chưa có giá nhập")
                && xaml.Contains("Phiếu nhập hàng hiện có sản phẩm chưa nhập giá. Vui lòng kiểm tra danh sách bên dưới trước khi hoàn thành.")
                && xaml.Contains("Hủy, quay lại chỉnh sửa")
                && xaml.Contains("Bỏ qua và tạo phiếu")
                && xaml.Contains("Text=\"STT\"")
                && xaml.Contains("Text=\"{Binding STT}\""),
            "Tiêu đề, nội dung, cột bảng hoặc tên 2 nút của CanhBaoGiaNhapWindow chưa đúng yêu cầu.");

        Console.WriteLine("PASSED");
    }

    private static void KiemTraTestE_HuyDeChinhSuaVaChanEnter()
    {
        Console.Write("[Test E] Hủy để chỉnh sửa: giữ dữ liệu, focus + bôi đen ô giá Hoa B, chặn Enter... ");
        var (window, vm) = MoManLapPhieuNhap();
        vm.ThemSanPhamVaoPhieuNhapCommand.Execute(new SanPham
        {
            Id = 201,
            MaSanPham = "SP201",
            TenSanPham = "Hoa A",
            GiaVon = 500000m,
            GiaBan = 600000m,
            TonKho = 50m
        });
        vm.ThemSanPhamVaoPhieuNhapCommand.Execute(new SanPham
        {
            Id = 202,
            MaSanPham = "SP202",
            TenSanPham = "Hoa B",
            GiaVon = 0m,
            GiaBan = 100000m,
            TonKho = 50m
        });
        ChayJobs(160);
        vm.PhieuNhapItems[0].SoLuong = 20m;
        vm.PhieuNhapItems[1].SoLuong = 10m;
        var hoaA = vm.PhieuNhapItems[0];
        var hoaB = vm.PhieuNhapItems[1];
        ChayJobs();

        var danhSach = MainWindowViewModel.LayDanhSachSanPhamChuaCoGia(vm.PhieuNhapItems);
        var dialogHuy = new CanhBaoGiaNhapWindow(danhSach);
        dialogHuy.Show(window);
        ChayJobs();
        KiemTra(dialogHuy.Title == "Cảnh báo: Sản phẩm chưa có giá nhập", "Tiêu đề hộp thoại sai.");
        KiemTra(dialogHuy.FindControl<ItemsControl>("DanhSachItems")!.ItemCount == 1,
            "Danh sách cảnh báo phải hiển thị đúng 1 sản phẩm giá 0 (Hoa B).");

        dialogHuy.FindControl<Button>("QuayLaiButton")!
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        ChayJobs();
        KiemTra(dialogHuy.KetQuaTask.IsCompletedSuccessfully && !dialogHuy.KetQuaTask.Result,
            "Chọn 'Hủy, quay lại chỉnh sửa' phải trả về false để không lưu phiếu.");

        // Kiểm tra dữ liệu nguyên vẹn và focus đúng ô giá của Hoa B kèm Select All
        KiemTra(vm.PhieuNhapItems.Count == 2 && hoaA.SoLuong == 20m && hoaA.DonGiaNhap == 500000m
                && hoaB.SoLuong == 10m && hoaB.DonGiaNhap == 0m,
            "Sau khi hủy, toàn bộ sản phẩm/số lượng/giá phải giữ nguyên.");

        var dongThieuGiaDauTien = vm.PhieuNhapItems.First(i => i.DonGiaNhap == 0m);
        vm.ChuyenDenGiaNhapCommand.Execute(dongThieuGiaDauTien);
        ChayJobs(160);

        var grid = window.FindControl<DataGrid>("GridPhieuNhapItems")!;
        var hoaBPriceBox = grid.GetVisualDescendants().OfType<MoneyTextBox>()
            .FirstOrDefault(t => ReferenceEquals(t.DataContext, hoaB));
        KiemTra(hoaBPriceBox is not null, "Không tìm thấy MoneyTextBox của Hoa B trong GridPhieuNhapItems.");
        var hoaBPriceInput = hoaBPriceBox!.FindControl<TextBox>("Input")!;
        KiemTra(hoaBPriceInput.IsFocused, "Chọn Hủy phải đưa focus đúng ô Giá nhập của Hoa B.");
        KiemTra(hoaBPriceInput.SelectionStart == 0 && hoaBPriceInput.SelectionEnd == hoaBPriceInput.Text!.Length,
            "Ô Giá nhập của Hoa B phải được tự động bôi đen giá trị cũ để nhập ngay.");

        // Kiểm tra nhấn Enter trong hộp thoại: phải được xử lý (e.Handled = true) và không kích hoạt lại nút Hoàn thành.
        var dialogEnter = new CanhBaoGiaNhapWindow(danhSach);
        dialogEnter.Show(window);
        ChayJobs();
        var enterArgs = new KeyEventArgs { Key = Key.Enter, RoutedEvent = InputElement.KeyDownEvent };
        dialogEnter.RaiseEvent(enterArgs);
        ChayJobs();
        KiemTra(enterArgs.Handled, "Enter trong hộp thoại cảnh báo phải được đánh dấu Handled để không rò rỉ ra MainWindow.");
        KiemTra(dialogEnter.KetQuaTask.IsCompletedSuccessfully && !dialogEnter.KetQuaTask.Result,
            "Enter mặc định trong hộp thoại (focus đang ở Hủy) không được tự xác nhận tạo phiếu.");

        Console.WriteLine("PASSED");
    }

    private static void KiemTraTestF_BoQuaDeTaoPhieu()
    {
        Console.Write("[Test F] Bỏ qua và tạo phiếu: trả true, giữ giá 0, khóa nút chống lưu trùng... ");
        var owner = TaoCuaSoChua(new StackPanel());
        var hoaB = TaoDong(2, "Hoa B", 0m, 10m, "bó");
        var danhSach = MainWindowViewModel.LayDanhSachSanPhamChuaCoGia(new[] { hoaB });

        var dialogBoQua = new CanhBaoGiaNhapWindow(danhSach);
        dialogBoQua.Show(owner);
        ChayJobs();

        var nutBoQua = dialogBoQua.FindControl<Button>("BoQuaButton")!;
        var nutHuy = dialogBoQua.FindControl<Button>("QuayLaiButton")!;
        nutBoQua.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        nutHuy.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        ChayJobs();

        KiemTra(dialogBoQua.KetQuaTask.IsCompletedSuccessfully && dialogBoQua.KetQuaTask.Result,
            "Chọn 'Bỏ qua và tạo phiếu' phải trả về true để tiếp tục luồng lưu phiếu.");
        KiemTra(!nutBoQua.IsEnabled && !nutHuy.IsEnabled,
            "Sau khi chọn, cả hai nút phải bị khóa để tránh xử lý trùng.");
        KiemTra(hoaB.DonGiaNhap == 0m && hoaB.ThanhTien == 0m,
            "Giá nhập và thành tiền của Hoa B phải giữ nguyên bằng 0, không tự thay đổi.");

        Console.WriteLine("PASSED");
    }

    private static void KiemTraTestG_KhongCoSanPhamGiaKhong()
    {
        Console.Write("[Test G] Không có sản phẩm giá 0: không cảnh báo, hoàn thành bình thường... ");
        var dong = new[]
        {
            TaoDong(1, "Hoa A", 500000m, 20m, "bó"),
            TaoDong(2, "Hoa B", 120000m, 10m, "bó")
        };

        KiemTra(MainWindowViewModel.LayDanhSachSanPhamChuaCoGia(dong).Count == 0,
            "Phiếu có tất cả sản phẩm giá > 0 thì không được hiện cảnh báo.");
        KiemTra(MainWindowViewModel.LayDanhSachSanPhamChuaCoGia(null).Count == 0,
            "Danh sách rỗng thì không được cảnh báo.");

        Console.WriteLine("PASSED");
    }
}
