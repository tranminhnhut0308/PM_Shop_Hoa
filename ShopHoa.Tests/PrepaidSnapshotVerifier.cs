using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Dapper;
using MySqlConnector;
using ShopHoa.Models;
using ShopHoa.Services;

namespace ShopHoa.Tests;

/// <summary>
/// Đối chiếu snapshot số dư trả trước với các biến động thực tế theo trình tự thời gian.
/// </summary>
internal static class PrepaidSnapshotVerifier
{
    public static async Task<bool> RunAsync()
    {
        var config = new DatabaseConfigService().Load();
        var csb = new MySqlConnectionStringBuilder
        {
            Server = config.Server,
            Port = (uint)config.Port,
            Database = config.Database,
            UserID = config.User,
            Password = config.Password,
            SslMode = MySqlSslMode.None,
            CharacterSet = "utf8mb4"
        };
        await using var db = new MySqlConnection(csb.ConnectionString);
        await db.OpenAsync();

        var service = new DatabaseService();
        var ok = true;

        var doiTacCanKiemTra = await db.QueryAsync<(uint Id, string Ma, decimal SoDu)>(
            """
            SELECT kh.id AS Id, kh.ma_khach_hang AS Ma, COALESCE(kh.so_du_tra_truoc,0) AS SoDu
            FROM khach_hang kh
            WHERE EXISTS (SELECT 1 FROM lich_su_tra_truoc_khach_hang ls WHERE ls.khach_hang_id = kh.id)
            ORDER BY kh.so_du_tra_truoc DESC
            LIMIT 5;
            """);

        foreach (var kh in doiTacCanKiemTra)
            ok &= await KiemTraKhachHangAsync(db, service, kh.Id, kh.Ma, kh.SoDu, laKhachHang: true);

        var nhaCungCaps = await db.QueryAsync<(uint Id, string Ma, decimal SoDu)>(
            """
            SELECT ncc.id AS Id, ncc.ma_nha_cung_cap AS Ma, COALESCE(ncc.so_du_tra_truoc,0) AS SoDu
            FROM nha_cung_cap ncc
            WHERE EXISTS (SELECT 1 FROM lich_su_tra_truoc_ncc ls WHERE ls.nha_cung_cap_id = ncc.id)
            ORDER BY ncc.so_du_tra_truoc DESC
            LIMIT 5;
            """);

        foreach (var ncc in nhaCungCaps)
            ok &= await KiemTraKhachHangAsync(db, service, ncc.Id, ncc.Ma, ncc.SoDu, laKhachHang: false);

        ok &= await KiemTraTruongHopBaoCaoAsync(db, service);

        if (ok)
            Console.WriteLine("DB: snapshot số dư trả trước khớp lịch sử biến động theo thời gian thực tế.");
        return ok;
    }

    private static async Task<bool> KiemTraKhachHangAsync(
        MySqlConnection db,
        DatabaseService service,
        uint doiTacId,
        string ma,
        decimal soDuHienTai,
        bool laKhachHang)
    {
        var bang = laKhachHang ? "lich_su_tra_truoc_khach_hang" : "lich_su_tra_truoc_ncc";
        var cot = laKhachHang ? "khach_hang_id" : "nha_cung_cap_id";
        var suKiens = (await db.QueryAsync<SuKienTraTruoc>(
            $"""
            SELECT id AS Id, ma_giao_dich AS MaGiaoDich, loai_giao_dich AS LoaiGiaoDich,
                   loai_chung_tu AS LoaiChungTu, ma_chung_tu AS MaChungTu,
                   so_tien AS SoTien, so_du_truoc AS SoDuTruoc, so_du_sau AS SoDuSau,
                   thoi_gian AS ThoiGian
            FROM {bang} WHERE {cot}=@Id
            ORDER BY thoi_gian ASC, id ASC;
            """, new { Id = doiTacId })).AsList();

        var tongLuyKe = suKiens.Sum(x => x.ThayDoi);
        if (!KiemTra(tongLuyKe == soDuHienTai,
                $"{(laKhachHang ? "KH" : "NCC")} {ma}: tổng biến động {tongLuyKe:N0} phải bằng số dư hiện tại {soDuHienTai:N0}."))
            return false;

        await service.RecalculateDebtSnapshotsAsync(laKhachHang, doiTacId);
        var snapshots = await service.GetDebtSnapshotsAsync(laKhachHang, doiTacId, null, null, null, 1, 500);
        if (snapshots.Count == 0)
            return KiemTra(false, $"{ma}: phải có ít nhất một dòng snapshot công nợ.");

        var lichSu = TinhSoDuLuyKeDenThoiDiem(suKiens);
        foreach (var snapshot in snapshots)
        {
            var expected = TimSoDuTaiThoiDiem(lichSu, snapshot.MaChungTu, snapshot.ThoiGian);
            if (!KiemTra(snapshot.SoDuTraTruocSau == expected,
                    $"{ma} / {snapshot.MaChungTu}: snapshot {snapshot.SoDuTraTruocSau:N0} phải bằng số dư lũy kế tại thời điểm {expected:N0}."))
                return false;
        }

        return true;
    }

    private static async Task<bool> KiemTraTruongHopBaoCaoAsync(MySqlConnection db, DatabaseService service)
    {
        var kh = await db.QuerySingleOrDefaultAsync<(uint? Id, decimal SoDu)>(
            """
            SELECT id AS Id, COALESCE(so_du_tra_truoc,0) AS SoDu
            FROM khach_hang WHERE ma_khach_hang='KH001025' LIMIT 1;
            """);
        if (!kh.Id.HasValue)
            return true;

        var suKiens = (await db.QueryAsync<SuKienTraTruoc>(
            """
            SELECT id AS Id, ma_giao_dich AS MaGiaoDich, loai_giao_dich AS LoaiGiaoDich,
                   loai_chung_tu AS LoaiChungTu, ma_chung_tu AS MaChungTu,
                   so_tien AS SoTien, so_du_truoc AS SoDuTruoc, so_du_sau AS SoDuSau,
                   thoi_gian AS ThoiGian
            FROM lich_su_tra_truoc_khach_hang WHERE khach_hang_id=@Id
            ORDER BY thoi_gian ASC, id ASC;
            """, new { Id = kh.Id.Value })).AsList();

        if (!suKiens.Any(x => x.MaChungTu == "PT0086")
            || !suKiens.Any(x => x.MaChungTu == "PT0092")
            || !suKiens.Any(x => x.MaChungTu == "HD261130-004"))
            return true;

        await service.RecalculateDebtSnapshotsAsync(true, kh.Id.Value);
        var snapshots = await service.GetDebtSnapshotsAsync(true, kh.Id.Value, null, null, null, 1, 500);

        var expected = new Dictionary<string, decimal>
        {
            ["PT0086"] = 200_000m,
            ["PT0092"] = 300_000m,
            ["HD261130-004"] = 250_000m
        };

        foreach (var pair in expected)
        {
            var snapshot = snapshots.FirstOrDefault(x => x.MaChungTu == pair.Key);
            if (!KiemTra(snapshot is not null && snapshot.SoDuTraTruocSau == pair.Value,
                    $"KH001025 / {pair.Key}: số dư sau giao dịch phải là {pair.Value:N0} đ."))
                return false;
        }

        return KiemTra(kh.SoDu == 250_000m,
            $"KH001025: số dư trả trước hiện tại phải là 250.000 đ, thực tế {kh.SoDu:N0} đ.");
    }

    private static decimal TimSoDuTaiThoiDiem(
        IReadOnlyList<(SuKienTraTruoc SuKien, decimal SoDu)> lichSu,
        string maChungTu,
        DateTime thoiGian)
    {
        var cungChungTu = lichSu
            .Where(x => x.SuKien.ThoiGian == thoiGian
                        && string.Equals(x.SuKien.MaChungTu, maChungTu, StringComparison.Ordinal))
            .ToList();
        if (cungChungTu.Count > 0)
            return cungChungTu[^1].SoDu;

        var truocDo = lichSu.Where(x => x.SuKien.ThoiGian <= thoiGian).ToList();
        return truocDo.Count > 0 ? truocDo[^1].SoDu : 0m;
    }

    private static IReadOnlyList<(SuKienTraTruoc SuKien, decimal SoDu)> TinhSoDuLuyKeDenThoiDiem(
        IReadOnlyList<SuKienTraTruoc> suKiens)
    {
        var result = new List<(SuKienTraTruoc, decimal)>();
        decimal running = 0m;
        foreach (var suKien in suKiens.OrderBy(x => x.ThoiGian).ThenBy(x => x.Id))
        {
            running += suKien.ThayDoi;
            result.Add((suKien, running));
        }
        return result;
    }

    private static bool KiemTra(bool dieuKien, string thongBao)
    {
        if (!dieuKien)
            Console.WriteLine(thongBao);
        return dieuKien;
    }
}
