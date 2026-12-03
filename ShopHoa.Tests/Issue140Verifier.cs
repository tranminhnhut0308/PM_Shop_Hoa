using System;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using ShopHoa.Controls;
using ShopHoa.Helpers;

namespace ShopHoa.Tests;

/// <summary>
/// Issue #140: kiểm tra không mất chữ số khi gõ liên tục vào các ô nhập số.
/// Mô phỏng đúng chuỗi TextChanged -> Binding -> SyncFromValue bằng control thật.
/// </summary>
internal static class Issue140Verifier
{
    public static bool Run()
    {
        EnsureApp();

        if (!VerifyParseAndFormat()
            || !VerifyContinuousTyping()
            || !VerifySelectAllAndEditing()
            || !VerifyCommitOnLeave()
            || !VerifyBindingDoesNotOverwrite()
            || !VerifyFocusCycleAndPartialEdit()
            || !VerifyDecimalQuantity()
            || !VerifyProductEditorNumbers()
            || !VerifyWindowsKeyDownAndTextInputAreNotDuplicated()
            || !VerifyPaymentAmount())
        {
            return false;
        }

        Console.WriteLine("Issue #140: gõ liên tục, Ctrl+A, Backspace/Delete, rời ô và binding không làm mất chữ số.");
        return true;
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
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static void DatText(TextBox textBox, string text)
    {
        textBox.SetCurrentValue(TextBox.TextProperty, text);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
    }

    private static string DinhDangKhiGo(string raw)
    {
        return MoneyInput.TryFormatEditingText(raw, raw.Length, MoneyInput.GiaTienToiDa,
            out var formatted, out _)
            ? formatted
            : raw;
    }

    private static bool VerifyParseAndFormat()
    {
        var cases = new (string Text, decimal Value, string Formatted)[]
        {
            ("100000", 100000m, "100.000"),
            ("1500000", 1500000m, "1.500.000"),
            ("123456789", 123456789m, "123.456.789")
        };

        foreach (var (text, value, formatted) in cases)
        {
            if (!MoneyInput.TryParse(text, false, out var parsed, out _) || parsed != value)
                return Fail($"Không đọc đúng '{text}'.");
            if (MoneyInput.Format(parsed) != formatted)
                return Fail($"'{text}' phải hiển thị '{formatted}', thực tế '{MoneyInput.Format(parsed)}'.");
        }

        return true;
    }

    private static bool VerifyContinuousTyping()
    {
        var box = new MoneyTextBox();
        var window = TaoCuaSoChua(box);
        var input = box.FindControl<TextBox>("Input")!;
        input.Focus();

        var typed = string.Empty;
        foreach (var digit in "123456789")
        {
            typed += digit;
            DatText(input, typed);
            if (input.Text != DinhDangKhiGo(typed))
                return Fail($"Mất chữ số sau khi gõ '{typed}': thực tế '{input.Text}'.");
            if (box.Value != decimal.Parse(typed, CultureInfo.InvariantCulture))
                return Fail($"Value phải theo kịp chuỗi đang gõ '{typed}', thực tế {box.Value}.");
        }

        return true;
    }

    private static bool VerifySelectAllAndEditing()
    {
        var box = new MoneyTextBox();
        var window = TaoCuaSoChua(box);
        var input = box.FindControl<TextBox>("Input")!;
        input.Focus();
        DatText(input, "123456789");
        input.SelectAll();
        if (input.SelectedText != "123.456.789")
            return Fail("Ctrl+A phải chọn toàn bộ nội dung ô tiền.");

        DatText(input, "1500000");
        if (input.Text != "1.500.000")
            return Fail("Thay thế toàn bộ bằng Ctrl+A bị ghi đè.");

        input.CaretIndex = 4;
        DatText(input, "1509000");
        if (input.Text != "1.509.000")
            return Fail("Sửa giữa chuỗi đang nhập bị ghi đè.");

        DatText(input, "15000");
        if (input.Text != "15.000")
            return Fail("Backspace/Delete (xóa bớt chữ số) bị ghi đè.");

        return true;
    }

    private static bool VerifyCommitOnLeave()
    {
        var box = new MoneyTextBox();
        var window = TaoCuaSoChua(box);
        var input = box.FindControl<TextBox>("Input")!;
        input.Focus();
        DatText(input, "1500000");

        box.CommitInput();

        if (box.Value != 1500000m || input.Text != "1.500.000")
            return Fail($"Rời ô phải lưu 1.500.000, thực tế Value={box.Value}, Text='{input.Text}'.");

        return true;
    }

    private static bool VerifyWindowsKeyDownAndTextInputAreNotDuplicated()
    {
        var box = new MoneyTextBox();
        var window = TaoCuaSoChua(box);
        var input = box.FindControl<TextBox>("Input")!;
        input.Focus();

        foreach (var (key, text) in new[]
        {
            (Key.D1, "1"), (Key.D0, "0"), (Key.D0, "0"),
            (Key.D0, "0"), (Key.D0, "0"), (Key.D0, "0")
        })
        {
            input.RaiseEvent(new KeyEventArgs
            {
                RoutedEvent = InputElement.KeyDownEvent,
                Key = key,
                KeyModifiers = KeyModifiers.None
            });
            input.RaiseEvent(new TextInputEventArgs
            {
                RoutedEvent = InputElement.TextInputEvent,
                Text = text
            });
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        }

        return input.Text == "100.000" && box.Value == 100000m
            ? true
            : Fail($"Chuỗi KeyDown + TextInput bị nhân đôi: Text='{input.Text}', Value={box.Value}.");
    }

    private static bool VerifyBindingDoesNotOverwrite()
    {
        var box = new MoneyTextBox();
        var window = TaoCuaSoChua(box);
        var input = box.FindControl<TextBox>("Input")!;
        input.Focus();
        DatText(input, "123456");

        if (!input.IsFocused)
            return Fail("Không thiết lập được focus cho ô tiền trong môi trường kiểm thử.");
        box.Value = 999m;
        if (input.Text != "123.456")
            return Fail($"Binding/VM đổi Value lúc đang gõ không được ghi đè Text, thực tế '{input.Text}'.");

        box.CommitInput();
        if (box.Value != 123456m)
            return Fail("Sau khi rời ô, giá trị người gõ phải thắng giá trị binding cũ.");

        return true;
    }

    private static bool VerifyFocusCycleAndPartialEdit()
    {
        var box = new MoneyTextBox();
        var window = TaoCuaSoChua(box);
        var input = box.FindControl<TextBox>("Input")!;
        DatText(input, "100000");
        box.CommitInput();

        input.Focus();
        if (input.Text != "100.000")
            return Fail("Focus lại phải thấy số đã định dạng.");

        var edited = input.Text!.Remove(4, 1).Insert(4, "5");
        DatText(input, edited);
        if (input.Text != edited)
            return Fail("Chỉnh sửa một phần sau khi focus lại bị ghi đè.");

        box.CommitInput();
        if (box.Value <= 0m)
            return Fail("Giá trị sau khi chỉnh sửa một phần phải được cập nhật.");

        return true;
    }

    private static bool VerifyDecimalQuantity()
    {
        if (!SoLuongFormat.TryParse("1.5", out var motNam) || Math.Abs(motNam - 1.5m) > 0.0001m)
            return Fail("Số lượng thập phân '1.5' phải giữ nguyên phần thập phân.");
        if (!SoLuongFormat.TryParse("1,5", out var motPhay) || Math.Abs(motPhay - 1.5m) > 0.0001m)
            return Fail("Số lượng thập phân '1,5' phải giữ nguyên phần thập phân.");
        if (!SoLuongFormat.TryParse("100000", out var tramNghin) || tramNghin != 100000m)
            return Fail("Số lượng nguyên lớn phải đọc đúng 100000.");

        return true;
    }

    private static bool VerifyProductEditorNumbers()
    {
        var window = new ShopHoa.Views.ProductEditorWindow();
        window.Show();
        var tonKho = window.FindControl<TextBox>("TonKhoTextBox")!;
        tonKho.Focus();

        var typed = string.Empty;
        foreach (var digit in "123456")
        {
            typed += digit;
            DatText(tonKho, typed);
            if (tonKho.Text != typed)
                return Fail($"Ô tồn kho mất chữ số khi gõ '{typed}': '{tonKho.Text}'.");
        }

        NumericTextEdit.Commit(tonKho);
        if (tonKho.Text != "123.456")
            return Fail($"Tồn kho sau rời ô phải là '123.456', thực tế '{tonKho.Text}'.");

        return true;
    }

        private static bool VerifyPaymentAmount()
    {
        var window = new ShopHoa.Views.ThuNoKhachHangWindow("KH", "Khách test", 0m, 0m);
        window.Show();
        var money = window.FindControl<ShopHoa.Controls.MoneyTextBox>("TxtSoTienThu")!;
        var amount = money.FindControl<TextBox>("Input")!;
        amount.Focus();

        var typed = string.Empty;
        foreach (var digit in "1500000")
        {
            typed += digit;
            DatText(amount, typed);
            var expected = DinhDangKhiGo(typed);
            if (amount.Text != expected)
                return Fail($"Ô tiền thu phải định dạng real-time '{expected}', thực tế '{amount.Text}'.");
        }

        money.CommitInput();
        if (amount.Text != "1.500.000" || money.Value != 1_500_000m)
            return Fail($"Tiền thu sau commit phải là '1.500.000'/1500000, thực tế '{amount.Text}'/{money.Value}.");

        return true;
    }
private static bool Fail(string message)
    {
        Console.WriteLine(message);
        return false;
    }
}
