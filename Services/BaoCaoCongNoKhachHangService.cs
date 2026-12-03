using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Dapper;
using MySqlConnector;
using ShopHoa.Models;

namespace ShopHoa.Services;

/// <summary>
/// Đọc sổ công nợ chi tiết khách hàng. Sổ cái là nguồn duy nhất cho số dư:
/// ghi nợ làm tăng nợ, ghi có làm giảm nợ. Không dùng lại SUM(con_no) của
/// hóa đơn vì cách đó bỏ sót điều chỉnh và các nghiệp vụ đã ghi sổ.
/// </summary>
public sealed class BaoCaoCongNoKhachHangService
{
    private readonly Func<Task<MySqlConnection>> _taoKetNoi;

    public BaoCaoCongNoKhachHangService(Func<Task<MySqlConnection>> taoKetNoi)
    {
        _taoKetNoi = taoKetNoi;
    }

    public async Task<IReadOnlyList<uint>> TaiKhachHangIdsAsync(
        string? timKiem,
        CancellationToken token = default)
    {
        await using var connection = await _taoKetNoi();
        var keyword = string.IsNullOrWhiteSpace(timKiem) ? null : $"%{timKiem.Trim()}%";
        var rows = await connection.QueryAsync<uint>(new CommandDefinition(
            """
            SELECT id
            FROM khach_hang
            WHERE trang_thai = 1
              AND (@Keyword IS NULL
                   OR ma_khach_hang LIKE @Keyword
                   OR ten_khach_hang LIKE @Keyword
                   OR COALESCE(so_dien_thoai, '') LIKE @Keyword)
            ORDER BY ten_khach_hang, id;
            """, new { Keyword = keyword }, cancellationToken: token));
        return rows.AsList();
    }

    public async Task<IReadOnlyList<BaoCaoCongNoKhachHang>> TaiBaoCaoAsync(
        IReadOnlyCollection<uint> khachHangIds,
        DateTime tuNgay,
        DateTime denNgay,
        CancellationToken token = default)
    {
        var ids = khachHangIds.Where(x => x > 0).Distinct().ToArray();
        if (ids.Length == 0)
            return Array.Empty<BaoCaoCongNoKhachHang>();

        var tu = tuNgay.Date;
        var denKeTiep = denNgay.Date.AddDays(1);
        await using var connection = await _taoKetNoi();

        var customers = (await connection.QueryAsync<CustomerRow>(new CommandDefinition(
            """
            SELECT kh.id AS KhachHangId,
                   kh.ma_khach_hang AS MaKhachHang,
                   kh.ten_khach_hang AS TenKhachHang,
                   COALESCE(kh.so_dien_thoai, '') AS SoDienThoai,
                   COALESCE(cn.ten_chi_nhanh, '') AS ChiNhanh
            FROM khach_hang kh
            LEFT JOIN chi_nhanh cn ON cn.id = kh.chi_nhanh_id
            WHERE kh.id IN @Ids
            ORDER BY kh.ten_khach_hang, kh.id;
            """, new { Ids = ids }, cancellationToken: token))).AsList();

        var ledgers = (await connection.QueryAsync<LedgerRow>(new CommandDefinition(
            """
            SELECT id AS Id, khach_hang_id AS KhachHangId,
                   COALESCE(loai_giao_dich, '') AS LoaiGiaoDich,
                   COALESCE(loai_chung_tu, '') AS LoaiChungTu,
                   COALESCE(ma_chung_tu, '') AS MaChungTu,
                   COALESCE(ghi_no, 0) AS GhiNo,
                   COALESCE(ghi_co, 0) AS GhiCo,
                   thoi_gian AS ThoiGian,
                   COALESCE(ghi_chu, '') AS GhiChu
            FROM lich_su_cong_no_khach_hang
            WHERE khach_hang_id IN @Ids
            ORDER BY khach_hang_id, thoi_gian, id;
            """, new { Ids = ids }, cancellationToken: token))).AsList();

        var invoiceCodes = ledgers
            .Where(x => LaBanHang(x) && x.ThoiGian >= tu && x.ThoiGian < denKeTiep)
            .Select(x => x.MaChungTu)
            .Where(x => x.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var items = invoiceCodes.Length == 0
            ? []
            : (await connection.QueryAsync<InvoiceItemRow>(new CommandDefinition(
                """
                SELECT hd.ma_hoa_don AS MaHoaDon,
                       COALESCE(ct.ma_san_pham, '') AS MaSanPham,
                       ct.ten_san_pham AS TenSanPham,
                       COALESCE(ct.don_vi_tinh, '') AS DonViTinh,
                       ct.so_luong AS SoLuong,
                       ct.don_gia AS DonGia,
                       ct.giam_gia AS GiamGia,
                       ct.thanh_tien AS ThanhTien
                FROM chi_tiet_hoa_don_ban_hang ct
                INNER JOIN hoa_don_ban_hang hd ON hd.id = ct.hoa_don_id
                WHERE hd.ma_hoa_don IN @InvoiceCodes
                ORDER BY hd.ma_hoa_don, ct.id;
                """, new { InvoiceCodes = invoiceCodes }, cancellationToken: token))).AsList();

        var itemsByInvoice = items
            .GroupBy(x => x.MaHoaDon, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x => x.Key, x => x.ToList(), StringComparer.OrdinalIgnoreCase);

        var result = new List<BaoCaoCongNoKhachHang>(customers.Count);
        foreach (var customer in customers)
        {
            var customerLedger = ledgers.Where(x => x.KhachHangId == customer.KhachHangId).ToList();
            var inPeriod = customerLedger.Where(x => x.ThoiGian >= tu && x.ThoiGian < denKeTiep).ToList();
            var report = new BaoCaoCongNoKhachHang
            {
                KhachHangId = customer.KhachHangId,
                MaKhachHang = customer.MaKhachHang ?? "",
                TenKhachHang = customer.TenKhachHang ?? "",
                SoDienThoai = customer.SoDienThoai ?? "",
                ChiNhanh = customer.ChiNhanh ?? "",
                TuNgay = tu,
                DenNgay = denNgay.Date,
                NoDauKy = customerLedger.Where(x => x.ThoiGian < tu)
                    .Sum(x => x.GhiNo - x.GhiCo),
                PhatSinhNo = inPeriod.Sum(x => x.GhiNo),
                PhatSinhCo = inPeriod.Sum(x => x.GhiCo)
            };

            foreach (var ledger in inPeriod)
                ThemDong(report.GiaoDich, ledger, itemsByInvoice);

            result.Add(report);
        }

        return result;
    }

    private static void ThemDong(
        List<BaoCaoCongNoKhachHangDong> rows,
        LedgerRow ledger,
        IReadOnlyDictionary<string, List<InvoiceItemRow>> itemsByInvoice)
    {
        if (LaBanHang(ledger))
        {
            rows.Add(new BaoCaoCongNoKhachHangDong
            {
                ThoiGian = ledger.ThoiGian,
                MaChungTu = ledger.MaChungTu,
                DienGiai = "Bán hàng",
                GhiNo = ledger.GhiNo,
                GhiCo = ledger.GhiCo,
                LaDongChungTu = true
            });

            if (itemsByInvoice.TryGetValue(ledger.MaChungTu, out var items))
            {
                foreach (var item in items)
                {
                    rows.Add(new BaoCaoCongNoKhachHangDong
                    {
                        MaSanPham = item.MaSanPham,
                        DienGiai = item.TenSanPham,
                        DonViTinh = item.DonViTinh,
                        SoLuong = item.SoLuong,
                        DonGia = item.DonGia,
                        GiamGia = item.GiamGia,
                        GiaBanTra = item.DonGia,
                        ThanhTien = item.ThanhTien
                    });
                }
            }

            return;
        }

        rows.Add(new BaoCaoCongNoKhachHangDong
        {
            ThoiGian = ledger.ThoiGian,
            MaChungTu = ledger.MaChungTu,
            DienGiai = MoTaGiaoDich(ledger),
            GhiNo = ledger.GhiNo,
            GhiCo = ledger.GhiCo,
            LaDongChungTu = true
        });
    }

    private static bool LaBanHang(LedgerRow row)
    {
        // Một số dữ liệu cũ lưu khoản thu liên quan hóa đơn với
        // loai_chung_tu = 'HOA_DON'. Phải ưu tiên nhận diện giao dịch thu,
        // nếu không dòng thanh toán sẽ bị biến thành một nhóm bán hàng.
        if (row.LoaiGiaoDich.Contains("THU", StringComparison.OrdinalIgnoreCase)
            || row.LoaiGiaoDich.Contains("THANH_TOAN", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        // Sửa/hủy hóa đơn cũng có thể mang loai_chung_tu = HOA_DON nhưng chỉ
        // là bút toán điều chỉnh, không được nhân bản thành một nhóm sản phẩm.
        if (row.LoaiGiaoDich.Contains("DIEU_CHINH", StringComparison.OrdinalIgnoreCase)
            || row.LoaiGiaoDich.Contains("HUY", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return row.LoaiGiaoDich.Contains("BAN_HANG", StringComparison.OrdinalIgnoreCase)
            || row.LoaiChungTu.Contains("HOA_DON", StringComparison.OrdinalIgnoreCase);
    }

    private static string MoTaGiaoDich(LedgerRow row)
    {
        if (row.LoaiGiaoDich.Contains("THU", StringComparison.OrdinalIgnoreCase))
            return "Thanh toán công nợ";
        if (row.LoaiGiaoDich.Contains("DIEU_CHINH", StringComparison.OrdinalIgnoreCase))
            return "Điều chỉnh công nợ";
        if (row.LoaiGiaoDich.Contains("HUY", StringComparison.OrdinalIgnoreCase))
            return "Hoàn tác công nợ";
        return string.IsNullOrWhiteSpace(row.GhiChu) ? row.LoaiGiaoDich : row.GhiChu;
    }

    private sealed class CustomerRow
    {
        public uint KhachHangId { get; set; }
        public string? MaKhachHang { get; set; }
        public string? TenKhachHang { get; set; }
        public string? SoDienThoai { get; set; }
        public string? ChiNhanh { get; set; }
    }

    private sealed class LedgerRow
    {
        public ulong Id { get; set; }
        public uint KhachHangId { get; set; }
        public string LoaiGiaoDich { get; set; } = "";
        public string LoaiChungTu { get; set; } = "";
        public string MaChungTu { get; set; } = "";
        public decimal GhiNo { get; set; }
        public decimal GhiCo { get; set; }
        public DateTime ThoiGian { get; set; }
        public string GhiChu { get; set; } = "";
    }

    private sealed class InvoiceItemRow
    {
        public string MaHoaDon { get; set; } = "";
        public string MaSanPham { get; set; } = "";
        public string TenSanPham { get; set; } = "";
        public string DonViTinh { get; set; } = "";
        public decimal SoLuong { get; set; }
        public decimal DonGia { get; set; }
        public decimal GiamGia { get; set; }
        public decimal ThanhTien { get; set; }
    }
}
