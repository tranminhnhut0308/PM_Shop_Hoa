using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Dapper;
using MySqlConnector;
using ShopHoa.Helpers;
using ShopHoa.Models;

namespace ShopHoa.Services;

public sealed partial class DatabaseService
{
    private static bool _daDamBaoBangSnapshotCongNo;
    private static readonly SemaphoreSlim _khoaDamBaoBangSnapshotCongNo = new(1, 1);
    private static readonly SemaphoreSlim _khoaTinhLaiSnapshotCongNo = new(1, 1);
    private bool? _hasBangDieuChinhCongNo;

    private static string TenBangSnapshot(bool laKhachHang) => laKhachHang
        ? "lich_su_snapshot_cong_no_khach_hang"
        : "lich_su_snapshot_cong_no_nha_cung_cap";

    private static string CotDoiTac(bool laKhachHang) => laKhachHang ? "khach_hang_id" : "nha_cung_cap_id";

    public async Task EnsureDebtSnapshotSchemaAsync()
    {
        if (_daDamBaoBangSnapshotCongNo)
            return;

        await _khoaDamBaoBangSnapshotCongNo.WaitAsync();
        try
        {
            if (_daDamBaoBangSnapshotCongNo)
                return;

            await using var connection = await OpenAsync();

            var cot = CotDoiTac(true);
            await connection.ExecuteAsync(
                $"""
                CREATE TABLE IF NOT EXISTS lich_su_snapshot_cong_no_khach_hang (
                  id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
                  {cot} INT UNSIGNED NOT NULL,
                  ma_chung_tu VARCHAR(50) NOT NULL,
                  loai_giao_dich VARCHAR(30) NOT NULL,
                  thoi_gian DATETIME NOT NULL,
                  tong_tien_hoa_don DECIMAL(15,2) NOT NULL DEFAULT 0,
                  so_tien_thanh_toan DECIMAL(15,2) NOT NULL DEFAULT 0,
                  nguon_tien_tt VARCHAR(50) NOT NULL DEFAULT '',
                  cong_no_truoc DECIMAL(15,2) NOT NULL DEFAULT 0,
                  cong_no_sau DECIMAL(15,2) NOT NULL DEFAULT 0,
                  so_du_tra_truoc_sau DECIMAL(15,2) NOT NULL DEFAULT 0,
                  cap_nhat_luc DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
                  PRIMARY KEY (id),
                  UNIQUE KEY uk_snapshot_kh_chung_tu ({cot}, ma_chung_tu),
                  KEY idx_snapshot_kh_thoi_gian ({cot}, thoi_gian DESC, id DESC)
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
                """);

            cot = CotDoiTac(false);
            await connection.ExecuteAsync(
                $"""
                CREATE TABLE IF NOT EXISTS lich_su_snapshot_cong_no_nha_cung_cap (
                  id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
                  {cot} INT UNSIGNED NOT NULL,
                  ma_chung_tu VARCHAR(50) NOT NULL,
                  loai_giao_dich VARCHAR(30) NOT NULL,
                  thoi_gian DATETIME NOT NULL,
                  tong_tien_hoa_don DECIMAL(15,2) NOT NULL DEFAULT 0,
                  so_tien_thanh_toan DECIMAL(15,2) NOT NULL DEFAULT 0,
                  nguon_tien_tt VARCHAR(50) NOT NULL DEFAULT '',
                  cong_no_truoc DECIMAL(15,2) NOT NULL DEFAULT 0,
                  cong_no_sau DECIMAL(15,2) NOT NULL DEFAULT 0,
                  so_du_tra_truoc_sau DECIMAL(15,2) NOT NULL DEFAULT 0,
                  cap_nhat_luc DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
                  PRIMARY KEY (id),
                  UNIQUE KEY uk_snapshot_ncc_chung_tu ({cot}, ma_chung_tu),
                  KEY idx_snapshot_ncc_thoi_gian ({cot}, thoi_gian DESC, id DESC)
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
                """);

            await EnsureColumnExistsAsync(connection, "lich_su_snapshot_cong_no_khach_hang", "nguon_giao_dich", "VARCHAR(30) NOT NULL DEFAULT ''");
            await EnsureColumnExistsAsync(connection, "lich_su_snapshot_cong_no_khach_hang", "ghi_chu", "TEXT DEFAULT NULL");
            await EnsureColumnExistsAsync(connection, "lich_su_snapshot_cong_no_nha_cung_cap", "nguon_giao_dich", "VARCHAR(30) NOT NULL DEFAULT ''");
            await EnsureColumnExistsAsync(connection, "lich_su_snapshot_cong_no_nha_cung_cap", "ghi_chu", "TEXT DEFAULT NULL");

            _daDamBaoBangSnapshotCongNo = true;
        }
        finally
        {
            _khoaDamBaoBangSnapshotCongNo.Release();
        }
    }

    public async Task RecalculateDebtSnapshotsAsync(
        bool laKhachHang,
        uint doiTacId,
        DateTime? tuThoiDiem = null)
    {
        if (doiTacId == 0)
            return;

        await EnsureDebtSnapshotSchemaAsync();
        await EnsureTraTruocSchemaAsync();
        if (laKhachHang)
        {
            await EnsureBangLichSuThanhToanKhachHangAsync();
            await EnsurePhieuQuyHoaDonColumnsAsync();
            await EnsurePhieuQuyKhachHangColumnsAsync();
            await EnsurePhieuQuyCancelColumnsAsync();
            await EnsureHoaDonTrackingColumnsAsync();
        }
        else
        {
            await EnsureBangLichSuThanhToanNhaCungCapAsync();
        }

        await _khoaTinhLaiSnapshotCongNo.WaitAsync();
        try
        {
            await using var connection = await OpenAsync();
            await using var transaction = await connection.BeginTransactionAsync();
            try
            {
                await RecalculateDebtSnapshotsTrongGiaoDichAsync(
                    connection, transaction, laKhachHang, doiTacId, tuThoiDiem);
                await transaction.CommitAsync();
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }
        finally
        {
            _khoaTinhLaiSnapshotCongNo.Release();
        }
    }

    internal async Task RecalculateDebtSnapshotsTrongGiaoDichAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        bool laKhachHang,
        uint doiTacId,
        DateTime? tuThoiDiem)
    {
        var bangDoiTac = laKhachHang ? "khach_hang" : "nha_cung_cap";
        var soDuTraTruocHienTai = await connection.ExecuteScalarAsync<decimal?>(
            $"SELECT so_du_tra_truoc FROM {bangDoiTac} WHERE id=@Id FOR UPDATE;",
            new { Id = doiTacId }, transaction);
        if (soDuTraTruocHienTai is null)
            return;

        var giaoDichs = laKhachHang
            ? await DocGiaoDichKhachHangAsync(connection, transaction, doiTacId)
            : await DocGiaoDichNhaCungCapAsync(connection, transaction, doiTacId);

        var suKienTraTruoc = await DocSuKienTraTruocAsync(
            connection, transaction, laKhachHang, doiTacId);
        if (suKienTraTruoc.Count > 0)
        {
            var soDuTheoChungTu = DebtSnapshotCalculator.TinhSoDuTraTruocTheoLichSu(
                suKienTraTruoc, giaoDichs);
            foreach (var giaoDich in giaoDichs)
            {
                if (soDuTheoChungTu.TryGetValue(giaoDich.MaChungTu, out var soDu))
                    giaoDich.SoDuTraTruocTaiThoiDiem = soDu;
            }
        }

        var ketQua = DebtSnapshotCalculator.TinhLai(giaoDichs, tuThoiDiem);

        // Số dư hiện tại chỉ được dùng để đối chiếu. Không áp dụng ngược số dư này
        // cho một giao dịch trong quá khứ khi có biến động phát sinh sau giao dịch đó.
        var thoiDienGiaoDichCuoi = ketQua.TatCaSnapshot.Count > 0
            ? ketQua.TatCaSnapshot[^1].ThoiGian
            : (DateTime?)null;
        var coBienDongSauGiaoDichCuoi = suKienTraTruoc.Count > 0 && thoiDienGiaoDichCuoi.HasValue
            && suKienTraTruoc.Any(x => x.ThoiGian > thoiDienGiaoDichCuoi.Value);
        if (suKienTraTruoc.Count > 0
            && !coBienDongSauGiaoDichCuoi
            && ketQua.TatCaSnapshot.Count > 0
            && ketQua.TatCaSnapshot[^1].SoDuTraTruocSau != soDuTraTruocHienTai.Value)
        {
            ketQua.TatCaSnapshot[^1].SoDuTraTruocSau = soDuTraTruocHienTai.Value;
            ketQua.SoDuTraTruocCuoi = soDuTraTruocHienTai.Value;
        }

        var bangSnapshot = TenBangSnapshot(laKhachHang);
        var cotDoiTac = CotDoiTac(laKhachHang);

        var soDongHienCo = await connection.ExecuteScalarAsync<int>(
            $"SELECT COUNT(*) FROM {bangSnapshot} WHERE {cotDoiTac}=@Id;",
            new { Id = doiTacId }, transaction);

        var canGhiToanBo = !tuThoiDiem.HasValue || soDongHienCo < ketQua.TatCaSnapshot.Count;
        var danhSachGhi = canGhiToanBo ? ketQua.TatCaSnapshot : ketQua.SnapshotCanCapNhat;

        if (!canGhiToanBo && tuThoiDiem.HasValue)
        {
            await connection.ExecuteAsync(
                $"DELETE FROM {bangSnapshot} WHERE {cotDoiTac}=@Id AND thoi_gian>=@Tu;",
                new { Id = doiTacId, Tu = tuThoiDiem.Value }, transaction);
        }
        else
        {
            await connection.ExecuteAsync(
                $"DELETE FROM {bangSnapshot} WHERE {cotDoiTac}=@Id;",
                new { Id = doiTacId }, transaction);
        }

        foreach (var snapshot in danhSachGhi)
        {
            await connection.ExecuteAsync(
                $"""
                INSERT INTO {bangSnapshot}
                  ({cotDoiTac}, ma_chung_tu, loai_giao_dich, thoi_gian,
                   tong_tien_hoa_don, so_tien_thanh_toan, nguon_tien_tt, nguon_giao_dich,
                   cong_no_truoc, cong_no_sau, so_du_tra_truoc_sau, ghi_chu)
                VALUES
                  (@Id, @Ma, @Loai, @ThoiGian, @Tong, @DaTra, @Nguon, @NguonGiaoDich, @NoTruoc, @NoSau, @TraTruoc, @GhiChu)
                ON DUPLICATE KEY UPDATE
                  loai_giao_dich = VALUES(loai_giao_dich),
                  thoi_gian = VALUES(thoi_gian),
                  tong_tien_hoa_don = VALUES(tong_tien_hoa_don),
                  so_tien_thanh_toan = VALUES(so_tien_thanh_toan),
                  nguon_tien_tt = VALUES(nguon_tien_tt),
                  nguon_giao_dich = VALUES(nguon_giao_dich),
                  cong_no_truoc = VALUES(cong_no_truoc),
                  cong_no_sau = VALUES(cong_no_sau),
                  so_du_tra_truoc_sau = VALUES(so_du_tra_truoc_sau),
                  ghi_chu = VALUES(ghi_chu);
                """,
                new
                {
                    Id = doiTacId,
                    Ma = snapshot.MaChungTu,
                    Loai = snapshot.Loai.ToString(),
                    snapshot.ThoiGian,
                    Tong = snapshot.TongTienHoaDon,
                    DaTra = snapshot.SoTienThanhToan,
                    Nguon = snapshot.NguonTienThanhToan,
                    NguonGiaoDich = snapshot.NguonGiaoDich,
                    NoTruoc = snapshot.CongNoTruoc,
                    NoSau = snapshot.CongNoSau,
                    TraTruoc = snapshot.SoDuTraTruocSau,
                    GhiChu = string.IsNullOrWhiteSpace(snapshot.GhiChu) ? null : snapshot.GhiChu
                }, transaction);
        }
    }

    private static async Task<IReadOnlyList<SuKienTraTruoc>> DocSuKienTraTruocAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        bool laKhachHang,
        uint doiTacId)
    {
        var bang = laKhachHang
            ? "lich_su_tra_truoc_khach_hang"
            : "lich_su_tra_truoc_ncc";
        var cot = CotDoiTac(laKhachHang);

        var rows = await connection.QueryAsync<SuKienTraTruoc>(
            $"""
            SELECT id AS Id,
                   ma_giao_dich AS MaGiaoDich,
                   loai_giao_dich AS LoaiGiaoDich,
                   loai_chung_tu AS LoaiChungTu,
                   ma_chung_tu AS MaChungTu,
                   so_tien AS SoTien,
                   so_du_truoc AS SoDuTruoc,
                   so_du_sau AS SoDuSau,
                   thoi_gian AS ThoiGian
            FROM {bang}
            WHERE {cot}=@Id
            ORDER BY thoi_gian ASC, id ASC;
            """,
            new { Id = doiTacId }, transaction);

        return rows.AsList();
    }

    private async Task<bool> HasBangDieuChinhCongNoAsync(MySqlConnection connection, MySqlTransaction? transaction)
    {
        if (_hasBangDieuChinhCongNo.HasValue)
            return _hasBangDieuChinhCongNo.Value;

        var count = await connection.ExecuteScalarAsync<long>(
            """
            SELECT COUNT(*) FROM information_schema.TABLES
            WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'dieu_chinh_cong_no';
            """,
            transaction: transaction);
        _hasBangDieuChinhCongNo = count > 0;
        return _hasBangDieuChinhCongNo.Value;
    }

    private async Task<IReadOnlyList<GiaoDichCongNo>> DocGiaoDichKhachHangAsync(
        MySqlConnection connection, MySqlTransaction transaction, uint khachHangId)
    {
        var khachInfo = await connection.QueryFirstOrDefaultAsync<(string? Ma, string? Ten)>(
            """
            SELECT COALESCE(TRIM(ma_khach_hang), '') AS Ma,
                   COALESCE(TRIM(ten_khach_hang), '') AS Ten
            FROM khach_hang
            WHERE id = @Id
            LIMIT 1;
            """,
            new { Id = khachHangId }, transaction);

        var maKhach = khachInfo.Ma?.Trim() ?? string.Empty;
        var tenKhach = khachInfo.Ten?.Trim() ?? string.Empty;
        var laKhachLe = LaTenKhachLe(maKhach, tenKhach);

        var tenKhachLaDuyNhat = false;
        if (!laKhachLe && tenKhach.Length > 0)
        {
            var cungTen = (await connection.QueryAsync<string>(
                """
                SELECT COALESCE(TRIM(ten_khach_hang), '')
                FROM khach_hang
                WHERE trang_thai = 1
                  AND TRIM(ten_khach_hang) = @Ten;
                """,
                new { Ten = tenKhach }, transaction)).AsList();

            // Kiểm tra duy nhất chính xác có phân biệt dấu tiếng Việt (tránh utf8mb4_unicode_ci ghép nhầm "Lê Minh" với "Lệ Minh").
            tenKhachLaDuyNhat = cungTen.Count(t =>
                string.Equals(t.Trim(), tenKhach, StringComparison.OrdinalIgnoreCase)) == 1;
        }

        var hoaDons = (await connection.QueryAsync<HoaDonCongNoNguon>(
            """
            SELECT id AS Id,
                   ma_hoa_don AS MaHoaDon,
                   thoi_gian_ban AS ThoiGian,
                   khach_can_tra AS KhachCanTra,
                   khach_da_thanh_toan AS KhachDaThanhToan,
                   COALESCE(doanh_so_da_ghi_nhan, 1) AS DoanhSoDaGhiNhan
            FROM hoa_don_ban_hang
            WHERE khach_hang_id = @Id
              AND COALESCE(trang_thai_hoa_don, 'HOAN_THANH') NOT IN ('DA_HUY', 'HUY', 'LUU_TAM');
            """, new { Id = khachHangId }, transaction)).AsList();

        var thanhToanPhanBos = (await connection.QueryAsync<ThanhToanPhanBoNguon>(
            """
            SELECT tt.id AS Id,
                   tt.hoa_don_id AS HoaDonId,
                   tt.so_tien AS SoTien,
                   tt.ma_giao_dich AS MaGiaoDich,
                   tt.ghi_chu AS GhiChu,
                   tt.thoi_gian AS ThoiGian
            FROM thanh_toan tt
            INNER JOIN hoa_don_ban_hang hd ON hd.id = tt.hoa_don_id
            WHERE hd.khach_hang_id = @Id
              AND COALESCE(hd.trang_thai_hoa_don, 'HOAN_THANH') NOT IN ('DA_HUY', 'HUY', 'LUU_TAM')
              AND COALESCE(tt.trang_thai, 'HOAN_THANH') = 'HOAN_THANH';
            """, new { Id = khachHangId }, transaction)).AsList();

        var phieuThus = (await connection.QueryAsync<PhieuThuCongNoNguon>(
            """
            SELECT id AS Id,
                   ma_giao_dich AS MaGiaoDich,
                   thoi_gian AS ThoiGian,
                   so_tien AS SoTien,
                   ghi_chu AS GhiChu
            FROM lich_su_thanh_toan_cong_no_khach_hang
            WHERE khach_hang_id = @Id
              AND COALESCE(trang_thai, 'HOAN_THANH') = 'HOAN_THANH';
            """, new { Id = khachHangId }, transaction)).AsList();

        var coCotKhachHang = _hasPhieuQuyKhachHangColumns == true;
        var coCotHoaDon = _hasPhieuQuyHoaDonColumns == true;
        var hoaDonIds = hoaDons.Select(h => h.Id).ToArray();
        var maHoaDons = hoaDons.Select(h => h.MaHoaDon.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

        var dieuKienKhach = new List<string>();
        if (coCotKhachHang)
        {
            dieuKienKhach.Add("pc.khach_hang_id = @Id");
            if (!laKhachLe && maKhach.Length > 0)
                dieuKienKhach.Add("(pc.khach_hang_id IS NULL AND TRIM(COALESCE(pc.ma_khach_hang, '')) = @MaKhach)");
        }
        if (coCotHoaDon && hoaDonIds.Length > 0)
            dieuKienKhach.Add("(pc.hoa_don_ban_hang_id IN @HoaDonIds)");
        if (coCotHoaDon && maHoaDons.Length > 0)
            dieuKienKhach.Add("(pc.ma_hoa_don IN @MaHoaDons)");
        if (tenKhachLaDuyNhat)
        {
            var dieuKienChuaGanKhach = coCotKhachHang
                ? "pc.khach_hang_id IS NULL AND TRIM(COALESCE(pc.ma_khach_hang, '')) = '' AND "
                : string.Empty;
            dieuKienKhach.Add($"({dieuKienChuaGanKhach}TRIM(COALESCE(pc.nguoi_nop_nhan, '')) = @TenKhach)");
        }

        var phieuQuys = new List<PhieuQuyKhachHangNguon>();
        if (dieuKienKhach.Count > 0)
        {
            var cotKhachSelect = coCotKhachHang
                ? "pc.khach_hang_id AS KhachHangId, pc.ma_khach_hang AS MaKhachHang,"
                : "CAST(NULL AS UNSIGNED) AS KhachHangId, CAST(NULL AS CHAR(50)) AS MaKhachHang,";
            var cotHoaDonSelect = coCotHoaDon
                ? "pc.hoa_don_ban_hang_id AS HoaDonBanHangId, pc.ma_hoa_don AS MaHoaDon,"
                : "CAST(NULL AS UNSIGNED) AS HoaDonBanHangId, CAST(NULL AS CHAR(50)) AS MaHoaDon,";

            var rawPhieuQuys = (await connection.QueryAsync<PhieuQuyKhachHangNguon>(
                $"""
                SELECT pc.id AS Id,
                       pc.ma_phieu_chi AS MaPhieu,
                       pc.loai_phieu AS LoaiPhieu,
                       ncp.ma_nhom AS MaNhomChiPhi,
                       pc.thoi_gian_chi AS ThoiGian,
                       pc.so_tien AS SoTien,
                       {cotHoaDonSelect}
                       {cotKhachSelect}
                       pc.nguoi_nop_nhan AS NguoiNopNhan,
                       pc.noi_dung AS NoiDung,
                       pc.ghi_chu AS GhiChu
                FROM phieu_chi pc
                LEFT JOIN nhom_chi_phi ncp ON ncp.id = pc.nhom_chi_phi_id
                WHERE COALESCE(pc.trang_thai, 'HOAN_THANH') = 'HOAN_THANH'
                  AND ({string.Join(" OR ", dieuKienKhach)});
                """,
                new
                {
                    Id = khachHangId,
                    MaKhach = maKhach,
                    TenKhach = tenKhach,
                    HoaDonIds = hoaDonIds.Length > 0 ? hoaDonIds : new ulong[] { 0 },
                    MaHoaDons = maHoaDons.Length > 0 ? maHoaDons : new[] { string.Empty }
                },
                transaction)).AsList();

            var hoaDonIdSet = new HashSet<ulong>(hoaDonIds);
            var maHoaDonSet = new HashSet<string>(maHoaDons, StringComparer.OrdinalIgnoreCase);

            foreach (var pc in rawPhieuQuys)
            {
                var lienKetTrucTiep = (pc.KhachHangId.HasValue && pc.KhachHangId.Value == khachHangId)
                    || (!laKhachLe && maKhach.Length > 0 && string.Equals(pc.MaKhachHang?.Trim(), maKhach, StringComparison.OrdinalIgnoreCase))
                    || (pc.HoaDonBanHangId.HasValue && hoaDonIdSet.Contains(pc.HoaDonBanHangId.Value))
                    || (!string.IsNullOrWhiteSpace(pc.MaHoaDon) && maHoaDonSet.Contains(pc.MaHoaDon.Trim()));

                if (!lienKetTrucTiep)
                {
                    // Khi khớp qua tên trên dữ liệu cũ chưa có khach_hang_id, bắt buộc khớp chính xác
                    // có phân biệt dấu tiếng Việt và thuộc nhóm thu khách hàng / hoàn tiền / không phân nhóm.
                    if (!tenKhachLaDuyNhat
                        || !string.Equals(pc.NguoiNopNhan?.Trim(), tenKhach, StringComparison.OrdinalIgnoreCase))
                        continue;

                    var laThu = LaPhieuThu(pc.LoaiPhieu, pc.MaPhieu);
                    var maNhom = pc.MaNhomChiPhi?.Trim() ?? string.Empty;
                    if (laThu)
                    {
                        if (maNhom.Length > 0
                            && !string.Equals(maNhom, "THU_KHACH_HANG", StringComparison.OrdinalIgnoreCase))
                            continue;
                    }
                    else if (!string.Equals(maNhom, "HOAN_TIEN_KHACH", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                }

                phieuQuys.Add(pc);
            }
        }

        var dieuChinhs = new List<DieuChinhCongNoNguon>();
        if (await HasBangDieuChinhCongNoAsync(connection, transaction))
        {
            var rawDieuChinhs = await connection.QueryAsync<(ulong Id, string Ma, decimal SoTien, string? Loai, string? LyDo, DateTime ThoiGian)>(
                """
                SELECT id AS Id,
                       ma_dieu_chinh AS Ma,
                       so_tien AS SoTien,
                       loai_dieu_chinh AS Loai,
                       ly_do AS LyDo,
                       thoi_gian AS ThoiGian
                FROM dieu_chinh_cong_no
                WHERE khach_hang_id = @Id;
                """,
                new { Id = khachHangId }, transaction);

            foreach (var dc in rawDieuChinhs)
            {
                var loai = (dc.Loai ?? string.Empty).Trim().ToUpperInvariant();
                var soTienCoDau = loai.Contains("GIAM", StringComparison.Ordinal) || loai.Contains("CO", StringComparison.Ordinal)
                    ? -Math.Abs(dc.SoTien)
                    : loai.Contains("TANG", StringComparison.Ordinal) || loai.Contains("NO", StringComparison.Ordinal)
                        ? Math.Abs(dc.SoTien)
                        : dc.SoTien;

                dieuChinhs.Add(new DieuChinhCongNoNguon
                {
                    Id = dc.Id,
                    MaChungTu = string.IsNullOrWhiteSpace(dc.Ma) ? $"DC{dc.Id}" : dc.Ma.Trim(),
                    ThoiGian = dc.ThoiGian,
                    SoTienDieuChinh = soTienCoDau,
                    GhiChu = dc.LyDo
                });
            }
        }

        var phieuTraHangs = new List<PhieuTraHangNguon>();
        if (await HasBangTraHangAsync())
        {
            var rawTraHangs = await connection.QueryAsync<PhieuTraHangNguon>(
                """
                SELECT id AS Id,
                       ma_phieu_tra AS MaPhieuTra,
                       thoi_gian_tra AS ThoiGian,
                       GREATEST(0, COALESCE(tong_tien_tra, 0) - COALESCE(tien_hoan, 0)) AS TongTienTra,
                       ly_do AS GhiChu
                FROM phieu_tra_hang
                WHERE khach_hang_id = @Id
                  AND COALESCE(trang_thai, 'HOAN_THANH') = 'HOAN_THANH';
                """,
                new { Id = khachHangId }, transaction);

            phieuTraHangs.AddRange(rawTraHangs);
        }

        return CustomerDebtTransactionMerger.HopNhat(
            hoaDons,
            thanhToanPhanBos,
            phieuThus,
            phieuQuys,
            dieuChinhs,
            phieuTraHangs);
    }

    private static async Task<IReadOnlyList<GiaoDichCongNo>> DocGiaoDichNhaCungCapAsync(
        MySqlConnection connection, MySqlTransaction transaction, uint nhaCungCapId)
    {
        var phieuNhaps = await connection.QueryAsync<GiaoDichCongNo>(
            """
            SELECT id AS Id, ma_phieu_nhap AS MaChungTu, thoi_gian_nhap AS ThoiGian,
                   tong_tien_nhap AS TongTienHoaDon, da_thanh_toan AS SoTienThanhToan
            FROM phieu_nhap_hang
            WHERE nha_cung_cap_id=@Id
              AND COALESCE(trang_thai,'DA_NHAP_HANG') NOT IN ('DA_HUY','HUY','LUU_TAM');
            """, new { Id = nhaCungCapId }, transaction);

        var thanhToans = await connection.QueryAsync<GiaoDichCongNo>(
            """
            SELECT id AS Id, ma_giao_dich AS MaChungTu, thoi_gian AS ThoiGian,
                   so_tien AS SoTienThanhToan
            FROM lich_su_thanh_toan_cong_no_nha_cung_cap
            WHERE nha_cung_cap_id=@Id AND COALESCE(trang_thai,'HOAN_THANH')='HOAN_THANH';
            """, new { Id = nhaCungCapId }, transaction);

        var danhSach = new List<GiaoDichCongNo>();
        foreach (var pn in phieuNhaps)
        {
            pn.Loai = LoaiGiaoDichCongNo.NhapHang;
            danhSach.Add(pn);
        }
        foreach (var tt in thanhToans)
        {
            tt.Loai = LoaiGiaoDichCongNo.ThanhToan;
            danhSach.Add(tt);
        }
        return danhSach;
    }

    public async Task<IReadOnlyList<SnapshotCongNo>> GetDebtSnapshotsAsync(
        bool laKhachHang,
        uint doiTacId,
        DateTime? tuNgay,
        DateTime? denNgay,
        string? keyword,
        int page,
        int pageSize)
    {
        await EnsureDebtSnapshotSchemaAsync();

        var bang = TenBangSnapshot(laKhachHang);
        var cot = CotDoiTac(laKhachHang);
        var tu = tuNgay?.Date;
        var denKeTiep = denNgay?.Date.AddDays(1);
        var tuKhoa = string.IsNullOrWhiteSpace(keyword) ? string.Empty : keyword.Trim();

        await using var connection = await OpenAsync();

        var rows = await connection.QueryAsync<SnapshotCongNo>(
            $"""
            SELECT ma_chung_tu AS MaChungTu, loai_giao_dich AS Loai, thoi_gian AS ThoiGian,
                   tong_tien_hoa_don AS TongTienHoaDon, so_tien_thanh_toan AS SoTienThanhToan,
                   nguon_tien_tt AS NguonTienThanhToan,
                   COALESCE(nguon_giao_dich, '') AS NguonGiaoDich,
                   cong_no_truoc AS CongNoTruoc,
                   cong_no_sau AS CongNoSau, so_du_tra_truoc_sau AS SoDuTraTruocSau,
                   COALESCE(ghi_chu, '') AS GhiChu
            FROM {bang}
            WHERE {cot}=@Id
              AND (@Tu IS NULL OR thoi_gian >= @Tu)
              AND (@Den IS NULL OR thoi_gian < @Den)
              AND (@TuKhoa = '' OR ma_chung_tu LIKE CONCAT('%', @TuKhoa, '%'))
            ORDER BY thoi_gian DESC, id DESC
            LIMIT @GioiHan OFFSET @BoQua;
            """,
            new
            {
                Id = doiTacId,
                Tu = tu,
                Den = denKeTiep,
                TuKhoa = tuKhoa,
                GioiHan = Math.Max(1, pageSize),
                BoQua = Math.Max(0, (page - 1) * Math.Max(1, pageSize))
            });

        return rows.AsList();
    }

    public async Task<SnapshotCongNo?> GetDebtSnapshotByCodeAsync(
        bool laKhachHang,
        uint doiTacId,
        string maChungTu)
    {
        if (string.IsNullOrWhiteSpace(maChungTu))
            return null;

        await EnsureDebtSnapshotSchemaAsync();
        await RecalculateDebtSnapshotsAsync(laKhachHang, doiTacId);

        var bang = TenBangSnapshot(laKhachHang);
        var cot = CotDoiTac(laKhachHang);

        await using var connection = await OpenAsync();

        return await connection.QueryFirstOrDefaultAsync<SnapshotCongNo>(
            $"""
            SELECT ma_chung_tu AS MaChungTu, loai_giao_dich AS Loai, thoi_gian AS ThoiGian,
                   tong_tien_hoa_don AS TongTienHoaDon, so_tien_thanh_toan AS SoTienThanhToan,
                   nguon_tien_tt AS NguonTienThanhToan,
                   COALESCE(nguon_giao_dich, '') AS NguonGiaoDich,
                   cong_no_truoc AS CongNoTruoc,
                   cong_no_sau AS CongNoSau, so_du_tra_truoc_sau AS SoDuTraTruocSau,
                   COALESCE(ghi_chu, '') AS GhiChu
            FROM {bang}
            WHERE {cot}=@Id AND ma_chung_tu=@Ma
            ORDER BY id DESC LIMIT 1;
            """, new { Id = doiTacId, Ma = maChungTu.Trim() });
    }

    public async Task<int> CountDebtSnapshotsAsync(
        bool laKhachHang,
        uint doiTacId,
        DateTime? tuNgay,
        DateTime? denNgay,
        string? keyword)
    {
        await EnsureDebtSnapshotSchemaAsync();

        var bang = TenBangSnapshot(laKhachHang);
        var cot = CotDoiTac(laKhachHang);
        var tuKhoa = string.IsNullOrWhiteSpace(keyword) ? string.Empty : keyword.Trim();

        await using var connection = await OpenAsync();

        return await connection.ExecuteScalarAsync<int>(
            $"""
            SELECT COUNT(*) FROM {bang}
            WHERE {cot}=@Id
              AND (@Tu IS NULL OR thoi_gian >= @Tu)
              AND (@Den IS NULL OR thoi_gian < @Den)
              AND (@TuKhoa = '' OR ma_chung_tu LIKE CONCAT('%', @TuKhoa, '%'));
            """,
            new
            {
                Id = doiTacId,
                Tu = tuNgay?.Date,
                Den = denNgay?.Date.AddDays(1),
                TuKhoa = tuKhoa
            });
    }

    public async Task<TongHopSnapshotCongNo> GetDebtSnapshotSummaryAsync(
        bool laKhachHang, uint doiTacId)
    {
        await EnsureDebtSnapshotSchemaAsync();

        var bang = TenBangSnapshot(laKhachHang);
        var cot = CotDoiTac(laKhachHang);

        await using var connection = await OpenAsync();

        var rows = await connection.QueryAsync<SnapshotCongNo>(
            $"""
            SELECT ma_chung_tu AS MaChungTu, loai_giao_dich AS Loai, thoi_gian AS ThoiGian,
                   tong_tien_hoa_don AS TongTienHoaDon, so_tien_thanh_toan AS SoTienThanhToan,
                   nguon_tien_tt AS NguonTienThanhToan,
                   COALESCE(nguon_giao_dich, '') AS NguonGiaoDich,
                   cong_no_truoc AS CongNoTruoc,
                   cong_no_sau AS CongNoSau, so_du_tra_truoc_sau AS SoDuTraTruocSau,
                   COALESCE(ghi_chu, '') AS GhiChu
            FROM {bang} WHERE {cot}=@Id;
            """, new { Id = doiTacId });

        return DebtSnapshotCalculator.TongHop(rows);
    }
}
