using System;
using System.Linq;
using System.Threading.Tasks;
using Dapper;
using MySqlConnector;
using ShopHoa.Services;

namespace ShopHoa.Tests;

/// <summary>
/// Đối chiếu snapshot số dư trả trước với số dư hiện tại trên thẻ đối tác.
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

        var khachHangId = await db.QuerySingleOrDefaultAsync<uint?>(
            "SELECT id FROM khach_hang WHERE COALESCE(so_du_tra_truoc,0)>0 ORDER BY so_du_tra_truoc DESC LIMIT 1;");
        if (khachHangId.HasValue)
        {
            var soDu = await db.QuerySingleAsync<decimal>(
                "SELECT COALESCE(so_du_tra_truoc,0) FROM khach_hang WHERE id=@Id;", new { Id = khachHangId.Value });
            await service.RecalculateDebtSnapshotsAsync(true, khachHangId.Value);
            var snapshots = await service.GetDebtSnapshotsAsync(true, khachHangId.Value, null, null, null, 1, 100);
            var cuoi = snapshots.OrderBy(x => x.ThoiGian).ThenBy(x => x.MaChungTu, StringComparer.Ordinal).LastOrDefault();

            ok &= KiemTra(cuoi is not null && cuoi.SoDuTraTruocSau == soDu,
                $"KH {khachHangId}: snapshot cuối phải bằng số dư thống kê {soDu:N0} đ.");
            ok &= KiemTra(snapshots.Any(x => x.SoDuTraTruocSau > 0),
                $"KH {khachHangId}: phải có ít nhất một dòng snapshot có số dư trả trước > 0.");
        }

        var nhaCungCapId = await db.QuerySingleOrDefaultAsync<uint?>(
            "SELECT id FROM nha_cung_cap WHERE COALESCE(so_du_tra_truoc,0)>0 ORDER BY so_du_tra_truoc DESC LIMIT 1;");
        if (nhaCungCapId.HasValue)
        {
            var soDu = await db.QuerySingleAsync<decimal>(
                "SELECT COALESCE(so_du_tra_truoc,0) FROM nha_cung_cap WHERE id=@Id;", new { Id = nhaCungCapId.Value });
            await service.RecalculateDebtSnapshotsAsync(false, nhaCungCapId.Value);
            var snapshots = await service.GetDebtSnapshotsAsync(false, nhaCungCapId.Value, null, null, null, 1, 100);
            var cuoi = snapshots.OrderBy(x => x.ThoiGian).ThenBy(x => x.MaChungTu, StringComparer.Ordinal).LastOrDefault();

            ok &= KiemTra(cuoi is not null && cuoi.SoDuTraTruocSau == soDu,
                $"NCC {nhaCungCapId}: snapshot cuối phải bằng số dư thống kê {soDu:N0} đ.");
        }

        if (ok)
            Console.WriteLine("DB: snapshot số dư trả trước khớp ô thống kê ở cả khách hàng và nhà cung cấp.");
        return ok;
    }

    private static bool KiemTra(bool dieuKien, string thongBao)
    {
        if (!dieuKien)
            Console.WriteLine(thongBao);
        return dieuKien;
    }
}
