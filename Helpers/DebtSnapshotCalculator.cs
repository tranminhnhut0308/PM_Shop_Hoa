using System;
using System.Collections.Generic;
using System.Linq;
using ShopHoa.Models;

namespace ShopHoa.Helpers;

/// <summary>
/// Bộ tính snapshot công nợ thống nhất theo dòng thời gian cho cả Khách hàng (công nợ phải thu)
/// và Nhà cung cấp (công nợ phải trả).
///
/// Nguyên tắc nghiệp vụ:
/// - Duyệt toàn bộ giao dịch theo thứ tự thời gian tăng dần (ổn định theo thời gian, loại, mã chứng từ, ID).
/// - Hỗ trợ số dư đầu kỳ (công nợ đầu kỳ và số dư trả trước đầu kỳ).
/// - Hóa đơn bán hàng (KH) / Phiếu nhập hàng (NCC) làm tăng công nợ; ưu tiên cấn trừ Số dư trả trước hiện có.
/// - Phiếu thu (KH) / Thanh toán (NCC) làm giảm công nợ; phần vượt công nợ chuyển thành Số dư trả trước (công nợ không bao giờ âm).
/// - Phân biệt rõ Tiền thanh toán thực tế và Tiền sử dụng số dư trả trước để không cộng trùng tổng thanh toán.
/// </summary>
public static class DebtSnapshotCalculator
{
    public static KetQuaTinhSnapshotCongNo TinhLai(
        IEnumerable<GiaoDichCongNo> giaoDichs,
        DateTime? tuThoiDiem = null,
        decimal soDuNoDauKy = 0m,
        decimal soDuTraTruocDauKy = 0m,
        LoaiDoiTacCongNo? loaiDoiTac = null,
        uint doiTacId = 0)
    {
        var danhSach = (giaoDichs ?? Enumerable.Empty<GiaoDichCongNo>())
            .OrderBy(x => x.ThoiGian)
            .ThenBy(x => XepLoai(x.Loai))
            .ThenBy(x => x.MaChungTu, StringComparer.Ordinal)
            .ThenBy(x => x.Id)
            .ThenBy(x => x.NguonGiaoDich, StringComparer.Ordinal)
            .ToList();

        var loaiThucTe = loaiDoiTac ?? SuyRaLoaiDoiTac(danhSach);
        var quyTac = QuyTacDoiTac.TheoLoai(loaiThucTe);

        // Chuẩn hóa số dư đầu kỳ: không cho phép công nợ âm (nếu âm chuyển thành trả trước đầu kỳ).
        decimal congNo = soDuNoDauKy;
        decimal traTruoc = Math.Max(0m, soDuTraTruocDauKy);
        if (loaiThucTe == LoaiDoiTacCongNo.KhachHang)
        {
            // Legacy customer prepaid balance is folded into the single signed balance.
            congNo -= traTruoc;
            traTruoc = 0m;
        }
        else if (congNo < 0m)
        {
            traTruoc += -congNo;
            congNo = 0m;
        }

        var soDuNoDauKyChuan = congNo;
        var soDuTraTruocDauKyChuan = traTruoc;

        var tatCa = new List<SnapshotCongNo>(danhSach.Count);
        var canCapNhat = new List<SnapshotCongNo>();
        var phanBos = new List<PhanBoTraTruocCongNo>();
        decimal tongMua = 0m;
        decimal tongThanhToanThucTe = 0m;
        decimal tongSuDungTraTruoc = 0m;
        int thuTu = 0;

        foreach (var giaoDich in danhSach)
        {
            thuTu++;
            var congNoTruoc = congNo;
            var traTruocTruoc = traTruoc;
            var tienThucTe = Math.Max(0m, giaoDich.SoTienThanhToan);
            decimal tienTraTruocSuDung = 0m;
            decimal soTienThanhToanHienThi;
            string nguonTien;
            var laPhatSinhNo = quyTac.LaChungTuPhatSinhNo(giaoDich.Loai);

            if (loaiThucTe == LoaiDoiTacCongNo.KhachHang)
            {
                if (laPhatSinhNo)
                {
                    var tongTien = Math.Max(0m, giaoDich.TongTienHoaDon);
                    tongMua += tongTien;
                    congNo = congNoTruoc + tongTien - tienThucTe;
                    soTienThanhToanHienThi = tienThucTe;
                    nguonTien = tienThucTe > 0m ? quyTac.MaNguonTienThucTe : string.Empty;
                }
                else
                {
                    congNo = congNoTruoc - tienThucTe;
                    soTienThanhToanHienThi = tienThucTe;
                    nguonTien = tienThucTe > 0m ? quyTac.MaNguonTienThucTe : string.Empty;
                }
                traTruoc = 0m;
            }
            else if (giaoDich.SoDuTraTruocTaiThoiDiem.HasValue)
            {
                // Chế độ giữ biến động số dư trả trước tường minh (khi có sự kiện hoàn trả/điều chỉnh ngoài luồng).
                var soDuTraTruocSau = Math.Max(0m, giaoDich.SoDuTraTruocTaiThoiDiem.Value);
                if (laPhatSinhNo)
                {
                    var tongTien = Math.Max(0m, giaoDich.TongTienHoaDon);
                    tongMua += tongTien;

                    var giamTraTruoc = Math.Max(0m, traTruocTruoc - soDuTraTruocSau);
                    tienTraTruocSuDung = Math.Min(tongTien, giamTraTruoc);

                    // Khi gọi qua chế độ explicit prepaid (PrepaidSnapshotVerifier),
                    // giaoDich.SoTienThanhToan từ bảng gốc có thể đã bao gồm tiền trả trước:
                    // tách rạch ròi phần tiền thực tế và phần trả trước để không trừ 2 lần.
                    var tienMatTachRa = tienThucTe >= tienTraTruocSuDung
                        ? tienThucTe - tienTraTruocSuDung
                        : tienThucTe;
                    var thanhToanTong = Math.Min(tongTien, tienMatTachRa + tienTraTruocSuDung);
                    congNo = congNoTruoc + tongTien - thanhToanTong;
                    if (congNo < 0m)
                        congNo = 0m;

                    tienThucTe = tienMatTachRa;
                    soTienThanhToanHienThi = tienThucTe + tienTraTruocSuDung;
                    nguonTien = XacDinhNguonTien(tienThucTe, tienTraTruocSuDung, quyTac.MaNguonTienThucTe);
                }
                else
                {
                    congNo = Math.Max(0m, congNoTruoc - tienThucTe);
                    soTienThanhToanHienThi = tienThucTe;
                    nguonTien = tienThucTe > 0m ? quyTac.MaNguonTienThucTe : string.Empty;
                }

                traTruoc = soDuTraTruocSau;
            }
            else if (laPhatSinhNo)
            {
                // 1. Chứng từ phát sinh công nợ (Hóa đơn bán hàng của KH / Phiếu nhập hàng của NCC)
                var tongTien = Math.Max(0m, giaoDich.TongTienHoaDon);
                tongMua += tongTien;

                // Ưu tiên tự động sử dụng số dư trả trước cho phần cần thanh toán của hóa đơn/phiếu nhập.
                var conCanThanhToan = Math.Max(0m, tongTien - tienThucTe);
                if (traTruoc > 0m && conCanThanhToan > 0m)
                    tienTraTruocSuDung = Math.Min(traTruoc, conCanThanhToan);

                traTruoc = traTruocTruoc - tienTraTruocSuDung;
                congNo = congNoTruoc + tongTien - tienThucTe - tienTraTruocSuDung;

                // Nếu đối tác trả tiền mặt ngay trên hóa đơn vượt cả công nợ + tổng hóa đơn → phần dư sang trả trước.
                if (congNo < 0m)
                {
                    traTruoc += -congNo;
                    congNo = 0m;
                }

                soTienThanhToanHienThi = tienThucTe + tienTraTruocSuDung;
                nguonTien = XacDinhNguonTien(tienThucTe, tienTraTruocSuDung, quyTac.MaNguonTienThucTe);
            }
            else
            {
                // 2. Chứng từ thanh toán công nợ (Phiếu thu của KH / Thanh toán của NCC)
                if (tienThucTe <= congNoTruoc)
                {
                    congNo = congNoTruoc - tienThucTe;
                    traTruoc = traTruocTruoc;
                }
                else
                {
                    var tienDu = tienThucTe - congNoTruoc;
                    congNo = 0m;
                    traTruoc = traTruocTruoc + tienDu;
                }

                soTienThanhToanHienThi = tienThucTe;
                nguonTien = tienThucTe > 0m ? quyTac.MaNguonTienThucTe : string.Empty;
            }

            tongThanhToanThucTe += tienThucTe;
            tongSuDungTraTruoc += tienTraTruocSuDung;

            if (tienTraTruocSuDung > 0m)
            {
                phanBos.Add(new PhanBoTraTruocCongNo
                {
                    LoaiDoiTac = loaiThucTe,
                    DoiTacId = doiTacId,
                    MaChungTuHoaDon = giaoDich.MaChungTu,
                    GiaoDichId = giaoDich.Id,
                    ThoiGian = giaoDich.ThoiGian,
                    SoTienPhanBo = tienTraTruocSuDung,
                    SoDuTruoc = traTruocTruoc,
                    SoDuSau = traTruoc
                });
            }

            var snapshot = new SnapshotCongNo
            {
                ThuTuTinh = thuTu,
                GiaoDichId = giaoDich.Id,
                NguonGiaoDich = giaoDich.NguonGiaoDich,
                MaChungTu = giaoDich.MaChungTu,
                Loai = giaoDich.Loai,
                ThoiGian = giaoDich.ThoiGian,
                TongTienHoaDon = laPhatSinhNo ? Math.Max(0m, giaoDich.TongTienHoaDon) : 0m,
                SoTienThanhToan = soTienThanhToanHienThi,
                TienThanhToanThucTe = tienThucTe,
                TienTraTruocSuDung = tienTraTruocSuDung,
                NguonTienThanhToan = nguonTien,
                CongNoTruoc = giaoDich.CongNoTruocDacBiet ?? congNoTruoc,
                CongNoSau = giaoDich.CongNoSauDacBiet ?? congNo,
                SoDuTraTruocTruoc = traTruocTruoc,
                SoDuTraTruocSau = traTruoc,
                // Giữ cùng quy ước với sổ cái: hóa đơn ghi nợ, thanh toán ghi có.
                // Thanh toán tại quầy của hóa đơn chỉ được ghi ở dòng hóa đơn,
                // không tạo thêm một khoản thanh toán thứ hai.
                GhiNo = laPhatSinhNo ? Math.Max(0m, giaoDich.TongTienHoaDon) : 0m,
                GhiCo = laPhatSinhNo
                    ? Math.Min(Math.Max(0m, giaoDich.TongTienHoaDon), tienThucTe + tienTraTruocSuDung)
                    : Math.Min(Math.Max(0m, giaoDich.SoTienThanhToan), congNoTruoc),
                GhiChu = giaoDich.GhiChu
            };

            if (giaoDich.CongNoSauDacBiet.HasValue)
                congNo = giaoDich.CongNoSauDacBiet.Value;

            tatCa.Add(snapshot);
            if (!tuThoiDiem.HasValue || giaoDich.ThoiGian >= tuThoiDiem.Value)
                canCapNhat.Add(snapshot);
        }

        return new KetQuaTinhSnapshotCongNo
        {
            SoDuNoDauKy = soDuNoDauKyChuan,
            SoDuTraTruocDauKy = soDuTraTruocDauKyChuan,
            TatCaSnapshot = tatCa,
            SnapshotCanCapNhat = canCapNhat,
            PhanBoTraTruocs = phanBos,
            CongNoCuoi = congNo,
            SoDuTraTruocCuoi = traTruoc,
            TongTienDaMua = tongMua,
            TongTienDaThanhToanThucTe = tongThanhToanThucTe,
            TongTienSuDungTraTruoc = tongSuDungTraTruoc
        };
    }

    /// <summary>
    /// Tính số dư trả trước ngay sau mỗi giao dịch theo trình tự thời gian thực tế
    /// từ danh sách sự kiện biến động trả trước (nộp dư, cấn trừ, hoàn trả, điều chỉnh).
    /// </summary>
    public static IReadOnlyDictionary<string, decimal> TinhSoDuTraTruocTheoLichSu(
        IEnumerable<SuKienTraTruoc> suKiens,
        IEnumerable<GiaoDichCongNo> giaoDichs)
    {
        var danhSachSuKien = (suKiens ?? Enumerable.Empty<SuKienTraTruoc>())
            .OrderBy(x => x.ThoiGian)
            .ThenBy(x => x.Id)
            .ToList();

        var soDuSauTheoId = new Dictionary<ulong, decimal>();
        decimal soDuChay = 0m;
        foreach (var suKien in danhSachSuKien)
        {
            soDuChay += suKien.ThayDoi;
            soDuSauTheoId[suKien.Id] = soDuChay;
        }

        var ketQua = new Dictionary<string, decimal>(StringComparer.Ordinal);
        foreach (var giaoDich in giaoDichs ?? Enumerable.Empty<GiaoDichCongNo>())
        {
            if (string.IsNullOrWhiteSpace(giaoDich.MaChungTu))
                continue;

            var suKienCuaGiaoDich = danhSachSuKien.LastOrDefault(
                x => x.ThoiGian == giaoDich.ThoiGian
                     && string.Equals(x.MaChungTu, giaoDich.MaChungTu, StringComparison.Ordinal))
                ?? danhSachSuKien.LastOrDefault(x => x.ThoiGian <= giaoDich.ThoiGian);

            ketQua[giaoDich.MaChungTu] = suKienCuaGiaoDich is null
                ? 0m
                : soDuSauTheoId[suKienCuaGiaoDich.Id];
        }

        return ketQua;
    }

    /// <summary>
    /// Tổng hợp 4 ô thống kê từ danh sách snapshot đã tính.
    /// Lưu ý: TongTienDaThanhToan chỉ cộng tiền thanh toán thực tế (KHÔNG cộng trùng tiền phân bổ trả trước).
    /// </summary>
    public static TongHopSnapshotCongNo TongHop(
        IEnumerable<SnapshotCongNo> snapshots,
        decimal soDuNoDauKy = 0m,
        decimal soDuTraTruocDauKy = 0m)
    {
        var danhSach = (snapshots ?? Enumerable.Empty<SnapshotCongNo>()).ToList();
        var cuoi = danhSach
            .OrderBy(x => x.ThoiGian)
            .ThenBy(x => x.ThuTuTinh)
            .ThenBy(x => XepLoai(x.Loai))
            .ThenBy(x => x.MaChungTu, StringComparer.Ordinal)
            .ThenBy(x => x.GiaoDichId)
            .LastOrDefault();

        // Tương thích ngược với các bản ghi snapshot cũ chưa có cột tien_thanh_toan_thuc_te:
        // nếu cả TienThanhToanThucTe và TienTraTruocSuDung đều = 0 nhưng SoTienThanhToan > 0
        // và không phải thuần SO_DU_TRA_TRUOC thì lấy SoTienThanhToan.
        decimal tongThucTe = 0m;
        decimal tongTraTruoc = 0m;
        foreach (var s in danhSach)
        {
            if (s.TienThanhToanThucTe > 0m || s.TienTraTruocSuDung > 0m)
            {
                tongThucTe += s.TienThanhToanThucTe;
                tongTraTruoc += s.TienTraTruocSuDung;
            }
            else if (s.SoTienThanhToan > 0m)
            {
                if (string.Equals(s.NguonTienThanhToan, "SO_DU_TRA_TRUOC", StringComparison.Ordinal))
                    tongTraTruoc += s.SoTienThanhToan;
                else
                    tongThucTe += s.SoTienThanhToan;
            }
        }

        return new TongHopSnapshotCongNo
        {
            TongSoGiaoDich = danhSach.Count,
            SoDuNoDauKy = soDuNoDauKy,
            SoDuTraTruocDauKy = 0m,
            TongTienDaMua = danhSach.Where(x => x.LaHoaDon).Sum(x => x.TongTienHoaDon),
            TongTienDaThanhToan = tongThucTe,
            TongTienSuDungTraTruoc = tongTraTruoc,
            CongNoHienTai = cuoi?.CongNoSau ?? soDuNoDauKy - Math.Max(0m, soDuTraTruocDauKy),
            SoDuTraTruoc = 0m
        };
    }

    private static LoaiDoiTacCongNo SuyRaLoaiDoiTac(IReadOnlyList<GiaoDichCongNo> danhSach)
    {
        return danhSach.Any(x => x.Loai is LoaiGiaoDichCongNo.NhapHang or LoaiGiaoDichCongNo.ThanhToan)
            ? LoaiDoiTacCongNo.NhaCungCap
            : LoaiDoiTacCongNo.KhachHang;
    }

    private static string XacDinhNguonTien(
        decimal tienThucTe,
        decimal tienTraTruocSuDung,
        string maNguonTienThucTe)
    {
        if (tienTraTruocSuDung > 0m && tienThucTe > 0m)
            return "KET_HOP";
        if (tienTraTruocSuDung > 0m)
            return "SO_DU_TRA_TRUOC";
        if (tienThucTe > 0m)
            return maNguonTienThucTe;
        return string.Empty;
    }

    private static int XepLoai(LoaiGiaoDichCongNo loai) => loai switch
    {
        LoaiGiaoDichCongNo.BanHang => 0,
        LoaiGiaoDichCongNo.NhapHang => 0,
        LoaiGiaoDichCongNo.ThuNo => 1,
        LoaiGiaoDichCongNo.ThanhToan => 1,
        _ => 2
    };

    /// <summary>
    /// Quy tắc nghiệp vụ tách biệt giữa công nợ phải thu (Khách hàng) và công nợ phải trả (Nhà cung cấp).
    /// </summary>
    private sealed class QuyTacDoiTac
    {
        public LoaiDoiTacCongNo LoaiDoiTac { get; }
        public string MaNguonTienThucTe { get; }
        private readonly LoaiGiaoDichCongNo _loaiPhatSinhNo;

        private QuyTacDoiTac(LoaiDoiTacCongNo loaiDoiTac, string maNguonTienThucTe, LoaiGiaoDichCongNo loaiPhatSinhNo)
        {
            LoaiDoiTac = loaiDoiTac;
            MaNguonTienThucTe = maNguonTienThucTe;
            _loaiPhatSinhNo = loaiPhatSinhNo;
        }

        public bool LaChungTuPhatSinhNo(LoaiGiaoDichCongNo loai) => loai == _loaiPhatSinhNo;

        public static QuyTacDoiTac TheoLoai(LoaiDoiTacCongNo loai) => loai switch
        {
            LoaiDoiTacCongNo.KhachHang => new QuyTacDoiTac(
                LoaiDoiTacCongNo.KhachHang, "KHACH_HANG", LoaiGiaoDichCongNo.BanHang),
            LoaiDoiTacCongNo.NhaCungCap => new QuyTacDoiTac(
                LoaiDoiTacCongNo.NhaCungCap, "NHA_CUNG_CAP", LoaiGiaoDichCongNo.NhapHang),
            _ => throw new ArgumentOutOfRangeException(nameof(loai))
        };
    }
}
