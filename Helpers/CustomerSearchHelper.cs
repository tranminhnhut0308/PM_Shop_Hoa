using System.Text;
using ShopHoa.Models;

namespace ShopHoa.Helpers;

/// <summary>
/// Tiện ích tìm kiếm khách hàng trên màn bán hàng: chuẩn hóa không dấu / không phân biệt
/// hoa thường, khớp từng từ (AND) trên tên, mã khách hàng và số điện thoại, đồng thời
/// chấm điểm để ưu tiên kết quả khớp tốt nhất lên đầu danh sách gợi ý.
/// </summary>
public static class CustomerSearchHelper
{
    public static string ChuanHoa(string? input) => ProductSearchHelper.ChuanHoa(input);

    public static string[] TachTuKhoa(string? keyword) => ProductSearchHelper.TachTuKhoa(keyword);

    /// <summary>Bỏ mọi ký tự không phải chữ số để so khớp số điện thoại bất kể định dạng.</summary>
    public static string SoDienThoaiChuanHoa(string? soDienThoai)
    {
        if (string.IsNullOrWhiteSpace(soDienThoai))
            return string.Empty;

        var builder = new StringBuilder(soDienThoai.Length);
        foreach (var c in soDienThoai)
        {
            if (char.IsAsciiDigit(c))
                builder.Append(c);
        }

        return builder.ToString();
    }

    private static string NoiDuLieu(KhachHang? khachHang)
    {
        if (khachHang is null)
            return string.Empty;

        return string.Join(
            ' ',
            ChuanHoa(khachHang.TenKhachHang),
            ChuanHoa(khachHang.MaKhachHang),
            SoDienThoaiChuanHoa(khachHang.SoDienThoai));
    }

    /// <summary>
    /// Một khách hàng khớp khi mọi từ trong từ khóa đều xuất hiện trong tên,
    /// mã khách hàng hoặc số điện thoại (đã chuẩn hóa). Không có từ nào thì luôn khớp.
    /// </summary>
    public static bool KhopTimKiem(string? keyword, KhachHang? khachHang)
    {
        var tokens = TachTuKhoa(keyword);
        if (tokens.Length == 0)
            return true;

        var duLieu = NoiDuLieu(khachHang);
        foreach (var token in tokens)
        {
            if (!duLieu.Contains(token, StringComparison.Ordinal))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Điểm càng nhỏ thì độ ưu tiên càng cao (0 là cao nhất):
    /// khớp chính xác &gt; bắt đầu bằng từ khóa &gt; chứa nguyên cụm &gt; chứa đủ các từ &gt; khớp một phần.
    /// </summary>
    public static int TinhDiemUuTien(string? keyword, KhachHang? khachHang)
    {
        var query = ChuanHoa(keyword);
        if (query.Length == 0 || khachHang is null)
            return 999;

        var ten = ChuanHoa(khachHang.TenKhachHang);
        var ma = ChuanHoa(khachHang.MaKhachHang);
        var sdt = SoDienThoaiChuanHoa(khachHang.SoDienThoai);

        if (ten == query)
            return 10;
        if (sdt.Length > 0 && sdt == query)
            return 12;
        if (ma.Length > 0 && ma == query)
            return 14;

        if (ten.StartsWith(query, StringComparison.Ordinal))
            return 20;
        if (sdt.Length > 0 && sdt.StartsWith(query, StringComparison.Ordinal))
            return 25;
        if (ma.Length > 0 && ma.StartsWith(query, StringComparison.Ordinal))
            return 28;

        var viTri = ten.IndexOf(query, StringComparison.Ordinal);
        if (viTri >= 0)
        {
            var dauTu = viTri == 0 || char.IsWhiteSpace(ten[viTri - 1]);
            var cuoiTu = viTri + query.Length == ten.Length || char.IsWhiteSpace(ten[viTri + query.Length]);
            if (dauTu && cuoiTu)
                return 30;
            return dauTu ? 40 : 50;
        }

        var tokens = TachTuKhoa(keyword);
        if (tokens.Length > 0 && tokens.All(t => ten.Contains(t, StringComparison.Ordinal)))
            return 60;

        var duLieu = NoiDuLieu(khachHang);
        if (tokens.Length > 0 && tokens.All(t => duLieu.Contains(t, StringComparison.Ordinal)))
            return 70;

        if (tokens.Any(t => ten.Contains(t, StringComparison.Ordinal)))
            return 80;

        return 100;
    }

    /// <summary>Lọc dữ liệu đã tải theo từ khóa rồi sắp xếp theo độ khớp, giới hạn số kết quả.</summary>
    public static IReadOnlyList<KhachHang> LocVaSapXep(
        string? keyword,
        IEnumerable<KhachHang>? nguon,
        int gioiHan = 20)
    {
        if (nguon is null || TachTuKhoa(keyword).Length == 0)
            return [];

        return nguon
            .Where(kh => KhopTimKiem(keyword, kh))
            .OrderBy(kh => TinhDiemUuTien(keyword, kh))
            .ThenBy(kh => ChuanHoa(kh.TenKhachHang).Length)
            .Take(gioiHan)
            .ToList();
    }
}
