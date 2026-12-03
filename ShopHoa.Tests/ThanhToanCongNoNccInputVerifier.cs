using System;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using ShopHoa.Helpers;
using ShopHoa.Models;
using ShopHoa.Views;

namespace ShopHoa.Tests;

internal static class ThanhToanCongNoNccInputVerifier
{
    private const decimal CongNo = 1_000_000m;

    public static bool Run()
    {
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("vi-VN");
        try
        {
            return Chay();
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    private static bool Chay()
    {
        if (Application.Current is null)
        {
            AppBuilder.Configure<App>()
                .UseHeadless(new AvaloniaHeadlessPlatformOptions())
                .SetupWithoutStarting();
        }

        if (!VerifyKeyboard("Bàn phím ENG", Key.D2, "2", Key.D0, "0", false)
            || !VerifyKeyboard("Bàn phím VIE (0000042a)", Key.D2, "â", Key.D0, "đ", false)
            || !VerifyKeyboard("Numpad", Key.NumPad2, "2", Key.NumPad0, "0", false)
            || !VerifyLettersBlocked()
            || !VerifyTextInputFallback()
            || !VerifyRequiredAmounts()
            || !VerifyDeleteAndRetype()
            || !VerifyLargeAmount()
            || !VerifyConfirm())
        {
            return false;
        }

        Console.WriteLine("Thanh toán công nợ NCC: nhập số tiền bằng ENG/VIE/Numpad, xóa-nhập lại, hàng nghìn và lưu decimal đều đạt.");
        return true;
    }

    private static bool VerifyKeyboard(string ten, Key keyDau, string textDau, Key keyCuoi, string textCuoi, bool checkButton)
    {
        var (window, box) = MoCuaSo();
        try
        {
            box.Focus();
            Jobs();

            Go(box, keyDau, textDau);
            for (var i = 0; i < 5; i++)
                Go(box, keyCuoi, textCuoi);

            if (box.Text != "200.000")
                return Fail($"[{ten}] Gõ 200000 kỳ vọng '200.000', thực tế '{box.Text}'.");

            Go(box, Key.Enter, null);
            if (box.Text != "200.000")
                return Fail($"[{ten}] Sau commit kỳ vọng '200.000', thực tế '{box.Text}'.");

            var conNoSau = window.FindControl<TextBlock>("TxtCongNoSau")!;
            if (conNoSau.Text != "800.000 đ")
                return Fail($"[{ten}] Công nợ sau kỳ vọng '800.000 đ', thực tế '{conNoSau.Text}'.");

            return true;
        }
        finally
        {
            window.Close();
        }
    }

    private static bool VerifyLettersBlocked()
    {
        var (window, box) = MoCuaSo();
        try
        {
            box.Focus();
            Jobs();
            Go(box, Key.A, "a");
            Go(box, Key.B, "b");
            if (!string.IsNullOrEmpty(box.Text))
                return Fail($"Chữ cái phải bị chặn, thực tế '{box.Text}'.");

            Go(box, Key.D5, "5");
            if (box.Text != "5")
                return Fail($"Sau chữ cái bị chặn vẫn phải gõ được số, thực tế '{box.Text}'.");
            return true;
        }
        finally
        {
            window.Close();
        }
    }

    private static bool VerifyDeleteAndRetype()
    {
        var (window, box) = MoCuaSo();
        try
        {
            box.Focus();
            Jobs();
            Go(box, Key.D1, "1");
            Go(box, Key.D2, "2");
            Go(box, Key.D3, "3");
            if (box.Text != "123")
                return Fail($"Nhập ban đầu kỳ vọng '123', thực tế '{box.Text}'.");

            box.SelectAll();
            Go(box, Key.D2, "2");
            for (var i = 0; i < 5; i++)
                Go(box, Key.D0, "0");

            if (box.Text != "200.000")
                return Fail($"Xóa và nhập lại kỳ vọng '200.000', thực tế '{box.Text}'.");

            Go(box, Key.Enter, null);
            if (!MoneyInput.TryParse(box.Text, false, out var value, out _) || value != 200000m)
                return Fail($"Giá trị decimal sau commit sai: '{box.Text}' -> {value}.");
            return true;
        }
        finally
        {
            window.Close();
        }
    }

    private static bool VerifyTextInputFallback()
    {
        var (window, box) = MoCuaSo();
        try
        {
            box.Focus();
            Jobs();

            // Mô phỏng đường TextInput của Win32 khi KeyDown đã bị native/IME xử lý.
            foreach (var digit in "2500000")
            {
                box.RaiseEvent(new TextInputEventArgs
                {
                    Text = digit.ToString(),
                    RoutedEvent = InputElement.TextInputEvent,
                    Source = box
                });
            }

            if (box.Text != "2.500.000")
                return Fail($"TextInput fallback kỳ vọng '2.500.000', thực tế '{box.Text}'.");

            box.RaiseEvent(new RoutedEventArgs(InputElement.LostFocusEvent, box));
            if (box.Text != "2.500.000")
                return Fail($"TextInput fallback sau LostFocus kỳ vọng '2.500.000', thực tế '{box.Text}'.");

            if (!MoneyInput.TryParse(box.Text, false, out var value, out _) || value != 2_500_000m)
                return Fail($"TextInput fallback lưu decimal sai: {value}.");

            return true;
        }
        finally
        {
            window.Close();
        }
    }

    private static bool VerifyRequiredAmounts()
    {
        foreach (var expected in new[] { "100000", "2500000" })
        {
            var (window, box) = MoCuaSo();
            try
            {
                box.Focus();
                Jobs();
                foreach (var digit in expected)
                    Go(box, Key.D0 + (digit - '0'), digit.ToString());

                var expectedDisplay = MoneyInput.Format(decimal.Parse(expected, CultureInfo.InvariantCulture));
                if (box.Text != expectedDisplay)
                    return Fail($"Nhập {expected} kỳ vọng '{expectedDisplay}', thực tế '{box.Text}'.");

                Go(box, Key.Enter, null);
                if (!MoneyInput.TryParse(box.Text, false, out var value, out _)
                    || value != decimal.Parse(expected, CultureInfo.InvariantCulture))
                {
                    return Fail($"Nhập {expected} lưu decimal sai: '{box.Text}' -> {value}.");
                }
            }
            finally
            {
                window.Close();
            }
        }

        return true;
    }

    private static bool VerifyLargeAmount()
    {
        var (window, box) = MoCuaSo();
        try
        {
            box.Focus();
            Jobs();
            foreach (var digit in "1500000")
                Go(box, Key.D0 + (digit - '0'), digit.ToString());

            if (box.Text != "1.500.000")
                return Fail($"Số lớn khi gõ kỳ vọng '1.500.000', thực tế '{box.Text}'.");

            Go(box, Key.Enter, null);
            if (box.Text != "1.500.000")
                return Fail($"Số lớn sau commit kỳ vọng '1.500.000', thực tế '{box.Text}'.");

            if (!MoneyInput.TryParse(box.Text, false, out var value, out _) || value != 1_500_000m)
                return Fail($"Parse '1.500.000' sai: {value}.");
            return true;
        }
        finally
        {
            window.Close();
        }
    }

    private static bool VerifyConfirm()
    {
        var (window, box) = MoCuaSo();
        try
        {
            box.Focus();
            Jobs();
            Go(box, Key.D2, "2");
            for (var i = 0; i < 5; i++)
                Go(box, Key.D0, "0");
            Go(box, Key.Enter, null);

            var nutXacNhan = window.GetVisualDescendants()
                .OfType<Button>()
                .FirstOrDefault(b => b.Content is string s && s.Contains("Xác nhận"));
            if (nutXacNhan is null)
                return Fail("Không tìm thấy nút xác nhận thanh toán.");

            nutXacNhan.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Jobs();

            var dialogResult = typeof(Window)
                .GetField("_dialogResult", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.GetValue(window);
            if (dialogResult is not ThanhToanCongNoNhaCungCapYeuCau request)
                return Fail("Xác nhận không trả về yêu cầu thanh toán.");
            if (request.SoTien != 200000m)
                return Fail($"Số tiền lưu xuống kỳ vọng 200000, thực tế {request.SoTien}.");
            if (request.PhuongThuc != "TIEN_MAT")
                return Fail($"Phương thức mặc định sai: {request.PhuongThuc}.");
            return true;
        }
        finally
        {
            window.Close();
        }
    }

    private static (Window Window, TextBox Box) MoCuaSo()
    {
        var window = new ThanhToanCongNoNhaCungCapWindow(
            "NCC01", "Nhà cung cấp test", CongNo, 0m, "tester")
        {
            Width = 600,
            Height = 700
        };
        window.Show();
        Jobs();
        var box = window.FindControl<TextBox>("TxtSoTienThanhToan")
                  ?? throw new InvalidOperationException("Thiếu TxtSoTienThanhToan.");
        return (window, box);
    }

    private static void Go(TextBox box, Key key, string? text)
    {
        var keyArgs = new KeyEventArgs
        {
            Key = key,
            KeyModifiers = KeyModifiers.None,
            RoutedEvent = InputElement.KeyDownEvent,
            Source = box
        };
        box.RaiseEvent(keyArgs);
        if (!keyArgs.Handled && text is not null)
        {
            box.RaiseEvent(new TextInputEventArgs
            {
                Text = text,
                RoutedEvent = InputElement.TextInputEvent,
                Source = box
            });
        }
        Jobs();
    }

    private static void Jobs()
    {
        for (var i = 0; i < 3; i++)
        {
            System.Threading.Thread.Sleep(30);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        }
    }

    private static bool Fail(string message)
    {
        Console.WriteLine("[Thanh toán công nợ NCC] " + message);
        return false;
    }
}
