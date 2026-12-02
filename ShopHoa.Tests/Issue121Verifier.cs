using System;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ShopHoa.Controls;
using ShopHoa.Helpers;
using ShopHoa.Models;
using ShopHoa.ViewModels;
using ShopHoa.Views;

namespace ShopHoa.Tests;

/// <summary>
/// Issue #121: Tổng sửa và chuẩn hóa toàn bộ các ô nhập số trên ShopHoa.
/// Kiểm thử đầy đủ cả bàn phím Tiếng Việt (Telex/VNI/layout 0000042a) và Tiếng Anh (US),
/// Numpad, dán từ Clipboard, tự động bôi đen khi focus lần đầu, chỉnh sửa một phần,
/// xóa dữ liệu & Backspace/Delete qua dấu chấm, số thập phân, lưu/tải lại,
/// tính toán nghiệp vụ (tiền thối, công nợ, giá vốn, tổng tiền hóa đơn) và
/// cửa sổ Thanh toán công nợ nhà cung cấp (1.000.000đ - 200.000đ = 800.000đ).
/// </summary>
internal static class Issue121Verifier
{
    public static int Run()
    {
        EnsureApp();

        if (!VerifyFormatRules()
            || !VerifyTypingSequence()
            || !VerifyKeyboardAndPaste()
            || !VerifyVietnameseAndEnglishKeyboardsIdentical()
            || !VerifyCultureIndependence()
            || !VerifyLiveFormattingAndPartialEditOnTextBox()
            || !VerifySelectAllAndReplace()
            || !VerifyQuantityAndDecimalPrecision()
            || !VerifyProductAndQuickQuantityScreens()
            || !VerifySalesImportAndFilterScreens()
            || !VerifySupplierDebtPaymentWindow()
            || !VerifyCustomerDebtAndInvoiceDebtWindows()
            || !VerifyNormalTextBoxNotAffected())
        {
            return 1;
        }

        Console.WriteLine("Issue #121: TOÀN BỘ 13 NHÓM KIỂM THỬ CHUẨN HÓA Ô NHẬP SỐ ĐẠT 100% (VIE & ENG, Numpad, Clipboard, SelectAll, Thập phân, Nghiệp vụ).");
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

    private static bool VerifyFormatRules()
    {
        var cases = new (decimal Value, string Expected)[]
        {
            (1000m, "1.000"),
            (10000m, "10.000"),
            (200000m, "200.000"),
            (1000000m, "1.000.000"),
            (123456789m, "123.456.789")
        };

        foreach (var (value, expected) in cases)
        {
            if (MoneyInput.Format(value) != expected
                || !MoneyInput.TryParse(expected, true, out var parsed, out _, "Số tiền")
                || parsed != value)
                return Fail($"Định dạng/parse sai cho {value}: kỳ vọng {expected}.");
        }

        return true;
    }

    private static bool VerifyTypingSequence()
    {
        var text = string.Empty;
        foreach (var (typed, expected) in new (string, string)[]
                 {
                     ("2", "2"), ("20", "20"), ("200", "200"), ("2000", "2.000"),
                     ("20000", "20.000"), ("200000", "200.000")
                 })
        {
            text += typed[^1];
            if (!MoneyInput.TryFormatEditingText(text, text.Length, MoneyInput.GiaTienToiDa,
                    out var formatted, out var caret)
                || formatted != expected
                || caret != formatted.Length)
                return Fail($"Gõ '{text}' kỳ vọng '{expected}', thực tế '{formatted}' (caret {caret}).");
            text = expected;
        }

        if (!MoneyInput.TryParse(text, true, out var value, out _, "Số tiền") || value != 200000m)
            return Fail($"Parse '{text}' phải ra 200000, thực tế {value}.");

        return true;
    }

    private static bool VerifyKeyboardAndPaste()
    {
        // Nhập 1500000 -> 1.500.000
        if (!MoneyInput.TryFormatEditingText("1500000", 7, MoneyInput.GiaTienToiDa,
                out var formatted, out var caret)
            || formatted != "1.500.000"
            || caret != formatted.Length)
            return Fail("Nhập 1500000 phải hiển thị 1.500.000.");

        // Dán từ clipboard có ký hiệu tiền & khoảng trắng
        if (!MoneyInput.TryFormatEditingText(" 1.234.900 ₫ ", 13, MoneyInput.GiaTienToiDa,
                out var pasted, out _)
            || pasted != "1.234.900"
            || !MoneyInput.TryParse(pasted, true, out var pasteValue, out _, "Số tiền")
            || pasteValue != 1234900m)
            return Fail("Dán số từ clipboard sai: " + pasted);

        // Telex: 'd' là ký tự tạm trước khi thành 'đ' → giữ nguyên; khi thành 'đ' → format.
        if (!MoneyInput.TryFormatEditingText("200000d", 7, MoneyInput.GiaTienToiDa,
                out var composing, out var composingCaret)
            || composing != "200000d"
            || composingCaret != 7)
            return Fail("Chuỗi tạm IME tiếng Việt bị ghi đè.");

        if (!MoneyInput.TryFormatEditingText("200000đ", 7, MoneyInput.GiaTienToiDa,
                out var composed, out _)
            || composed != "200.000")
            return Fail("Số có ký hiệu 'đ' sau khi gõ tiếng Việt sai: " + composed);

        if (!MoneyInput.TryFormatEditingText("200000,5", 8, MoneyInput.GiaTienToiDa,
                out var decimalText, out _)
            || decimalText != "200.000,5"
            || !MoneyInput.TryParse(decimalText, true, out var decimalValue, out _, "Số tiền")
            || decimalValue != 200000.5m)
            return Fail("Nhập số thập phân sai: " + decimalText);

        return true;
    }

    /// <summary>
    /// Kiểm thử thực tế bàn phím Tiếng Anh (US), Numpad và Tiếng Việt (cả tắt IME Telex/VNI
    /// lẫn layout Vietnamese chuẩn 0000042a phát sinh ă/â/ê/ô/dấu thanh/đ cho phím D1..D0).
    /// </summary>
    private static bool VerifyVietnameseAndEnglishKeyboardsIdentical()
    {
        var moneyBox = new MoneyTextBox();
        var host = new Window { Content = moneyBox, Width = 300, Height = 100 };
        Layout(host);
        var input = moneyBox.FindControl<TextBox>("Input")!;

        if (InputMethod.GetIsInputMethodEnabled(input))
            return Fail("MoneyTextBox Input phải tắt IME (IsInputMethodEnabled = false) để bộ gõ VIE không giữ preedit.");

        // 1. Gõ "200000" bằng bàn phím Vietnamese layout 0000042a (D2 -> 'â', D0 -> 'đ')
        input.Focus();
        Dispatcher.UIThread.RunJobs();
        input.SelectAll();
        SimulateKeyAndText(input, Key.D2, "â");
        SimulateKeyAndText(input, Key.D0, "đ");
        SimulateKeyAndText(input, Key.D0, "đ");
        SimulateKeyAndText(input, Key.D0, "đ");
        SimulateKeyAndText(input, Key.D0, "đ");
        SimulateKeyAndText(input, Key.D0, "đ");

        if (input.Text != "200.000" || moneyBox.Value != 200000m)
            return Fail($"Bàn phím Vietnamese (0000042a): gõ D2+5xD0 kỳ vọng '200.000' (200000), thực tế '{input.Text}' ({moneyBox.Value}).");

        // 2. Gõ "1500000" bằng Numpad (NumPad1..NumPad0)
        input.SelectAll();
        SimulateKeyAndText(input, Key.NumPad1, "1");
        SimulateKeyAndText(input, Key.NumPad5, "5");
        SimulateKeyAndText(input, Key.NumPad0, "0");
        SimulateKeyAndText(input, Key.NumPad0, "0");
        SimulateKeyAndText(input, Key.NumPad0, "0");
        SimulateKeyAndText(input, Key.NumPad0, "0");
        SimulateKeyAndText(input, Key.NumPad0, "0");

        if (input.Text != "1.500.000" || moneyBox.Value != 1500000m)
            return Fail($"Numpad: gõ 1500000 kỳ vọng '1.500.000' (1500000), thực tế '{input.Text}' ({moneyBox.Value}).");

        // 3. Gõ chữ cái không hợp lệ (ví dụ 'a') phải bị chặn, không làm hỏng giá trị đang nhập
        var textBeforeLetter = input.Text;
        SimulateKeyAndText(input, Key.A, "a");
        if (input.Text != textBeforeLetter || moneyBox.Value != 1500000m)
            return Fail($"Gõ chữ cái 'a' làm hỏng ô số: '{input.Text}'.");

        // 4. Ô số lượng: nhấn '.' trên bàn phím ENG/Numpad phải quy đổi mượt sang ',' chuẩn vi-VN
        var qtyBox = new MoneyTextBox { DinhDangSoLuong = true, Minimum = 0.001m, Maximum = 999999m };
        var qtyHost = new Window { Content = qtyBox, Width = 300, Height = 100 };
        Layout(qtyHost);
        var qtyInput = qtyBox.FindControl<TextBox>("Input")!;
        qtyInput.Focus();
        Dispatcher.UIThread.RunJobs();
        qtyInput.SelectAll();

        SimulateKeyAndText(qtyInput, Key.D1, "ă"); // Vietnamese layout D1 -> 'ă' => '1'
        SimulateKeyAndText(qtyInput, Key.Decimal, ".");
        SimulateKeyAndText(qtyInput, Key.D5, "\u0300"); // Vietnamese layout D5 -> dấu huyền => '5'
        qtyBox.CommitInput();

        if (qtyInput.Text != "1,5" || qtyBox.Value != 1.5m)
            return Fail($"Ô số lượng gõ D1 + Decimal(.) + D5 trên layout VIE kỳ vọng '1,5' (1.5), thực tế '{qtyInput.Text}' ({qtyBox.Value}).");

        return true;
    }

    private static bool VerifyCultureIndependence()
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            foreach (var name in new[] { "en-US", "vi-VN" })
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(name);
                CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(name);

                var moneyText = MoneyInput.Format(1234567.5m);
                var moneyOk = MoneyInput.TryParse("1.234.567,5", true, out var value, out _, "Số tiền");
                var qtyOk = SoLuongFormat.TryParse("1.5", out var qty);
                var qtyBigOk = SoLuongFormat.TryParse("1.000.000", out var qtyBig);
                var qtyText = SoLuongFormat.HienThi(1500m);
                if (moneyText != "1.234.567,50"
                    || !moneyOk
                    || value != 1234567.5m
                    || !qtyOk
                    || qty != 1.5m
                    || !qtyBigOk
                    || qtyBig != 1000000m
                    || qtyText != "1.500")
                    return Fail($"Kết quả đổi theo CultureInfo {name}: format={moneyText}, parse={moneyOk}/{value}, qty={qtyOk}/{qty}, qtyBig={qtyBigOk}/{qtyBig}, qtyText={qtyText}.");
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;
        }

        return true;
    }

    private static bool VerifyLiveFormattingAndPartialEditOnTextBox()
    {
        var box = new TextBox();
        var options = NumericInputBehavior.Money(MoneyInput.GiaTienToiDa, "Số tiền");
        NumericInputBehavior.Attach(box, options);
        var host = new Window { Content = box, Width = 300, Height = 100 };
        Layout(host);

        if (InputMethod.GetIsInputMethodEnabled(box))
            return Fail("TextBox gắn NumericInputBehavior phải tắt IME (IsInputMethodEnabled = false).");

        var text = string.Empty;
        foreach (var c in "200000")
        {
            text += c;
            box.SetCurrentValue(TextBox.TextProperty, text);
            box.CaretIndex = (box.Text ?? string.Empty).Length;
            NumericInputBehavior.FormatLive(box, options);
            Dispatcher.UIThread.RunJobs();
        }

        if (box.Text != "200.000" || box.CaretIndex != box.Text.Length)
            return Fail($"TextBox live format sai: '{box.Text}', caret {box.CaretIndex}.");

        // Chỉnh sửa một phần ở giữa chuỗi
        box.SetCurrentValue(TextBox.TextProperty, "1234900");
        box.CaretIndex = 3;
        NumericInputBehavior.FormatLive(box, options);
        if (box.Text != "1.234.900" || box.CaretIndex != 4)
            return Fail($"Sửa giữa chuỗi sai: '{box.Text}', caret {box.CaretIndex}.");

        // Nhấn Delete ngay trước dấu chấm ("200|.000") phải vượt dấu chấm và xóa đúng chữ số sau dấu chấm ("20.000")
        box.SetCurrentValue(TextBox.TextProperty, "200.000");
        box.CaretIndex = 3;
        box.SelectionStart = 3;
        box.SelectionEnd = 3;
        box.RaiseEvent(new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent,
            Key = Key.Delete,
            Source = box
        });
        Dispatcher.UIThread.RunJobs();
        if (box.Text != "20.000" || box.CaretIndex != 4)
            return Fail($"Delete trước dấu chấm bị kẹt con trỏ: kỳ vọng '20.000' (caret=4), thực tế '{box.Text}' (caret={box.CaretIndex}).");

        // Nhấn Backspace ngay sau dấu chấm ("200.|000") phải vượt dấu chấm và xóa đúng chữ số trước dấu chấm ("20.000")
        box.SetCurrentValue(TextBox.TextProperty, "200.000");
        box.CaretIndex = 4;
        box.SelectionStart = 4;
        box.SelectionEnd = 4;
        box.RaiseEvent(new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent,
            Key = Key.Back,
            Source = box
        });
        Dispatcher.UIThread.RunJobs();
        if (box.Text != "20.000" || box.CaretIndex != 2)
            return Fail($"Backspace sau dấu chấm không vượt dấu chấm: kỳ vọng '20.000' (caret=2), thực tế '{box.Text}' (caret={box.CaretIndex}).");

        // Xóa toàn bộ rồi nhập lại
        box.SetCurrentValue(TextBox.TextProperty, "");
        Dispatcher.UIThread.RunJobs();
        if (box.Text != "")
            return Fail("Xóa toàn bộ dữ liệu không giữ rỗng.");
        box.SetCurrentValue(TextBox.TextProperty, "350000");
        Dispatcher.UIThread.RunJobs();
        if (box.Text != "350.000")
            return Fail($"Nhập lại sau khi xóa sai: '{box.Text}'.");

        if (!NumericInputBehavior.TryCommit("200.000", options, out var value, out var formatted, out _)
            || value != 200000m || formatted != "200.000")
            return Fail("Commit chuỗi đã định dạng sai.");

        return true;
    }

    private static bool VerifySelectAllAndReplace()
    {
        var box = new TextBox { Text = "200.000" };
        var options = NumericInputBehavior.Money(MoneyInput.GiaTienToiDa, "Số tiền");
        NumericInputBehavior.Attach(box, options);
        var host = new Window { Content = box, Width = 300, Height = 100 };
        Layout(host);

        // Focus lần đầu -> bôi đen toàn bộ 200.000 ngay lập tức
        box.Focus();
        Dispatcher.UIThread.RunJobs();

        if (box.SelectionStart != 0 || box.SelectionEnd != "200.000".Length)
            return Fail($"Focus lần đầu không bôi đen: {box.SelectionStart}-{box.SelectionEnd}.");

        // Gõ 350000 thay thế -> 350.000
        SimulateKeyAndText(box, Key.D3, "3");
        SimulateKeyAndText(box, Key.D5, "5");
        SimulateKeyAndText(box, Key.D0, "0");
        SimulateKeyAndText(box, Key.D0, "0");
        SimulateKeyAndText(box, Key.D0, "0");
        SimulateKeyAndText(box, Key.D0, "0");

        if (!NumericInputBehavior.Commit(box, options) || box.Text != "350.000")
            return Fail("Thay thế số cũ bằng 350000 sai: " + box.Text);

        // Khi đang focus, đặt con trỏ vào giữa để sửa một phần -> KHÔNG tự bôi đen lại
        box.CaretIndex = 2;
        box.SelectionStart = 2;
        box.SelectionEnd = 2;
        Dispatcher.UIThread.RunJobs();
        if (box.SelectionStart != 2 || box.SelectionEnd != 2)
            return Fail("Không được tự bôi đen lại khi người dùng đã đặt con trỏ chỉnh sửa một phần.");

        return true;
    }

    private static bool VerifyQuantityAndDecimalPrecision()
    {
        // Kiểm tra định dạng & parse số lượng thập phân: KHÔNG biến "1.5" thành 15, KHÔNG biến "0.125" thành 125, KHÔNG biến "1234.5" thành "1.234.5"
        var qtyOptions = NumericInputBehavior.Quantity(9999999m, "Số lượng");

        if (!NumericInputBehavior.TryCommit("1.5", qtyOptions, out var v15, out var f15, out _)
            || v15 != 1.5m || f15 != "1,5")
            return Fail($"TryCommit số lượng '1.5' sai: value={v15}, formatted='{f15}'.");

        if (!NumericInputBehavior.TryCommit("0.125", qtyOptions, out var v0125, out var f0125, out _)
            || v0125 != 0.125m || f0125 != "0,125")
            return Fail($"TryCommit số lượng '0.125' sai: value={v0125}, formatted='{f0125}'.");

        if (!NumericInputBehavior.TryCommit("1.000.000", qtyOptions, out var v1m, out var f1m, out _)
            || v1m != 1000000m || f1m != "1.000.000")
            return Fail($"TryCommit số lượng '1.000.000' sai: value={v1m}, formatted='{f1m}'.");

        if (!MoneyInput.TryFormatEditingText("1234.5", 6, 9999999m, out var f12345, out _, allowDecimal: true, dotIsDecimal: true)
            || f12345 != "1.234,5")
            return Fail($"Live format '1234.5' cho số lượng sai (phải là '1.234,5'): thực tế '{f12345}'.");

        if (!MoneyInput.TryFormatEditingText("0.125", 5, 9999999m, out var fZeroDec, out _, allowDecimal: true, dotIsDecimal: true)
            || fZeroDec != "0,125")
            return Fail($"Live format '0.125' cho số lượng sai (phải là '0,125'): thực tế '{fZeroDec}'.");

        // Xóa 1 số từ "1.000" bằng Backspace trong ô số lượng -> "100" (KHÔNG biến thành "1,00")
        var qtyTb = new TextBox();
        NumericInputBehavior.Attach(qtyTb, qtyOptions);
        var qtyWin = new Window { Content = qtyTb, Width = 300, Height = 100 };
        Layout(qtyWin);
        qtyTb.Focus();
        qtyTb.SetCurrentValue(TextBox.TextProperty, "1000");
        Dispatcher.UIThread.RunJobs();
        if (qtyTb.Text != "1.000")
            return Fail($"Số lượng '1000' phải hiện '1.000', thực tế '{qtyTb.Text}'.");
        qtyTb.SetCurrentValue(TextBox.TextProperty, "1.00");
        Dispatcher.UIThread.RunJobs();
        if (qtyTb.Text != "100")
            return Fail($"Backspace từ '1.000' phải thành '100', thực tế '{qtyTb.Text}'.");

        // Kiểm tra MoneyTextBox ở chế độ số lượng
        var box = new MoneyTextBox { DinhDangSoLuong = true, Minimum = 0.001m, Maximum = 999999m, Value = 100.5m };
        var host = new Window { Content = box, Width = 300, Height = 100 };
        Layout(host);

        var input = box.FindControl<TextBox>("Input");
        if (input is null || input.Text != "100,5")
            return Fail($"Hiển thị số lượng thập phân sai: '{input?.Text}'.");

        input.Focus();
        box.CommitInput();
        input.SetCurrentValue(TextBox.TextProperty, "1.5");
        box.CommitInput();
        if (box.Value != 1.5m || input.Text != "1,5")
            return Fail($"Số lượng '1.5' phải giữ nguyên 1.5 ('1,5'), thực tế '{input.Text}' ({box.Value}).");

        input.SetCurrentValue(TextBox.TextProperty, "1500");
        box.CommitInput();
        if (box.Value != 1500m || input.Text != "1.500")
            return Fail($"Số lượng 1500 phải hiển thị 1.500, thực tế '{input.Text}' ({box.Value}).");

        return true;
    }

    private static bool VerifyProductAndQuickQuantityScreens()
    {
        // 1. ProductEditorWindow: lưu số thập phân 1.5 cho Tồn kho và số tiền 250.000 / 180.000, tải lại giữ nguyên
        var editor = new ProductEditorWindow { Width = 700, Height = 900 };
        Layout(editor);

        var tenBox = editor.FindControl<TextBox>("TenSanPhamTextBox")!;
        var giaBanBox = editor.FindControl<MoneyTextBox>("GiaBanTextBox")!;
        var giaVonBox = editor.FindControl<MoneyTextBox>("GiaVonTextBox")!;
        var tonKhoBox = editor.FindControl<TextBox>("TonKhoTextBox")!;
        var khachDatBox = editor.FindControl<TextBox>("KhachDatTextBox")!;

        tenBox.SetCurrentValue(TextBox.TextProperty, "Hoa kiểm thử #121");
        giaBanBox.FindControl<TextBox>("Input")!.SetCurrentValue(TextBox.TextProperty, "250000");
        giaVonBox.FindControl<TextBox>("Input")!.SetCurrentValue(TextBox.TextProperty, "180000");
        tonKhoBox.SetCurrentValue(TextBox.TextProperty, "1.5");
        khachDatBox.SetCurrentValue(TextBox.TextProperty, "1200");
        Dispatcher.UIThread.RunJobs();

        var saveBtn = editor.FindControl<Button>("SaveButton")!;
        saveBtn.RaiseEvent(new RoutedEventArgs { RoutedEvent = Button.ClickEvent, Source = saveBtn });
        Dispatcher.UIThread.RunJobs();

        var saved = editor.Product;
        if (saved.GiaBan != 250000m || saved.GiaVon != 180000m || saved.TonKhoExcel != 1.5m || saved.KhachDat != 1200m)
            return Fail($"ProductEditorWindow lưu sai: GiaBan={saved.GiaBan}, GiaVon={saved.GiaVon}, TonKho={saved.TonKhoExcel}, KhachDat={saved.KhachDat}.");

        // Mở lại sản phẩm -> hiển thị chuẩn vi-VN
        var reopened = new ProductEditorWindow(saved) { Width = 700, Height = 900 };
        Layout(reopened);
        if (reopened.FindControl<MoneyTextBox>("GiaBanTextBox")!.FindControl<TextBox>("Input")!.Text != "250.000"
            || reopened.FindControl<MoneyTextBox>("GiaVonTextBox")!.FindControl<TextBox>("Input")!.Text != "180.000"
            || reopened.FindControl<TextBox>("TonKhoTextBox")!.Text != "1,5"
            || reopened.FindControl<TextBox>("KhachDatTextBox")!.Text != "1.200")
            return Fail("ProductEditorWindow tải lại hiển thị định dạng số không khớp.");

        // 2. ChinhSoLuongNhanhWindow: nhập 1.5 phải lưu 1.5m (không phải 15!)
        var quickWin = new ChinhSoLuongNhanhWindow(saved) { Width = 500, Height = 400 };
        Layout(quickWin);
        var quickBox = quickWin.FindControl<TextBox>("SoLuongTextBox")!;
        quickBox.SetCurrentValue(TextBox.TextProperty, "1.5");
        Dispatcher.UIThread.RunJobs();
        quickWin.RaiseEvent(new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent,
            Key = Key.Enter,
            Source = quickBox
        });
        Dispatcher.UIThread.RunJobs();
        if (quickWin.KetQua is null || quickWin.KetQua.SoLuongTonMoi != 1.5m)
            return Fail($"ChinhSoLuongNhanhWindow nhập '1.5' kỳ vọng 1.5m, thực tế {quickWin.KetQua?.SoLuongTonMoi}.");

        return true;
    }

    private static bool VerifySalesImportAndFilterScreens()
    {
        var main = new MainWindow { Width = 1400, Height = 900 };
        Layout(main);
        var vm = (MainWindowViewModel)main.DataContext!;

        // 1. Kiểm tra 4 ô bộ lọc tiền (cho phép để trống, định dạng hàng nghìn khi nhập)
        foreach (var name in new[] { "InvoiceFilterMinTotalBox", "InvoiceFilterMaxTotalBox", "SoQuyLocTienTuBox", "SoQuyLocTienDenBox" })
        {
            var filterBox = main.FindControl<TextBox>(name);
            if (filterBox is null)
                return Fail($"MainWindow thiếu ô lọc tiền {name}.");

            if (InputMethod.GetIsInputMethodEnabled(filterBox))
                return Fail($"Ô lọc {name} phải tắt IME.");

            filterBox.SetCurrentValue(TextBox.TextProperty, "500000");
            Dispatcher.UIThread.RunJobs();
            if (filterBox.Text != "500.000")
                return Fail($"Ô lọc {name} nhập 500000 kỳ vọng '500.000', thực tế '{filterBox.Text}'.");

            filterBox.SetCurrentValue(TextBox.TextProperty, "");
            filterBox.RaiseEvent(new RoutedEventArgs(InputElement.LostFocusEvent, filterBox));
            Dispatcher.UIThread.RunJobs();
            if (ToolTip.GetTip(filterBox) is string tip && !string.IsNullOrWhiteSpace(tip))
                return Fail($"Ô lọc tùy chọn {name} để trống không được báo lỗi tooltip: '{tip}'.");
        }

        // 2. Kiểm tra tính toán Bán hàng/POS: tiền hàng, tiền khách đưa, tiền thối, công nợ
        vm.IsSalesPanelVisible = true;
        var tab = new SaleCartTab { State = new SaleCartDraftState { SoThuTu = 1 }, IsActive = true };
        vm.SaleCartTabs.Clear();
        vm.SaleCartTabs.Add(tab);
        vm.KichHoatCartTab(tab);

        var sp = new SanPham
        {
            Id = 921,
            MaSanPham = "SP121",
            TenSanPham = "Hoa cúc #121",
            DonViTinh = "Bó",
            GiaBan = 100000m,
            TonKho = 5000m
        };
        if (!vm.ThemSanPhamVaoGioHangVoiKetQuaAsync(sp).GetAwaiter().GetResult())
            return Fail("Không thêm được sản phẩm vào giỏ hàng POS.");

        var item = vm.SaleCart[0];
        item.SoLuong = 3m;
        vm.CapNhatTongTienBanHangCommand.Execute(null);
        vm.TienKhachDua = 500000m;
        if (vm.SaleTotal != 300000m || vm.TienThoi != 200000m || vm.TienCongNo != 0m)
            return Fail($"Tính toán POS (tiền thối) sai: Total={vm.SaleTotal}, TienThoi={vm.TienThoi}, CongNo={vm.TienCongNo}.");

        vm.TienKhachDua = 200000m;
        if (vm.TienCongNo != 100000m || vm.TienThoi != 0m)
            return Fail($"Tính toán POS (công nợ) sai: Total={vm.SaleTotal}, TienThoi={vm.TienThoi}, CongNo={vm.TienCongNo}.");

        // 3. Kiểm tra Nhập hàng: số lượng + đơn giá + chi phí khác + đã thanh toán -> công nợ NCC
        vm.PhieuNhapItems.Clear();
        vm.PhieuNhapItems.Add(new ChiTietPhieuNhapHang
        {
            SanPham = sp,
            SoLuong = 10m,
            DonGiaNhap = 100000m
        });
        vm.PhieuNhapChiPhiKhac = 50000m;
        vm.PhieuNhapDaThanhToan = 250000m;
        vm.RecalculatePhieuNhapTongTienHang();
        if (vm.PhieuNhapTongTienHang != 1000000m
            || vm.PhieuNhapTongTienNhap != 1050000m
            || vm.PhieuNhapConNo != 800000m)
            return Fail($"Tính toán Nhập hàng sai: Hang={vm.PhieuNhapTongTienHang}, Nhap={vm.PhieuNhapTongTienNhap}, ConNo={vm.PhieuNhapConNo}.");

        return true;
    }

    private static bool VerifySupplierDebtPaymentWindow()
    {
        // Kiểm thử thực tế cửa sổ Thanh toán công nợ NCC trên CẢ 2 cấu hình bàn phím: English (US) và Vietnamese
        var originalCulture = CultureInfo.CurrentCulture;
        try
        {
            foreach (var mode in new[] { ("en-US", false), ("vi-VN", true) })
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(mode.Item1);
                CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(mode.Item1);

                var window = new ThanhToanCongNoNhaCungCapWindow("NCC01", "Nhà cung cấp test", 1000000m, 0m, "tester")
                {
                    Width = 700,
                    Height = 700
                };
                Layout(window);

                var debtBefore = window.FindControl<TextBlock>("TxtCongNo");
                var amountBox = window.FindControl<TextBox>("TxtSoTienThanhToan");
                var debtAfter = window.FindControl<TextBlock>("TxtCongNoSau");
                if (debtBefore is null || amountBox is null || debtAfter is null)
                    return Fail("Cửa sổ thanh toán công nợ NCC thiếu ô nhập hoặc nhãn công nợ.");

                if (debtBefore.Text != "1.000.000 đ")
                    return Fail($"[{mode.Item1}] Công nợ ban đầu kỳ vọng '1.000.000 đ', thực tế '{debtBefore.Text}'.");

                if (InputMethod.GetIsInputMethodEnabled(amountBox))
                    return Fail("TxtSoTienThanhToan phải tắt IME để bàn phím VIE/ENG cho kết quả giống nhau.");

                amountBox.Focus();
                Dispatcher.UIThread.RunJobs();

                if (mode.Item2)
                {
                    // Bàn phím Vietnamese (0000042a): D2 -> 'â', D0 -> 'đ'
                    SimulateKeyAndText(amountBox, Key.D2, "â");
                    SimulateKeyAndText(amountBox, Key.D0, "đ");
                    SimulateKeyAndText(amountBox, Key.D0, "đ");
                    SimulateKeyAndText(amountBox, Key.D0, "đ");
                    SimulateKeyAndText(amountBox, Key.D0, "đ");
                    SimulateKeyAndText(amountBox, Key.D0, "đ");
                }
                else
                {
                    // Bàn phím English (US): D2 -> '2', D0 -> '0'
                    SimulateKeyAndText(amountBox, Key.D2, "2");
                    SimulateKeyAndText(amountBox, Key.D0, "0");
                    SimulateKeyAndText(amountBox, Key.D0, "0");
                    SimulateKeyAndText(amountBox, Key.D0, "0");
                    SimulateKeyAndText(amountBox, Key.D0, "0");
                    SimulateKeyAndText(amountBox, Key.D0, "0");
                }

                if (amountBox.Text != "200.000")
                    return Fail($"[{mode.Item1}] Cửa sổ NCC: nhập 200000 phải hiện '200.000', thực tế '{amountBox.Text}'.");

                if (debtAfter.Text != "800.000 đ")
                    return Fail($"[{mode.Item1}] Công nợ còn lại (live) kỳ vọng '800.000 đ', thực tế '{debtAfter.Text}'.");

                NumericTextEdit.Commit(amountBox, MoneyInput.GiaTienToiDa, false, "Số tiền thanh toán");
                if (debtAfter.Text != "800.000 đ")
                    return Fail($"[{mode.Item1}] Công nợ còn lại (commit) kỳ vọng '800.000 đ', thực tế '{debtAfter.Text}'.");

                if (!ThanhToanSoTienHopLe(amountBox.Text, out var amount) || amount != 200000m)
                    return Fail($"[{mode.Item1}] Giá trị lưu xuống DB kỳ vọng 200000, thực tế {amount}.");
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalCulture;
        }

        return true;
    }

    private static bool VerifyCustomerDebtAndInvoiceDebtWindows()
    {
        // ThuNoKhachHangWindow
        var khWin = new ThuNoKhachHangWindow("KH01", "Khách test", 1000000m, 0m) { Width = 700, Height = 750 };
        Layout(khWin);
        var khAmount = khWin.FindControl<TextBox>("TxtSoTienThu")!;
        var khAfter = khWin.FindControl<TextBlock>("TxtConNoSauThu")!;
        khAmount.Focus();
        SimulateKeyAndText(khAmount, Key.D2, "â");
        SimulateKeyAndText(khAmount, Key.D0, "đ");
        SimulateKeyAndText(khAmount, Key.D0, "đ");
        SimulateKeyAndText(khAmount, Key.D0, "đ");
        SimulateKeyAndText(khAmount, Key.D0, "đ");
        SimulateKeyAndText(khAmount, Key.D0, "đ");
        if (khAmount.Text != "200.000" || khAfter.Text != "800.000 đ")
            return Fail($"ThuNoKhachHangWindow sai: amount='{khAmount.Text}', after='{khAfter.Text}'.");

        // ThanhToanPhieuNhapWindow (mặc định có sẵn công nợ -> focus phải bôi đen để nhập thay thế)
        var pn = new PhieuNhapHang { TenNhaCungCap = "NCC A", TongTienNhap = 1000000m, DaThanhToan = 0m, ConNo = 1000000m };
        var pnWin = new ThanhToanPhieuNhapWindow(pn) { Width = 600, Height = 650 };
        Layout(pnWin);
        var pnMoney = pnWin.FindControl<MoneyTextBox>("TienThanhToanBox")!;
        var pnInput = pnMoney.FindControl<TextBox>("Input")!;
        if (pnInput.Text != "1.000.000")
            return Fail($"ThanhToanPhieuNhapWindow mặc định kỳ vọng '1.000.000', thực tế '{pnInput.Text}'.");
        pnInput.Focus();
        Dispatcher.UIThread.RunJobs();
        if (pnInput.SelectionStart != 0 || pnInput.SelectionEnd != "1.000.000".Length)
            return Fail("ThanhToanPhieuNhapWindow focus lần đầu phải bôi đen toàn bộ 1.000.000.");

        // ThuNoHoaDonWindow
        var hd = new HoaDon { MaHoaDon = "HD001", KhachCanTra = 1000000m, KhachDaThanhToan = 0m, ConNo = 1000000m };
        var hdWin = new ThuNoHoaDonWindow(hd) { Width = 600, Height = 650 };
        Layout(hdWin);
        var hdMoney = hdWin.FindControl<MoneyTextBox>("TienThuBox")!;
        var hdInput = hdMoney.FindControl<TextBox>("Input")!;
        if (hdInput.Text != "1.000.000")
            return Fail($"ThuNoHoaDonWindow mặc định kỳ vọng '1.000.000', thực tế '{hdInput.Text}'.");

        return true;
    }

    private static bool VerifyNormalTextBoxNotAffected()
    {
        var window = new ThanhToanCongNoNhaCungCapWindow("NCC01", "Nhà cung cấp", 1000000m, 0m, "tester");
        Layout(window);
        var noteBox = window.FindControl<TextBox>("TxtGhiChu")!;
        if (!InputMethod.GetIsInputMethodEnabled(noteBox))
            return Fail("Ô nhập văn bản thông thường (TxtGhiChu) KHÔNG được tắt IME.");

        noteBox.Text = "Ghi chú cũ";
        noteBox.CaretIndex = noteBox.Text.Length;
        noteBox.Focus();
        Dispatcher.UIThread.RunJobs();
        if (noteBox.SelectionStart == 0 && noteBox.SelectionEnd == noteBox.Text.Length)
            return Fail("Ô nhập văn bản thông thường (TxtGhiChu) KHÔNG được tự động SelectAll như ô nhập số.");

        return true;
    }

    private static void SimulateKeyAndText(TextBox box, Key key, string text)
    {
        var keyArgs = new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent,
            Key = key,
            KeyModifiers = KeyModifiers.None,
            Source = box
        };
        box.RaiseEvent(keyArgs);

        var textArgs = new TextInputEventArgs
        {
            RoutedEvent = InputElement.TextInputEvent,
            Text = text,
            Source = box
        };
        box.RaiseEvent(textArgs);
        Dispatcher.UIThread.RunJobs();
    }

    private static bool ThanhToanSoTienHopLe(string? text, out decimal amount)
    {
        amount = 0m;
        if (string.IsNullOrWhiteSpace(text) || text.Contains(','))
            return false;
        return text.Any(char.IsDigit) && MoneyInput.TryParse(text, false, out amount, out _, "Số tiền thanh toán");
    }

    private static void Layout(Control root)
    {
        if (root is Window window)
            window.Show();

        void Apply(Visual visual)
        {
            if (visual is TemplatedControl templated)
                templated.ApplyTemplate();
            if (visual is ContentPresenter presenter)
                presenter.UpdateChild();
            foreach (var child in visual.GetVisualChildren().ToList())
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

    private static bool Fail(string message)
    {
        Console.Error.WriteLine("[Issue 121] " + message);
        return false;
    }
}
