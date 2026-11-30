using System;
using ShopHoa.Helpers;

namespace ShopHoa.Tests;

/// <summary>
/// Kiểm thử trình đọc ngày/giờ dùng chung của DateEntryBox:
/// - Gõ trực tiếp dd/MM/yyyy, dd/MM/yyyy HH:mm, các định dạng hay dán từ Excel.
/// - Ngày cuối tháng, cuối năm, năm nhuận và ngày không tồn tại.
/// - Giờ/phút hợp lệ, ngày giữ giờ hiện tại khi chỉ nhập ngày.
/// - Không đổi Kind/UTC khi lưu xuống MySQL.
/// </summary>
internal static class DateInputParserVerifier
{
    public static int Run()
    {
        if (!VerifyDateFormat()
            || !VerifyLeapYearAndMonthEnds()
            || !VerifyInvalidDates()
            || !VerifyTimeInput()
            || !VerifyCompactInput()
            || !VerifyKeepCurrentTime()
            || !VerifyFormatAndKind())
        {
            return 1;
        }

        if (!DebtSnapshotVerifier.Run())
            return 1;

        Console.WriteLine("Các ca nhập ngày/giờ dùng chung (dd/MM/yyyy HH:mm, năm nhuận, giờ hợp lệ) đều đạt.");
        return 0;
    }

    private static bool VerifyDateFormat()
    {
        var cases = new (string Text, DateTime Expected)[]
        {
            ("30/11/2026", new DateTime(2026, 11, 30)),
            ("28/11/2026", new DateTime(2026, 11, 28)),
            ("3/1/2026", new DateTime(2026, 1, 3)),
            ("30-11-2026", new DateTime(2026, 11, 30)),
            ("2026-11-30", new DateTime(2026, 11, 30))
        };

        foreach (var (text, expected) in cases)
        {
            if (!DateInputParser.TryParse(text, false, null, out var value, out _)
                || value != expected)
            {
                return Fail($"Không đọc được ngày '{text}'.");
            }
        }

        return true;
    }

    private static bool VerifyLeapYearAndMonthEnds()
    {
        var cases = new (string Text, DateTime Expected)[]
        {
            ("29/02/2024", new DateTime(2024, 2, 29)),
            ("29/02/2028", new DateTime(2028, 2, 29)),
            ("31/01/2026", new DateTime(2026, 1, 31)),
            ("31/12/2026", new DateTime(2026, 12, 31))
        };

        foreach (var (text, expected) in cases)
        {
            if (!DateInputParser.TryParse(text, false, null, out var value, out _)
                || value != expected)
            {
                return Fail($"Không đọc được ngày cuối tháng/năm nhuận '{text}'.");
            }
        }

        return true;
    }

    private static bool VerifyInvalidDates()
    {
        var invalid = new[] { "29/02/2026", "31/04/2026", "30/02/2026", "32/11/2026", "30/11/abc" };
        foreach (var text in invalid)
        {
            if (DateInputParser.TryParse(text, false, null, out _, out var error) || error is null)
                return Fail($"Ngày không hợp lệ '{text}' phải bị từ chối kèm thông báo.");
        }

        if (!DateInputParser.TryParse("31/04/2026", false, null, out _, out var message)
            && !message!.Contains("dd/MM/yyyy"))
        {
            return Fail("Thông báo lỗi phải hướng dẫn định dạng dd/MM/yyyy.");
        }

        return true;
    }

    private static bool VerifyTimeInput()
    {
        var cases = new (string Text, DateTime Expected)[]
        {
            ("30/11/2026 16:11", new DateTime(2026, 11, 30, 16, 11, 0)),
            ("30/11/2026 09:30", new DateTime(2026, 11, 30, 9, 30, 0)),
            ("1/2/2026 8:5", new DateTime(2026, 2, 1, 8, 5, 0))
        };

        foreach (var (text, expected) in cases)
        {
            if (!DateInputParser.TryParse(text, true, null, out var value, out _)
                || value != expected)
            {
                return Fail($"Không đọc được ngày giờ '{text}'.");
            }
        }

        var invalidTimes = new[] { "30/11/2026 25:11", "30/11/2026 16:60", "30/11/2026 -1:30" };
        foreach (var text in invalidTimes)
        {
            if (DateInputParser.TryParse(text, true, null, out _, out _))
                return Fail($"Giờ không hợp lệ '{text}' phải bị từ chối.");
        }

        return true;
    }

    private static bool VerifyCompactInput()
    {
        if (!DateInputParser.TryParse("30112026", false, null, out var dateOnly, out _)
            || dateOnly != new DateTime(2026, 11, 30))
        {
            return Fail("Không đọc được ngày gõ liền 30112026.");
        }

        if (!DateInputParser.TryParse("301120261611", true, null, out var dateTime, out _)
            || dateTime != new DateTime(2026, 11, 30, 16, 11, 0))
        {
            return Fail("Không đọc được ngày giờ gõ liền 301120261611.");
        }

        return true;
    }

    private static bool VerifyKeepCurrentTime()
    {
        var current = new DateTime(2026, 11, 10, 8, 11, 0);
        if (!DateInputParser.TryParse("12/05/2027", true, current, out var value, out _)
            || value != new DateTime(2027, 5, 12, 8, 11, 0))
        {
            return Fail("Chỉ nhập ngày trong ô ngày giờ phải giữ nguyên giờ hiện tại.");
        }

        return true;
    }

    private static bool VerifyFormatAndKind()
    {
        var value = new DateTime(2026, 11, 30, 16, 11, 0, DateTimeKind.Unspecified);
        if (DateInputParser.Format(value, true) != "30/11/2026 16:11"
            || DateInputParser.Format(value, false) != "30/11/2026")
        {
            return Fail("Định dạng hiển thị phải là dd/MM/yyyy và dd/MM/yyyy HH:mm.");
        }

        if (!DateInputParser.TryParse("30/11/2026 16:11", true, null, out var parsed, out _)
            || parsed.Kind != DateTimeKind.Unspecified)
        {
            return Fail("Ngày giờ sau khi đọc phải giữ Kind=Unspecified để không lệch múi giờ khi lưu MySQL.");
        }

        return true;
    }

    private static bool Fail(string message)
    {
        Console.WriteLine(message);
        return false;
    }
}
