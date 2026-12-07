using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ShopHoa.Controls;
using ShopHoa.Helpers;
using ShopHoa.Models;
using ShopHoa.ViewModels;
using ShopHoa.Views;

namespace ShopHoa.Tests;

/// <summary>
/// Issue #140 (phạm vi mở rộng): xác nhận các ô nhập tiền/số lượng trên mọi màn hình
/// dùng chung MoneyTextBox / TextBox số thực sự hiển thị ô nhập (không chỉ nhãn "đ"),
/// nhận dữ liệu gõ vào, đẩy ngược lên ViewModel/model và giữ nguyên sau khi tải lại.
/// </summary>
internal static class Issue140FullVerifier
{
    public static int Run()
    {
        EnsureApp();

        if (!VerifyMoneyTextBoxVisualTree()
            || !VerifyProductEditorRoundTrip()
            || !VerifyDotPriceInputInProductEditor()
            || !VerifySalesCartRoundTrip()
            || !VerifyNoHidingStyles())
        {
            return 1;
        }

        Console.WriteLine("Issue #140 (mở rộng): ô nhập giá bán/giá vốn/đơn giá/số lượng hiển thị đầy đủ và cập nhật đúng dữ liệu.");
        return 0;
    }

    private static void EnsureApp()
    {
        if (Application.Current is not null)
            return;
        AppBuilder.Configure<App>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions())
            .SetupWithoutStarting();
    }

    private static void Layout(Control root)
    {
        if (root is Window window)
            window.Show();
        void Apply(Visual v)
        {
            if (v is TemplatedControl tc)
                tc.ApplyTemplate();
            if (v is ContentPresenter cp)
                cp.UpdateChild();
            foreach (var child in Avalonia.VisualTree.VisualExtensions.GetVisualChildren(v).ToList())
                Apply(child);
        }
        for (var i = 0; i < 3; i++)
        {
            Apply(root);
            root.Measure(new Size(1400, 900));
            root.Arrange(new Rect(0, 0, 1400, 900));
            if (root is Window w)
                w.UpdateLayout();
        }
        Dispatcher.UIThread.RunJobs();
    }

    private static bool VerifyMoneyTextBoxVisualTree()
    {
        var box = new MoneyTextBox { Value = 150000m, Width = 160, Height = 32 };
        var host = new Window { Content = box, Width = 400, Height = 200 };
        Layout(host);

        var input = box.FindControl<TextBox>("Input");
        if (input is null || !input.IsVisible || !input.IsEnabled || input.IsReadOnly)
            return Fail("MoneyTextBox: ô Input không hiển thị hoặc không cho nhập.");

        if (input.Bounds.Width <= 0 || input.Bounds.Height <= 0)
            return Fail("MoneyTextBox: ô Input có kích thước bằng 0 (bị ẩn bởi layout).");

        if (input.Text != "150.000")
            return Fail($"MoneyTextBox: kỳ vọng '150.000', thực tế '{input.Text}'.");

        var validation = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(input)
            .OfType<DataValidationErrors>()
            .FirstOrDefault();
        if (validation is null || !validation.IsVisible)
            return Fail("MoneyTextBox: DataValidationErrors (chứa TextPresenter) bị ẩn làm mất ô nhập.");

        var presenter = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(input)
            .OfType<TextPresenter>()
            .FirstOrDefault();
        if (presenter is null || !presenter.IsVisible)
            return Fail("MoneyTextBox: TextPresenter không hiển thị (chỉ còn ký hiệu tiền tệ).");

        return true;
    }

    private static bool VerifyProductEditorRoundTrip()
    {
        var window = new ProductEditorWindow
        {
            Width = 700,
            Height = 900
        };
        Layout(window);

        var giaBan = window.FindControl<MoneyTextBox>("GiaBanTextBox");
        var giaVon = window.FindControl<MoneyTextBox>("GiaVonTextBox");
        var tonKho = window.FindControl<TextBox>("TonKhoTextBox");
        if (giaBan is null || giaVon is null || tonKho is null)
            return Fail("ProductEditorWindow: thiếu ô Giá bán / Giá vốn / Tồn kho.");

        if (!MoneyBoxVisible(giaBan, "Giá bán") || !MoneyBoxVisible(giaVon, "Giá vốn"))
            return false;

        var inputBan = giaBan.FindControl<TextBox>("Input")!;
        inputBan.Focus();
        SetText(inputBan, "175000");
        giaBan.CommitInput();
        if (giaBan.Value != 175000m || inputBan.Text != "175.000")
            return Fail($"Giá bán sau commit: Value={giaBan.Value}, Text='{inputBan.Text}'.");

        var inputVon = giaVon.FindControl<TextBox>("Input")!;
        inputVon.Focus();
        SetText(inputVon, "120500");
        giaVon.CommitInput();
        if (giaVon.Value != 120500m)
            return Fail($"Giá vốn sau commit: {giaVon.Value}.");

        SetText(tonKho, "250");
        NumericTextEdit.Commit(tonKho, 999999999m, true, "Tồn kho");
        if (tonKho.Text != "250")
            return Fail($"Tồn kho sau commit: '{tonKho.Text}'.");

        SetText(window.FindControl<TextBox>("TenSanPhamTextBox")!, "Hoa test #140");
        var save = window.FindControl<Button>("SaveButton")!;
        save.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs
        {
            RoutedEvent = Button.ClickEvent,
            Source = save
        });
        Dispatcher.UIThread.RunJobs();

        var product = window.Product;
        if (product.GiaBan != 175000m || product.GiaVon != 120500m || product.TonKhoExcel != 250m)
            return Fail($"Lưu sản phẩm sai: Giá bán={product.GiaBan}, Giá vốn={product.GiaVon}, Tồn={product.TonKhoExcel}.");

        var reopened = new ProductEditorWindow(product) { Width = 700, Height = 900 };
        Layout(reopened);
        var reloadBan = reopened.FindControl<MoneyTextBox>("GiaBanTextBox")!;
        var reloadVon = reopened.FindControl<MoneyTextBox>("GiaVonTextBox")!;
        if (reloadBan.Value != 175000m || reloadVon.Value != 120500m)
            return Fail($"Mở lại sản phẩm sai: Giá bán={reloadBan.Value}, Giá vốn={reloadVon.Value}.");

        return true;
    }

    private static bool VerifyDotPriceInputInProductEditor()
    {
        var window = new ProductEditorWindow
        {
            Width = 700,
            Height = 900
        };
        Layout(window);

        var giaBan = window.FindControl<MoneyTextBox>("GiaBanTextBox")!;
        var giaVon = window.FindControl<MoneyTextBox>("GiaVonTextBox")!;
        var inputBan = giaBan.FindControl<TextBox>("Input")!;
        var inputVon = giaVon.FindControl<TextBox>("Input")!;

        // 1. Gõ số thập phân bằng dấu '.' (12.5) ở ô Giá bán
        inputBan.Focus();
        Dispatcher.UIThread.RunJobs();
        inputBan.SelectAll();
        TypeKey(inputBan, Key.D1, "1");
        TypeKey(inputBan, Key.D2, "2");
        TypeKey(inputBan, Key.OemPeriod, ".");
        if (inputBan.Text != "12.")
            return Fail($"Gõ '12.' phải giữ dấu chấm, thực tế '{inputBan.Text}'.");
        TypeKey(inputBan, Key.D5, "5");
        if (giaBan.Value != 12.5m)
            return Fail($"Gõ '12.5' ở Giá bán phải ra 12.5, thực tế {giaBan.Value} ('{inputBan.Text}').");
        giaBan.CommitInput();
        if (giaBan.Value != 12.5m || inputBan.Text != "12,50")
            return Fail($"Commit '12.5' ở Giá bán sai: Value={giaBan.Value}, Text='{inputBan.Text}'.");

        // 2. Gõ số thập phân 0.5 bằng Numpad Decimal ở ô Giá vốn
        inputVon.Focus();
        Dispatcher.UIThread.RunJobs();
        inputVon.SelectAll();
        TypeKey(inputVon, Key.D0, "0");
        TypeKey(inputVon, Key.Decimal, ".");
        TypeKey(inputVon, Key.D5, "5");
        if (giaVon.Value != 0.5m)
            return Fail($"Gõ '0.5' ở Giá vốn phải ra 0.5, thực tế {giaVon.Value} ('{inputVon.Text}').");
        giaVon.CommitInput();
        if (giaVon.Value != 0.5m || inputVon.Text != "0,50")
            return Fail($"Commit '0.5' ở Giá vốn sai: Value={giaVon.Value}, Text='{inputVon.Text}'.");

        // 3. Gõ số tiền có dấu '.' hàng nghìn (50.000) vẫn phải ra 50.000 đ
        inputBan.Focus();
        Dispatcher.UIThread.RunJobs();
        inputBan.SelectAll();
        TypeKey(inputBan, Key.D5, "5");
        TypeKey(inputBan, Key.D0, "0");
        TypeKey(inputBan, Key.OemPeriod, ".");
        TypeKey(inputBan, Key.D0, "0");
        TypeKey(inputBan, Key.D0, "0");
        TypeKey(inputBan, Key.D0, "0");
        if (giaBan.Value != 50000m || inputBan.Text != "50.000")
            return Fail($"Gõ '50.000' ở Giá bán phải ra 50000 ('50.000'), thực tế {giaBan.Value} ('{inputBan.Text}').");

        return true;
    }

    private static void TypeKey(TextBox input, Key key, string text)
    {
        var keyArgs = new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent,
            Key = key,
            KeyModifiers = KeyModifiers.None
        };
        input.RaiseEvent(keyArgs);
        if (!keyArgs.Handled)
        {
            var textArgs = new TextInputEventArgs
            {
                RoutedEvent = InputElement.TextInputEvent,
                Text = text
            };
            input.RaiseEvent(textArgs);
            if (!textArgs.Handled)
            {
                var current = input.Text ?? string.Empty;
                var start = Math.Clamp(Math.Min(input.SelectionStart, input.SelectionEnd), 0, current.Length);
                var end = Math.Clamp(Math.Max(input.SelectionStart, input.SelectionEnd), 0, current.Length);
                var next = string.Concat(current.AsSpan(0, start), text, current.AsSpan(end));
                input.CaretIndex = start + text.Length;
                input.SelectionStart = input.CaretIndex;
                input.SelectionEnd = input.CaretIndex;
                input.SetCurrentValue(TextBox.TextProperty, next);
            }
        }
        Dispatcher.UIThread.RunJobs();
    }

    private static bool MoneyBoxVisible(MoneyTextBox box, string ten)
    {
        var input = box.FindControl<TextBox>("Input");
        if (input is null || !input.IsVisible || !input.IsEnabled || input.IsReadOnly)
            return Fail($"{ten}: ô nhập không hiển thị hoặc bị khóa.");
        if (input.Bounds.Width <= 0 || input.Bounds.Height <= 0)
            return Fail($"{ten}: ô nhập có kích thước bằng 0.");
        var presenter = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(input)
            .OfType<TextPresenter>()
            .FirstOrDefault();
        if (presenter is null || !presenter.IsVisible)
            return Fail($"{ten}: TextPresenter bị ẩn.");
        return true;
    }

    private static bool VerifySalesCartRoundTrip()
    {
        var window = new MainWindow { Width = 1400, Height = 900 };
        Layout(window);
        var vm = (MainWindowViewModel)window.DataContext!;
        vm.IsSalesPanelVisible = true;
        var tab = new SaleCartTab { State = new SaleCartDraftState { SoThuTu = 1 }, IsActive = true };
        vm.SaleCartTabs.Clear();
        vm.SaleCartTabs.Add(tab);
        vm.KichHoatCartTab(tab);

        var sp = new SanPham
        {
            Id = 901,
            MaSanPham = "SP140",
            TenSanPham = "Hoa test #140",
            DonViTinh = "Bó",
            GiaBan = 50000m,
            TonKho = 100m
        };
        if (!vm.ThemSanPhamVaoGioHangVoiKetQuaAsync(sp).GetAwaiter().GetResult() || vm.SaleCart.Count != 1)
            return Fail("Không thêm được sản phẩm vào giỏ hàng.");

        Layout(window);
        var cart = vm.SaleCart[0];
        var priceBox = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(window)
            .OfType<MoneyTextBox>()
            .FirstOrDefault(b => ReferenceEquals(b.DataContext, cart));
        if (priceBox is null || !MoneyBoxVisible(priceBox, "Đơn giá giỏ hàng"))
            return Fail("Giỏ hàng: không tìm thấy ô Đơn giá hoặc ô bị ẩn.");

        var priceInput = priceBox.FindControl<TextBox>("Input")!;
        priceInput.Focus();
        SetText(priceInput, "65000");
        priceBox.CommitInput();
        if (cart.DonGia != 65000m)
            return Fail($"Đơn giá trong ViewModel kỳ vọng 65.000, thực tế {cart.DonGia}.");

        var qtyBox = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(window)
            .OfType<TextBox>()
            .FirstOrDefault(t => ReferenceEquals(t.DataContext, cart) && t.Classes.Contains("cartQuantityBox"));
        if (qtyBox is null)
            return Fail("Giỏ hàng: không tìm thấy ô số lượng.");
        SetText(qtyBox, "3");
        Dispatcher.UIThread.RunJobs();
        if (cart.SoLuong != 3m || cart.ThanhTien != 195000m)
            return Fail($"Số lượng/thành tiền sai: {cart.SoLuong} / {cart.ThanhTien}.");

        return true;
    }

    private static bool VerifyNoHidingStyles()
    {
        var files = new[]
        {
            "Controls/MoneyTextBox.axaml",
            "Views/ProductEditorWindow.axaml",
            "Views/PhieuNhapEditorWindow.axaml",
            "Views/HoaDonEditorWindow.axaml",
            "Views/MainWindow.axaml",
            "Views/NhapGiaBanWindow.axaml"
        };
        var root = new System.IO.DirectoryInfo(System.IO.Directory.GetCurrentDirectory());
        while (root is not null && !System.IO.File.Exists(System.IO.Path.Combine(root.FullName, "ShopHoa.sln")))
            root = root.Parent;
        if (root is null)
        {
            // Khi chạy từ thư mục bin, truy ngược từ assembly để vẫn tìm được gốc dự án.
            root = new System.IO.DirectoryInfo(AppContext.BaseDirectory);
            while (root is not null && !System.IO.File.Exists(System.IO.Path.Combine(root.FullName, "ShopHoa.sln")))
                root = root.Parent;
        }
        if (root is null)
            return true;

        foreach (var file in files)
        {
            var path = System.IO.Path.Combine(root.FullName, file.Replace('/', System.IO.Path.DirectorySeparatorChar));
            if (!System.IO.File.Exists(path))
                return Fail($"Không tìm thấy {file}.");
            var xaml = System.IO.File.ReadAllText(path);
            if (xaml.Contains("/template/ DataValidationErrors") && xaml.Contains("IsVisible\" Value=\"False"))
                return Fail($"{file}: vẫn còn style ẩn DataValidationErrors (root template của TextBox).");
        }
        return true;
    }

    private static void SetText(TextBox box, string text)
    {
        box.SetCurrentValue(TextBox.TextProperty, text);
        Dispatcher.UIThread.RunJobs();
    }

    private static bool Fail(string message)
    {
        Console.WriteLine(message);
        return false;
    }
}
