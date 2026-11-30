using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace ShopHoa.Helpers;

/// <summary>
/// Đọc chuỗi ngày/giờ người dùng gõ theo định dạng Việt Nam.
/// Không tự định dạng lại nội dung đang gõ; chỉ phân tích khi commit.
/// </summary>
public static class DateInputParser
{
    private static readonly string[] DateOnlyFormats =
    [
        "dd/MM/yyyy",
        "d/M/yyyy",
        "dd-MM-yyyy",
        "d-M-yyyy",
        "dd.MM.yyyy",
        "d.M.yyyy",
        "yyyy-MM-dd",
        "yyyy/MM/dd"
    ];

    private static readonly string[] DateTimeFormats =
    [
        "dd/MM/yyyy HH:mm",
        "dd/MM/yyyy H:mm",
        "dd/MM/yyyy H:m",
        "d/M/yyyy HH:mm",
        "d/M/yyyy H:mm",
        "d/M/yyyy H:m",
        "dd/MM/yyyy HH:mm:ss",
        "dd/MM/yyyy H:mm:ss",
        "dd/MM/yyyy H:m:s",
        "d/M/yyyy HH:mm:ss",
        "d/M/yyyy H:mm:ss",
        "d/M/yyyy H:m:s",
        "dd-MM-yyyy HH:mm",
        "dd-MM-yyyy H:mm",
        "dd-MM-yyyy H:m",
        "d-M-yyyy HH:mm",
        "d-M-yyyy H:mm",
        "d-M-yyyy H:m",
        "dd.MM.yyyy HH:mm",
        "dd.MM.yyyy H:mm",
        "dd.MM.yyyy H:m",
        "d.M.yyyy HH:mm",
        "d.M.yyyy H:mm",
        "d.M.yyyy H:m",
        "yyyy-MM-dd HH:mm",
        "yyyy-MM-dd H:mm",
        "yyyy-MM-dd H:m",
        "yyyy/MM/dd HH:mm",
        "yyyy/MM/dd H:mm",
        "yyyy/MM/dd H:m"
    ];

    public static bool TryParse(
        string? text,
        bool showTime,
        DateTime? giaTriHienTai,
        out DateTime value,
        out string? error)
    {
        value = default;
        error = null;

        var raw = (text ?? string.Empty).Trim();
        if (raw.Length == 0)
        {
            error = "Vui lòng nhập ngày.";
            return false;
        }

        // Cho phép người dùng gõ dấu chấm hoặc khoảng trắng quanh các dấu phân cách.
        raw = raw.Replace('–', '-').Replace('—', '-');
        raw = Regex.Replace(raw, @"\s*([/:\-])\s*", "$1");
        raw = raw.Replace('.', '/');

        var coGio = raw.Contains(':');

        if (showTime)
        {
            if (TryParseExact(raw, DateTimeFormats, out var ngayGio))
            {
                value = DateTime.SpecifyKind(ngayGio, DateTimeKind.Unspecified);
                return true;
            }

            if (TryParseDateOnly(raw, out var ngay))
            {
                var gio = giaTriHienTai?.TimeOfDay ?? DateTime.Now.TimeOfDay;
                value = DateTime.SpecifyKind(ngay.Date + gio, DateTimeKind.Unspecified);
                return true;
            }
        }
        else
        {
            if (TryParseDateOnly(raw, out var ngay))
            {
                value = DateTime.SpecifyKind(ngay.Date, DateTimeKind.Unspecified);
                return true;
            }

            // Ô chỉ hiển thị ngày nhưng vẫn chấp nhận chuỗi có giờ khi dán vào.
            if (coGio && TryParseExact(raw, DateTimeFormats, out var ngayGio))
            {
                value = DateTime.SpecifyKind(ngayGio.Date, DateTimeKind.Unspecified);
                return true;
            }
        }

        if (TryParseCompact(raw, showTime, giaTriHienTai, out value))
            return true;

        error = showTime
            ? "Ngày giờ không hợp lệ. Nhập dạng dd/MM/yyyy HH:mm."
            : "Ngày không hợp lệ. Nhập dạng dd/MM/yyyy.";
        return false;
    }

    public static string Format(DateTime? value, bool showTime)
    {
        if (!value.HasValue)
            return string.Empty;

        return value.Value.ToString(
            showTime ? "dd/MM/yyyy HH:mm" : "dd/MM/yyyy",
            CultureInfo.InvariantCulture);
    }

    private static bool TryParseExact(string raw, string[] formats, out DateTime value)
    {
        return DateTime.TryParseExact(
            raw,
            formats,
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out value);
    }

    private static bool TryParseDateOnly(string raw, out DateTime value)
    {
        return TryParseExact(raw, DateOnlyFormats, out value);
    }

    private static bool TryParseCompact(
        string raw,
        bool showTime,
        DateTime? giaTriHienTai,
        out DateTime value)
    {
        value = default;

        var digits = Regex.Replace(raw, @"[^\d]", "");
        if (digits.Length is not (8 or 12))
            return false;

        if (!DateTime.TryParseExact(
                digits[..8],
                "ddMMyyyy",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var ngay))
        {
            return false;
        }

        var gio = giaTriHienTai?.TimeOfDay ?? DateTime.Now.TimeOfDay;
        if (digits.Length == 12)
        {
            if (!int.TryParse(digits.Substring(8, 2), out var hour) ||
                !int.TryParse(digits.Substring(10, 2), out var minute) ||
                hour is < 0 or > 23 ||
                minute is < 0 or > 59)
            {
                return false;
            }

            gio = new TimeSpan(hour, minute, 0);
        }

        value = DateTime.SpecifyKind(
            showTime ? ngay.Date + gio : ngay.Date,
            DateTimeKind.Unspecified);
        return true;
    }
}
