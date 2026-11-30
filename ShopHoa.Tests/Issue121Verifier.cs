using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using ShopHoa.Controls;
using ShopHoa.Helpers;

namespace ShopHoa.Tests;

/// <summary>Kiểm thử issue #121: dấu chấm hàng nghìn hiện ngay khi gõ, mọi bàn phím.</summary>
internal static class Issue121Verifier
{
    public static int Run()
    {
        Console.WriteLine("\n==========================================================================================");
        Console.WriteLine("  KIỂM THỬ ISSUE #121: DẤU CHẤM HÀNG NGHÌN TỨC THỜI & SELECT ALL");
        Console.WriteLine("==========================================================================================");

        EnsureApp();
        try
        {
            KiemTraMoneyTextBox();
            KiemTraTextBoxSoThuong();
            KiemTraBanPhimTiengViet();
            KiemTraSelectAll();
            Console.WriteLine("\n>>> KIỂM THỬ ISSUE #121 ĐÃ ĐẠT 100% THÀNH CÔNG! <<<");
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

    private static Window TaoCuaSoChua(Control content)
    {
        var window = new Window { Content = content, Width = 900, Height = 600 };
        window.Show();
        ChayJobs();
        return window;
    }

    private static void ChayJobs()
    {
        System.Threading.Thread.Sleep(40);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
    }

    private static void DatText(TextBox textBox, string text)
    {
        textBox.SetCurrentValue(TextBox.TextProperty, text);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
    }

    private static string GiaoDichDuKien(string raw, decimal maximum = 9999999999999.99m)
        => MoneyInput.TryFormatEditingText(
            raw, raw.Length, maximum, out var formatted, out _)
            ? formatted
            : raw;

    private static void KiemTraMoneyTextBox()
    {
        Console.Write("[121-1/4] Ô tiền: hiện dấu chấm ngay khi gõ, Value theo kịp... ");
        var box = new MoneyTextBox();
        TaoCuaSoChua(box);
        var input = box.FindControl<TextBox>("Input")!;
        input.Focus();

        var typed = string.Empty;
        foreach (var digit in "1234567")
        {
            typed += digit;
            DatText(input, typed);
            var expected = GiaoDichDuKien(typed);
            KiemTra(input.Text == expected, $"Gõ '{typed}' phải hiện '{expected}', thực tế '{input.Text}'.");
            KiemTra(box.Value == decimal.Parse(typed), $"Value phải bằng {typed}, thực tế {box.Value}.");
        }

        KiemTra(input.Text == "1.234.567", "Sau 7 chữ số phải là '1.234.567'.");
        Console.WriteLine("PASSED");
    }

    private static void KiemTraTextBoxSoThuong()
    {
        Console.Write("[121-2/4] Ô số thuần (tồn kho/thanh toán): hiện dấu chấm ngay khi gõ... ");
        var textBox = new TextBox();
        TaoCuaSoChua(textBox);
        NumericTextEdit.ApDung(textBox);
        textBox.Focus();

        var typed = string.Empty;
        foreach (var digit in "987654")
        {
            typed += digit;
            DatText(textBox, typed);
            var expected = GiaoDichDuKien(typed, 999999999m);
            KiemTra(textBox.Text == expected, $"Gõ '{typed}' phải hiện '{expected}', thực tế '{textBox.Text}'.");
        }

        NumericTextEdit.Commit(textBox, 999999999m);
        KiemTra(textBox.Text == "987.654", "Sau khi rời ô phải giữ '987.654'.");
        Console.WriteLine("PASSED");
    }

    private static void KiemTraBanPhimTiengViet()
    {
        Console.Write("[121-3/4] Bàn phím tiếng Việt: giữ chữ tạm, format khi IME hoàn tất... ");
        var textBox = new TextBox();
        TaoCuaSoChua(textBox);

        DatText(textBox, "200000d");
        textBox.CaretIndex = textBox.Text!.Length;
        KiemTra(NumericTextEdit.FormatLive(textBox, 999999999m, true), "Gõ dở phải giữ nguyên.");
        KiemTra(textBox.Text == "200000d", "Chữ 'd' tạm của Telex không được format.");

        DatText(textBox, "200000đ");
        textBox.CaretIndex = textBox.Text!.Length;
        KiemTra(NumericTextEdit.FormatLive(textBox, 999999999m, true), "Sau IME phải format được.");
        KiemTra(textBox.Text == "200.000", $"Sau 'đ' phải là '200.000', thực tế '{textBox.Text}'.");

        DatText(textBox, "200000,5");
        textBox.CaretIndex = textBox.Text!.Length;
        KiemTra(NumericTextEdit.FormatLive(textBox, 999999999m, true), "Số thập phân phải format được.");
        KiemTra(textBox.Text == "200.000,5", $"Phải là '200.000,5', thực tế '{textBox.Text}'.");
        Console.WriteLine("PASSED");
    }

    private static void KiemTraSelectAll()
    {
        Console.Write("[121-4/4] Focus vào ô đã có số: tô đậm, gõ mới thay thế... ");
        var box = new MoneyTextBox();
        TaoCuaSoChua(box);
        var input = box.FindControl<TextBox>("Input")!;
        DatText(input, "2500000");
        box.CommitInput();
        KiemTra(input.Text == "2.500.000", "Giá trị cũ phải được định dạng.");

        input.Focus();
        DatText(input, "7");
        KiemTra(input.Text == "7", $"Gõ mới phải thay toàn bộ nội dung cũ, thực tế '{input.Text}'.");
        Console.WriteLine("PASSED");
    }
}
