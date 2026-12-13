using ShopHoa.Helpers;

namespace ShopHoa.Tests;

internal static class ThanhToanBanHangCalculatorVerifier
{
    public static int Run()
    {
        var cases = new[]
        {
            (NoCu: 387_000m, HoaDon: 70_000m, KhachDua: 500_000m, Expected: -43_000m),
            (NoCu: 387_000m, HoaDon: 70_000m, KhachDua: 457_000m, Expected: 0m),
            (NoCu: 387_000m, HoaDon: 70_000m, KhachDua: 400_000m, Expected: 57_000m),
            (NoCu: 0m, HoaDon: 70_000m, KhachDua: 100_000m, Expected: -30_000m),
        };

        foreach (var item in cases)
        {
            var result = ThanhToanBanHangCalculator.Tinh(item.NoCu, item.HoaDon, item.KhachDua);
            if (result.CongNoSau != item.Expected)
            {
                Console.Error.WriteLine($"FAIL: {item.NoCu}/{item.HoaDon}/{item.KhachDua} => {result.CongNoSau}, expected {item.Expected}");
                return 1;
            }

            Console.WriteLine($"PASS: nợ cũ {item.NoCu:N0}, hóa đơn {item.HoaDon:N0}, khách đưa {item.KhachDua:N0} => còn lại {result.CongNoSau:N0}");
        }

        return 0;
    }
}
