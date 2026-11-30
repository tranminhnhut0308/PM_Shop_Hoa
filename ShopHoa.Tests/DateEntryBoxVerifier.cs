using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using ShopHoa.Controls;

namespace ShopHoa.Tests;

/// <summary>
/// Kiểm thử ô nhập ngày dùng chung: gõ trực tiếp, xác nhận bằng Enter/CommitText,
/// không ghi đè dữ liệu đang nhập, đồng bộ giữa TextBox và lịch, tên tháng/thứ tiếng Việt.
/// </summary>
internal static class DateEntryBoxVerifier
{
    public static int Run()
    {
        AppBuilder.Configure<App>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions())
            .SetupWithoutStarting();

        if (!VerifyVietnameseLabels()
            || !VerifyDirectTyping()
            || !VerifyCompactTyping()
            || !VerifyInvalidTyping()
            || !VerifyLeapYear()
            || !VerifyTwoWaySync()
            || !VerifyCalendarPopupRenders())
        {
            return 1;
        }

        Console.WriteLine("Ô nhập ngày dùng chung: gõ trực tiếp, đồng bộ hai chiều và lịch tiếng Việt đều đạt.");
        return 0;
    }

    private static bool VerifyVietnameseLabels()
    {
        if (DateCalendarView.TenThang.Length != 12
            || DateCalendarView.TenThang[0] != "Tháng 1"
            || DateCalendarView.TenThang[9] != "Tháng 10"
            || DateCalendarView.TenThang[11] != "Tháng 12")
        {
            return Fail("Tên tháng trong lịch phải là tiếng Việt.");
        }

        if (DateCalendarView.TenThu.Length != 7
            || DateCalendarView.TenThu[0] != "Thứ Hai"
            || DateCalendarView.TenThu[6] != "Chủ Nhật")
        {
            return Fail("Tên các thứ trong lịch phải là tiếng Việt.");
        }

        return true;
    }

    private static bool VerifyDirectTyping()
    {
        var box = new DateEntryBox();
        if (box.FindControl<TextBox>("InputTextBox") is not { IsReadOnly: false })
            return Fail("Ô nhập ngày phải là TextBox cho phép gõ trực tiếp.");

        box.Text = "28/11/2026";
        if (!box.CommitText()
            || box.Value != new DateTime(2026, 11, 28)
            || box.Text != "28/11/2026"
            || box.HasError)
        {
            return Fail($"Gõ trực tiếp 28/11/2026 sai: Value={box.Value:dd/MM/yyyy}, Text={box.Text}.");
        }

        return true;
    }

    private static bool VerifyCompactTyping()
    {
        var box = new DateEntryBox();
        box.Text = "30112026";
        if (!box.CommitText()
            || box.Value != new DateTime(2026, 11, 30)
            || box.Text != "30/11/2026")
        {
            return Fail($"Gõ liền 30112026 phải tự định dạng thành 30/11/2026, nhận được '{box.Text}'.");
        }

        return true;
    }

    private static bool VerifyInvalidTyping()
    {
        var box = new DateEntryBox();
        box.Text = "32/11/2026";
        if (box.CommitText()
            || !box.HasError
            || box.Value is not null
            || box.ErrorMessage is null
            || box.Text != "32/11/2026")
        {
            return Fail("Ngày 32/11/2026 phải bị từ chối, giữ nguyên nội dung và hiện thông báo lỗi.");
        }

        return true;
    }

    private static bool VerifyLeapYear()
    {
        var box = new DateEntryBox();
        box.Text = "29/02/2028";
        if (!box.CommitText() || box.Value != new DateTime(2028, 2, 29))
            return Fail("Ngày 29/02/2028 (năm nhuận) phải hợp lệ.");

        return true;
    }

    private static bool VerifyTwoWaySync()
    {
        var box = new DateEntryBox { ShowTime = true };
        box.Value = new DateTime(2026, 11, 30, 16, 11, 0);
        if (box.Text != "30/11/2026 16:11")
            return Fail("Gán Value từ ViewModel phải cập nhật TextBox.");

        box.SelectedDate = new DateTimeOffset(new DateTime(2026, 11, 28));
        if (box.Value != new DateTime(2026, 11, 28)
            || box.Text != "28/11/2026 00:00")
        {
            return Fail("Gán SelectedDate từ ViewModel phải cập nhật Value mà không làm lệch ngày.");
        }

        return true;
    }

    private static bool VerifyCalendarPopupRenders()
    {
        var box = new DateEntryBox();
        var window = new Window { Content = box, Width = 600, Height = 400 };
        window.Show();
        box.OpenCalendar();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick(2);

        var opened = box.IsDropDownOpen;
        var calendar = box.FindControl<DateCalendarView>("DateCalendar");
        window.Close();

        if (!opened || calendar is null)
            return Fail("Popup lịch tùy chỉnh không mở hoặc không render được.");

        return true;
    }

    private static bool Fail(string message)
    {
        Console.WriteLine(message);
        return false;
    }
}
