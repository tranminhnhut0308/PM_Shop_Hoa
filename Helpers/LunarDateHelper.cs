using System;

namespace ShopHoa.Helpers;

/// <summary>
/// Chuyển đổi lịch Âm/Dương cho các preset thời gian "âm lịch" của Issue #146.
/// Bảng dữ liệu 1900-2100 theo chuẩn lịch Âm (bit 16-19: tháng nhuận, bit 5-16:
/// ngày tháng lớn/nhỏ, 4 bit thấp: số tháng nhuận).
/// </summary>
public static class LunarDateHelper
{
    private static readonly int[] LunarInfo =
    [
        0x04BD8, 0x04AE0, 0x0A570, 0x054D5, 0x0D260, 0x0D950, 0x16554, 0x056A0, 0x09AD0, 0x055D2, // 1900-1909
        0x04AE0, 0x0A5B6, 0x0A4D0, 0x0D250, 0x1D255, 0x0B540, 0x0D6A0, 0x0ADA2, 0x095B0, 0x14977, // 1910-1919
        0x04970, 0x0A4B0, 0x0B4B5, 0x06A50, 0x06D40, 0x1AB54, 0x02B60, 0x09570, 0x052F2, 0x04970, // 1920-1929
        0x06566, 0x0D4A0, 0x0EA50, 0x06E95, 0x05AD0, 0x02B60, 0x186E3, 0x092E0, 0x1C8D7, 0x0C950, // 1930-1939
        0x0D4A0, 0x1D8A6, 0x0B550, 0x056A0, 0x1A5B4, 0x025D0, 0x092D0, 0x0D2B2, 0x0A950, 0x0B557, // 1940-1949
        0x06CA0, 0x0B550, 0x15355, 0x04DA0, 0x0A5B0, 0x14573, 0x052B0, 0x0A9A8, 0x0E950, 0x06AA0, // 1950-1959
        0x0AEA6, 0x0AB50, 0x04B60, 0x0AAE4, 0x0A570, 0x05260, 0x0F263, 0x0D950, 0x05B57, 0x056A0, // 1960-1969
        0x096D0, 0x04DD5, 0x04AD0, 0x0A4D0, 0x0D4D4, 0x0D250, 0x0D558, 0x0B540, 0x0B6A0, 0x195A6, // 1970-1979
        0x095B0, 0x049B0, 0x0A974, 0x0A4B0, 0x0B27A, 0x06A50, 0x06D40, 0x0AF46, 0x0AB60, 0x09570, // 1980-1989
        0x04AF5, 0x04970, 0x064B0, 0x074A3, 0x0EA50, 0x06B58, 0x055C0, 0x0AB60, 0x096D5, 0x092E0, // 1990-1999
        0x0C960, 0x0D954, 0x0D4A0, 0x0DA50, 0x07552, 0x056A0, 0x0ABB7, 0x025D0, 0x092D0, 0x0CAB5, // 2000-2009
        0x0A950, 0x0B4A0, 0x0BAA4, 0x0AD50, 0x055D9, 0x04BA0, 0x0A5B0, 0x15176, 0x052B0, 0x0A930, // 2010-2019
        0x07954, 0x06AA0, 0x0AD50, 0x05B52, 0x04B60, 0x0A6E6, 0x0A4E0, 0x0D260, 0x0EA65, 0x0D530, // 2020-2029
        0x05AA0, 0x076A3, 0x096D0, 0x04AFB, 0x04AD0, 0x0A4D0, 0x1D0B6, 0x0D250, 0x0D520, 0x0DD45, // 2030-2039
        0x0B5A0, 0x056D0, 0x055B2, 0x049B0, 0x0A577, 0x0A4B0, 0x0AA50, 0x1B255, 0x06D20, 0x0ADA0, // 2040-2049
        0x14B63, 0x09370, 0x049F8, 0x04970, 0x064B0, 0x168A6, 0x0EA50, 0x06B20, 0x1A6C4, 0x0AAE0, // 2050-2059
        0x0A2E0, 0x0D2E3, 0x0C960, 0x0D557, 0x0D4A0, 0x0DA50, 0x05D55, 0x056A0, 0x0A6D0, 0x055D4, // 2060-2069
        0x052D0, 0x0A9B8, 0x0A950, 0x0B4A0, 0x0B6A6, 0x0AD50, 0x055A0, 0x0ABA4, 0x0A5B0, 0x052B0, // 2070-2079
        0x0B273, 0x06930, 0x07337, 0x06AA0, 0x0AD50, 0x14B55, 0x04B60, 0x0A570, 0x054E4, 0x0D160, // 2080-2089
        0x0E968, 0x0D520, 0x0DAA0, 0x16AA6, 0x056D0, 0x04AE0, 0x0A9D4, 0x0A2D0, 0x0D150, 0x0F252, // 2090-2099
        0x0D520 // 2100
    ];

    private static readonly DateTime NgayGoc = new(1900, 1, 31);

    public readonly record struct NgayAmLich(int Nam, int Thang, int Ngay, bool LaThangNhuận);

    private static int ThangNhuận(int nam)
        => nam >= 1900 && nam <= 2100 ? LunarInfo[nam - 1900] & 0xF : 0;

    private static int SoNgayThang(int nam, int thang)
        => thang is >= 1 and <= 12 && nam is >= 1900 and <= 2100
            ? (LunarInfo[nam - 1900] & (0x10000 >> thang)) != 0 ? 30 : 29
            : 29;

    private static int SoNgayThangNhuận(int nam)
        => ThangNhuận(nam) != 0 && nam is >= 1900 and <= 2100
            ? (LunarInfo[nam - 1900] & 0x10000) != 0 ? 30 : 29
            : 0;

    private static int SoNgayNam(int nam)
    {
        var soNgay = 348;
        for (var bit = 0x8000; bit > 0x8; bit >>= 1)
            if ((LunarInfo[nam - 1900] & bit) != 0) soNgay++;
        return soNgay + SoNgayThangNhuận(nam);
    }

    public static bool TryDoiDuongSangAm(DateTime duongLich, out NgayAmLich amLich)
    {
        amLich = default;
        var ngay = duongLich.Date;
        if (ngay < NgayGoc || ngay > new DateTime(2100, 12, 31))
            return false;

        var chenhLech = (int)(ngay - NgayGoc).TotalDays;
        var nam = 1900;
        for (; nam <= 2100; nam++)
        {
            var soNgayNam = SoNgayNam(nam);
            if (chenhLech < soNgayNam) break;
            chenhLech -= soNgayNam;
        }
        if (nam > 2100)
            return false;

        var thangNhuận = ThangNhuận(nam);
        for (var thang = 1; thang <= 12; thang++)
        {
            var soNgay = SoNgayThang(nam, thang);
            if (chenhLech < soNgay)
            {
                amLich = new NgayAmLich(nam, thang, chenhLech + 1, false);
                return true;
            }
            chenhLech -= soNgay;

            if (thangNhuận == thang)
            {
                soNgay = SoNgayThangNhuận(nam);
                if (chenhLech < soNgay)
                {
                    amLich = new NgayAmLich(nam, thang, chenhLech + 1, true);
                    return true;
                }
                chenhLech -= soNgay;
            }
        }
        return false;
    }

    public static bool TryDoiAmSangDuong(int nam, int thang, int ngay, bool laThangNhuận, out DateTime duongLich)
    {
        duongLich = default;
        if (nam < 1900 || nam >= 2100 || thang is < 1 or > 12 || ngay < 1)
            return false;

        var soNgay = 0;
        for (var i = 1900; i < nam; i++)
            soNgay += SoNgayNam(i);

        for (var i = 1; i < thang; i++)
        {
            soNgay += SoNgayThang(nam, i);
            if (ThangNhuận(nam) == i)
                soNgay += SoNgayThangNhuận(nam);
        }

        if (laThangNhuận)
        {
            if (ThangNhuận(nam) != thang)
                return false;
            if (ngay > SoNgayThangNhuận(nam))
                return false;
        }
        else if (ngay > SoNgayThang(nam, thang))
        {
            return false;
        }

        duongLich = NgayGoc.AddDays(soNgay + ngay - 1);
        return true;
    }

    /// <summary>Khoảng thời gian của tháng âm lịch chứa ngày dương lịch đã cho.</summary>
    public static (DateTime TuNgay, DateTime DenNgay) KhoangThangAmLich(DateTime duongLich)
    {
        if (!TryDoiDuongSangAm(duongLich, out var amLich)
            || !TryDoiAmSangDuong(amLich.Nam, amLich.Thang, 1, amLich.LaThangNhuận, out var tuNgay))
            return (duongLich.Date, duongLich.Date);

        var denNgay = tuNgay.AddDays(SoNgayThangCuaNgayAm(amLich) - 1);
        return (tuNgay, denNgay);
    }

    private static int SoNgayThangCuaNgayAm(NgayAmLich amLich)
        => amLich.LaThangNhuận
            ? SoNgayThangNhuận(amLich.Nam)
            : SoNgayThang(amLich.Nam, amLich.Thang);

    /// <summary>Ngày đầu năm âm lịch (Tết) của năm âm chứa ngày dương lịch đã cho.</summary>
    public static DateTime BatDauNamAmLich(DateTime duongLich)
        => TryDoiDuongSangAm(duongLich, out var amLich)
           && TryDoiAmSangDuong(amLich.Nam, 1, 1, false, out var tet)
            ? tet
            : duongLich.Date;
}
