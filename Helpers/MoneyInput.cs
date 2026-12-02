using System.Globalization;
using System.Text;

namespace ShopHoa.Helpers;

/// <summary>
/// Quy tắc đọc/ghi số tiền theo kiểu Việt Nam.
/// Tách riêng phần tính toán khỏi phần giao diện để dùng chung cho
/// ô nhập và cho việc hiển thị tổng tiền.
/// </summary>
public static class MoneyInput
{
    private static readonly CultureInfo VietnameseCulture = CultureInfo.GetCultureInfo("vi-VN");
    private static readonly char[] NegativeSigns = { '-', '\u2212', '\u2013', '\u2014' };

    /// <summary>
    /// Định dạng tiền Việt Nam có dấu phân cách hàng nghìn.
    /// Số nguyên thì không hiện phần thập phân (75.000 chứ không phải 75.000,00).
    /// </summary>
    public static string Format(decimal value)
    {
        return value == decimal.Truncate(value)
            ? value.ToString("N0", VietnameseCulture)
            : value.ToString("N2", VietnameseCulture);
    }

    /// <summary>Số trần không dấu phân cách, dùng khi người dùng đang gõ/sửa số.</summary>
    public static string ToRawText(decimal value)
    {
        return value == decimal.Truncate(value)
            ? value.ToString("0", CultureInfo.InvariantCulture)
            : value.ToString("0.##", CultureInfo.InvariantCulture);
    }

    public static bool TryFormatEditingText(
        string? text,
        int caret,
        decimal maximum,
        out string formatted,
        out int formattedCaret,
        bool allowDecimal = true,
        bool dotIsDecimal = false)
    {
        var source = text ?? string.Empty;
        caret = Math.Clamp(caret, 0, source.Length);

        // Số lượng cho phép cả "1.5" lẫn "1,5" là thập phân; tiền chỉ dùng ","
        // làm dấu thập phân vì "." luôn là dấu phân cách hàng nghìn.
        // Khi nhận dấu "." thập phân ở ô số lượng, quy về dấu "," chuẩn vi-VN
        // để luôn phân biệt rạch ròi dấu "." hàng nghìn và dấu "," thập phân (vd 1.234,5).
        if (dotIsDecimal && allowDecimal && TryReplaceDecimalDot(source, out var normalizedDotSource))
            source = normalizedDotSource;

        if (ContainsNegativeSign(source))
        {
            formatted = string.Empty;
            formattedCaret = 0;
            return false;
        }

        if (!allowDecimal && source.Contains(','))
        {
            formatted = string.Empty;
            formattedCaret = 0;
            return false;
        }

        // Bộ gõ tiếng Việt (Telex/VNI) tạm thời đặt một chữ cái ASCII ngay trước
        // con trỏ rồi mới biến đổi thành ký tự có dấu (ví dụ "dd" -> "đ").
        // Giữ nguyên chuỗi trong lúc chờ IME hoàn tất để không ghi đè/backspace
        // làm mất chữ số người dùng vừa nhập.
        if (IsTransientComposition(source, caret))
        {
            formatted = source;
            formattedCaret = caret;
            return true;
        }

        var parts = ExtractEditingParts(source, caret);
        var integer = NormalizeLeadingZeros(parts.Integer, out var removedLeadingZeros);
        var digitsBeforeCaret = Math.Max(0, parts.DigitsBeforeCaret - removedLeadingZeros);
        var groupedInteger = GroupDigits(integer);
        formatted = parts.HasDecimal
            ? $"{groupedInteger},{parts.Fraction}"
            : groupedInteger;

        if (integer.Length == 0 && parts.HasDecimal)
            formatted = $",{parts.Fraction}";

        formattedCaret = parts.CaretIsInFraction
            ? FindCaretAfterDecimal(formatted, parts.FractionDigitsBeforeCaret)
            : FindCaretAfterIntegerDigits(formatted, digitsBeforeCaret);

        if (formatted.Length == 0 || formatted is "," or "." || formatted.EndsWith(','))
            return true;

        if (dotIsDecimal)
            return SoLuongFormat.TryParse(formatted, out var qtyParsed)
                   && qtyParsed >= 0m
                   && qtyParsed <= maximum;

        return TryParse(formatted, false, out var parsed, out _) && parsed <= maximum;
    }

    private static bool TryReplaceDecimalDot(string source, out string result)
    {
        result = source;
        if (source.Contains(','))
            return false;

        var firstDot = source.IndexOf('.');
        if (firstDot < 0)
            return false;

        var lastDot = source.LastIndexOf('.');
        if (firstDot == lastDot)
        {
            // "0.5", "0.125", "0.500", "0." hoặc ".5" luôn là thập phân (không bao giờ là hàng nghìn).
            var integerSpan = source.AsSpan(0, firstDot).Trim();
            var fractionSpan = source.AsSpan(firstDot + 1).Trim();
            var isZeroInteger = integerSpan.Length == 0
                || (integerSpan.Length == 1 && integerSpan[0] == '0');

            // "1.000", "10.500" là phân cách nghìn; "1.5", "10.50", "1234.5", "1." là thập phân.
            if (!isZeroInteger && fractionSpan.Length == 3 && AllDigits(fractionSpan) && integerSpan.Length <= 3)
                return false;

            result = string.Concat(source.AsSpan(0, firstDot), ",", source.AsSpan(firstDot + 1));
            return true;
        }

        // Trường hợp người dùng đã có số phân cách nghìn (vd "1.234") rồi gõ thêm "." ở cuối ("1.234." hoặc "1.234.5")
        var trailingFraction = source.AsSpan(lastDot + 1).Trim();
        if (trailingFraction.Length != 3)
        {
            result = string.Concat(source.AsSpan(0, lastDot), ",", source.AsSpan(lastDot + 1));
            return true;
        }

        return false;
    }

    private static bool AllDigits(ReadOnlySpan<char> span)
    {
        foreach (var ch in span)
        {
            if (ch is < '0' or > '9')
                return false;
        }
        return span.Length > 0;
    }

    /// <summary>
    /// Giá trị lớn nhất mà cột DECIMAL(15,2) của MySQL chịu được (9999999999999.99).
    /// Chặn sớm ở tầng ứng dụng để không đợi tới lúc MySQL báo lỗi.
    /// </summary>
    public const decimal GiaTienToiDa = 9999999999999.99m;

    /// <summary>
    /// Đọc nghiêm ngặt số tiền người dùng gõ, có báo lỗi để hiển thị ngay trên form.
    /// Khác <see cref="Parse"/> ở chỗ: Parse im lặng trả 0 khi sai, còn hàm này nêu rõ lý do.
    /// Chấp nhận "3.842.857", "3842857", "1.500,5" và cho phép giá bằng 0.
    /// </summary>
    public static bool TryParse(
        string? text,
        bool batBuoc,
        out decimal value,
        out string loi,
        string tenTruong = "Giá bán")
    {
        value = 0m;
        loi = "";

        var ten = string.IsNullOrWhiteSpace(tenTruong) ? "Giá bán" : tenTruong.Trim();
        var raw = (text ?? "").Trim();

        if (ContainsNegativeSign(raw))
        {
            loi = $"{ten} không được âm.";
            return false;
        }

        // Bỏ ký hiệu tiền, chữ cái và mọi ký tự không phải số/dấu phân cách.
        // Nhờ vậy chuỗi tạm của bộ gõ tiếng Việt vẫn đọc được đúng phần số.
        var normalized = KeepNumericCharacters(raw);

        if (normalized.Length == 0)
        {
            loi = batBuoc ? $"{ten} không được để trống." : "";
            return !batBuoc;
        }

        // Chỉ có dấu chấm thì coi là dấu phân cách hàng nghìn (kiểu Việt Nam),
        // có dấu phẩy thì dấu phẩy mới là dấu thập phân.
        if (normalized.Contains(','))
            normalized = normalized.Replace(".", string.Empty).Replace(',', '.');
        else
            normalized = normalized.Replace(".", string.Empty);

        if (!decimal.TryParse(
                normalized,
                NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture,
                out value))
        {
            value = 0m;
            loi = $"{ten} chỉ được nhập bằng số, không nhập chữ.";
            return false;
        }

        if (value < 0)
        {
            loi = $"{ten} không được âm.";
            return false;
        }

        if (value > GiaTienToiDa)
        {
            loi = $"{ten} vượt quá giới hạn cho phép ({Format(GiaTienToiDa)} đ).";
            value = 0m;
            return false;
        }

        // Cột DECIMAL(15,2) chỉ giữ 2 chữ số thập phân.
        value = Math.Round(value, 2, MidpointRounding.AwayFromZero);

        return true;
    }

    /// <summary>
    /// Đọc số từ chuỗi người dùng gõ. Chấp nhận cả "3.842.857", "3842857", "1.500,5".
    /// Không parse được thì trả về 0 để người dùng vẫn nhập tiếp được.
    /// </summary>
    public static decimal Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || ContainsNegativeSign(text))
            return 0m;

        var normalized = KeepNumericCharacters(text);

        if (normalized.Length == 0)
            return 0m;

        if (normalized.Contains(','))
        {
            // "1.500,5" -> bỏ dấu phân cách nghìn, đổi dấu phẩy thành dấu thập phân
            normalized = normalized.Replace(".", string.Empty).Replace(',', '.');
        }
        else
        {
            // Chỉ có dấu chấm -> coi là dấu phân cách hàng nghìn
            normalized = normalized.Replace(".", string.Empty);
        }

        return decimal.TryParse(
            normalized,
            NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture,
            out var result)
            ? result
            : 0m;
    }

    private static bool ContainsNegativeSign(string source)
        => source.IndexOfAny(NegativeSigns) >= 0;

    internal static bool IsTransientComposition(string source, int caret)
    {
        if (caret <= 0 || caret > source.Length)
            return false;

        var ch = source[caret - 1];
        if (ch is 'đ' or 'Đ' or '₫')
            return false;

        return ch is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z')
               or '^' or '`' or '~' or '?';
    }

    private static string KeepNumericCharacters(string source)
    {
        if (source.Length == 0)
            return string.Empty;

        var builder = new StringBuilder(source.Length);
        foreach (var character in source)
        {
            if (character is >= '0' and <= '9' or '.' or ',')
                builder.Append(character);
        }

        return builder.ToString();
    }

    private static EditingParts ExtractEditingParts(string source, int caret)
    {
        var decimalSeparator = source.IndexOf(',');
        var hasDecimal = decimalSeparator >= 0;
        var digitsBeforeCaret = 0;
        var fractionalDigitsBeforeCaret = 0;
        var caretIsInFraction = hasDecimal && caret > decimalSeparator;
        var integerDigits = new StringBuilder();
        var fractionalDigits = new StringBuilder();

        for (var index = 0; index < source.Length; index++)
        {
            var character = source[index];
            if (character is < '0' or > '9')
                continue;

            if (hasDecimal && index > decimalSeparator)
            {
                fractionalDigits.Append(character);
                if (index < caret)
                    fractionalDigitsBeforeCaret++;
            }
            else
            {
                integerDigits.Append(character);
                if (index < caret)
                    digitsBeforeCaret++;
            }
        }

        return new EditingParts(
            integerDigits.ToString(),
            fractionalDigits.ToString(),
            digitsBeforeCaret,
            fractionalDigitsBeforeCaret,
            hasDecimal,
            caretIsInFraction);
    }

    private static string NormalizeLeadingZeros(string integer, out int removedLeadingZeros)
    {
        removedLeadingZeros = 0;
        if (integer.Length == 0)
            return integer;

        var normalized = integer.TrimStart('0');
        if (normalized.Length == 0)
        {
            removedLeadingZeros = integer.Length - 1;
            return "0";
        }

        removedLeadingZeros = integer.Length - normalized.Length;
        return normalized;
    }

    private static string GroupDigits(string digits)
    {
        if (digits.Length <= 3)
            return digits;

        var grouped = new StringBuilder(digits.Length + digits.Length / 3);
        var firstGroupLength = digits.Length % 3;
        if (firstGroupLength == 0)
            firstGroupLength = 3;

        grouped.Append(digits.AsSpan(0, firstGroupLength));
        for (var index = firstGroupLength; index < digits.Length; index += 3)
        {
            grouped.Append('.');
            grouped.Append(digits.AsSpan(index, 3));
        }

        return grouped.ToString();
    }

    private static int FindCaretAfterIntegerDigits(string text, int digitCount)
    {
        if (digitCount == 0)
            return 0;

        var seen = 0;
        for (var index = 0; index < text.Length; index++)
        {
            if (!char.IsDigit(text[index]))
                continue;

            if (++seen == digitCount)
                return index + 1;
        }

        return text.Length;
    }

    private static int FindCaretAfterDecimal(string text, int fractionalDigitCount)
    {
        var separator = text.IndexOf(',');
        if (separator < 0)
            return text.Length;

        var caret = separator + 1;
        for (var seen = 0; seen < fractionalDigitCount && caret < text.Length; caret++)
        {
            if (char.IsDigit(text[caret]))
                seen++;
        }

        return caret;
    }

    private sealed record EditingParts(
        string Integer,
        string Fraction,
        int DigitsBeforeCaret,
        int FractionDigitsBeforeCaret,
        bool HasDecimal,
        bool CaretIsInFraction);
}
