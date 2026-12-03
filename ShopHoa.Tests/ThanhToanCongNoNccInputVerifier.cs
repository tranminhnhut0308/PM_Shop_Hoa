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

        if (!VerifyKeyboard("Ban phim ENG", Key.D2, "2", Key.D0, "0", false)
            || !VerifyKeyboard("Ban phim VIE (0000042a)", Key.D2, "2", Key.D0, "0", false)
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

        Console.WriteLine("Thanh toan cong no NCC: nhap so tien realtime, format hang nghin, xoa/nhap lai, luu decimal dat.");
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
                return Fail($"[{ten}] Go 200000 ky vong '200.000', thuc te '{box.Text}'.");

            Go(box, Key.Enter, null);
            if (box.Text != "200.000")
                return Fail($"[{ten}] Sau commit ky vong '200.000', thuc te '{box.Text}'.");

            var conNoSau = window.FindControl<TextBlock>("TxtCongNoSau")!;
            if (conNoSau.Text?.Replace("₫","đ") != "800.000 đ")
                return Fail($"[{ten}] Cong no sau ky vong '800.000 đ', thuc te '{conNoSau.Text}'.");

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
                return Fail($"Chu cai phai bi chan, thuc te '{box.Text}'.");

            Go(box, Key.D5, "5");
            if (box.Text != "5")
                return Fail($"Sau chu cai bi chan van phai go duoc so, thuc te '{box.Text}'.");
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
                return Fail($"Nhap ban dau ky vong '123', thuc te '{box.Text}'.");

            box.SelectAll();
            Go(box, Key.D2, "2");
            for (var i = 0; i < 5; i++)
                Go(box, Key.D0, "0");

            if (box.Text != "200.000")
                return Fail($"Xoa va nhap lai ky vong '200.000', thuc te '{box.Text}'.");

            Go(box, Key.Enter, null);
            if (!MoneyInput.TryParse(box.Text, false, out var value, out _) || value != 200000m)
                return Fail($"Gia tri decimal sau commit sai: '{box.Text}' -> {value}.");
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

            foreach (var digit in "2500000")
            {
                box.RaiseEvent(new TextInputEventArgs
                {
                    Text = digit.ToString(),
                    RoutedEvent = InputElement.TextInputEvent,
                    Source = box
                });
            }
            Jobs();

            if (box.Text != "2.500.000")
                return Fail($"TextInput fallback ky vong '2.500.000', thuc te '{box.Text}'.");

            box.RaiseEvent(new RoutedEventArgs(InputElement.LostFocusEvent, box));
            Jobs();
            if (box.Text != "2.500.000")
                return Fail($"TextInput fallback sau LostFocus ky vong '2.500.000', thuc te '{box.Text}'.");

            if (!MoneyInput.TryParse(box.Text, false, out var value, out _) || value != 2_500_000m)
                return Fail($"TextInput fallback luu decimal sai: {value}.");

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
                    return Fail($"Nhap {expected} ky vong '{expectedDisplay}', thuc te '{box.Text}'.");

                Go(box, Key.Enter, null);
                if (!MoneyInput.TryParse(box.Text, false, out var value, out _)
                    || value != decimal.Parse(expected, CultureInfo.InvariantCulture))
                {
                    return Fail($"Nhap {expected} luu decimal sai: '{box.Text}' -> {value}.");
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
                return Fail($"So lon khi go ky vong '1.500.000', thuc te '{box.Text}'.");

            Go(box, Key.Enter, null);
            if (box.Text != "1.500.000")
                return Fail($"So lon sau commit ky vong '1.500.000', thuc te '{box.Text}'.");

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
                .FirstOrDefault(b => b.Content is string s && (s.Contains("Xac nhan") || s.Contains("Xác nhận")));
            if (nutXacNhan is null)
                return Fail("Khong tim thay nut xac nhan thanh toan.");

            nutXacNhan.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Jobs();

            var dialogResult = typeof(Window)
                .GetField("_dialogResult", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.GetValue(window);
            if (dialogResult is not ThanhToanCongNoNhaCungCapYeuCau request)
                return Fail("Xac nhan khong tra ve yeu cau thanh toan.");
            if (request.SoTien != 200000m)
                return Fail($"So tien luu xuong ky vong 200000, thuc te {request.SoTien}.");
            if (request.PhuongThuc != "TIEN_MAT")
                return Fail($"Phuong thuc mac dinh sai: {request.PhuongThuc}.");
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
            "NCC01", "Nha cung cap test", CongNo, 0m, "tester")
        {
            Width = 600,
            Height = 700
        };
        window.Show();
        Jobs();
        var moneyBox = window.FindControl<ShopHoa.Controls.MoneyTextBox>("TxtSoTienThanhToan")
                  ?? throw new InvalidOperationException("Thieu TxtSoTienThanhToan.");
        var box = moneyBox.FindControl<TextBox>("Input")
                  ?? throw new InvalidOperationException("Thieu Input.");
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
        Console.WriteLine("[Thanh toan cong no NCC] " + message);
        return false;
    }
}
