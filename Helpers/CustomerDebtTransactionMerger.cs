using System;
using System.Collections.Generic;
using System.Linq;
using ShopHoa.Models;

namespace ShopHoa.Helpers;

public sealed class HoaDonCongNoNguon
{
    public ulong Id { get; set; }
    public string MaHoaDon { get; set; } = string.Empty;
    public DateTime ThoiGian { get; set; }
    public decimal KhachCanTra { get; set; }
    public decimal KhachDaThanhToan { get; set; }
    public bool DoanhSoDaGhiNhan { get; set; } = true;
}

public sealed class ThanhToanPhanBoNguon
{
    public ulong Id { get; set; }
    public ulong HoaDonId { get; set; }
    public decimal SoTien { get; set; }
    public string? MaGiaoDich { get; set; }
    public string? GhiChu { get; set; }
    public DateTime ThoiGian { get; set; }
}

public sealed class PhieuThuCongNoNguon
{
    public ulong Id { get; set; }
    public string MaGiaoDich { get; set; } = string.Empty;
    public DateTime ThoiGian { get; set; }
    public decimal SoTien { get; set; }
    public string? GhiChu { get; set; }
}

public sealed class PhieuQuyKhachHangNguon
{
    public ulong Id { get; set; }
    public string MaPhieu { get; set; } = string.Empty;
    public string? LoaiPhieu { get; set; }
    public string? MaNhomChiPhi { get; set; }
    public DateTime ThoiGian { get; set; }
    public decimal SoTien { get; set; }
    public ulong? HoaDonBanHangId { get; set; }
    public string? MaHoaDon { get; set; }
    public uint? KhachHangId { get; set; }
    public string? MaKhachHang { get; set; }
    public string? NguoiNopNhan { get; set; }
    public string? NoiDung { get; set; }
    public string? GhiChu { get; set; }
}

public sealed class DieuChinhCongNoNguon
{
    public ulong Id { get; set; }
    public string MaChungTu { get; set; } = string.Empty;
    public DateTime ThoiGian { get; set; }
    public decimal SoTienDieuChinh { get; set; }
    public string? GhiChu { get; set; }
}

public sealed class PhieuTraHangNguon
{
    public ulong Id { get; set; }
    public string MaPhieuTra { get; set; } = string.Empty;
    public DateTime ThoiGian { get; set; }
    public decimal TongTienTra { get; set; }
    public string? GhiChu { get; set; }
}

/// <summary>
/// Hợp nhất đầy đủ mọi nguồn giao dịch công nợ khách hàng (hóa đơn bán hàng,
/// phiếu thu công nợ, phiếu thu độc lập từ Sổ quỹ / Import, hoàn tiền, trả hàng,
/// điều chỉnh công nợ) và chống tính trùng bằng khóa liên kết / mã chứng từ.
/// </summary>
public static class CustomerDebtTransactionMerger
{
    public static IReadOnlyList<GiaoDichCongNo> HopNhat(
        IEnumerable<HoaDonCongNoNguon>? hoaDons,
        IEnumerable<ThanhToanPhanBoNguon>? thanhToanPhanBos,
        IEnumerable<PhieuThuCongNoNguon>? lichSuThanhToanCongNos,
        IEnumerable<PhieuQuyKhachHangNguon>? phieuQuys,
        IEnumerable<DieuChinhCongNoNguon>? dieuChinhs = null,
        IEnumerable<PhieuTraHangNguon>? phieuTraHangs = null)
    {
        var danhSachHoaDon = (hoaDons ?? Enumerable.Empty<HoaDonCongNoNguon>())
            .Where(h => !string.IsNullOrWhiteSpace(h.MaHoaDon))
            .ToList();

        var danhSachPhanBo = (thanhToanPhanBos ?? Enumerable.Empty<ThanhToanPhanBoNguon>())
            .Where(t => t.SoTien > 0m)
            .ToList();

        var danhSachThuCongNo = (lichSuThanhToanCongNos ?? Enumerable.Empty<PhieuThuCongNoNguon>())
            .Where(p => !string.IsNullOrWhiteSpace(p.MaGiaoDich) && p.SoTien > 0m)
            .ToList();

        var danhSachPhieuQuy = (phieuQuys ?? Enumerable.Empty<PhieuQuyKhachHangNguon>())
            .Where(p => !string.IsNullOrWhiteSpace(p.MaPhieu) && p.SoTien > 0m)
            .ToList();

        var hoaDonById = new Dictionary<ulong, HoaDonCongNoNguon>();
        var hoaDonByCode = new Dictionary<string, HoaDonCongNoNguon>(StringComparer.OrdinalIgnoreCase);
        var daTraTaiQuay = new Dictionary<ulong, decimal>();
        var daLienKetTthd = new Dictionary<ulong, decimal>();

        foreach (var hd in danhSachHoaDon)
        {
            var ma = hd.MaHoaDon.Trim();
            hoaDonById[hd.Id] = hd;
            hoaDonByCode[ma] = hd;
            daTraTaiQuay[hd.Id] = Math.Max(0m, hd.KhachDaThanhToan);
            daLienKetTthd[hd.Id] = 0m;
        }

        var ketQua = new List<GiaoDichCongNo>();
        var maPhieuDaGhiNhan = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var phanBoDaDung = new HashSet<ulong>();

        // 1. Phiếu thu từ lịch sử thanh toán công nợ (ThuNoKhachHangAsync)
        foreach (var phieu in danhSachThuCongNo)
        {
            var ma = phieu.MaGiaoDich.Trim();
            if (!maPhieuDaGhiNhan.Add(ma))
                continue;

            ketQua.Add(new GiaoDichCongNo
            {
                Id = phieu.Id,
                MaChungTu = ma,
                Loai = LoaiGiaoDichCongNo.ThuNo,
                ThoiGian = phieu.ThoiGian,
                SoTienThanhToan = phieu.SoTien,
                NguonGiaoDich = "THU_CONG_NO",
                GhiChu = phieu.GhiChu?.Trim() ?? string.Empty
            });
        }

        // Trừ phần thanh toán đã được phân bổ từ các phiếu thu công nợ ra khỏi
        // khach_da_thanh_toan của hóa đơn để không trừ công nợ hai lần.
        foreach (var pb in danhSachPhanBo)
        {
            if (!hoaDonById.ContainsKey(pb.HoaDonId))
                continue;

            var khopMa = !string.IsNullOrWhiteSpace(pb.MaGiaoDich)
                         && maPhieuDaGhiNhan.Contains(pb.MaGiaoDich.Trim());

            if (!khopMa && !string.IsNullOrWhiteSpace(pb.GhiChu))
            {
                foreach (var ma in maPhieuDaGhiNhan)
                {
                    if (pb.GhiChu.Contains($"[Phiếu thu {ma}]", StringComparison.OrdinalIgnoreCase))
                    {
                        khopMa = true;
                        break;
                    }
                }
            }

            if (khopMa)
            {
                phanBoDaDung.Add(pb.Id);
                daTraTaiQuay[pb.HoaDonId] = Math.Max(0m, daTraTaiQuay[pb.HoaDonId] - pb.SoTien);
            }
        }

        // 2. Phiếu thu / hoàn tiền từ Sổ quỹ (phieu_chi): bao gồm phiếu thu độc lập,
        //    phiếu thu import từ file, và phiếu thu nợ 1 hóa đơn (ThuNoHoaDonAsync).
        decimal tongPhieuThuImportDocLap = 0m;
        DateTime? thoiGianPhieuThuImportCuoi = null;

        foreach (var pc in danhSachPhieuQuy.OrderBy(p => p.ThoiGian).ThenBy(p => p.Id))
        {
            var ma = pc.MaPhieu.Trim();
            var laThu = LaPhieuThu(pc.LoaiPhieu, ma);

            if (laThu)
            {
                // Chống trùng #1: đã có trong lịch sử thanh toán công nợ hoặc đã thêm trước đó.
                if (maPhieuDaGhiNhan.Contains(ma))
                    continue;

                // Chống trùng #2: phiếu thu bán hàng gắn trực tiếp với hóa đơn lúc lập đơn
                // đã được tính trong khach_da_thanh_toan tại thời điểm lập hóa đơn.
                if (pc.HoaDonBanHangId.HasValue && hoaDonById.ContainsKey(pc.HoaDonBanHangId.Value))
                    continue;

                // Chống trùng #3: phiếu thu có ma_hoa_don nhưng không có hoa_don_ban_hang_id
                // (ví dụ ThuNoHoaDonAsync thu nợ sau khi bán, hoặc phiếu thu gắn mã hóa đơn).
                if (!string.IsNullOrWhiteSpace(pc.MaHoaDon)
                    && hoaDonByCode.TryGetValue(pc.MaHoaDon.Trim(), out var hdLienKet))
                {
                    var pbKhop = TimPhanBoCuaPhieuThuHoaDon(
                        danhSachPhanBo, phanBoDaDung, hdLienKet.Id, ma, pc.SoTien, pc.ThoiGian);

                    if (pbKhop is not null)
                    {
                        phanBoDaDung.Add(pbKhop.Id);
                        daTraTaiQuay[hdLienKet.Id] = Math.Max(0m, daTraTaiQuay[hdLienKet.Id] - pbKhop.SoTien);

                        if (maPhieuDaGhiNhan.Add(ma))
                        {
                            ketQua.Add(new GiaoDichCongNo
                            {
                                Id = pc.Id,
                                MaChungTu = ma,
                                Loai = LoaiGiaoDichCongNo.ThuNo,
                                ThoiGian = pc.ThoiGian,
                                SoTienThanhToan = pc.SoTien,
                                NguonGiaoDich = "SO_QUY",
                                GhiChu = TaoGhiChuPhieuQuy(pc)
                            });
                        }
                        continue;
                    }

                    // Không có dòng phân bổ trong thanh_toan -> đã nằm trực tiếp trên hóa đơn.
                    if (daTraTaiQuay[hdLienKet.Id] >= pc.SoTien)
                        continue;
                }

                // Chống trùng #4: phiếu thu kèm hóa đơn nhập từ KiotViet (TTHD<mã hóa đơn>).
                if (ma.StartsWith("TTHD", StringComparison.OrdinalIgnoreCase) && ma.Length > 4)
                {
                    var maHdSuyRa = ma[2..];
                    if (hoaDonByCode.TryGetValue(maHdSuyRa, out var hdTthd)
                        && daTraTaiQuay[hdTthd.Id] >= pc.SoTien)
                    {
                        daLienKetTthd[hdTthd.Id] += pc.SoTien;
                        continue;
                    }
                }

                // Phiếu thu độc lập từ Sổ quỹ hoặc Import từ file -> ghi nhận đúng 1 lần.
                if (!maPhieuDaGhiNhan.Add(ma))
                    continue;

                var laImportKiotViet = ma.StartsWith("TT", StringComparison.OrdinalIgnoreCase)
                                       && !ma.StartsWith("TTHD", StringComparison.OrdinalIgnoreCase);

                var nguon = laImportKiotViet
                    || (!string.IsNullOrWhiteSpace(pc.GhiChu)
                        && pc.GhiChu.Contains("import", StringComparison.OrdinalIgnoreCase))
                    ? "IMPORT"
                    : "SO_QUY";

                ketQua.Add(new GiaoDichCongNo
                {
                    Id = pc.Id,
                    MaChungTu = ma,
                    Loai = LoaiGiaoDichCongNo.ThuNo,
                    ThoiGian = pc.ThoiGian,
                    SoTienThanhToan = pc.SoTien,
                    NguonGiaoDich = nguon,
                    GhiChu = TaoGhiChuPhieuQuy(pc)
                });

                if (laImportKiotViet)
                {
                    tongPhieuThuImportDocLap += pc.SoTien;
                    if (!thoiGianPhieuThuImportCuoi.HasValue || pc.ThoiGian > thoiGianPhieuThuImportCuoi.Value)
                        thoiGianPhieuThuImportCuoi = pc.ThoiGian;
                }
            }
            else if (string.Equals(pc.MaNhomChiPhi, "HOAN_TIEN_KHACH", StringComparison.OrdinalIgnoreCase))
            {
                // Phiếu chi hoàn tiền cho khách hàng (chỉ tính các phiếu độc lập không thuộc
                // hóa đơn đã bị hủy hoàn toàn khỏi dòng thời gian).
                var ganHoaDonDaBiLoai =
                    (pc.HoaDonBanHangId.HasValue && !hoaDonById.ContainsKey(pc.HoaDonBanHangId.Value))
                    || (!string.IsNullOrWhiteSpace(pc.MaHoaDon) && !hoaDonByCode.ContainsKey(pc.MaHoaDon.Trim()));

                if (ganHoaDonDaBiLoai)
                    continue;

                if (!maPhieuDaGhiNhan.Add(ma))
                    continue;

                ketQua.Add(new GiaoDichCongNo
                {
                    Id = pc.Id,
                    MaChungTu = ma,
                    Loai = LoaiGiaoDichCongNo.HoanTien,
                    ThoiGian = pc.ThoiGian,
                    SoTienThanhToan = 0m,
                    SoTienDieuChinh = pc.SoTien,
                    NguonGiaoDich = "HOAN_TIEN",
                    GhiChu = TaoGhiChuPhieuQuy(pc)
                });
            }
        }

        // Chống trùng #5: Hóa đơn import từ phần mềm cũ (doanh_so_da_ghi_nhan = 0)
        // có khach_da_thanh_toan đã được KiotViet phân bổ ngược từ các phiếu thu TT...
        // Khi đã đưa các phiếu thu TT... vào dòng thời gian, phải bóc phần phân bổ ngược
        // tương ứng khỏi hóa đơn import để không trừ công nợ 2 lần.
        if (tongPhieuThuImportDocLap > 0m)
        {
            var conLaiCanBoc = tongPhieuThuImportDocLap;
            var hoaDonImport = danhSachHoaDon
                .Where(h => !h.DoanhSoDaGhiNhan && daTraTaiQuay[h.Id] > daLienKetTthd[h.Id])
                .OrderByDescending(h => !thoiGianPhieuThuImportCuoi.HasValue || h.ThoiGian <= thoiGianPhieuThuImportCuoi.Value)
                .ThenByDescending(h => h.ThoiGian)
                .ThenByDescending(h => h.Id)
                .ToList();

            foreach (var hd in hoaDonImport)
            {
                if (conLaiCanBoc <= 0m)
                    break;

                var coTheBoc = Math.Max(0m, daTraTaiQuay[hd.Id] - daLienKetTthd[hd.Id]);
                if (coTheBoc <= 0m)
                    continue;

                var boc = Math.Min(conLaiCanBoc, coTheBoc);
                daTraTaiQuay[hd.Id] -= boc;
                conLaiCanBoc -= boc;
            }
        }

        // 3. Hóa đơn bán hàng
        foreach (var hd in danhSachHoaDon)
        {
            ketQua.Add(new GiaoDichCongNo
            {
                Id = hd.Id,
                MaChungTu = hd.MaHoaDon.Trim(),
                Loai = LoaiGiaoDichCongNo.BanHang,
                ThoiGian = hd.ThoiGian,
                TongTienHoaDon = Math.Max(0m, hd.KhachCanTra),
                SoTienThanhToan = Math.Max(0m, daTraTaiQuay[hd.Id]),
                NguonGiaoDich = hd.DoanhSoDaGhiNhan ? "HOA_DON" : "IMPORT"
            });
        }

        // 4. Phiếu trả hàng (nếu có)
        foreach (var pt in phieuTraHangs ?? Enumerable.Empty<PhieuTraHangNguon>())
        {
            if (string.IsNullOrWhiteSpace(pt.MaPhieuTra) || pt.TongTienTra <= 0m)
                continue;

            var ma = pt.MaPhieuTra.Trim();
            if (!maPhieuDaGhiNhan.Add(ma))
                continue;

            ketQua.Add(new GiaoDichCongNo
            {
                Id = pt.Id,
                MaChungTu = ma,
                Loai = LoaiGiaoDichCongNo.TraHang,
                ThoiGian = pt.ThoiGian,
                SoTienThanhToan = 0m,
                SoTienDieuChinh = -pt.TongTienTra,
                NguonGiaoDich = "TRA_HANG",
                GhiChu = pt.GhiChu?.Trim() ?? string.Empty
            });
        }

        // 5. Điều chỉnh công nợ (nếu có)
        foreach (var dc in dieuChinhs ?? Enumerable.Empty<DieuChinhCongNoNguon>())
        {
            if (string.IsNullOrWhiteSpace(dc.MaChungTu) || dc.SoTienDieuChinh == 0m)
                continue;

            var ma = dc.MaChungTu.Trim();
            if (!maPhieuDaGhiNhan.Add(ma))
                continue;

            ketQua.Add(new GiaoDichCongNo
            {
                Id = dc.Id,
                MaChungTu = ma,
                Loai = LoaiGiaoDichCongNo.DieuChinh,
                ThoiGian = dc.ThoiGian,
                SoTienThanhToan = 0m,
                SoTienDieuChinh = dc.SoTienDieuChinh,
                NguonGiaoDich = "DIEU_CHINH",
                GhiChu = dc.GhiChu?.Trim() ?? string.Empty
            });
        }

        return ketQua;
    }

    private static ThanhToanPhanBoNguon? TimPhanBoCuaPhieuThuHoaDon(
        IReadOnlyList<ThanhToanPhanBoNguon> danhSachPhanBo,
        HashSet<ulong> phanBoDaDung,
        ulong hoaDonId,
        string maPhieu,
        decimal soTien,
        DateTime thoiGianPhieu)
    {
        // Ưu tiên 1: khớp chính xác bằng mã giao dịch trên bảng thanh_toan.
        var khopMa = danhSachPhanBo.FirstOrDefault(pb =>
            !phanBoDaDung.Contains(pb.Id)
            && pb.HoaDonId == hoaDonId
            && (!string.IsNullOrWhiteSpace(pb.MaGiaoDich)
                && string.Equals(pb.MaGiaoDich.Trim(), maPhieu, StringComparison.OrdinalIgnoreCase)));
        if (khopMa is not null)
            return khopMa;

        // Ưu tiên 2: khớp ghi chú tham chiếu mã phiếu thu.
        var khopGhiChu = danhSachPhanBo.FirstOrDefault(pb =>
            !phanBoDaDung.Contains(pb.Id)
            && pb.HoaDonId == hoaDonId
            && !string.IsNullOrWhiteSpace(pb.GhiChu)
            && pb.GhiChu.Contains(maPhieu, StringComparison.OrdinalIgnoreCase));
        if (khopGhiChu is not null)
            return khopGhiChu;

        // Ưu tiên 3 (dữ liệu cũ của ThuNoHoaDonAsync chưa lưu ma_giao_dich):
        // khớp cùng hóa đơn, chưa có mã giao dịch, đúng số tiền và cùng ngày/gần thời điểm.
        return danhSachPhanBo
            .Where(pb =>
                !phanBoDaDung.Contains(pb.Id)
                && pb.HoaDonId == hoaDonId
                && string.IsNullOrWhiteSpace(pb.MaGiaoDich)
                && pb.SoTien == soTien
                && Math.Abs((pb.ThoiGian - thoiGianPhieu).TotalMinutes) <= 5d)
            .OrderBy(pb => Math.Abs((pb.ThoiGian - thoiGianPhieu).TotalSeconds))
            .FirstOrDefault();
    }

    private static bool LaPhieuThu(string? loaiPhieu, string maPhieu)
    {
        if (!string.IsNullOrWhiteSpace(loaiPhieu))
            return string.Equals(loaiPhieu.Trim(), "THU", StringComparison.OrdinalIgnoreCase);

        var ma = maPhieu.Trim().ToUpperInvariant();
        return ma.StartsWith("PT", StringComparison.Ordinal)
               || ma.StartsWith("TT", StringComparison.Ordinal);
    }

    private static string TaoGhiChuPhieuQuy(PhieuQuyKhachHangNguon pc)
    {
        if (!string.IsNullOrWhiteSpace(pc.GhiChu))
            return pc.GhiChu.Trim();
        if (!string.IsNullOrWhiteSpace(pc.NoiDung))
            return pc.NoiDung.Trim();
        return string.Empty;
    }
}
