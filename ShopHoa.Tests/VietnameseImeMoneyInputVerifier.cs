using System;
using System.Linq;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using ShopHoa.Controls;
using ShopHoa.Helpers;

namespace ShopHoa.Tests;

/// <summary>
/// Mô phỏng vòng đời composition của UniKey/EVKey/IME trên ô tiền thật:
/// phím số bị IME biến thành dấu thanh vẫn thành chữ số, không nhân đôi phím,
/// trạng thái START không kèm END không được chặn nhập liệu.
/// </summary>
internal static class VietnameseImeMoneyInputVerifier
{
    public static int Run()
    {
        EnsureApp();
        return VerifyCompositionDoesNotDuplicateKeys()
            && VerifyDigitRecoveredAfterComposition()
            && VerifyVietnameseKeyboardDigitRowFormatsDotsLive()
            && VerifyStaleCompositionDoesNotBlockTyping()
            && VerifyNumpadPasteAndMidStringEdit()
            && VerifyOtherMoneyFieldsUnaffected()
            ? 0
            : 1;
    }

    private static void EnsureApp()
    {
        if (Application.Current is not null)
            return;
        AppBuilder.Configure<App>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions())
            .SetupWithoutStarting();
    }

    private static void Flush() => Avalonia.Threading.Dispatcher.UIThread.RunJobs();

    private static (Window Window, MoneyTextBox Money, TextBox Input, TextPresenter Presenter) TaoOThuNo()
    {
        var window = new ShopHoa.Views.ThuNoKhachHangWindow("KH", "Khách test", 2_000_000m, 100_000m);
        window.Show();
        Flush();
        var money = window.FindControl<MoneyTextBox>("TxtSoTienThu")!;
        var input = money.FindControl<TextBox>("Input")!;
        input.Focus();
        Flush();
        var presenter = input.GetVisualDescendants().OfType<TextPresenter>().FirstOrDefault()
            ?? throw new InvalidOperationException("Không tìm thấy TextPresenter của ô tiền.");
        return (window, money, input, presenter);
    }

    private static void DatPreedit(TextPresenter presenter, string? text)
        => presenter.SetValue(TextPresenter.PreeditTextProperty, text);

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
        Flush();
    }

    private static bool KiemTra(bool dieuKien, string thongBao)
    {
        if (dieuKien)
            return true;
        Console.WriteLine(thongBao);
        return false;
    }

    private static bool VerifyCompositionDoesNotDuplicateKeys()
    {
        var (_, money, input, presenter) = TaoOThuNo();

        DatPreedit(presenter, "n");
        Flush();
        if (!KiemTra(WindowsImeTextInputFix.IsComposing(input),
                "Preedit khác rỗng phải được nhận diện là IME đang composition."))
            return false;

        var caretBefore = input.CaretIndex;
        GoSo(input, Key.D6, "6");
        if (!KiemTra(input.Text == "6",
                $"TextInput native trong lúc composing chỉ được nhập một lần, thực tế '{input.Text}'."))
            return false;
        if (!KiemTra(input.CaretIndex == 1 && caretBefore == 0,
                $"Caret không bị nhảy lúc composing, thực tế trước={caretBefore}, sau={input.CaretIndex}."))
            return false;

        DatPreedit(presenter, null);
        Flush();
        GoSo(input, Key.D7, "7");
        if (!KiemTra(input.Text == "67" && money.Value == 67m,
                $"Sau khi IME kết thúc gõ số phải bình thường, thực tế '{input.Text}'/{money.Value}."))
            return false;

        return true;
    }

    private static bool VerifyDigitRecoveredAfterComposition()
    {
        var (_, money, input, presenter) = TaoOThuNo();

        DatPreedit(presenter, "\u0300");
        Flush();
        if (!KiemTra(WindowsImeTextInputFix.IsComposing(input),
                "Dấu thanh đang preedit phải được nhận diện là IME composing."))
            return false;

        // UniKey VNI/EVKey biến phím số thành dấu thanh rời; chữ số chỉ có ở KeyDown.
        GoSo(input, Key.D5, "\u0300");
        DatPreedit(presenter, null);
        Flush();

        if (!KiemTra(input.Text == "5" && money.Value == 5m,
                $"Phím số bị IME biến thành dấu thanh phải thành '5', thực tế '{input.Text}'/{money.Value}."))
            return false;

        GoSo(input, Key.D0, "0");
        if (!KiemTra(input.Text == "50" && money.Value == 50m,
                $"Tiếp tục gõ sau khi hồi phục chữ số phải ra '50', thực tế '{input.Text}'/{money.Value}."))
            return false;

        return true;
    }

    private static bool VerifyVietnameseKeyboardDigitRowFormatsDotsLive()
    {
        var (_, money, input, _) = TaoOThuNo();

        if (!KiemTra(!InputMethod.GetIsInputMethodEnabled(input),
                "Ô nhập tiền phải tắt IME composition để dấu '.' nhảy tức thời khi bật bàn phím tiếng Việt."))
            return false;

        // Mô phỏng bàn phím tiếng Việt Windows (0000042a): D1..D5, D0 phát ra ă, â, ê, ô, dấu huyền, đ.
        var sequence = new[]
        {
            (Key.D1, "ă"),
            (Key.D2, "â"),
            (Key.D3, "ê"),
            (Key.D4, "ô"),
            (Key.D5, "\u0300"),
            (Key.D0, "đ")
        };

        foreach (var (key, text) in sequence)
            GoSo(input, key, text);

        if (!KiemTra(input.Text == "123.450" && money.Value == 123450m,
                $"Gõ 123450 bằng bàn phím tiếng Việt phải nhảy dấu '.' thành '123.450', thực tế '{input.Text}'/{money.Value}."))
            return false;

        return true;
    }

    private static bool VerifyStaleCompositionDoesNotBlockTyping()
    {
        var (_, money, input, _) = TaoOThuNo();

        var state = GetOrCreateHookState(input);
        SetHookState(state, "InComposition", true);
        SetHookState(state, "CompositionTextBox", input);
        SetHookState(state, "LastNonEmptyCompStr", null);

        GoSo(input, Key.D5, "5");
        GoSo(input, Key.D0, "0");
        if (!KiemTra(input.Text == "50" && money.Value == 50m,
                $"Cờ InComposition stale (hết preedit) không được chặn phím số, thực tế '{input.Text}'/{money.Value}."))
            return false;

        var other = new TextBox();
        SetHookState(state, "CompositionTextBox", other);
        SetHookState(state, "LastNonEmptyCompStr", "x");
        if (!KiemTra(!WindowsImeTextInputFix.IsComposing(input),
                "Composition của ô khác không được tính là composing của ô tiền."))
            return false;

        SetHookState(state, "InComposition", false);
        SetHookState(state, "CompositionTextBox", null);
        SetHookState(state, "LastNonEmptyCompStr", null);
        return true;
    }

    private static object GetOrCreateHookState(TextBox input)
    {
        var topLevel = TopLevel.GetTopLevel(input)
            ?? throw new InvalidOperationException("Không tìm thấy TopLevel của ô tiền.");
        var tableField = typeof(WindowsImeTextInputFix).GetField("s_states", BindingFlags.Static | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("Không tìm thấy bảng trạng thái IME.");
        var table = tableField.GetValue(null)!;
        var getOrCreate = table.GetType().GetMethod("GetOrCreateValue")
            ?? throw new InvalidOperationException("Không tìm thấy GetOrCreateValue.");
        return getOrCreate.Invoke(table, new object[] { topLevel })!;
    }

    private static void SetHookState(object state, string fieldName, object? value)
    {
        var field = state.GetType().GetField(fieldName,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException($"Không tìm thấy field {fieldName} của HookState.");
        field.SetValue(state, value);
    }

    private static bool VerifyNumpadPasteAndMidStringEdit()
    {
        var (_, money, input, _) = TaoOThuNo();

        foreach (var (key, digit) in new[]
                 {
                     (Key.NumPad1, "1"), (Key.NumPad2, "2"), (Key.NumPad3, "3"), (Key.NumPad4, "4")
                 })
            GoSo(input, key, digit);
        if (!KiemTra(input.Text == "1.234" && money.Value == 1234m,
                $"Bàn phím số phải nhập được số tiền, thực tế '{input.Text}'/{money.Value}."))
            return false;

        input.CaretIndex = 2;
        input.SelectionStart = 2;
        input.SelectionEnd = 2;
        GoSo(input, Key.D9, "9");
        if (!KiemTra(input.Text == "19.234" && money.Value == 19234m,
                $"Sửa giữa chuỗi phải giữ các chữ số khác, thực tế '{input.Text}'/{money.Value}."))
            return false;

        input.SetCurrentValue(TextBox.TextProperty, string.Empty);
        Flush();
        input.RaiseEvent(new TextInputEventArgs
        {
            RoutedEvent = InputElement.TextInputEvent,
            Text = " 1.234.900 ₫ "
        });
        Flush();
        if (!KiemTra(input.Text == "1.234.900" && money.Value == 1234900m,
                $"Dán số tiền phải giữ dấu chấm hàng nghìn, thực tế '{input.Text}'/{money.Value}."))
            return false;

        return true;
    }

    private static bool VerifyOtherMoneyFieldsUnaffected()
    {
        var window = new ShopHoa.Views.ThanhToanCongNoNhaCungCapWindow("NCC", "Nhà cung cấp test", 500_000m, "NV");
        window.Show();
        Flush();
        var money = window.FindControl<MoneyTextBox>("TxtSoTienThanhToan")!;
        var input = money.FindControl<TextBox>("Input")!;
        input.Focus();
        Flush();

        foreach (var digit in "25000")
            GoSo(input, Key.D0 + (digit - '0'), digit.ToString());
        if (!KiemTra(input.Text == "25.000" && money.Value == 25000m,
                $"Ô tiền thanh toán NCC phải format giữ nguyên, thực tế '{input.Text}'/{money.Value}."))
            return false;

        return true;
    }
}
