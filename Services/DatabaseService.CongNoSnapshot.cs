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

    private static string TenBangSnapshot(bool laKhachHang) => laKhachHang
        ? "lich_su_snapshot_cong_no_khach_hang"
        : "lich_su_snapshot_cong_no_nha_cung_cap";

    private static string CotDoiTac(bool laKhachHang) => laKhachHang ? "khach_hang_id" : "nha_cung_cap_id";

    private static string MaLoaiDoiTac(bool laKhachHang) => laKhachHang ? "KHACH_HANG" : "NHA_CUNG_CAP";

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

            foreach (var laKhachHang in new[] { true, false })
            {
                var bang = TenBangSnapshot(laKhachHang);
                var cot = CotDoiTac(laKhachHang);
                var uk = laKhachHang ? "uk_snapshot_kh_chung_tu" : "uk_snapshot_ncc_chung_tu";
                var idx = laKhachHang ? "idx_snapshot_kh_thoi_gian" : "idx_snapshot_ncc_thoi_gian";

                await connection.ExecuteAsync(
                    $"""
                    CREATE TABLE IF NOT EXISTS {bang} (
                      id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
                      {cot} INT UNSIGNED NOT NULL,
                      thu_tu_tinh INT NOT NULL DEFAULT 0,
                      giao_dich_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
                      nguon_giao_dich VARCHAR(30) NOT NULL DEFAULT '',
                      ma_chung_tu VARCHAR(50) NOT NULL,
                      loai_giao_dich VARCHAR(30) NOT NULL,
                      thoi_gian DATETIME NOT NULL,
                      tong_tien_hoa_don DECIMAL(15,2) NOT NULL DEFAULT 0,
                      so_tien_thanh_toan DECIMAL(15,2) NOT NULL DEFAULT 0,
                      tien_thanh_toan_thuc_te DECIMAL(15,2) NOT NULL DEFAULT 0,
                      tien_tra_truoc_su_dung DECIMAL(15,2) NOT NULL DEFAULT 0,
                      nguon_tien_tt VARCHAR(50) NOT NULL DEFAULT '',
                      cong_no_truoc DECIMAL(15,2) NOT NULL DEFAULT 0,
                      cong_no_sau DECIMAL(15,2) NOT NULL DEFAULT 0,
                      so_du_tra_truoc_truoc DECIMAL(15,2) NOT NULL DEFAULT 0,
                      so_du_tra_truoc_sau DECIMAL(15,2) NOT NULL DEFAULT 0,
                      cap_nhat_luc DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
                      PRIMARY KEY (id),
                      UNIQUE KEY {uk} ({cot}, ma_chung_tu),
                      KEY {idx} ({cot}, thoi_gian DESC, id DESC)
                    ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
                    """);

                // Nâng cấp an toàn cho bảng đã tồn tại trước khi tái cấu trúc.
                await EnsureColumnExistsAsync(connection, bang, "thu_tu_tinh", "INT NOT NULL DEFAULT 0");
                await EnsureColumnExistsAsync(connection, bang, "giao_dich_id", "BIGINT UNSIGNED NOT NULL DEFAULT 0");
                await EnsureColumnExistsAsync(connection, bang, "nguon_giao_dich", "VARCHAR(30) NOT NULL DEFAULT ''");
                await EnsureColumnExistsAsync(connection, bang, "tien_thanh_toan_thuc_te", "DECIMAL(15,2) NOT NULL DEFAULT 0.00");
                await EnsureColumnExistsAsync(connection, bang, "tien_tra_truoc_su_dung", "DECIMAL(15,2) NOT NULL DEFAULT 0.00");
                await EnsureColumnExistsAsync(connection, bang, "so_du_tra_truoc_truoc", "DECIMAL(15,2) NOT NULL DEFAULT 0.00");
                await EnsureColumnExistsAsync(connection, bang, "ghi_chu", "TEXT NULL");
            }

            // Bảng truy vết phân bổ số dư trả trước vào từng hóa đơn / phiếu nhập cụ thể.
            await connection.ExecuteAsync(
                """
                CREATE TABLE IF NOT EXISTS phan_bo_tra_truoc_cong_no (
                  id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
                  doi_tac_loai VARCHAR(20) NOT NULL,
                  doi_tac_id INT UNSIGNED NOT NULL,
                  ma_chung_tu_hoa_don VARCHAR(50) NOT NULL,
                  giao_dich_id BIGINT UNSIGNED NOT NULL DEFAULT 0,
                  thoi_gian DATETIME NOT NULL,
                  so_tien_phan_bo DECIMAL(15,2) NOT NULL DEFAULT 0.00,
                  so_du_truoc DECIMAL(15,2) NOT NULL DEFAULT 0.00,
                  so_du_sau DECIMAL(15,2) NOT NULL DEFAULT 0.00,
                  cap_nhat_luc DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
                  PRIMARY KEY (id),
                  UNIQUE KEY uk_pbtt_doi_tac_chung_tu (doi_tac_loai, doi_tac_id, ma_chung_tu_hoa_don),
                  KEY idx_pbtt_doi_tac_thoi_gian (doi_tac_loai, doi_tac_id, thoi_gian DESC)
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
                """);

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
        await EnsurePhieuQuyExtraColumnsAsync();
        await EnsurePhieuQuyHoaDonColumnsAsync();
        await EnsurePhieuQuyPhieuNhapColumnsAsync();
        await EnsurePhieuQuyCancelColumnsAsync();
        if (laKhachHang)
        {
            await EnsureHoaDonTrackingColumnsAsync();
            await EnsureBangLichSuThanhToanKhachHangAsync();
        }
        else
        {
            await EnsurePhieuNhapTrackingColumnsAsync();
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

    internal async Task<KetQuaTinhSnapshotCongNo?> RecalculateDebtSnapshotsTrongGiaoDichAsync(
        MySqlConnection connection,
        MySqlTransaction transaction,
        bool laKhachHang,
        uint doiTacId,
        DateTime? tuThoiDiem)
    {
        var loaiDoiTac = laKhachHang ? LoaiDoiTacCongNo.KhachHang : LoaiDoiTacCongNo.NhaCungCap;
        var duLieu = laKhachHang
            ? await DocDuLieuCongNoKhachHangAsync(connection, transaction, doiTacId)
            : await DocDuLieuCongNoNhaCungCapAsync(connection, transaction, doiTacId);

        if (duLieu is null)
            return null;

        var giaoDichs = duLieu.GiaoDichs;
        var suKienTraTruoc = await DocSuKienTraTruocAsync(
            connection, transaction, laKhachHang, doiTacId);

        // Chỉ áp chế độ explicit prepaid khi có sự kiện ngoài luồng (HOAN_TRA / DIEU_CHINH)
        // không thể suy ra hoàn toàn từ các chứng từ hóa đơn & phiếu thu.
        var coSuKienNgoaiLuong = suKienTraTruoc.Any(x =>
            !string.Equals(x.LoaiGiaoDich, "THANH_TOAN_DU", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(x.LoaiGiaoDich, "CAN_TRU_HOA_DON", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(x.LoaiGiaoDich, "CAN_TRU_PHIEU_NHAP", StringComparison.OrdinalIgnoreCase));

        if (coSuKienNgoaiLuong)
        {
            var soDuTheoChungTu = DebtSnapshotCalculator.TinhSoDuTraTruocTheoLichSu(
                suKienTraTruoc, giaoDichs);
            foreach (var giaoDich in giaoDichs)
            {
                if (soDuTheoChungTu.TryGetValue(giaoDich.MaChungTu, out var soDu))
                    giaoDich.SoDuTraTruocTaiThoiDiem = soDu;
            }
        }

        var ketQua = DebtSnapshotCalculator.TinhLai(
            giaoDichs,
            tuThoiDiem,
            soDuNoDauKy: duLieu.SoDuNoDauKy,
            soDuTraTruocDauKy: duLieu.SoDuTraTruocDauKy,
            loaiDoiTac: loaiDoiTac,
            doiTacId: doiTacId);

        // Nếu có sự kiện trả trước ngoài luồng và đối chiếu đúng với số dư cuối hiện tại:
        var thoiDiemGiaoDichCuoi = ketQua.TatCaSnapshot.Count > 0
            ? ketQua.TatCaSnapshot[^1].ThoiGian
            : (DateTime?)null;
        var coBienDongSauGiaoDichCuoi = suKienTraTruoc.Count > 0 && thoiDiemGiaoDichCuoi.HasValue
            && suKienTraTruoc.Any(x => x.ThoiGian > thoiDiemGiaoDichCuoi.Value);
        if (coSuKienNgoaiLuong
            && !coBienDongSauGiaoDichCuoi
            && ketQua.TatCaSnapshot.Count > 0
            && ketQua.TatCaSnapshot[^1].SoDuTraTruocSau != duLieu.SoDuTraTruocHienTai)
        {
            ketQua.TatCaSnapshot[^1].SoDuTraTruocSau = duLieu.SoDuTraTruocHienTai;
            ketQua.SoDuTraTruocCuoi = duLieu.SoDuTraTruocHienTai;
        }

        var bangSnapshot = TenBangSnapshot(laKhachHang);
        var cotDoiTac = CotDoiTac(laKhachHang);

        // Xóa snapshot từ mốc tuThoiDiem trở đi (hoặc toàn bộ nếu tính lại từ đầu) rồi ghi mới trong transaction.
        if (tuThoiDiem.HasValue)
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

        // Loại bỏ các mã chứng từ đã bị xóa/hủy mà không còn trong giao dịch hiện tại
        var maHopLe = ketQua.TatCaSnapshot.Select(x => x.MaChungTu).ToHashSet(StringComparer.Ordinal);
        if (tuThoiDiem.HasValue && maHopLe.Count > 0)
        {
            var maDangLuu = (await connection.QueryAsync<string>(
                $"SELECT ma_chung_tu FROM {bangSnapshot} WHERE {cotDoiTac}=@Id;",
                new { Id = doiTacId }, transaction)).AsList();
            foreach (var maCu in maDangLuu)
            {
                if (!maHopLe.Contains(maCu))
                {
                    await connection.ExecuteAsync(
                        $"DELETE FROM {bangSnapshot} WHERE {cotDoiTac}=@Id AND ma_chung_tu=@Ma;",
                        new { Id = doiTacId, Ma = maCu }, transaction);
                }
            }
        }

        foreach (var snapshot in ketQua.SnapshotCanCapNhat)
        {
            await connection.ExecuteAsync(
                $"""
                INSERT INTO {bangSnapshot}
                  ({cotDoiTac}, thu_tu_tinh, giao_dich_id, nguon_giao_dich, ma_chung_tu, loai_giao_dich, thoi_gian,
                   tong_tien_hoa_don, so_tien_thanh_toan, tien_thanh_toan_thuc_te, tien_tra_truoc_su_dung,
                   nguon_tien_tt, cong_no_truoc, cong_no_sau, so_du_tra_truoc_truoc, so_du_tra_truoc_sau, ghi_chu)
                VALUES
                  (@Id, @ThuTu, @GdId, @NguonGd, @Ma, @Loai, @ThoiGian,
                   @Tong, @DaTra, @ThucTe, @TraTruocDung,
                   @Nguon, @NoTruoc, @NoSau, @TraTruocTruoc, @TraTruocSau, @GhiChu)
                ON DUPLICATE KEY UPDATE
                  thu_tu_tinh = VALUES(thu_tu_tinh),
                  giao_dich_id = VALUES(giao_dich_id),
                  nguon_giao_dich = VALUES(nguon_giao_dich),
                  loai_giao_dich = VALUES(loai_giao_dich),
                  thoi_gian = VALUES(thoi_gian),
                  tong_tien_hoa_don = VALUES(tong_tien_hoa_don),
                  so_tien_thanh_toan = VALUES(so_tien_thanh_toan),
                  tien_thanh_toan_thuc_te = VALUES(tien_thanh_toan_thuc_te),
                  tien_tra_truoc_su_dung = VALUES(tien_tra_truoc_su_dung),
                  nguon_tien_tt = VALUES(nguon_tien_tt),
                  cong_no_truoc = VALUES(cong_no_truoc),
                  cong_no_sau = VALUES(cong_no_sau),
                  so_du_tra_truoc_truoc = VALUES(so_du_tra_truoc_truoc),
                  so_du_tra_truoc_sau = VALUES(so_du_tra_truoc_sau),
                  ghi_chu = VALUES(ghi_chu);
                """,
                new
                {
                    Id = doiTacId,
                    ThuTu = snapshot.ThuTuTinh,
                    GdId = snapshot.GiaoDichId,
                    NguonGd = snapshot.NguonGiaoDich,
                    Ma = snapshot.MaChungTu,
                    Loai = snapshot.Loai.ToString(),
                    snapshot.ThoiGian,
                    Tong = snapshot.TongTienHoaDon,
                    DaTra = snapshot.SoTienThanhToan,
                    ThucTe = snapshot.TienThanhToanThucTe,
                    TraTruocDung = snapshot.TienTraTruocSuDung,
                    Nguon = snapshot.NguonTienThanhToan,
                    NoTruoc = snapshot.CongNoTruoc,
                    NoSau = snapshot.CongNoSau,
                    TraTruocTruoc = snapshot.SoDuTraTruocTruoc,
                    TraTruocSau = snapshot.SoDuTraTruocSau,
                    snapshot.GhiChu
                }, transaction);
        }

        // Lưu bảng truy vết phân bổ số dư trả trước vào từng hóa đơn / phiếu nhập (không tạo giao dịch sổ quỹ giả).
        var maLoaiDoiTac = MaLoaiDoiTac(laKhachHang);
        await connection.ExecuteAsync(
            "DELETE FROM phan_bo_tra_truoc_cong_no WHERE doi_tac_loai=@Loai AND doi_tac_id=@Id;",
            new { Loai = maLoaiDoiTac, Id = doiTacId }, transaction);

        foreach (var pb in ketQua.PhanBoTraTruocs)
        {
            await connection.ExecuteAsync(
                """
                INSERT INTO phan_bo_tra_truoc_cong_no
                  (doi_tac_loai, doi_tac_id, ma_chung_tu_hoa_don, giao_dich_id, thoi_gian,
                   so_tien_phan_bo, so_du_truoc, so_du_sau)
                VALUES
                  (@Loai, @Id, @MaHd, @GdId, @ThoiGian, @SoTien, @Truoc, @Sau)
                ON DUPLICATE KEY UPDATE
                  giao_dich_id = VALUES(giao_dich_id),
                  thoi_gian = VALUES(thoi_gian),
                  so_tien_phan_bo = VALUES(so_tien_phan_bo),
                  so_du_truoc = VALUES(so_du_truoc),
                  so_du_sau = VALUES(so_du_sau);
                """,
                new
                {
                    Loai = maLoaiDoiTac,
                    Id = doiTacId,
                    MaHd = pb.MaChungTuHoaDon,
                    GdId = pb.GiaoDichId,
                    pb.ThoiGian,
                    SoTien = pb.SoTienPhanBo,
                    Truoc = pb.SoDuTruoc,
                    Sau = pb.SoDuSau
                }, transaction);
        }

        // Đồng bộ số dư trả trước trên bảng đối tác theo timeline thực tế (khi không có biến động ngoài luồng).
        if (!coSuKienNgoaiLuong && !coBienDongSauGiaoDichCuoi && duLieu.SoDuTraTruocHienTai != ketQua.SoDuTraTruocCuoi)
        {
            var bangDoiTac = laKhachHang ? "khach_hang" : "nha_cung_cap";
            await connection.ExecuteAsync(
                $"UPDATE {bangDoiTac} SET so_du_tra_truoc = @SoDu WHERE id = @Id;",
                new { SoDu = ketQua.SoDuTraTruocCuoi, Id = doiTacId },
                transaction);
        }

        return ketQua;
    }

    private sealed class DuLieuCongNoDoiTac
    {
        public decimal SoDuNoDauKy { get; set; }
        public decimal SoDuTraTruocDauKy { get; set; }
        public decimal SoDuTraTruocHienTai { get; set; }
        public List<GiaoDichCongNo> GiaoDichs { get; } = new();
    }

    private sealed class HoaDonSnapshotRow
    {
        public ulong Id { get; set; }
        public string MaChungTu { get; set; } = string.Empty;
        public DateTime ThoiGian { get; set; }
        public decimal TongTienHoaDon { get; set; }
        public decimal DaThanhToanGoc { get; set; }
        public bool DoanhSoDaGhiNhan { get; set; }
        public decimal PhanBoPhieuThu { get; set; }
        public decimal CanTruTraTruoc { get; set; }
    }

    private sealed class PhieuNhapSnapshotRow
    {
        public ulong Id { get; set; }
        public string MaChungTu { get; set; } = string.Empty;
        public DateTime ThoiGian { get; set; }
        public decimal TongTienHoaDon { get; set; }
        public decimal DaThanhToanGoc { get; set; }
        public bool TongMuaDaGhiNhan { get; set; }
        public decimal PhanBoThanhToanNcc { get; set; }
        public decimal CanTruTraTruoc { get; set; }
    }

    internal static async Task<KetQuaTinhSnapshotCongNo?> TinhSnapshotCongNoKhachHangReadOnlyAsync(
        MySqlConnection connection,
        uint khachHangId)
    {
        if (khachHangId == 0)
            return null;

        var duLieu = await DocDuLieuCongNoKhachHangAsync(
            connection, transaction: null, khachHangId, khoaCapNhat: false);
        if (duLieu is null)
            return null;

        var giaoDichs = duLieu.GiaoDichs;
        var suKienTraTruoc = await DocSuKienTraTruocAsync(
            connection, transaction: null, laKhachHang: true, khachHangId);

        var coSuKienNgoaiLuong = suKienTraTruoc.Any(x =>
            !string.Equals(x.LoaiGiaoDich, "THANH_TOAN_DU", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(x.LoaiGiaoDich, "CAN_TRU_HOA_DON", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(x.LoaiGiaoDich, "CAN_TRU_PHIEU_NHAP", StringComparison.OrdinalIgnoreCase));

        if (coSuKienNgoaiLuong)
        {
            var soDuTheoChungTu = DebtSnapshotCalculator.TinhSoDuTraTruocTheoLichSu(
                suKienTraTruoc, giaoDichs);
            foreach (var giaoDich in giaoDichs)
            {
                if (soDuTheoChungTu.TryGetValue(giaoDich.MaChungTu, out var soDu))
                    giaoDich.SoDuTraTruocTaiThoiDiem = soDu;
            }
        }

        var ketQua = DebtSnapshotCalculator.TinhLai(
            giaoDichs,
            tuThoiDiem: null,
            soDuNoDauKy: duLieu.SoDuNoDauKy,
            soDuTraTruocDauKy: duLieu.SoDuTraTruocDauKy,
            loaiDoiTac: LoaiDoiTacCongNo.KhachHang,
            doiTacId: khachHangId);

        var thoiDiemGiaoDichCuoi = ketQua.TatCaSnapshot.Count > 0
            ? ketQua.TatCaSnapshot[^1].ThoiGian
            : (DateTime?)null;
        var coBienDongSauGiaoDichCuoi = suKienTraTruoc.Count > 0 && thoiDiemGiaoDichCuoi.HasValue
            && suKienTraTruoc.Any(x => x.ThoiGian > thoiDiemGiaoDichCuoi.Value);
        if (coSuKienNgoaiLuong
            && !coBienDongSauGiaoDichCuoi
            && ketQua.TatCaSnapshot.Count > 0
            && ketQua.TatCaSnapshot[^1].SoDuTraTruocSau != duLieu.SoDuTraTruocHienTai)
        {
            ketQua.TatCaSnapshot[^1].SoDuTraTruocSau = duLieu.SoDuTraTruocHienTai;
            ketQua.SoDuTraTruocCuoi = duLieu.SoDuTraTruocHienTai;
        }

        return ketQua;
    }

    private static async Task<IReadOnlyList<SuKienTraTruoc>> DocSuKienTraTruocAsync(
        MySqlConnection connection,
        MySqlTransaction? transaction,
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

    private static async Task<DuLieuCongNoDoiTac?> DocDuLieuCongNoKhachHangAsync(
        MySqlConnection connection,
        MySqlTransaction? transaction,
        uint khachHangId,
        bool khoaCapNhat = true)
    {
        var lockClause = khoaCapNhat ? "\nFOR UPDATE" : string.Empty;
        var khach = await connection.QueryFirstOrDefaultAsync<(
            uint Id,
            string? TenKhachHang,
            decimal SoDuTraTruoc,
            bool CoDuLieuKiotViet,
            decimal NoCanThuHienTai)>(
            $"""
            SELECT id AS Id,
                   ten_khach_hang AS TenKhachHang,
                   COALESCE(so_du_tra_truoc, 0) AS SoDuTraTruoc,
                   COALESCE(co_du_lieu_kiotviet, 0) AS CoDuLieuKiotViet,
                   COALESCE(no_can_thu_hien_tai, 0) AS NoCanThuHienTai
            FROM khach_hang
            WHERE id=@Id{lockClause};
            """,
            new { Id = khachHangId }, transaction);

        if (khach.Id == 0)
            return null;

        var duLieu = new DuLieuCongNoDoiTac
        {
            SoDuTraTruocHienTai = Math.Max(0m, khach.SoDuTraTruoc)
        };

        // 1. Đọc phiếu thu công nợ chuẩn trong lich_su_thanh_toan_cong_no_khach_hang
        var phieuThus = (await connection.QueryAsync<GiaoDichCongNo>(
            """
            SELECT id AS Id,
                   ma_giao_dich AS MaChungTu,
                   thoi_gian AS ThoiGian,
                   so_tien AS SoTienThanhToan,
                   COALESCE(ghi_chu, '') AS GhiChu
            FROM lich_su_thanh_toan_cong_no_khach_hang
            WHERE khach_hang_id=@Id
              AND CONVERT(COALESCE(trang_thai,'HOAN_THANH') USING utf8mb4) COLLATE utf8mb4_unicode_ci
                  = _utf8mb4'HOAN_THANH' COLLATE utf8mb4_unicode_ci;
            """, new { Id = khachHangId }, transaction)).AsList();

        var maPhieuThuDaCo = new HashSet<string>(
            phieuThus.Select(x => x.MaChungTu),
            StringComparer.OrdinalIgnoreCase);

        foreach (var pt in phieuThus)
        {
            pt.Loai = LoaiGiaoDichCongNo.ThuNo;
            pt.NguonGiaoDich = "PHIEU_THU_CN";
            duLieu.GiaoDichs.Add(pt);
        }

        // 2. Đọc phiếu thu từ Sổ quỹ (phieu_chi):
        //    - Gồm cả phiếu thu nợ trực tiếp hóa đơn (ThuNoHoaDon: hoa_don_ban_hang_id IS NULL, ma_hoa_don IS NOT NULL)
        //      và phiếu thu độc lập Sổ quỹ / import KiotViet (TT00*/TT01*/TT02*/PT*).
        //    - Dùng PhieuQuySql.LaThu để không bỏ sót phiếu PT* có loai_phieu IS NULL.
        //    - KHÔNG lấy phiếu thanh toán ngay lúc bán hàng (hoa_don_ban_hang_id IS NOT NULL / TTHD*)
        //      để tránh cộng trùng với tiền thanh toán ngay trên hóa đơn.
        var phieuQuyDocLap = new List<GiaoDichCongNo>();
        var phieuThuHoaDon = new List<GiaoDichCongNo>();
        var maHoaDonCoTthd = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var phieuThuTheoHoaDonDaCo = new Dictionary<(string MaHoaDon, decimal SoTien), int>();
        var tenKhach = (khach.TenKhachHang ?? string.Empty).Trim();

        var pcRows = (await connection.QueryAsync<(
            ulong Id,
            string MaPhieu,
            DateTime ThoiGian,
            decimal SoTien,
            uint? HoaDonId,
            string? MaHoaDon,
<<<<<<< HEAD
            string? NoiDung,
            string? GhiChu)>(
            $"""
=======
            string? GhiChu)>(
            """
>>>>>>> ab46f0c3ad9d44f9fcdf513ed1e772905d454d4c
            SELECT pc.id AS Id,
                   pc.ma_phieu_chi AS MaPhieu,
                   pc.thoi_gian_chi AS ThoiGian,
                   pc.so_tien AS SoTien,
                   pc.hoa_don_ban_hang_id AS HoaDonId,
                   pc.ma_hoa_don AS MaHoaDon,
<<<<<<< HEAD
                   COALESCE(pc.noi_dung, '') AS NoiDung,
                   COALESCE(pc.ghi_chu, pc.noi_dung, '') AS GhiChu
            FROM phieu_chi pc
            LEFT JOIN nhom_chi_phi ncp ON ncp.id = pc.nhom_chi_phi_id
            WHERE {PhieuQuySql.LaThu}
              AND COALESCE(pc.trang_thai, 'HOAN_THANH') = 'HOAN_THANH'
              AND (ncp.ten_nhom IS NULL
                   OR ncp.ma_nhom = 'THU_KHACH_HANG'
                   OR ncp.ten_nhom = 'Thu khách hàng'
                   OR ncp.ten_nhom LIKE 'Thu%khách hàng%')
              AND ((@TenKhach <> '' AND TRIM(COALESCE(pc.nguoi_nop_nhan, '')) = @TenKhach)
                   OR (pc.hoa_don_ban_hang_id IS NULL
                       AND pc.ma_hoa_don IS NOT NULL
                       AND EXISTS (
                           SELECT 1
                           FROM hoa_don_ban_hang hd
                           WHERE hd.khach_hang_id = @KhachHangId
                             AND hd.ma_hoa_don COLLATE utf8mb4_unicode_ci = pc.ma_hoa_don COLLATE utf8mb4_unicode_ci
                             AND COALESCE(hd.trang_thai_hoa_don, 'HOAN_THANH') NOT IN ('DA_HUY', 'HUY', 'LUU_TAM')
                       )));
            """,
            new { TenKhach = tenKhach, KhachHangId = khachHangId }, transaction)).AsList();
=======
                   COALESCE(pc.ghi_chu, pc.noi_dung, '') AS GhiChu
            FROM phieu_chi pc
            LEFT JOIN nhom_chi_phi ncp ON ncp.id = pc.nhom_chi_phi_id
            WHERE (CONVERT(COALESCE(pc.loai_phieu, '') USING utf8mb4) COLLATE utf8mb4_unicode_ci
                      = CONVERT(CONCAT('T','HU') USING utf8mb4) COLLATE utf8mb4_unicode_ci
                   OR (CONVERT(COALESCE(pc.loai_phieu, '') USING utf8mb4) COLLATE utf8mb4_unicode_ci
                          = _utf8mb4'' COLLATE utf8mb4_unicode_ci
                       AND CONVERT(COALESCE(ncp.ten_nhom, '') USING utf8mb4) COLLATE utf8mb4_unicode_ci
                          = CONVERT(CONCAT('Thu', ' khách hàng') USING utf8mb4) COLLATE utf8mb4_unicode_ci))
              AND CONVERT(COALESCE(pc.trang_thai, 'HOAN_THANH') USING utf8mb4) COLLATE utf8mb4_unicode_ci
                      = _utf8mb4'HOAN_THANH' COLLATE utf8mb4_unicode_ci
              AND (pc.khach_hang_id = @Id
                   OR ((pc.khach_hang_id IS NULL OR pc.khach_hang_id = 0)
                       AND @TenKhach <> ''
                       AND CONVERT(TRIM(COALESCE(pc.nguoi_nop_nhan, '')) USING utf8mb4) COLLATE utf8mb4_unicode_ci
                           = CONVERT(@TenKhach USING utf8mb4) COLLATE utf8mb4_unicode_ci))
              AND (ncp.ten_nhom IS NULL OR CONVERT(ncp.ten_nhom USING utf8mb4) COLLATE utf8mb4_unicode_ci
                      = CONVERT(CONCAT('Thu', ' khách hàng') USING utf8mb4) COLLATE utf8mb4_unicode_ci);
            """,
            new { Id = khachHangId, TenKhach = tenKhach }, transaction)).AsList();
>>>>>>> ab46f0c3ad9d44f9fcdf513ed1e772905d454d4c

        foreach (var pc in pcRows)
        {
            if (pc.MaPhieu.StartsWith("TTHD", StringComparison.OrdinalIgnoreCase))
            {
                // Phiếu thu thanh toán ngay theo hóa đơn (VD TTHD086165 -> HD086165):
                // đã nằm trong cột khach_da_thanh_toan của hóa đơn, chỉ ghi nhận để nhận diện.
                var maHd = pc.MaPhieu.Substring(2);
                maHoaDonCoTthd.Add(maHd);
                continue;
<<<<<<< HEAD
            }

            var noiDung = (pc.NoiDung ?? string.Empty).Trim();
            if (pc.HoaDonId.HasValue
                || noiDung.StartsWith("Thu tiền bán hàng - hóa đơn", StringComparison.OrdinalIgnoreCase))
            {
                // Phiếu thu phát sinh ngay tại thời điểm bán hàng: đã tính trong tiền trả ngay của hóa đơn.
                if (!string.IsNullOrWhiteSpace(pc.MaHoaDon))
                    maHoaDonCoTthd.Add(pc.MaHoaDon.Trim());
                continue;
            }

            if (maPhieuThuDaCo.Contains(pc.MaPhieu))
                continue;

            maPhieuThuDaCo.Add(pc.MaPhieu);
            if (!string.IsNullOrWhiteSpace(pc.MaHoaDon))
            {
                // Phiếu thu nợ trực tiếp cho một hóa đơn (ThuNoHoaDon: hoa_don_ban_hang_id = NULL, ma_hoa_don = HD...):
                // khoản này đã nằm trong bảng thanh_toan (và bị trừ khỏi tiền trả tại quầy của hóa đơn)
                // nên phải hiển thị thành một dòng Phiếu thu riêng đúng thời điểm thu nợ.
                var maHdClean = pc.MaHoaDon.Trim().ToUpperInvariant();
                var khoa = (maHdClean, pc.SoTien);
                phieuThuTheoHoaDonDaCo[khoa] = phieuThuTheoHoaDonDaCo.TryGetValue(khoa, out var dem) ? dem + 1 : 1;

                phieuThuHoaDon.Add(new GiaoDichCongNo
                {
                    Id = pc.Id,
                    NguonGiaoDich = "PHIEU_THU_HD",
                    MaChungTu = pc.MaPhieu,
                    Loai = LoaiGiaoDichCongNo.ThuNo,
                    ThoiGian = pc.ThoiGian,
                    SoTienThanhToan = pc.SoTien,
                    GhiChu = pc.GhiChu ?? string.Empty
                });
            }
            else
            {
                phieuQuyDocLap.Add(new GiaoDichCongNo
                {
                    Id = pc.Id,
                    NguonGiaoDich = "PHIEU_QUY_THU",
                    MaChungTu = pc.MaPhieu,
                    Loai = LoaiGiaoDichCongNo.ThuNo,
                    ThoiGian = pc.ThoiGian,
                    SoTienThanhToan = pc.SoTien,
                    GhiChu = pc.GhiChu ?? string.Empty
                });
=======
>>>>>>> ab46f0c3ad9d44f9fcdf513ed1e772905d454d4c
            }

            if (pc.HoaDonId.HasValue || !string.IsNullOrWhiteSpace(pc.MaHoaDon))
            {
                if (!string.IsNullOrWhiteSpace(pc.MaHoaDon))
                    maHoaDonCoTthd.Add(pc.MaHoaDon.Trim());
                continue;
            }

            if (maPhieuThuDaCo.Contains(pc.MaPhieu))
                continue;

            maPhieuThuDaCo.Add(pc.MaPhieu);
            phieuQuyDocLap.Add(new GiaoDichCongNo
            {
                Id = pc.Id,
                NguonGiaoDich = "PHIEU_QUY_THU",
                MaChungTu = pc.MaPhieu,
                Loai = LoaiGiaoDichCongNo.ThuNo,
                ThoiGian = pc.ThoiGian,
                SoTienThanhToan = pc.SoTien,
                GhiChu = pc.GhiChu ?? string.Empty
            });
        }

        // 2b. Fallback an toàn cho các lần thu nợ hóa đơn lẻ trong bảng thanh_toan (ma_giao_dich IS NULL)
        //     mà dữ liệu cũ không có dòng phieu_chi tương ứng, tránh mất phiếu thu hoặc lệch công nợ.
        var thanhToanLeRows = (await connection.QueryAsync<(
            ulong Id,
            string MaThanhToan,
            string MaHoaDon,
            DateTime ThoiGian,
            decimal SoTien,
            string? GhiChu)>(
            """
            SELECT tt.id AS Id,
                   tt.ma_thanh_toan AS MaThanhToan,
                   hd.ma_hoa_don AS MaHoaDon,
                   tt.thoi_gian AS ThoiGian,
                   tt.so_tien AS SoTien,
                   COALESCE(tt.ghi_chu, '') AS GhiChu
            FROM thanh_toan tt
            INNER JOIN hoa_don_ban_hang hd ON hd.id = tt.hoa_don_id
            WHERE hd.khach_hang_id = @Id
              AND COALESCE(hd.trang_thai_hoa_don, 'HOAN_THANH') NOT IN ('DA_HUY', 'HUY', 'LUU_TAM')
              AND (tt.ma_giao_dich IS NULL OR TRIM(tt.ma_giao_dich) = '')
              AND COALESCE(tt.trang_thai, 'HOAN_THANH') = 'HOAN_THANH'
              AND tt.so_tien > 0;
            """,
            new { Id = khachHangId }, transaction)).AsList();

        foreach (var tt in thanhToanLeRows)
        {
            var khoa = (tt.MaHoaDon.Trim().ToUpperInvariant(), tt.SoTien);
            if (phieuThuTheoHoaDonDaCo.TryGetValue(khoa, out var conLai) && conLai > 0)
            {
                phieuThuTheoHoaDonDaCo[khoa] = conLai - 1;
                continue;
            }

            if (string.IsNullOrWhiteSpace(tt.MaThanhToan) || maPhieuThuDaCo.Contains(tt.MaThanhToan))
                continue;

            maPhieuThuDaCo.Add(tt.MaThanhToan);
            phieuThuHoaDon.Add(new GiaoDichCongNo
            {
                Id = tt.Id,
                NguonGiaoDich = "THANH_TOAN_HD",
                MaChungTu = tt.MaThanhToan,
                Loai = LoaiGiaoDichCongNo.ThuNo,
                ThoiGian = tt.ThoiGian,
                SoTienThanhToan = tt.SoTien,
                GhiChu = string.IsNullOrWhiteSpace(tt.GhiChu)
                    ? $"Thu nợ hóa đơn {tt.MaHoaDon}"
                    : tt.GhiChu
            });
        }

        foreach (var ptHd in phieuThuHoaDon)
            duLieu.GiaoDichs.Add(ptHd);

        foreach (var pq in phieuQuyDocLap)
            duLieu.GiaoDichs.Add(pq);

        // 3. Đọc hóa đơn bán hàng hợp lệ kèm khoản đã phân bổ từ phiếu thu / trả trước để không cộng trùng
        var hoaDons = (await connection.QueryAsync<HoaDonSnapshotRow>(
            """
            SELECT hd.id AS Id,
                   hd.ma_hoa_don AS MaChungTu,
                   hd.thoi_gian_ban AS ThoiGian,
                   hd.khach_can_tra AS TongTienHoaDon,
                   hd.khach_da_thanh_toan AS DaThanhToanGoc,
                   COALESCE(hd.doanh_so_da_ghi_nhan, 1) AS DoanhSoDaGhiNhan,
                   COALESCE((
                       SELECT SUM(tt.so_tien)
                       FROM thanh_toan tt
                       WHERE tt.hoa_don_id = hd.id
                         AND CONVERT(COALESCE(tt.trang_thai, 'HOAN_THANH') USING utf8mb4) COLLATE utf8mb4_unicode_ci
                               = _utf8mb4'HOAN_THANH' COLLATE utf8mb4_unicode_ci
                   ), 0) AS PhanBoPhieuThu,
                   COALESCE((
                       SELECT SUM(lt.so_tien)
                       FROM lich_su_tra_truoc_khach_hang lt
                       WHERE lt.khach_hang_id = hd.khach_hang_id
<<<<<<< HEAD
                         AND lt.ma_chung_tu COLLATE utf8mb4_unicode_ci = hd.ma_hoa_don COLLATE utf8mb4_unicode_ci
                         AND lt.loai_giao_dich = 'CAN_TRU_HOA_DON'
=======
                         AND CONVERT(lt.ma_chung_tu USING utf8mb4) COLLATE utf8mb4_unicode_ci
                               = CONVERT(hd.ma_hoa_don USING utf8mb4) COLLATE utf8mb4_unicode_ci
              AND CONVERT(lt.loai_giao_dich USING utf8mb4) COLLATE utf8mb4_unicode_ci
                    = _utf8mb4'CAN_TRU_HOA_DON' COLLATE utf8mb4_unicode_ci
>>>>>>> ab46f0c3ad9d44f9fcdf513ed1e772905d454d4c
                   ), 0) AS CanTruTraTruoc
            FROM hoa_don_ban_hang hd
            WHERE hd.khach_hang_id=@Id
              AND CONVERT(COALESCE(hd.trang_thai_hoa_don,'HOAN_THANH') USING utf8mb4) COLLATE utf8mb4_unicode_ci
                    NOT IN (CONVERT(CONCAT('DA', '_HUY') USING utf8mb4) COLLATE utf8mb4_unicode_ci,
                            CONVERT('HUY' USING utf8mb4) COLLATE utf8mb4_unicode_ci,
                            CONVERT('LUU_TAM' USING utf8mb4) COLLATE utf8mb4_unicode_ci);
            """, new { Id = khachHangId }, transaction)).AsList();

        var coPhieuQuyImportDocLap = phieuQuyDocLap.Count > 0;
        decimal tongNetImport = 0m;

        foreach (var hd in hoaDons)
        {
            decimal tienMatTaiQuay;
            if (!hd.DoanhSoDaGhiNhan && coPhieuQuyImportDocLap)
            {
                // Hóa đơn import từ KiotViet: các khoản phân bổ từ phiếu thu độc lập (TT00/01/02)
                // đã được ghi vào phiếu thu riêng; chỉ giữ tiền trả tại quầy khi có phiếu TTHD tương ứng.
                tienMatTaiQuay = maHoaDonCoTthd.Contains(hd.MaChungTu)
                    ? Math.Max(0m, hd.DaThanhToanGoc - hd.PhanBoPhieuThu - hd.CanTruTraTruoc)
                    : 0m;
            }
            else
            {
                tienMatTaiQuay = Math.Max(0m, hd.DaThanhToanGoc - hd.PhanBoPhieuThu - hd.CanTruTraTruoc);
            }

            if (!hd.DoanhSoDaGhiNhan)
                tongNetImport += Math.Max(0m, hd.TongTienHoaDon) - tienMatTaiQuay;

            duLieu.GiaoDichs.Add(new GiaoDichCongNo
            {
                Id = hd.Id,
                NguonGiaoDich = "HOA_DON",
                MaChungTu = hd.MaChungTu,
                Loai = LoaiGiaoDichCongNo.BanHang,
                ThoiGian = hd.ThoiGian,
                TongTienHoaDon = hd.TongTienHoaDon,
                SoTienThanhToan = tienMatTaiQuay
            });
        }

        // 4. Đọc số dư đầu kỳ (từ bảng sổ cái nếu có dòng đầu kỳ tường minh; nếu dữ liệu KiotViet có chênh lệch đầu kỳ trước mốc export thì xác định công nợ đầu kỳ).
        var soDuDauKyTuSoCai = await connection.ExecuteScalarAsync<decimal>(
            """
            SELECT COALESCE(SUM(ghi_no - ghi_co), 0)
            FROM lich_su_cong_no_khach_hang
            WHERE khach_hang_id=@Id
              AND loai_giao_dich IN ('GHI_NO_DAU_KY', 'SO_DU_DAU_KY');
            """, new { Id = khachHangId }, transaction);

        if (soDuDauKyTuSoCai != 0m)
        {
            duLieu.SoDuNoDauKy = soDuDauKyTuSoCai;
        }
        else if (khach.CoDuLieuKiotViet && khach.NoCanThuHienTai > 0m)
        {
            var tongPhieuQuyImport = phieuQuyDocLap.Sum(x => x.SoTienThanhToan);
            var netTuDuLieuImport = tongNetImport - tongPhieuQuyImport;
            // Chỉ ghi nhận công nợ đầu kỳ dương khi nợ KiotViet lớn hơn phát sinh ròng của các chứng từ đã import.
            if (khach.NoCanThuHienTai > netTuDuLieuImport && hoaDons.Any(x => !x.DoanhSoDaGhiNhan))
                duLieu.SoDuNoDauKy = khach.NoCanThuHienTai - netTuDuLieuImport;
        }

        return duLieu;
    }

    private static async Task<DuLieuCongNoDoiTac?> DocDuLieuCongNoNhaCungCapAsync(
        MySqlConnection connection, MySqlTransaction transaction, uint nhaCungCapId)
    {
        var ncc = await connection.QueryFirstOrDefaultAsync<(
            uint Id,
            string? TenNhaCungCap,
            decimal SoDuTraTruoc,
            bool CoDuLieuKiotViet,
            decimal? NoCanTraHienTai)>(
            """
            SELECT id AS Id,
                   ten_nha_cung_cap AS TenNhaCungCap,
                   COALESCE(so_du_tra_truoc, 0) AS SoDuTraTruoc,
                   COALESCE(co_du_lieu_kiotviet, 0) AS CoDuLieuKiotViet,
                   no_can_tra_hien_tai AS NoCanTraHienTai
            FROM nha_cung_cap
            WHERE id=@Id
            FOR UPDATE;
            """,
            new { Id = nhaCungCapId }, transaction);

        if (ncc.Id == 0)
            return null;

        var duLieu = new DuLieuCongNoDoiTac
        {
            SoDuTraTruocHienTai = Math.Max(0m, ncc.SoDuTraTruoc)
        };

        // 1. Đọc phiếu thanh toán công nợ NCC chuẩn
        var thanhToans = (await connection.QueryAsync<GiaoDichCongNo>(
            """
            SELECT id AS Id,
                   ma_giao_dich AS MaChungTu,
                   thoi_gian AS ThoiGian,
                   so_tien AS SoTienThanhToan,
                   COALESCE(ghi_chu, '') AS GhiChu
            FROM lich_su_thanh_toan_cong_no_nha_cung_cap
            WHERE nha_cung_cap_id=@Id
              AND CONVERT(COALESCE(trang_thai,'HOAN_THANH') USING utf8mb4) COLLATE utf8mb4_unicode_ci
                  = _utf8mb4'HOAN_THANH' COLLATE utf8mb4_unicode_ci;
            """, new { Id = nhaCungCapId }, transaction)).AsList();

        var maThanhToanDaCo = new HashSet<string>(
            thanhToans.Select(x => x.MaChungTu),
            StringComparer.OrdinalIgnoreCase);

        foreach (var tt in thanhToans)
        {
            tt.Loai = LoaiGiaoDichCongNo.ThanhToan;
            tt.NguonGiaoDich = "PHIEU_TT_NCC";
            duLieu.GiaoDichs.Add(tt);
        }

        // 2. Đọc phiếu chi trả NCC từ Sổ quỹ (phieu_chi):
        //    - Gồm cả phiếu chi thanh toán trực tiếp cho 1 phiếu nhập (ThanhToanPhieuNhapAsync:
        //      noi_dung bắt đầu bằng "Thanh toán công nợ nhập hàng") và phiếu chi độc lập Sổ quỹ / import KiotViet.
        //    - Dùng PhieuQuySql.LaChi để không bỏ sót phiếu PC* tạo trong ứng dụng có loai_phieu IS NULL.
        //    - KHÔNG lấy phiếu chi thanh toán ngay lúc lập phiếu nhập ("Thanh toán tiền nhập hàng - phiếu" / PCPN*)
        //      để tránh cộng trùng với tiền trả ngay trên phiếu nhập.
        var phieuChiDocLap = new List<GiaoDichCongNo>();
        var phieuChiPhieuNhap = new List<GiaoDichCongNo>();
        var maPhieuNhapCoPcpn = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var phieuChiTheoPhieuNhapDaCo = new Dictionary<(string MaPhieuNhap, decimal SoTien), int>();
        var tenNcc = (ncc.TenNhaCungCap ?? string.Empty).Trim();

        var pcRows = (await connection.QueryAsync<(
            ulong Id,
            string MaPhieu,
            DateTime ThoiGian,
            decimal SoTien,
            uint? PhieuNhapId,
            string? MaPhieuNhap,
            string? NoiDung,
            string? GhiChu)>(
            $"""
            SELECT pc.id AS Id,
                   pc.ma_phieu_chi AS MaPhieu,
                   pc.thoi_gian_chi AS ThoiGian,
                   pc.so_tien AS SoTien,
                   pc.phieu_nhap_hang_id AS PhieuNhapId,
                   pc.ma_phieu_nhap AS MaPhieuNhap,
                   COALESCE(pc.noi_dung, '') AS NoiDung,
                   COALESCE(pc.ghi_chu, pc.noi_dung, '') AS GhiChu
            FROM phieu_chi pc
            LEFT JOIN nhom_chi_phi ncp ON ncp.id = pc.nhom_chi_phi_id
            WHERE {PhieuQuySql.LaChi}
              AND COALESCE(pc.trang_thai, 'HOAN_THANH') = 'HOAN_THANH'
              AND (ncp.ten_nhom IS NULL
                   OR ncp.ma_nhom = 'CHI_NHA_CUNG_CAP'
                   OR ncp.ten_nhom = 'Chi nhà cung cấp'
                   OR ncp.ten_nhom LIKE 'Chi%nhà cung cấp%')
              AND ((@TenNcc <> '' AND TRIM(COALESCE(pc.nguoi_nop_nhan, '')) = @TenNcc)
                   OR (pc.phieu_nhap_hang_id IS NOT NULL
                       AND EXISTS (
                           SELECT 1
                           FROM phieu_nhap_hang pn
                           WHERE pn.id = pc.phieu_nhap_hang_id
                             AND pn.nha_cung_cap_id = @NhaCungCapId
                             AND COALESCE(pn.trang_thai, 'DA_NHAP_HANG') NOT IN ('DA_HUY', 'HUY', 'LUU_TAM')
                       ))
                   OR (pc.ma_phieu_nhap IS NOT NULL
                       AND EXISTS (
                           SELECT 1
                           FROM phieu_nhap_hang pn
                           WHERE pn.nha_cung_cap_id = @NhaCungCapId
                             AND pn.ma_phieu_nhap = pc.ma_phieu_nhap
                             AND COALESCE(pn.trang_thai, 'DA_NHAP_HANG') NOT IN ('DA_HUY', 'HUY', 'LUU_TAM')
                       )));
            """,
            new { TenNcc = tenNcc, NhaCungCapId = nhaCungCapId }, transaction)).AsList();

        foreach (var pc in pcRows)
        {
<<<<<<< HEAD
            if (pc.MaPhieu.StartsWith("PCPN", StringComparison.OrdinalIgnoreCase))
=======
            var pcRows = (await connection.QueryAsync<(
                ulong Id,
                string MaPhieu,
                DateTime ThoiGian,
                decimal SoTien,
                uint? PhieuNhapId,
                string? MaPhieuNhap,
                string? GhiChu)>(
                """
                SELECT pc.id AS Id,
                       pc.ma_phieu_chi AS MaPhieu,
                       pc.thoi_gian_chi AS ThoiGian,
                       pc.so_tien AS SoTien,
                       pc.phieu_nhap_hang_id AS PhieuNhapId,
                       pc.ma_phieu_nhap AS MaPhieuNhap,
                       COALESCE(pc.ghi_chu, pc.noi_dung, '') AS GhiChu
                FROM phieu_chi pc
                LEFT JOIN nhom_chi_phi ncp ON ncp.id = pc.nhom_chi_phi_id
                WHERE CONVERT(COALESCE(pc.loai_phieu, '') USING utf8mb4) COLLATE utf8mb4_unicode_ci
                          = _utf8mb4'CHI' COLLATE utf8mb4_unicode_ci
                  AND CONVERT(COALESCE(pc.trang_thai, 'HOAN_THANH') USING utf8mb4) COLLATE utf8mb4_unicode_ci
                          = _utf8mb4'HOAN_THANH' COLLATE utf8mb4_unicode_ci
                  AND CONVERT(TRIM(COALESCE(pc.nguoi_nop_nhan, '')) USING utf8mb4) COLLATE utf8mb4_unicode_ci
                          = CONVERT(@TenNcc USING utf8mb4) COLLATE utf8mb4_unicode_ci
                  AND (ncp.ten_nhom IS NULL OR CONVERT(ncp.ten_nhom USING utf8mb4) COLLATE utf8mb4_unicode_ci
                          = _utf8mb4'Chi nhà cung cấp' COLLATE utf8mb4_unicode_ci);
                """,
                new { TenNcc = tenNcc }, transaction)).AsList();

            foreach (var pc in pcRows)
>>>>>>> ab46f0c3ad9d44f9fcdf513ed1e772905d454d4c
            {
                maPhieuNhapCoPcpn.Add(pc.MaPhieu.Substring(2));
                continue;
            }

            var noiDung = (pc.NoiDung ?? string.Empty).Trim();
            var laPhieuChiTraNoPhieuNhap =
                noiDung.StartsWith("Thanh toán công nợ nhập hàng", StringComparison.OrdinalIgnoreCase);

            if ((pc.PhieuNhapId.HasValue || !string.IsNullOrWhiteSpace(pc.MaPhieuNhap))
                && !laPhieuChiTraNoPhieuNhap)
            {
                // Phiếu chi trả tiền ngay tại thời điểm lập phiếu nhập: đã tính trong tiền trả ngay của phiếu nhập.
                if (!string.IsNullOrWhiteSpace(pc.MaPhieuNhap))
                    maPhieuNhapCoPcpn.Add(pc.MaPhieuNhap.Trim());
                continue;
            }

            if (maThanhToanDaCo.Contains(pc.MaPhieu))
                continue;

            maThanhToanDaCo.Add(pc.MaPhieu);
            if (laPhieuChiTraNoPhieuNhap)
            {
                // Phiếu chi thanh toán công nợ cho 1 phiếu nhập (ThanhToanPhieuNhapAsync):
                // khoản này đã nằm trong thanh_toan_nha_cung_cap (và đã trừ khỏi tiền trả ngay của phiếu nhập)
                // nên hiển thị thành 1 dòng Phiếu chi riêng đúng thời điểm chi trả.
                if (!string.IsNullOrWhiteSpace(pc.MaPhieuNhap))
                {
                    var khoa = (pc.MaPhieuNhap.Trim().ToUpperInvariant(), pc.SoTien);
                    phieuChiTheoPhieuNhapDaCo[khoa] = phieuChiTheoPhieuNhapDaCo.TryGetValue(khoa, out var dem)
                        ? dem + 1
                        : 1;
                }

                phieuChiPhieuNhap.Add(new GiaoDichCongNo
                {
                    Id = pc.Id,
                    NguonGiaoDich = "PHIEU_CHI_PN",
                    MaChungTu = pc.MaPhieu,
                    Loai = LoaiGiaoDichCongNo.ThanhToan,
                    ThoiGian = pc.ThoiGian,
                    SoTienThanhToan = pc.SoTien,
                    GhiChu = pc.GhiChu ?? string.Empty
                });
            }
            else
            {
                phieuChiDocLap.Add(new GiaoDichCongNo
                {
                    Id = pc.Id,
                    NguonGiaoDich = "PHIEU_QUY_CHI",
                    MaChungTu = pc.MaPhieu,
                    Loai = LoaiGiaoDichCongNo.ThanhToan,
                    ThoiGian = pc.ThoiGian,
                    SoTienThanhToan = pc.SoTien,
                    GhiChu = pc.GhiChu ?? string.Empty
                });
            }
        }

        // 2b. Fallback an toàn cho các dòng thanh toán lẻ trong thanh_toan_nha_cung_cap
        //     không gắn với lịch sử thanh toán tổng hợp và không tìm thấy phieu_chi tương ứng.
        var thanhToanLeNccRows = (await connection.QueryAsync<(
            ulong Id,
            string MaThanhToan,
            string MaPhieuNhap,
            DateTime ThoiGian,
            decimal SoTien,
            string? GhiChu)>(
            """
            SELECT tt.id AS Id,
                   tt.ma_thanh_toan AS MaThanhToan,
                   pn.ma_phieu_nhap AS MaPhieuNhap,
                   tt.thoi_gian AS ThoiGian,
                   tt.so_tien AS SoTien,
                   COALESCE(tt.ghi_chu, '') AS GhiChu
            FROM thanh_toan_nha_cung_cap tt
            INNER JOIN phieu_nhap_hang pn ON pn.id = tt.phieu_nhap_id
            WHERE pn.nha_cung_cap_id = @Id
              AND COALESCE(pn.trang_thai, 'DA_NHAP_HANG') NOT IN ('DA_HUY', 'HUY', 'LUU_TAM')
              AND COALESCE(tt.trang_thai, 'HOAN_THANH') = 'HOAN_THANH'
              AND COALESCE(tt.phuong_thuc, '') <> 'CAN_TRU'
              AND tt.so_tien > 0;
            """,
            new { Id = nhaCungCapId }, transaction)).AsList();

        foreach (var tt in thanhToanLeNccRows)
        {
            // Bỏ qua các dòng phân bổ thuộc phiếu thanh toán công nợ tổng hợp đã đọc ở bước 1.
            var ghiChuTt = tt.GhiChu ?? string.Empty;
            var thuocPhieuTongHop = thanhToans.Any(p =>
                !string.IsNullOrWhiteSpace(p.MaChungTu)
                && ghiChuTt.Contains($"[Giao dịch {p.MaChungTu}]", StringComparison.OrdinalIgnoreCase));
            if (thuocPhieuTongHop)
                continue;

            var khoa = (tt.MaPhieuNhap.Trim().ToUpperInvariant(), tt.SoTien);
            if (phieuChiTheoPhieuNhapDaCo.TryGetValue(khoa, out var conLai) && conLai > 0)
            {
                phieuChiTheoPhieuNhapDaCo[khoa] = conLai - 1;
                continue;
            }

            if (string.IsNullOrWhiteSpace(tt.MaThanhToan) || maThanhToanDaCo.Contains(tt.MaThanhToan))
                continue;

            maThanhToanDaCo.Add(tt.MaThanhToan);
            phieuChiPhieuNhap.Add(new GiaoDichCongNo
            {
                Id = tt.Id,
                NguonGiaoDich = "THANH_TOAN_PN",
                MaChungTu = tt.MaThanhToan,
                Loai = LoaiGiaoDichCongNo.ThanhToan,
                ThoiGian = tt.ThoiGian,
                SoTienThanhToan = tt.SoTien,
                GhiChu = string.IsNullOrWhiteSpace(ghiChuTt)
                    ? $"Thanh toán công nợ phiếu nhập {tt.MaPhieuNhap}"
                    : ghiChuTt
            });
        }

        foreach (var pcPn in phieuChiPhieuNhap)
            duLieu.GiaoDichs.Add(pcPn);

        foreach (var pq in phieuChiDocLap)
            duLieu.GiaoDichs.Add(pq);

        // 3. Đọc phiếu nhập hàng hợp lệ kèm khoản đã phân bổ từ thanh toán NCC / trả trước
        var phieuNhaps = (await connection.QueryAsync<PhieuNhapSnapshotRow>(
            """
            SELECT pn.id AS Id,
                   pn.ma_phieu_nhap AS MaChungTu,
                   pn.thoi_gian_nhap AS ThoiGian,
                   pn.tong_tien_nhap AS TongTienHoaDon,
                   pn.da_thanh_toan AS DaThanhToanGoc,
                   COALESCE(pn.tong_mua_da_ghi_nhan, 1) AS TongMuaDaGhiNhan,
                   COALESCE((
                       SELECT SUM(tt.so_tien)
                       FROM thanh_toan_nha_cung_cap tt
                       WHERE tt.phieu_nhap_id = pn.id
                         AND CONVERT(COALESCE(tt.trang_thai, 'HOAN_THANH') USING utf8mb4) COLLATE utf8mb4_unicode_ci
                               = _utf8mb4'HOAN_THANH' COLLATE utf8mb4_unicode_ci
                         AND CONVERT(COALESCE(tt.phuong_thuc, '') USING utf8mb4) COLLATE utf8mb4_unicode_ci
                               <> _utf8mb4'CAN_TRU' COLLATE utf8mb4_unicode_ci
                   ), 0) AS PhanBoThanhToanNcc,
                   COALESCE((
                       SELECT SUM(lt.so_tien)
                       FROM lich_su_tra_truoc_ncc lt
                       WHERE lt.nha_cung_cap_id = pn.nha_cung_cap_id
<<<<<<< HEAD
                         AND lt.ma_chung_tu COLLATE utf8mb4_unicode_ci = pn.ma_phieu_nhap COLLATE utf8mb4_unicode_ci
                         AND lt.loai_giao_dich = 'CAN_TRU_PHIEU_NHAP'
=======
                         AND CONVERT(lt.ma_chung_tu USING utf8mb4) COLLATE utf8mb4_unicode_ci
                               = CONVERT(pn.ma_phieu_nhap USING utf8mb4) COLLATE utf8mb4_unicode_ci
                         AND CONVERT(lt.loai_giao_dich USING utf8mb4) COLLATE utf8mb4_unicode_ci
                               = _utf8mb4'CAN_TRU_PHIEU_NHAP' COLLATE utf8mb4_unicode_ci
>>>>>>> ab46f0c3ad9d44f9fcdf513ed1e772905d454d4c
                   ), 0) AS CanTruTraTruoc
            FROM phieu_nhap_hang pn
            WHERE pn.nha_cung_cap_id=@Id
              AND CONVERT(COALESCE(pn.trang_thai,'DA_NHAP_HANG') USING utf8mb4) COLLATE utf8mb4_unicode_ci
                  NOT IN (_utf8mb4'DA_HUY' COLLATE utf8mb4_unicode_ci,
                          _utf8mb4'HUY' COLLATE utf8mb4_unicode_ci,
                          _utf8mb4'LUU_TAM' COLLATE utf8mb4_unicode_ci);
            """, new { Id = nhaCungCapId }, transaction)).AsList();

        var coPhieuChiImportDocLap = phieuChiDocLap.Count > 0;
        var laDuLieuKiotViet = ncc.CoDuLieuKiotViet;

        foreach (var pn in phieuNhaps)
        {
            decimal tienTraTrucTiep;
            if (laDuLieuKiotViet && coPhieuChiImportDocLap && pn.PhanBoThanhToanNcc == 0m && pn.CanTruTraTruoc == 0m)
            {
                // Với phiếu nhập import KiotViet khi đã có phiếu chi PC00* độc lập:
                // chỉ tính da_thanh_toan trực tiếp khi khớp PCPN để không cộng trùng vào tổng thanh toán.
                tienTraTrucTiep = maPhieuNhapCoPcpn.Contains(pn.MaChungTu)
                    ? Math.Max(0m, pn.DaThanhToanGoc)
                    : 0m;
            }
            else
            {
                tienTraTrucTiep = Math.Max(0m, pn.DaThanhToanGoc - pn.PhanBoThanhToanNcc - pn.CanTruTraTruoc);
            }

            duLieu.GiaoDichs.Add(new GiaoDichCongNo
            {
                Id = pn.Id,
                NguonGiaoDich = "PHIEU_NHAP",
                MaChungTu = pn.MaChungTu,
                Loai = LoaiGiaoDichCongNo.NhapHang,
                ThoiGian = pn.ThoiGian,
                TongTienHoaDon = pn.TongTienHoaDon,
                SoTienThanhToan = tienTraTrucTiep
            });
        }

        // 4. Đọc số dư đầu kỳ NCC
        var soDuDauKyTuSoCai = await connection.ExecuteScalarAsync<decimal>(
            """
            SELECT COALESCE(SUM(ghi_no - ghi_co), 0)
            FROM lich_su_cong_no_nha_cung_cap
            WHERE nha_cung_cap_id=@Id
              AND loai_giao_dich IN ('GHI_NO_DAU_KY', 'SO_DU_DAU_KY');
            """, new { Id = nhaCungCapId }, transaction);

        if (soDuDauKyTuSoCai != 0m)
        {
            duLieu.SoDuNoDauKy = soDuDauKyTuSoCai;
        }
        else if (ncc.CoDuLieuKiotViet && ncc.NoCanTraHienTai is > 0m)
        {
            var tongNhap = phieuNhaps.Sum(x => Math.Max(0m, x.TongTienHoaDon));
            var tongChi = duLieu.GiaoDichs.Where(x => !x.LaHoaDon).Sum(x => x.SoTienThanhToan)
                          + duLieu.GiaoDichs.Where(x => x.LaHoaDon).Sum(x => x.SoTienThanhToan);
            var net = tongNhap - tongChi;
            if (ncc.NoCanTraHienTai.Value > net && thanhToans.Count == 0)
                duLieu.SoDuNoDauKy = ncc.NoCanTraHienTai.Value - net;
        }

        return duLieu;
    }

    private static string DieuKienLocLoaiSnapshot(string? loaiFilter)
    {
        if (string.IsNullOrWhiteSpace(loaiFilter))
            return string.Empty;

        return loaiFilter.Trim().ToUpperInvariant() switch
        {
            "HOA_DON" or "PHIEU_NHAP" => "AND loai_giao_dich IN ('BanHang', 'NhapHang')",
            "PHIEU_THU" or "PHIEU_CHI" => "AND loai_giao_dich IN ('ThuNo', 'ThanhToan')",
            _ => string.Empty
        };
    }

    public async Task<IReadOnlyList<SnapshotCongNo>> GetDebtSnapshotsAsync(
        bool laKhachHang,
        uint doiTacId,
        DateTime? tuNgay,
        DateTime? denNgay,
        string? keyword,
        int page,
        int pageSize,
        bool sapXepTangDan = false,
        string? loaiFilter = null)
    {
        await EnsureDebtSnapshotSchemaAsync();

        var bang = TenBangSnapshot(laKhachHang);
        var cot = CotDoiTac(laKhachHang);
        var tu = tuNgay?.Date;
        var denKeTiep = denNgay?.Date.AddDays(1);
        var tuKhoa = string.IsNullOrWhiteSpace(keyword) ? string.Empty : keyword.Trim();
        var locLoaiSql = DieuKienLocLoaiSnapshot(loaiFilter);
        var orderSql = sapXepTangDan
            ? "ORDER BY thoi_gian ASC, thu_tu_tinh ASC, id ASC"
            : "ORDER BY thoi_gian DESC, thu_tu_tinh DESC, id DESC";

        await using var connection = await OpenAsync();

        var rows = await connection.QueryAsync<SnapshotCongNo>(
            $"""
            SELECT thu_tu_tinh AS ThuTuTinh,
                   giao_dich_id AS GiaoDichId,
                   nguon_giao_dich AS NguonGiaoDich,
                   ma_chung_tu AS MaChungTu,
                   loai_giao_dich AS Loai,
                   thoi_gian AS ThoiGian,
                   tong_tien_hoa_don AS TongTienHoaDon,
                   so_tien_thanh_toan AS SoTienThanhToan,
                   GREATEST(0, cong_no_sau - cong_no_truoc) AS GhiNo,
                   GREATEST(0, cong_no_truoc - cong_no_sau) AS GhiCo,
                   tien_thanh_toan_thuc_te AS TienThanhToanThucTe,
                   tien_tra_truoc_su_dung AS TienTraTruocSuDung,
                   nguon_tien_tt AS NguonTienThanhToan,
                   cong_no_truoc AS CongNoTruoc,
                   cong_no_sau AS CongNoSau,
                   so_du_tra_truoc_truoc AS SoDuTraTruocTruoc,
                   so_du_tra_truoc_sau AS SoDuTraTruocSau,
                   COALESCE(ghi_chu, '') AS GhiChu
            FROM {bang}
            WHERE {cot}=@Id
              AND (@Tu IS NULL OR thoi_gian >= @Tu)
              AND (@Den IS NULL OR thoi_gian < @Den)
              AND (@TuKhoa = '' OR ma_chung_tu LIKE CONCAT('%', @TuKhoa, '%'))
              {locLoaiSql}
            {orderSql}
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

        var records = rows.AsList();
        // Bảng snapshot lưu số dư chạy và số tiền thanh toán, còn hai cột
        // "Nợ phát sinh/Nợ giảm" là cách trình bày sổ cái nên được suy ra từ
        // chính dòng snapshot để không phụ thuộc dữ liệu lịch sử cũ đã thiếu
        // hai cột này.
        foreach (var record in records)
        {
            record.GhiNo = record.LaHoaDon ? Math.Max(0m, record.TongTienHoaDon) : 0m;
            record.GhiCo = record.LaHoaDon
                ? Math.Min(record.TongTienHoaDon, record.SoTienThanhToan)
                : Math.Min(record.SoTienThanhToan, record.CongNoTruoc);
        }

        return records;
    }

    /// <summary>
    /// Đọc lịch sử công nợ khách hàng theo dòng thời gian hợp nhất bằng truy vấn SQL phân trang.
    /// Chỉ tải đúng trang hiện tại (LIMIT/OFFSET) vào RAM, không tải toàn bộ lịch sử.
    /// </summary>
    public async Task<LichSuCongNoKhachHangPage> GetCustomerDebtTimelineAsync(
        uint customerId,
        DateTime? from,
        DateTime? toExclusive,
        string? keyword,
        int page,
        int pageSize,
        bool allowSyncCheck = true)
    {
        if (customerId == 0)
            return new LichSuCongNoKhachHangPage();

        await EnsureDebtSnapshotSchemaAsync();
        await EnsureTraTruocSchemaAsync();
        await EnsureHoaDonTrackingColumnsAsync();
        await EnsurePhieuQuyHoaDonColumnsAsync();
        await EnsurePhieuQuyLoaiPhieuColumnAsync();
        await EnsurePhieuQuyCancelColumnsAsync();
        await EnsureBangLichSuThanhToanKhachHangAsync();

        try
        {
            await EnsureCustomerSnapshotsSyncedIfNeededAsync(customerId, checkSourceCount: allowSyncCheck);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Không thể đồng bộ snapshot cho KH#{customerId}: {ex.Message}");
        }

        var coBangTraHang = await HasBangTraHangAsync();
        var tu = from?.Date;
        var denKeTiep = toExclusive?.Date;
        var term = keyword?.Trim() ?? string.Empty;
        var safePageSize = Math.Max(1, pageSize);
        var safePage = Math.Max(1, page);
        var offset = (safePage - 1) * safePageSize;

        var traHangUnionSql = coBangTraHang
            ? """
              UNION ALL
              SELECT
                  pth.id AS Id,
                  3 AS NguonThuTu,
                  0 AS ThuTuTinh,
                  CAST(pth.ma_phieu_tra AS CHAR(100)) COLLATE utf8mb4_unicode_ci AS MaGiaoDich,
                  pth.thoi_gian_tra AS ThoiGian,
                  CAST('Trả hàng' AS CHAR(100)) COLLATE utf8mb4_unicode_ci AS LoaiGiaoDich,
                  CAST(COALESCE(NULLIF(TRIM(pth.ly_do), ''), CONCAT('Trả hàng ', pth.ma_phieu_tra)) AS CHAR(1000)) COLLATE utf8mb4_unicode_ci AS NoiDung,
                  0 AS TongTienHoaDon,
                  COALESCE(pth.tien_hoan, 0) AS SoTienThanhToan,
                  0 AS NoPhatSinh,
                  GREATEST(0, COALESCE(pth.tong_tien_tra, 0) - COALESCE(pth.tien_hoan, 0)) AS NoGiam,
                  COALESCE((
                      SELECT sx.cong_no_sau
                      FROM lich_su_snapshot_cong_no_khach_hang sx
                      WHERE sx.khach_hang_id = pth.khach_hang_id AND sx.thoi_gian <= pth.thoi_gian_tra
                      ORDER BY sx.thoi_gian DESC, sx.thu_tu_tinh DESC, sx.id DESC
                      LIMIT 1
                  ), 0) AS CongNoSau,
                  COALESCE((
                      SELECT sx.so_du_tra_truoc_sau
                      FROM lich_su_snapshot_cong_no_khach_hang sx
                      WHERE sx.khach_hang_id = pth.khach_hang_id AND sx.thoi_gian <= pth.thoi_gian_tra
                      ORDER BY sx.thoi_gian DESC, sx.thu_tu_tinh DESC, sx.id DESC
                      LIMIT 1
                  ), 0) AS SoDuTraTruocSau,
                  CAST('KHACH_HANG' AS CHAR(50)) COLLATE utf8mb4_unicode_ci AS NguonTienCode,
                  CAST('TRA_HANG' AS CHAR(50)) COLLATE utf8mb4_unicode_ci AS NguonGiaoDich,
                  CAST('TRA_HANG' AS CHAR(30)) COLLATE utf8mb4_unicode_ci AS LoaiCode
              FROM phieu_tra_hang pth
              WHERE pth.khach_hang_id = @Id
                AND CONVERT(COALESCE(pth.trang_thai, 'HOAN_THANH') USING utf8mb4) COLLATE utf8mb4_unicode_ci
                    = _utf8mb4'HOAN_THANH' COLLATE utf8mb4_unicode_ci
                AND NOT EXISTS (
                    SELECT 1
                    FROM lich_su_cong_no_khach_hang lsx
                    WHERE lsx.khach_hang_id = pth.khach_hang_id
                      AND CONVERT(COALESCE(lsx.ma_chung_tu, '') USING utf8mb4) COLLATE utf8mb4_unicode_ci
                          = CONVERT(pth.ma_phieu_tra USING utf8mb4) COLLATE utf8mb4_unicode_ci
                )
              """
            : string.Empty;

        var unionSql = $"""
            SELECT
                s.giao_dich_id AS Id,
                0 AS NguonThuTu,
                s.thu_tu_tinh AS ThuTuTinh,
                CAST(s.ma_chung_tu AS CHAR(100)) COLLATE utf8mb4_unicode_ci AS MaGiaoDich,
                s.thoi_gian AS ThoiGian,
                CAST(CASE s.loai_giao_dich
                    WHEN 'BanHang' THEN 'Bán hàng'
                    WHEN 'ThuNo' THEN 'Phiếu thu'
                    WHEN 'NhapHang' THEN 'Phiếu nhập'
                    WHEN 'ThanhToan' THEN 'Thanh toán'
                    ELSE s.loai_giao_dich
                END AS CHAR(100)) COLLATE utf8mb4_unicode_ci AS LoaiGiaoDich,
                CAST(CASE
                    WHEN s.tien_tra_truoc_su_dung > 0 THEN CONCAT(
                        COALESCE(NULLIF(TRIM(s.ghi_chu), ''),
                            CASE s.loai_giao_dich WHEN 'BanHang' THEN 'Bán hàng' WHEN 'ThuNo' THEN 'Phiếu thu' ELSE s.loai_giao_dich END),
                        ' • Dùng trả trước ',
                        REPLACE(FORMAT(s.tien_tra_truoc_su_dung, 0), ',', '.'),
                        ' đ')
                    ELSE COALESCE(NULLIF(TRIM(s.ghi_chu), ''),
                        CASE s.loai_giao_dich WHEN 'BanHang' THEN 'Bán hàng' WHEN 'ThuNo' THEN 'Phiếu thu' ELSE s.loai_giao_dich END)
                END AS CHAR(1000)) COLLATE utf8mb4_unicode_ci AS NoiDung,
                CASE WHEN s.loai_giao_dich IN ('BanHang', 'NhapHang') THEN s.tong_tien_hoa_don ELSE 0 END AS TongTienHoaDon,
                s.so_tien_thanh_toan AS SoTienThanhToan,
                CASE WHEN s.loai_giao_dich IN ('BanHang', 'NhapHang') THEN GREATEST(0, s.tong_tien_hoa_don) ELSE 0 END AS NoPhatSinh,
                CASE WHEN s.loai_giao_dich IN ('BanHang', 'NhapHang')
                     THEN LEAST(GREATEST(0, s.tong_tien_hoa_don), s.so_tien_thanh_toan)
                     ELSE LEAST(s.so_tien_thanh_toan, s.cong_no_truoc)
                END AS NoGiam,
                s.cong_no_sau AS CongNoSau,
                s.so_du_tra_truoc_sau AS SoDuTraTruocSau,
                CAST(COALESCE(s.nguon_tien_tt, '') AS CHAR(50)) COLLATE utf8mb4_unicode_ci AS NguonTienCode,
                CAST(COALESCE(s.nguon_giao_dich, '') AS CHAR(50)) COLLATE utf8mb4_unicode_ci AS NguonGiaoDich,
                CAST(s.loai_giao_dich AS CHAR(30)) COLLATE utf8mb4_unicode_ci AS LoaiCode
            FROM lich_su_snapshot_cong_no_khach_hang s
            WHERE s.khach_hang_id = @Id
            UNION ALL
            SELECT
                lt.id AS Id,
                1 AS NguonThuTu,
                0 AS ThuTuTinh,
                CAST(COALESCE(NULLIF(TRIM(lt.ma_giao_dich), ''), NULLIF(TRIM(lt.ma_chung_tu), ''), CONCAT('TT-', lt.id)) AS CHAR(100)) COLLATE utf8mb4_unicode_ci AS MaGiaoDich,
                lt.thoi_gian AS ThoiGian,
                CAST(CASE
                    WHEN UPPER(CONVERT(COALESCE(lt.loai_giao_dich, '') USING utf8mb4) COLLATE utf8mb4_unicode_ci) LIKE '%HOAN%' THEN 'Hoàn tác trả trước'
                    WHEN UPPER(CONVERT(COALESCE(lt.loai_giao_dich, '') USING utf8mb4) COLLATE utf8mb4_unicode_ci) LIKE '%CAN_TRU%' THEN 'Cấn trừ trả trước'
                    WHEN UPPER(CONVERT(COALESCE(lt.loai_giao_dich, '') USING utf8mb4) COLLATE utf8mb4_unicode_ci) = _utf8mb4'THANH_TOAN_DU' COLLATE utf8mb4_unicode_ci THEN 'Nộp dư trả trước'
                    ELSE 'Điều chỉnh trả trước'
                END AS CHAR(100)) COLLATE utf8mb4_unicode_ci AS LoaiGiaoDich,
                CAST(COALESCE(NULLIF(TRIM(lt.ghi_chu), ''), lt.loai_giao_dich, '') AS CHAR(1000)) COLLATE utf8mb4_unicode_ci AS NoiDung,
                0 AS TongTienHoaDon,
                CASE WHEN UPPER(CONVERT(COALESCE(lt.loai_giao_dich, '') USING utf8mb4) COLLATE utf8mb4_unicode_ci) = _utf8mb4'THANH_TOAN_DU' COLLATE utf8mb4_unicode_ci THEN COALESCE(lt.so_tien, 0) ELSE 0 END AS SoTienThanhToan,
                0 AS NoPhatSinh,
                0 AS NoGiam,
                COALESCE((
                    SELECT sx.cong_no_sau
                    FROM lich_su_snapshot_cong_no_khach_hang sx
                    WHERE sx.khach_hang_id = lt.khach_hang_id AND sx.thoi_gian <= lt.thoi_gian
                    ORDER BY sx.thoi_gian DESC, sx.thu_tu_tinh DESC, sx.id DESC
                    LIMIT 1
                ), 0) AS CongNoSau,
                GREATEST(0, COALESCE(lt.so_du_sau, 0)) AS SoDuTraTruocSau,
                CAST('SO_DU_TRA_TRUOC' AS CHAR(50)) COLLATE utf8mb4_unicode_ci AS NguonTienCode,
                CAST('TRA_TRUOC' AS CHAR(50)) COLLATE utf8mb4_unicode_ci AS NguonGiaoDich,
                CAST(COALESCE(lt.loai_giao_dich, '') AS CHAR(30)) COLLATE utf8mb4_unicode_ci AS LoaiCode
            FROM lich_su_tra_truoc_khach_hang lt
            WHERE lt.khach_hang_id = @Id
              AND (
                  (UPPER(CONVERT(COALESCE(lt.loai_giao_dich, '') USING utf8mb4) COLLATE utf8mb4_unicode_ci) NOT LIKE '%CAN_TRU%'
                   AND UPPER(CONVERT(COALESCE(lt.loai_giao_dich, '') USING utf8mb4) COLLATE utf8mb4_unicode_ci) <> _utf8mb4'THANH_TOAN_DU' COLLATE utf8mb4_unicode_ci)
                  OR NOT EXISTS (
                      SELECT 1
                      FROM lich_su_snapshot_cong_no_khach_hang sx
                      WHERE sx.khach_hang_id = lt.khach_hang_id
                        AND CONVERT(sx.ma_chung_tu USING utf8mb4) COLLATE utf8mb4_unicode_ci
                            = CONVERT(COALESCE(lt.ma_chung_tu, '') USING utf8mb4) COLLATE utf8mb4_unicode_ci
                  )
              )
            UNION ALL
            SELECT
                ls.id AS Id,
                2 AS NguonThuTu,
                0 AS ThuTuTinh,
                CAST(COALESCE(NULLIF(TRIM(ls.ma_chung_tu), ''), CONCAT('DC-', ls.id)) AS CHAR(100)) COLLATE utf8mb4_unicode_ci AS MaGiaoDich,
                ls.thoi_gian AS ThoiGian,
                CAST(CASE
                    WHEN UPPER(CONVERT(COALESCE(ls.loai_giao_dich, '') USING utf8mb4) COLLATE utf8mb4_unicode_ci) = _utf8mb4'HUY_THANH_TOAN' COLLATE utf8mb4_unicode_ci THEN 'Hoàn tác phiếu thu'
                    WHEN UPPER(CONVERT(COALESCE(ls.loai_giao_dich, '') USING utf8mb4) COLLATE utf8mb4_unicode_ci) = _utf8mb4'HUY_HOA_DON' COLLATE utf8mb4_unicode_ci THEN 'Hoàn tác hóa đơn'
                    WHEN UPPER(CONVERT(COALESCE(ls.loai_giao_dich, '') USING utf8mb4) COLLATE utf8mb4_unicode_ci) = _utf8mb4'HOAN_TAC' COLLATE utf8mb4_unicode_ci THEN 'Hoàn tác công nợ'
                    WHEN UPPER(CONVERT(COALESCE(ls.loai_giao_dich, '') USING utf8mb4) COLLATE utf8mb4_unicode_ci) = _utf8mb4'KHACH_TRA_TRUOC' COLLATE utf8mb4_unicode_ci THEN 'Chuyển tiền trả trước'
                    WHEN UPPER(CONVERT(COALESCE(ls.loai_giao_dich, '') USING utf8mb4) COLLATE utf8mb4_unicode_ci) IN (_utf8mb4'GHI_NO_DAU_KY' COLLATE utf8mb4_unicode_ci, _utf8mb4'SO_DU_DAU_KY' COLLATE utf8mb4_unicode_ci) THEN 'Công nợ đầu kỳ'
                    WHEN UPPER(CONVERT(COALESCE(ls.loai_giao_dich, '') USING utf8mb4) COLLATE utf8mb4_unicode_ci) = _utf8mb4'TRA_HANG' COLLATE utf8mb4_unicode_ci THEN 'Trả hàng'
                    ELSE 'Điều chỉnh công nợ'
                END AS CHAR(100)) COLLATE utf8mb4_unicode_ci AS LoaiGiaoDich,
                CAST(COALESCE(NULLIF(TRIM(ls.ghi_chu), ''), ls.loai_giao_dich, '') AS CHAR(1000)) COLLATE utf8mb4_unicode_ci AS NoiDung,
                0 AS TongTienHoaDon,
                0 AS SoTienThanhToan,
                COALESCE(ls.ghi_no, 0) AS NoPhatSinh,
                COALESCE(ls.ghi_co, 0) AS NoGiam,
                GREATEST(0, COALESCE(ls.so_du, 0)) AS CongNoSau,
                COALESCE((
                    SELECT sx.so_du_tra_truoc_sau
                    FROM lich_su_snapshot_cong_no_khach_hang sx
                    WHERE sx.khach_hang_id = ls.khach_hang_id AND sx.thoi_gian <= ls.thoi_gian
                    ORDER BY sx.thoi_gian DESC, sx.thu_tu_tinh DESC, sx.id DESC
                    LIMIT 1
                ), 0) AS SoDuTraTruocSau,
                CAST('' AS CHAR(50)) COLLATE utf8mb4_unicode_ci AS NguonTienCode,
                CAST('SO_CAI_CONG_NO' AS CHAR(50)) COLLATE utf8mb4_unicode_ci AS NguonGiaoDich,
                CAST(COALESCE(ls.loai_giao_dich, '') AS CHAR(30)) COLLATE utf8mb4_unicode_ci AS LoaiCode
            FROM lich_su_cong_no_khach_hang ls
            WHERE ls.khach_hang_id = @Id
              AND CONVERT(COALESCE(ls.loai_giao_dich, '') USING utf8mb4) COLLATE utf8mb4_unicode_ci IN (
                  _utf8mb4'HUY_THANH_TOAN' COLLATE utf8mb4_unicode_ci,
                  _utf8mb4'DIEU_CHINH' COLLATE utf8mb4_unicode_ci,
                  _utf8mb4'GHI_NO' COLLATE utf8mb4_unicode_ci,
                  _utf8mb4'GHI_CO' COLLATE utf8mb4_unicode_ci,
                  _utf8mb4'HUY_HOA_DON' COLLATE utf8mb4_unicode_ci,
                  _utf8mb4'KHACH_TRA_TRUOC' COLLATE utf8mb4_unicode_ci,
                  _utf8mb4'HOAN_TAC' COLLATE utf8mb4_unicode_ci,
                  _utf8mb4'TRA_HANG' COLLATE utf8mb4_unicode_ci,
                  _utf8mb4'GHI_NO_DAU_KY' COLLATE utf8mb4_unicode_ci,
                  _utf8mb4'SO_DU_DAU_KY' COLLATE utf8mb4_unicode_ci
              )
            {traHangUnionSql}
            """;

        const string filterWhere = """
            WHERE (@From IS NULL OR timeline.ThoiGian >= @From)
              AND (@ToExclusive IS NULL OR timeline.ThoiGian < @ToExclusive)
              AND (@Keyword = ''
                   OR timeline.MaGiaoDich LIKE CONCAT('%', @Keyword, '%')
                   OR timeline.LoaiGiaoDich LIKE CONCAT('%', @Keyword, '%')
                   OR timeline.NoiDung LIKE CONCAT('%', @Keyword, '%'))
            """;

        var queryParams = new
        {
            Id = customerId,
            From = tu,
            ToExclusive = denKeTiep,
            Keyword = term,
            Limit = safePageSize,
            Offset = offset
        };

        await using var connection = await OpenAsync();

        var totalCount = await connection.ExecuteScalarAsync<int>(
            $"""
            SELECT COUNT(*)
            FROM (
                {unionSql}
            ) timeline
            {filterWhere};
            """,
            queryParams);

        var hasFilter = tu.HasValue || denKeTiep.HasValue || term.Length > 0;
        var unfilteredTotalCount = hasFilter
            ? await connection.ExecuteScalarAsync<int>(
                $"""
                SELECT COUNT(*)
                FROM (
                    {unionSql}
                ) timeline;
                """,
                new { Id = customerId })
            : totalCount;

        var pageRows = (await connection.QueryAsync<TimelineQueryRow>(
            $"""
            SELECT timeline.*
            FROM (
                {unionSql}
            ) timeline
            {filterWhere}
            ORDER BY timeline.ThoiGian ASC,
                     timeline.NguonThuTu ASC,
                     timeline.ThuTuTinh ASC,
                     timeline.MaGiaoDich ASC,
                     timeline.Id ASC
            LIMIT @Limit OFFSET @Offset;
            """,
            queryParams)).AsList();

        var rows = pageRows.Select(item =>
        {
            var isSnapshot = item.NguonThuTu == 0;
            var laHoaDon = isSnapshot && (item.LoaiCode == "BanHang" || item.LoaiCode == "NhapHang");
            var laPhieuThu = isSnapshot && !laHoaDon && item.NguonGiaoDich.Contains("PHIEU", StringComparison.OrdinalIgnoreCase);

            var nguonTien = item.NguonTienCode switch
            {
                "SO_DU_TRA_TRUOC" => "Số dư trả trước",
                "KHACH_HANG" => "KH",
                "NHA_CUNG_CAP" => "NCC",
                "KET_HOP" => "KH + Số dư trả trước",
                _ => string.Empty
            };

            return new LichSuCongNoKhachHangRow
            {
                Id = item.Id,
                MaGiaoDich = item.MaGiaoDich,
                ThoiGian = item.ThoiGian,
                LoaiGiaoDich = item.LoaiGiaoDich,
                NoiDung = item.NoiDung,
                TongTienHoaDon = item.TongTienHoaDon,
                SoTienThanhToan = item.SoTienThanhToan,
                NoPhatSinh = item.NoPhatSinh,
                NoGiam = item.NoGiam,
                CongNoSau = item.CongNoSau,
                SoDuTraTruocSau = item.SoDuTraTruocSau,
                NguonTien = nguonTien,
                NguonGiaoDich = item.NguonGiaoDich,
                CoTheMoChiTiet = laHoaDon || laPhieuThu,
                LaHoaDon = laHoaDon,
                LaPhieuThu = laPhieuThu,
                TrangThai = "HOAN_THANH"
            };
        }).ToList();

        var summary = await GetDebtSnapshotSummaryAsync(true, customerId);
        summary.TongSoGiaoDich = unfilteredTotalCount;

        return new LichSuCongNoKhachHangPage
        {
            Rows = rows,
            TotalCount = totalCount,
            Summary = summary
        };
    }

    private async Task EnsureCustomerSnapshotsSyncedIfNeededAsync(uint customerId, bool checkSourceCount)
    {
        if (customerId == 0)
            return;

        await using var connection = await OpenAsync();

        var snapStats = await connection.QueryFirstOrDefaultAsync<(int Count, int MinThuTu)>(
            """
            SELECT COUNT(*) AS Count, COALESCE(MIN(thu_tu_tinh), 0) AS MinThuTu
            FROM lich_su_snapshot_cong_no_khach_hang
            WHERE khach_hang_id = @Id;
            """,
            new { Id = customerId });

        if (snapStats.Count > 0 && snapStats.MinThuTu > 0 && !checkSourceCount)
            return;

        var tenKhach = (await connection.ExecuteScalarAsync<string?>(
            "SELECT ten_khach_hang FROM khach_hang WHERE id = @Id LIMIT 1;",
            new { Id = customerId }) ?? string.Empty).Trim();

        var hdCount = await connection.ExecuteScalarAsync<int>(
            """
            SELECT COUNT(*)
            FROM hoa_don_ban_hang
            WHERE khach_hang_id = @Id
              AND CONVERT(COALESCE(trang_thai_hoa_don, 'HOAN_THANH') USING utf8mb4) COLLATE utf8mb4_unicode_ci
                  NOT IN (_utf8mb4'DA_HUY' COLLATE utf8mb4_unicode_ci,
                          _utf8mb4'HUY' COLLATE utf8mb4_unicode_ci,
                          _utf8mb4'LUU_TAM' COLLATE utf8mb4_unicode_ci);
            """,
            new { Id = customerId });

        var ptCount = await connection.ExecuteScalarAsync<int>(
            """
            SELECT COUNT(*)
            FROM lich_su_thanh_toan_cong_no_khach_hang
            WHERE khach_hang_id = @Id
              AND CONVERT(COALESCE(trang_thai, 'HOAN_THANH') USING utf8mb4) COLLATE utf8mb4_unicode_ci
                  = _utf8mb4'HOAN_THANH' COLLATE utf8mb4_unicode_ci;
            """,
            new { Id = customerId });

        var pcCount = await connection.ExecuteScalarAsync<int>(
            """
            SELECT COUNT(*)
            FROM phieu_chi pc
            LEFT JOIN nhom_chi_phi ncp ON ncp.id = pc.nhom_chi_phi_id
            WHERE (CONVERT(COALESCE(pc.loai_phieu, '') USING utf8mb4) COLLATE utf8mb4_unicode_ci
                      = CONVERT(CONCAT('T','HU') USING utf8mb4) COLLATE utf8mb4_unicode_ci
                   OR (CONVERT(COALESCE(pc.loai_phieu, '') USING utf8mb4) COLLATE utf8mb4_unicode_ci
                          = _utf8mb4'' COLLATE utf8mb4_unicode_ci
                       AND CONVERT(COALESCE(ncp.ten_nhom, '') USING utf8mb4) COLLATE utf8mb4_unicode_ci
                          = CONVERT(CONCAT('Thu', ' khách hàng') USING utf8mb4) COLLATE utf8mb4_unicode_ci))
              AND CONVERT(COALESCE(pc.trang_thai, 'HOAN_THANH') USING utf8mb4) COLLATE utf8mb4_unicode_ci
                  = _utf8mb4'HOAN_THANH' COLLATE utf8mb4_unicode_ci
              AND (pc.khach_hang_id = @Id
                   OR ((pc.khach_hang_id IS NULL OR pc.khach_hang_id = 0)
                       AND @TenKhach <> ''
                       AND CONVERT(TRIM(COALESCE(pc.nguoi_nop_nhan, '')) USING utf8mb4) COLLATE utf8mb4_unicode_ci
                           = CONVERT(@TenKhach USING utf8mb4) COLLATE utf8mb4_unicode_ci))
              AND (ncp.ten_nhom IS NULL OR CONVERT(ncp.ten_nhom USING utf8mb4) COLLATE utf8mb4_unicode_ci
                      = CONVERT(CONCAT('Thu', ' khách hàng') USING utf8mb4) COLLATE utf8mb4_unicode_ci)
              AND pc.hoa_don_ban_hang_id IS NULL
              AND COALESCE(TRIM(pc.ma_hoa_don), '') = ''
              AND UPPER(COALESCE(pc.ma_phieu_chi, '')) NOT LIKE 'TTHD%'
              AND NOT EXISTS (
                  SELECT 1
                  FROM lich_su_thanh_toan_cong_no_khach_hang ls
                  WHERE ls.khach_hang_id = @Id
                    AND CONVERT(COALESCE(ls.trang_thai, 'HOAN_THANH') USING utf8mb4) COLLATE utf8mb4_unicode_ci
                        = _utf8mb4'HOAN_THANH' COLLATE utf8mb4_unicode_ci
                    AND CONVERT(ls.ma_giao_dich USING utf8mb4) COLLATE utf8mb4_unicode_ci
                        = CONVERT(pc.ma_phieu_chi USING utf8mb4) COLLATE utf8mb4_unicode_ci
              );
            """,
            new { Id = customerId, TenKhach = tenKhach });

        var expectedCount = hdCount + ptCount + pcCount;
        if (snapStats.Count != expectedCount || (snapStats.Count > 0 && snapStats.MinThuTu <= 0))
        {
            await RecalculateDebtSnapshotsAsync(true, customerId, null);
        }
    }

    private sealed class TimelineQueryRow
    {
        public ulong Id { get; set; }
        public int NguonThuTu { get; set; }
        public int ThuTuTinh { get; set; }
        public string MaGiaoDich { get; set; } = string.Empty;
        public DateTime ThoiGian { get; set; }
        public string LoaiGiaoDich { get; set; } = string.Empty;
        public string NoiDung { get; set; } = string.Empty;
        public decimal TongTienHoaDon { get; set; }
        public decimal SoTienThanhToan { get; set; }
        public decimal NoPhatSinh { get; set; }
        public decimal NoGiam { get; set; }
        public decimal CongNoSau { get; set; }
        public decimal SoDuTraTruocSau { get; set; }
        public string NguonTienCode { get; set; } = string.Empty;
        public string NguonGiaoDich { get; set; } = string.Empty;
        public string LoaiCode { get; set; } = string.Empty;
    }

    private async Task<KetQuaTinhSnapshotCongNo?> TinhLaiCongNoKhachHangTrucTiepAsync(uint customerId)
    {
        await using var connection = await OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        try
        {
            var duLieu = await DocDuLieuCongNoKhachHangAsync(connection, transaction, customerId);
            if (duLieu is null)
                return null;

            var suKienTraTruoc = await DocSuKienTraTruocAsync(connection, transaction, true, customerId);
            var coSuKienNgoaiLuong = suKienTraTruoc.Any(x =>
                !string.Equals(x.LoaiGiaoDich, "THANH_TOAN_DU", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(x.LoaiGiaoDich, "CAN_TRU_HOA_DON", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(x.LoaiGiaoDich, "CAN_TRU_PHIEU_NHAP", StringComparison.OrdinalIgnoreCase));

            if (coSuKienNgoaiLuong)
            {
                var soDuTheoChungTu = DebtSnapshotCalculator.TinhSoDuTraTruocTheoLichSu(
                    suKienTraTruoc, duLieu.GiaoDichs);
                foreach (var giaoDich in duLieu.GiaoDichs)
                {
                    if (soDuTheoChungTu.TryGetValue(giaoDich.MaChungTu, out var soDu))
                        giaoDich.SoDuTraTruocTaiThoiDiem = soDu;
                }
            }

            var result = DebtSnapshotCalculator.TinhLai(
                duLieu.GiaoDichs,
                soDuNoDauKy: duLieu.SoDuNoDauKy,
                soDuTraTruocDauKy: duLieu.SoDuTraTruocDauKy,
                loaiDoiTac: LoaiDoiTacCongNo.KhachHang,
                doiTacId: customerId);

            await transaction.RollbackAsync();
            return result;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    private sealed class DebtTimelineLedgerRow
    {
        public ulong Id { get; set; }
        public string LoaiGiaoDich { get; set; } = string.Empty;
        public string LoaiChungTu { get; set; } = string.Empty;
        public string MaChungTu { get; set; } = string.Empty;
        public decimal GhiNo { get; set; }
        public decimal GhiCo { get; set; }
        public decimal SoDu { get; set; }
        public DateTime ThoiGian { get; set; }
        public string GhiChu { get; set; } = string.Empty;
    }

    /// <summary>Đọc lịch sử công nợ gốc để không phụ thuộc dữ liệu snapshot đã tái dựng.</summary>
    public async Task<IReadOnlyList<SnapshotCongNo>> GetCustomerDebtLedgerHistoryAsync(
        uint customerId, int page, int pageSize)
    {
        if (customerId == 0)
            return Array.Empty<SnapshotCongNo>();

        await using var connection = await OpenAsync();
        var rows = (await connection.QueryAsync<CustomerDebtLedgerRow>(
            """
            SELECT ls.id AS Id,
                   COALESCE(ls.loai_giao_dich, '') AS LoaiGiaoDich,
                   COALESCE(ls.loai_chung_tu, '') AS LoaiChungTu,
                   COALESCE(ls.ma_chung_tu, '') AS MaChungTu,
                   COALESCE(ls.ghi_no, 0) AS GhiNo,
                   COALESCE(ls.ghi_co, 0) AS GhiCo,
                   COALESCE(ls.so_du, 0) AS SoDu,
                   ls.thoi_gian AS ThoiGian,
                   COALESCE(ls.ghi_chu, '') AS GhiChu,
                   hd.khach_can_tra AS TongTienHoaDon,
                   hd.khach_da_thanh_toan AS DaThanhToanHoaDon
            FROM lich_su_cong_no_khach_hang ls
            LEFT JOIN hoa_don_ban_hang hd
              ON hd.khach_hang_id = ls.khach_hang_id
             AND hd.ma_hoa_don = ls.ma_chung_tu
            WHERE ls.khach_hang_id = @Id
            ORDER BY ls.thoi_gian DESC, ls.id DESC
            LIMIT @Limit OFFSET @Offset;
            """,
            new
            {
                Id = customerId,
                Limit = Math.Max(1, pageSize),
                Offset = Math.Max(0, (page - 1) * Math.Max(1, pageSize))
            })).AsList();

        return rows.Select(row =>
        {
            var type = row.LoaiGiaoDich;
            var payment = type.Contains("THU", StringComparison.OrdinalIgnoreCase)
                          || type.Contains("THANH_TOAN", StringComparison.OrdinalIgnoreCase);
            var adjustment = type.Contains("DIEU_CHINH", StringComparison.OrdinalIgnoreCase)
                             || row.LoaiChungTu.Contains("DIEU_CHINH", StringComparison.OrdinalIgnoreCase)
                             || type.Contains("HUY", StringComparison.OrdinalIgnoreCase);
            var sale = !payment && !adjustment
                       && (type.Contains("BAN_HANG", StringComparison.OrdinalIgnoreCase)
                           || row.LoaiChungTu.Contains("HOA_DON", StringComparison.OrdinalIgnoreCase));
            var description = sale ? "Bán hàng"
                : adjustment ? (type.Contains("HUY", StringComparison.OrdinalIgnoreCase)
                    ? "Hoàn tác công nợ" : "Điều chỉnh công nợ")
                : payment ? "Thanh toán công nợ"
                : string.IsNullOrWhiteSpace(row.GhiChu) ? type : row.GhiChu;

            return new SnapshotCongNo
            {
                GiaoDichId = row.Id,
                NguonGiaoDich = "SO_CAI_CONG_NO",
                MaChungTu = row.MaChungTu,
                Loai = sale ? LoaiGiaoDichCongNo.BanHang : LoaiGiaoDichCongNo.ThuNo,
                LoaiGiaoDichMoTa = description,
                LaHoaDonOverride = sale,
                ThoiGian = row.ThoiGian,
                TongTienHoaDon = sale ? row.TongTienHoaDon ?? 0m : 0m,
                SoTienThanhToan = payment ? row.GhiCo : sale ? row.DaThanhToanHoaDon ?? 0m : 0m,
                GhiNo = row.GhiNo,
                GhiCo = row.GhiCo,
                CongNoTruoc = row.SoDu - row.GhiNo + row.GhiCo,
                CongNoSau = row.SoDu,
                CoSoDuTraTruocSnapshot = false,
                GhiChu = row.GhiChu,
                NguonTienThanhToan = payment ? "KHACH_HANG" : string.Empty
            };
        }).ToList();
    }

    public async Task<int> CountCustomerDebtLedgerHistoryAsync(uint customerId)
    {
        if (customerId == 0)
            return 0;

        await using var connection = await OpenAsync();
        return await connection.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM lich_su_cong_no_khach_hang WHERE khach_hang_id=@Id;",
            new { Id = customerId });
    }

    private sealed class CustomerDebtLedgerRow
    {
        public ulong Id { get; set; }
        public string LoaiGiaoDich { get; set; } = string.Empty;
        public string LoaiChungTu { get; set; } = string.Empty;
        public string MaChungTu { get; set; } = string.Empty;
        public decimal GhiNo { get; set; }
        public decimal GhiCo { get; set; }
        public decimal SoDu { get; set; }
        public DateTime ThoiGian { get; set; }
        public string GhiChu { get; set; } = string.Empty;
        public decimal? TongTienHoaDon { get; set; }
        public decimal? DaThanhToanHoaDon { get; set; }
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
            SELECT thu_tu_tinh AS ThuTuTinh,
                   giao_dich_id AS GiaoDichId,
                   nguon_giao_dich AS NguonGiaoDich,
                   ma_chung_tu AS MaChungTu,
                   loai_giao_dich AS Loai,
                   thoi_gian AS ThoiGian,
                   tong_tien_hoa_don AS TongTienHoaDon,
                   so_tien_thanh_toan AS SoTienThanhToan,
                   GREATEST(0, cong_no_sau - cong_no_truoc) AS GhiNo,
                   GREATEST(0, cong_no_truoc - cong_no_sau) AS GhiCo,
                   tien_thanh_toan_thuc_te AS TienThanhToanThucTe,
                   tien_tra_truoc_su_dung AS TienTraTruocSuDung,
                   nguon_tien_tt AS NguonTienThanhToan,
                   cong_no_truoc AS CongNoTruoc,
                   cong_no_sau AS CongNoSau,
                   so_du_tra_truoc_truoc AS SoDuTraTruocTruoc,
                   so_du_tra_truoc_sau AS SoDuTraTruocSau
            FROM {bang}
            WHERE {cot}=@Id AND ma_chung_tu=@Ma
            ORDER BY thu_tu_tinh DESC, id DESC LIMIT 1;
            """, new { Id = doiTacId, Ma = maChungTu.Trim() });
    }

    public async Task<int> CountDebtSnapshotsAsync(
        bool laKhachHang,
        uint doiTacId,
        DateTime? tuNgay,
        DateTime? denNgay,
        string? keyword,
        string? loaiFilter = null)
    {
        await EnsureDebtSnapshotSchemaAsync();

        var bang = TenBangSnapshot(laKhachHang);
        var cot = CotDoiTac(laKhachHang);
        var tuKhoa = string.IsNullOrWhiteSpace(keyword) ? string.Empty : keyword.Trim();
        var locLoaiSql = DieuKienLocLoaiSnapshot(loaiFilter);

        await using var connection = await OpenAsync();

        return await connection.ExecuteScalarAsync<int>(
            $"""
            SELECT COUNT(*) FROM {bang}
            WHERE {cot}=@Id
              AND (@Tu IS NULL OR thoi_gian >= @Tu)
              AND (@Den IS NULL OR thoi_gian < @Den)
              AND (@TuKhoa = '' OR ma_chung_tu LIKE CONCAT('%', @TuKhoa, '%'))
              {locLoaiSql};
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

        var agg = await connection.QueryFirstOrDefaultAsync<(
            int TongSoGiaoDich,
            decimal TongTienDaMua,
            decimal TongTienDaThanhToan,
            decimal TongTienSuDungTraTruoc)>(
            $"""
<<<<<<< HEAD
            SELECT thu_tu_tinh AS ThuTuTinh,
                   giao_dich_id AS GiaoDichId,
                   nguon_giao_dich AS NguonGiaoDich,
                   ma_chung_tu AS MaChungTu,
                   loai_giao_dich AS Loai,
                   thoi_gian AS ThoiGian,
                   tong_tien_hoa_don AS TongTienHoaDon,
                   so_tien_thanh_toan AS SoTienThanhToan,
                   GREATEST(0, cong_no_sau - cong_no_truoc) AS GhiNo,
                   GREATEST(0, cong_no_truoc - cong_no_sau) AS GhiCo,
                   tien_thanh_toan_thuc_te AS TienThanhToanThucTe,
                   tien_tra_truoc_su_dung AS TienTraTruocSuDung,
                   nguon_tien_tt AS NguonTienThanhToan,
                   cong_no_truoc AS CongNoTruoc,
                   cong_no_sau AS CongNoSau,
                   so_du_tra_truoc_truoc AS SoDuTraTruocTruoc,
                   so_du_tra_truoc_sau AS SoDuTraTruocSau
            FROM {bang} WHERE {cot}=@Id;
            """, new { Id = doiTacId });
=======
            SELECT COUNT(*) AS TongSoGiaoDich,
                   COALESCE(SUM(CASE
                       WHEN CONVERT(loai_giao_dich USING utf8mb4) COLLATE utf8mb4_unicode_ci
                            IN (_utf8mb4'BanHang' COLLATE utf8mb4_unicode_ci, _utf8mb4'NhapHang' COLLATE utf8mb4_unicode_ci)
                       THEN tong_tien_hoa_don
                       ELSE 0
                   END), 0) AS TongTienDaMua,
                   COALESCE(SUM(CASE
                       WHEN tien_thanh_toan_thuc_te > 0 OR tien_tra_truoc_su_dung > 0 THEN tien_thanh_toan_thuc_te
                       WHEN so_tien_thanh_toan > 0
                            AND CONVERT(COALESCE(nguon_tien_tt, '') USING utf8mb4) COLLATE utf8mb4_unicode_ci
                                <> _utf8mb4'SO_DU_TRA_TRUOC' COLLATE utf8mb4_unicode_ci
                       THEN so_tien_thanh_toan
                       ELSE 0
                   END), 0) AS TongTienDaThanhToan,
                   COALESCE(SUM(CASE
                       WHEN tien_thanh_toan_thuc_te > 0 OR tien_tra_truoc_su_dung > 0 THEN tien_tra_truoc_su_dung
                       WHEN so_tien_thanh_toan > 0
                            AND CONVERT(COALESCE(nguon_tien_tt, '') USING utf8mb4) COLLATE utf8mb4_unicode_ci
                                = _utf8mb4'SO_DU_TRA_TRUOC' COLLATE utf8mb4_unicode_ci
                       THEN so_tien_thanh_toan
                       ELSE 0
                   END), 0) AS TongTienSuDungTraTruoc
            FROM {bang}
            WHERE {cot} = @Id;
            """,
            new { Id = doiTacId });
>>>>>>> ab46f0c3ad9d44f9fcdf513ed1e772905d454d4c

        var last = await connection.QueryFirstOrDefaultAsync<(decimal CongNoSau, decimal SoDuTraTruocSau)?>(
            $"""
            SELECT cong_no_sau AS CongNoSau,
                   so_du_tra_truoc_sau AS SoDuTraTruocSau
            FROM {bang}
            WHERE {cot} = @Id
            ORDER BY thoi_gian DESC, thu_tu_tinh DESC, id DESC
            LIMIT 1;
            """,
            new { Id = doiTacId });

        return new TongHopSnapshotCongNo
        {
            TongSoGiaoDich = agg.TongSoGiaoDich,
            TongTienDaMua = agg.TongTienDaMua,
            TongTienDaThanhToan = agg.TongTienDaThanhToan,
            TongTienSuDungTraTruoc = agg.TongTienSuDungTraTruoc,
            CongNoHienTai = last?.CongNoSau ?? 0m,
            SoDuTraTruoc = last?.SoDuTraTruocSau ?? 0m
        };
    }

    /// <summary>
    /// Lấy danh sách truy vết phân bổ số dư trả trước vào từng hóa đơn / phiếu nhập của đối tác.
    /// </summary>
    public async Task<IReadOnlyList<PhanBoTraTruocCongNo>> GetPhanBoTraTruocCongNoAsync(
        bool laKhachHang,
        uint doiTacId)
    {
        await EnsureDebtSnapshotSchemaAsync();
        await using var connection = await OpenAsync();

        var rows = await connection.QueryAsync<PhanBoTraTruocCongNo>(
            """
            SELECT doi_tac_id AS DoiTacId,
                   ma_chung_tu_hoa_don AS MaChungTuHoaDon,
                   giao_dich_id AS GiaoDichId,
                   thoi_gian AS ThoiGian,
                   so_tien_phan_bo AS SoTienPhanBo,
                   so_du_truoc AS SoDuTruoc,
                   so_du_sau AS SoDuSau
            FROM phan_bo_tra_truoc_cong_no
            WHERE doi_tac_loai=@Loai AND doi_tac_id=@Id
            ORDER BY thoi_gian DESC, id DESC;
            """,
            new { Loai = MaLoaiDoiTac(laKhachHang), Id = doiTacId });

        var list = rows.AsList();
        var loai = laKhachHang ? LoaiDoiTacCongNo.KhachHang : LoaiDoiTacCongNo.NhaCungCap;
        foreach (var item in list)
            item.LoaiDoiTac = loai;
        return list;
    }

    /// <summary>
    /// Công cụ migration / tính lại toàn bộ snapshot cho dữ liệu cũ (chạy lại an toàn, không tạo phiếu thu/chi giả).
    /// Chế độ dryRun = true chỉ đọc và đối chiếu chênh lệch trước khi ghi dữ liệu.
    /// </summary>
    public async Task<KetQuaDoiChieuMigrationCongNo> RecalculateAllDebtSnapshotsAsync(
        bool dryRun = false,
        int? gioiHanMoiLoai = null,
        CancellationToken cancellationToken = default)
    {
        if (!dryRun)
        {
            await EnsureDebtSnapshotSchemaAsync();
            await EnsureTraTruocSchemaAsync();
            await EnsureHoaDonTrackingColumnsAsync();
            await EnsurePhieuNhapTrackingColumnsAsync();
            await EnsurePhieuQuyExtraColumnsAsync();
            await EnsurePhieuQuyHoaDonColumnsAsync();
            await EnsurePhieuQuyPhieuNhapColumnsAsync();
            await EnsurePhieuQuyCancelColumnsAsync();
            await EnsureBangLichSuThanhToanKhachHangAsync();
            await EnsureBangLichSuThanhToanNhaCungCapAsync();
        }

        var ketQua = new KetQuaDoiChieuMigrationCongNo { LaChayThu = dryRun };

        await using var connection = await OpenAsync();
        var limitClause = gioiHanMoiLoai is > 0 ? $" LIMIT {gioiHanMoiLoai.Value}" : "";

        var khIds = (await connection.QueryAsync<uint>(
            $"SELECT id FROM khach_hang ORDER BY id ASC{limitClause};")).AsList();
        var nccIds = (await connection.QueryAsync<uint>(
            $"SELECT id FROM nha_cung_cap ORDER BY id ASC{limitClause};")).AsList();

        foreach (var khId in khIds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (dryRun)
            {
                await using var tx = await connection.BeginTransactionAsync(cancellationToken);
                var duLieu = await DocDuLieuCongNoKhachHangAsync(connection, tx, khId);
                await tx.RollbackAsync(cancellationToken);
                if (duLieu is not null)
                {
                    var tinh = DebtSnapshotCalculator.TinhLai(
                        duLieu.GiaoDichs, null, duLieu.SoDuNoDauKy, duLieu.SoDuTraTruocDauKy, LoaiDoiTacCongNo.KhachHang, khId);
                    if (tinh.SoDuTraTruocCuoi != duLieu.SoDuTraTruocHienTai)
                    {
                        ketQua.SoDoiTacCoChenhLech++;
                        ketQua.ChiTietChenhLech.Add(
                            $"KH#{khId}: trả trước DB={duLieu.SoDuTraTruocHienTai:N0}, tính lại={tinh.SoDuTraTruocCuoi:N0}, nợ cuối={tinh.CongNoCuoi:N0}");
                    }
                }
            }
            else
            {
                await RecalculateDebtSnapshotsAsync(true, khId, null);
            }

            ketQua.SoKhachHangDaXuLy++;
        }

        foreach (var nccId in nccIds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (dryRun)
            {
                await using var tx = await connection.BeginTransactionAsync(cancellationToken);
                var duLieu = await DocDuLieuCongNoNhaCungCapAsync(connection, tx, nccId);
                await tx.RollbackAsync(cancellationToken);
                if (duLieu is not null)
                {
                    var tinh = DebtSnapshotCalculator.TinhLai(
                        duLieu.GiaoDichs, null, duLieu.SoDuNoDauKy, duLieu.SoDuTraTruocDauKy, LoaiDoiTacCongNo.NhaCungCap, nccId);
                    if (tinh.SoDuTraTruocCuoi != duLieu.SoDuTraTruocHienTai)
                    {
                        ketQua.SoDoiTacCoChenhLech++;
                        ketQua.ChiTietChenhLech.Add(
                            $"NCC#{nccId}: trả trước DB={duLieu.SoDuTraTruocHienTai:N0}, tính lại={tinh.SoDuTraTruocCuoi:N0}, nợ cuối={tinh.CongNoCuoi:N0}");
                    }
                }
            }
            else
            {
                await RecalculateDebtSnapshotsAsync(false, nccId, null);
            }

            ketQua.SoNhaCungCapDaXuLy++;
        }

        return ketQua;
    }

    /// <summary>
    /// Tra cứu ID khách hàng / nhà cung cấp từ tên đối tác (phục vụ đồng bộ snapshot khi sửa/hủy/import phiếu quỹ).
    /// </summary>
    private async Task RecalculateDebtSnapshotTheoPhieuQuyAsync(
        bool laPhieuThu,
        string? nguoiNopNhanCu,
        string? nguoiNopNhanMoi,
        DateTime? thoiGianCu,
        DateTime? thoiGianMoi)
    {
        var mocSomNhat = thoiGianCu.HasValue && thoiGianMoi.HasValue
            ? (thoiGianCu.Value <= thoiGianMoi.Value ? thoiGianCu.Value : thoiGianMoi.Value)
            : thoiGianCu ?? thoiGianMoi;

        var danhSachTen = new[] { nguoiNopNhanCu, nguoiNopNhanMoi }
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Select(t => t!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (danhSachTen.Count == 0)
            return;

        await using var connection = await OpenAsync();
        foreach (var ten in danhSachTen)
        {
            var id = laPhieuThu
                ? await connection.ExecuteScalarAsync<uint?>(
                    "SELECT id FROM khach_hang WHERE TRIM(ten_khach_hang) = @Ten LIMIT 1;",
                    new { Ten = ten })
                : await connection.ExecuteScalarAsync<uint?>(
                    "SELECT id FROM nha_cung_cap WHERE TRIM(ten_nha_cung_cap) = @Ten LIMIT 1;",
                    new { Ten = ten });

            if (id is > 0)
                await RecalculateDebtSnapshotsAsync(laPhieuThu, id.Value, mocSomNhat);
        }
    }
}
