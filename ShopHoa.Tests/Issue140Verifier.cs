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
    public static int RunPaymentInputOnly()
    {
        EnsureApp();
        return VerifyPaymentAmount() && VerifyPaymentAcceptance() ? 0 : 1;
    }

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
            || !VerifyPaymentAmount()
            || !VerifyPaymentAcceptance())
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

        var expected = new[]
        {
            "1", "12", "123", "1.234", "12.345", "123.456",
            "1.234.567", "12.345.678", "123.456.789"
        };

        var index = 0;
        foreach (var (key, text) in new[]
        {
            (Key.D1, "1"), (Key.D2, "2"), (Key.D3, "3"),
            (Key.D4, "4"), (Key.D5, "5"), (Key.D6, "6"),
            (Key.D7, "7"), (Key.D8, "8"), (Key.D9, "9")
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

            if (input.Text != expected[index])
                return Fail($"Text phải format ngay sau phím {index + 1}: kỳ vọng '{expected[index]}', thực tế '{input.Text}'.");

            index++;
        }

        return input.Text == "123.456.789" && box.Value == 123456789m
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

    private static (Window Window, MoneyTextBox Money, TextBox Input) TaoOThuNo()
    {
        var window = new ShopHoa.Views.ThuNoKhachHangWindow("KH", "Khách test", 2_000_000m, 100_000m);
        window.Show();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var money = window.FindControl<MoneyTextBox>("TxtSoTienThu")!;
        var input = money.FindControl<TextBox>("Input")!;
        input.Focus();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        return (window, money, input);
    }

    private static void GoSo(TextBox input, Key key, string text)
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

    private static bool KiemTraO(string ten, MoneyTextBox money, TextBox input, string expectedText, decimal expectedValue)
    {
        if (input.Text != expectedText)
            return Fail($"{ten}: text kỳ vọng '{expectedText}', thực tế '{input.Text}'.");
        if (money.Value != expectedValue)
            return Fail($"{ten}: Value kỳ vọng {expectedValue}, thực tế {money.Value}.");
        return true;
    }

    private static bool VerifyPaymentAcceptance()
    {
        var (window, money, amount) = TaoOThuNo();

        foreach (var digit in "1234")
            GoSo(amount, Key.D0 + (digit - '0'), digit.ToString());
        if (!KiemTraO("Nhập 1234", money, amount, "1.234", 1234m))
            return false;

        foreach (var digit in "567")
            GoSo(amount, Key.D0 + (digit - '0'), digit.ToString());
        if (!KiemTraO("Nhập 1234567", money, amount, "1.234.567", 1234567m))
            return false;

        var expectedBalance = $"{(2_000_000m - 1234567m).ToString("N0", CultureInfo.CurrentCulture)} đ";
        if (window.FindControl<TextBlock>("TxtConNoSauThu")?.Text != expectedBalance)
            return Fail($"Số dư sau thu kỳ vọng '{expectedBalance}', thực tế '{window.FindControl<TextBlock>("TxtConNoSauThu")?.Text}'.");

        amount.CaretIndex = 4;
        amount.SelectionStart = amount.CaretIndex;
        amount.SelectionEnd = amount.CaretIndex;
        amount.RaiseEvent(new KeyEventArgs
        {
            RoutedEvent = InputElement.KeyDownEvent,
            Key = Key.Back,
            KeyModifiers = KeyModifiers.None
        });
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        if (!KiemTraO("Xóa số giữa chuỗi", money, amount, "124.567", 124567m))
            return false;

        DatText(amount, "1.234");
        amount.CaretIndex = 2;
        amount.SelectionStart = 2;
        amount.SelectionEnd = 2;
        GoSo(amount, Key.D9, "9");
        if (!KiemTraO("Chèn số giữa chuỗi", money, amount, "19.234", 19234m))
            return false;

        DatText(amount, "1.234");
        amount.SelectAll();
        foreach (var digit in "250000")
            GoSo(amount, Key.D0 + (digit - '0'), digit.ToString());
        if (!KiemTraO("Ctrl+A thay thế", money, amount, "250.000", 250000m))
            return false;

        DatText(amount, "");
        amount.RaiseEvent(new TextInputEventArgs
        {
            RoutedEvent = InputElement.TextInputEvent,
            Text = " 1.234.900 ₫ "
        });
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        if (!KiemTraO("Dán số tiền", money, amount, "1.234.900", 1234900m))
            return false;

        DatText(amount, "");
        GoSo(amount, Key.D5, "\u0300");
        GoSo(amount, Key.NumPad0, "0");
        if (!KiemTraO("Bàn phím tiếng Việt/UniKey", money, amount, "50", 50m))
            return false;

        return true;
    }

    private static bool VerifyPaymentAmount()
    {
        var window = new ShopHoa.Views.ThuNoKhachHangWindow("KH", "Khách test", 2_000_000m, 100_000m);
        window.Show();
        var money = window.FindControl<ShopHoa.Controls.MoneyTextBox>("TxtSoTienThu")!;
        var amount = money.FindControl<TextBox>("Input")!;
        amount.Focus();

        var expected = new[]
        {
            "1", "12", "123", "1.234", "12.345", "123.456", "1.234.567"
        };
        var index = 0;
        foreach (var (key, digit) in new[]
        {
            (Key.D1, "1"), (Key.D2, "2"), (Key.D3, "3"),
            (Key.D4, "4"), (Key.D5, "5"), (Key.D6, "6"), (Key.D7, "7")
        })
        {
            amount.RaiseEvent(new KeyEventArgs
            {
                RoutedEvent = InputElement.KeyDownEvent,
                Key = key,
                KeyModifiers = KeyModifiers.None
            });
            amount.RaiseEvent(new TextInputEventArgs
            {
                RoutedEvent = InputElement.TextInputEvent,
                Text = digit
            });
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();

            if (amount.Text != expected[index])
                return Fail($"Ô tiền thu sau phím {index + 1} phải là '{expected[index]}', thực tế '{amount.Text}'.");
            var numericValue = decimal.Parse(string.Concat(expected[index].Where(char.IsDigit)), CultureInfo.InvariantCulture);
            if (money.Value != numericValue)
                return Fail($"Value tiền thu chưa cập nhật ngay sau phím {index + 1}.");
            var expectedBalance = $"{(2_000_000m - numericValue).ToString("N0", CultureInfo.CurrentCulture)} đ";
            var actualBalance = window.FindControl<TextBlock>("TxtConNoSauThu")?.Text;
            if (actualBalance != expectedBalance)
                return Fail($"Preview công nợ kỳ vọng '{expectedBalance}', thực tế '{actualBalance}'.");
            index++;
        }

        if (amount.Text != "1.234.567" || money.Value != 1_234_567m)
            return Fail($"Tiền thu phải là '1.234.567'/1234567 trước Enter, thực tế '{amount.Text}'/{money.Value}.");

        return true;
    }
    private static bool Fail(string message)
    {
        Console.WriteLine(message);
        return false;
    }
}
