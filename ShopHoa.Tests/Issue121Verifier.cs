using System;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ShopHoa.Controls;
using ShopHoa.Helpers;
using ShopHoa.Views;

namespace ShopHoa.Tests;

/// <summary>
/// Issue #121: chuẩn hóa toàn bộ ô nhập số (tiền/số lượng) về một cơ chế dùng chung.
/// Kiểm thử định dạng hàng nghìn theo thời gian gõ, bôi đen khi focus, thay thế
/// giá trị cũ, dán từ clipboard, thập phân, IME tiếng Việt, Numpad và độc lập CultureInfo.
/// </summary>
internal static class Issue121Verifier
{
    public static int Run()
    {
        EnsureApp();

        if (!VerifyFormatRules()
            || !VerifyTypingSequence()
            || !VerifyKeyboardAndPaste()
            || !VerifyCultureIndependence()
            || !VerifyLiveFormattingOnTextBox()
            || !VerifySelectAllAndReplace()
            || !VerifyQuantityMode()
            || !VerifySupplierDebtPaymentWindow())
        {
            return 1;
        }

        Console.WriteLine("Issue #121: mọi ô nhập số dùng chung một cơ chế format/parse, bôi đen khi focus và không đổi giá trị theo bàn phím.");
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
        // Bàn phím số phía trên và Numpad sinh cùng ký tự '0'..'9' → cùng kết quả.
        if (!MoneyInput.TryFormatEditingText("1500000", 7, MoneyInput.GiaTienToiDa,
                out var formatted, out var caret)
            || formatted != "1.500.000"
            || caret != formatted.Length)
            return Fail("Nhập 1500000 phải hiển thị 1.500.000.");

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
                var qtyText = SoLuongFormat.HienThi(1500m);
                if (moneyText != "1.234.567,50"
                    || !moneyOk
                    || value != 1234567.5m
                    || !qtyOk
                    || qty != 1.5m
                    || qtyText != "1.500")
                    return Fail($"Kết quả đổi theo CultureInfo {name}: format={moneyText}, parse={moneyOk}/{value}, qty={qtyOk}/{qty}, qtyText={qtyText}.");
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;
        }

        return true;
    }

    private static bool VerifyLiveFormattingOnTextBox()
    {
        var box = new TextBox();
        NumericInputBehavior.Attach(box, NumericInputBehavior.Money(MoneyInput.GiaTienToiDa, "Số tiền"));
        var host = new Window { Content = box, Width = 300, Height = 100 };
        Layout(host);

        var text = string.Empty;
        foreach (var c in "200000")
        {
            text += c;
            box.SetCurrentValue(TextBox.TextProperty, text);
            box.CaretIndex = box.Text.Length;
            NumericInputBehavior.FormatLive(box, NumericInputBehavior.Money(MoneyInput.GiaTienToiDa, "Số tiền"));
            Dispatcher.UIThread.RunJobs();
        }

        if (box.Text != "200.000" || box.CaretIndex != box.Text.Length)
            return Fail($"TextBox live format sai: '{box.Text}', caret {box.CaretIndex}.");

        box.SetCurrentValue(TextBox.TextProperty, "1234900");
        box.CaretIndex = 3;
        NumericInputBehavior.FormatLive(box, NumericInputBehavior.Money(MoneyInput.GiaTienToiDa, "Số tiền"));
        if (box.Text != "1.234.900" || box.CaretIndex != 4)
            return Fail($"Sửa giữa chuỗi sai: '{box.Text}', caret {box.CaretIndex}.");

        if (!NumericInputBehavior.TryCommit("200.000", NumericInputBehavior.Money(MoneyInput.GiaTienToiDa, "Số tiền"),
                out var value, out var formatted, out _) || value != 200000m || formatted != "200.000")
            return Fail("Commit chuỗi đã định dạng sai.");

        return true;
    }

    private static bool VerifySelectAllAndReplace()
    {
        var box = new TextBox { Text = "200.000" };
        NumericInputBehavior.Attach(box, NumericInputBehavior.Money(MoneyInput.GiaTienToiDa, "Số tiền"));
        var host = new Window { Content = box, Width = 300, Height = 100 };
        Layout(host);

        box.Focus();
        Dispatcher.UIThread.RunJobs();

        if (box.SelectionStart != 0 || box.SelectionEnd != "200.000".Length)
            return Fail($"Focus lần đầu không bôi đen: {box.SelectionStart}-{box.SelectionEnd}.");

        box.SetCurrentValue(TextBox.TextProperty, "350000");
        Dispatcher.UIThread.RunJobs();
        if (!NumericInputBehavior.Commit(box, NumericInputBehavior.Money(MoneyInput.GiaTienToiDa, "Số tiền"))
            || box.Text != "350.000")
            return Fail("Thay thế số cũ bằng 350000 sai: " + box.Text);

        return true;
    }

    private static bool VerifyQuantityMode()
    {
        var box = new MoneyTextBox { DinhDangSoLuong = true, Minimum = 0.001m, Maximum = 99999m, Value = 100.5m };
        var host = new Window { Content = box, Width = 300, Height = 100 };
        Layout(host);

        var input = box.FindControl<TextBox>("Input");
        if (input is null || input.Text != "100,5")
            return Fail($"Hiển thị số lượng thập phân sai: '{input?.Text}'.");

        input.Focus();
        box.CommitInput();
        input.SetCurrentValue(TextBox.TextProperty, "1.5");
        box.CommitInput();
        if (box.Value != 1.5m)
            return Fail($"Số lượng '1.5' phải giữ nguyên 1.5, thực tế {box.Value}.");

        input.SetCurrentValue(TextBox.TextProperty, "1500");
        box.CommitInput();
        if (box.Value != 1500m || input.Text != "1.500")
            return Fail($"Số lượng 1500 phải hiển thị 1.500, thực tế '{input.Text}' ({box.Value}).");

        return true;
    }

    private static bool VerifySupplierDebtPaymentWindow()
    {
        var window = new ThanhToanCongNoNhaCungCapWindow("", "Nhà cung cấp test", 1000000m, 0m, "tester")
        {
            Width = 700,
            Height = 700
        };
        Layout(window);

        var amountBox = window.FindControl<TextBox>("TxtSoTienThanhToan");
        var debtAfter = window.FindControl<TextBlock>("TxtCongNoSau");
        if (amountBox is null || debtAfter is null)
            return Fail("Cửa sổ thanh toán công nợ NCC thiếu ô nhập hoặc nhãn công nợ.");

        var text = string.Empty;
        foreach (var c in "200000")
        {
            text += c;
            amountBox.SetCurrentValue(TextBox.TextProperty, text);
            Dispatcher.UIThread.RunJobs();
        }

        if (amountBox.Text != "200.000")
            return Fail($"Cửa sổ NCC: nhập 200000 phải hiện 200.000, thực tế '{amountBox.Text}'.");

        NumericTextEdit.Commit(amountBox, MoneyInput.GiaTienToiDa, false, "Số tiền thanh toán");
        if (debtAfter.Text != "800.000 đ")
            return Fail($"Công nợ còn lại kỳ vọng '800.000 đ', thực tế '{debtAfter.Text}'.");

        if (!ThanhToanSoTienHopLe(amountBox.Text, out var amount) || amount != 200000m)
            return Fail($"Giá trị lưu xuống DB kỳ vọng 200000, thực tế {amount}.");

        return true;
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
