using System;
using System.Collections.Generic;
using System.Linq;
using ShopHoa.Models;

namespace ShopHoa.Helpers;

public static class DebtSnapshotCalculator
{
    public static KetQuaTinhSnapshotCongNo TinhLai(
        IEnumerable<GiaoDichCongNo> giaoDichs,
        DateTime? tuThoiDiem = null)
    {
        var danhSach = (giaoDichs ?? Enumerable.Empty<GiaoDichCongNo>())
            .OrderBy(x => x.ThoiGian)
            .ThenBy(x => XepLoai(x.Loai))
            .ThenBy(x => x.MaChungTu, StringComparer.Ordinal)
            .ThenBy(x => x.Id)
            .ToList();

        decimal congNo = 0m;
        decimal traTruoc = 0m;
        var tatCa = new List<SnapshotCongNo>(danhSach.Count);
        var canCapNhat = new List<SnapshotCongNo>();

        foreach (var giaoDich in danhSach)
        {
            var congNoTruoc = congNo;
            var traTruocTruoc = traTruoc;
            var tienThanhToan = Math.Max(0m, giaoDich.SoTienThanhToan);
            decimal tienTraTruocSuDung = 0m;
            string nguonTien;

            if (giaoDich.SoDuTraTruocTaiThoiDiem.HasValue)
            {
                var soDuTraTruocSau = Math.Max(0m, giaoDich.SoDuTraTruocTaiThoiDiem.Value);
                if (giaoDich.LaHoaDon)
                {
                    var tongTien = Math.Max(0m, giaoDich.TongTienHoaDon);
                    tienTraTruocSuDung = Math.Max(0m, Math.Min(
                        tongTien - tienThanhToan,
                        traTruocTruoc - soDuTraTruocSau));
                    congNo = congNoTruoc + tongTien - tienThanhToan - tienTraTruocSuDung;

                    // Số tiền thanh toán lưu trên hóa đơn đã bao gồm tiền trả trước,
                    // nên nguồn tiền được xác định bằng mức giảm thực tế của số dư.
                    nguonTien = traTruocTruoc > soDuTraTruocSau
                        ? "SO_DU_TRA_TRUOC"
                        : tienThanhToan > 0m ? NguonTienTheoLoai(giaoDich.Loai) : string.Empty;
                }
                else if (giaoDich.Loai is LoaiGiaoDichCongNo.DieuChinh or LoaiGiaoDichCongNo.HoanTien)
                {
                    congNo = congNoTruoc + giaoDich.SoTienDieuChinh;
                    nguonTien = string.Empty;
                }
                else if (giaoDich.Loai == LoaiGiaoDichCongNo.TraHang)
                {
                    var bienDong = giaoDich.SoTienDieuChinh != 0m ? giaoDich.SoTienDieuChinh : -tienThanhToan;
                    congNo = congNoTruoc + bienDong;
                    nguonTien = string.Empty;
                }
                else
                {
                    congNo = congNoTruoc - tienThanhToan;
                    nguonTien = tienThanhToan > 0m ? NguonTienTheoLoai(giaoDich.Loai) : string.Empty;
                }

                if (congNo < 0m)
                    congNo = 0m;

                traTruoc = soDuTraTruocSau;
            }
            else
            {
                if (giaoDich.LaHoaDon)
                {
                    var tongTien = Math.Max(0m, giaoDich.TongTienHoaDon);
                    if (traTruoc > 0m && tongTien > tienThanhToan)
                        tienTraTruocSuDung = Math.Min(traTruoc, tongTien - tienThanhToan);

                    traTruoc -= tienTraTruocSuDung;
                    congNo = congNoTruoc + tongTien - tienThanhToan - tienTraTruocSuDung;

                    nguonTien = tienTraTruocSuDung > 0m
                        ? "SO_DU_TRA_TRUOC"
                        : tienThanhToan > 0m ? NguonTienTheoLoai(giaoDich.Loai) : string.Empty;
                }
                else if (giaoDich.Loai is LoaiGiaoDichCongNo.DieuChinh or LoaiGiaoDichCongNo.HoanTien)
                {
                    congNo = congNoTruoc + giaoDich.SoTienDieuChinh;
                    nguonTien = string.Empty;
                }
                else if (giaoDich.Loai == LoaiGiaoDichCongNo.TraHang)
                {
                    var bienDong = giaoDich.SoTienDieuChinh != 0m ? giaoDich.SoTienDieuChinh : -tienThanhToan;
                    congNo = congNoTruoc + bienDong;
                    nguonTien = string.Empty;
                }
                else
                {
                    congNo = congNoTruoc - tienThanhToan;
                    nguonTien = tienThanhToan > 0m ? NguonTienTheoLoai(giaoDich.Loai) : string.Empty;
                }

                if (congNo < 0m)
                {
                    if (giaoDich.Loai is not (LoaiGiaoDichCongNo.DieuChinh or LoaiGiaoDichCongNo.HoanTien))
                        traTruoc += -congNo;
                    congNo = 0m;
                }
            }

            var nguonGiaoDich = string.IsNullOrWhiteSpace(giaoDich.NguonGiaoDich)
                ? NguonGiaoDichMacDinh(giaoDich.Loai)
                : giaoDich.NguonGiaoDich.Trim().ToUpperInvariant();

            var snapshot = new SnapshotCongNo
            {
                MaChungTu = giaoDich.MaChungTu,
                Loai = giaoDich.Loai,
                ThoiGian = giaoDich.ThoiGian,
                TongTienHoaDon = giaoDich.LaHoaDon ? Math.Max(0m, giaoDich.TongTienHoaDon) : 0m,
                SoTienThanhToan = tienThanhToan,
                NguonTienThanhToan = nguonTien,
                NguonGiaoDich = nguonGiaoDich,
                CongNoTruoc = congNoTruoc,
                CongNoSau = congNo,
                SoDuTraTruocSau = traTruoc,
                GhiChu = giaoDich.GhiChu ?? string.Empty
            };

            tatCa.Add(snapshot);
            if (!tuThoiDiem.HasValue || giaoDich.ThoiGian >= tuThoiDiem.Value)
                canCapNhat.Add(snapshot);
        }

        return new KetQuaTinhSnapshotCongNo
        {
            TatCaSnapshot = tatCa,
            SnapshotCanCapNhat = canCapNhat,
            CongNoCuoi = congNo,
            SoDuTraTruocCuoi = traTruoc
        };
    }

    /// <summary>
    /// Tính số dư trả trước ngay sau mỗi giao dịch theo trình tự thời gian thực tế.
    /// Không dùng so_du_sau đã lưu vì cột này phản ánh thứ tự thao tác ghi nhận,
    /// có thể khác thứ tự ngày giờ phát sinh của chứng từ (ví dụ phiếu thu ghi sau nhưng ghi ngày cũ).
    /// </summary>
    public static IReadOnlyDictionary<string, decimal> TinhSoDuTraTruocTheoLichSu(
        IEnumerable<SuKienTraTruoc> suKiens,
        IEnumerable<GiaoDichCongNo> giaoDichs)
    {
        var danhSachSuKien = (suKiens ?? Enumerable.Empty<SuKienTraTruoc>())
            .OrderBy(x => x.ThoiGian)
            .ThenBy(x => x.Id)
            .ToList();

        // Lũy kế chiều phát sinh thực tế theo thời gian: nộp tiền cộng, cấn trừ/hoàn trả trừ.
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

            // Ưu tiên biến động của chính chứng từ nếu trùng thời điểm.
            // Các biến động cùng thời điểm còn lại xếp theo id để kết quả ổn định.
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

    public static TongHopSnapshotCongNo TongHop(IEnumerable<SnapshotCongNo> snapshots)
    {
        var danhSach = (snapshots ?? Enumerable.Empty<SnapshotCongNo>())
            .OrderBy(x => x.ThoiGian)
            .ThenBy(x => XepLoai(x.Loai))
            .ThenBy(x => x.MaChungTu, StringComparer.Ordinal)
            .ToList();
        var cuoi = danhSach.LastOrDefault();

        return new TongHopSnapshotCongNo
        {
            TongSoGiaoDich = danhSach.Count,
            TongTienDaMua = danhSach.Where(x => x.LaHoaDon).Sum(x => x.TongTienHoaDon),
            TongTienDaThanhToan = danhSach.Sum(x => x.SoTienThanhToan),
            TongPhatSinhTang = danhSach.Where(x => x.PhatSinhCongNo > 0m).Sum(x => x.PhatSinhCongNo),
            TongPhatSinhGiam = danhSach.Where(x => x.PhatSinhCongNo < 0m).Sum(x => -x.PhatSinhCongNo),
            CongNoHienTai = cuoi?.CongNoSau ?? 0m,
            SoDuTraTruoc = cuoi?.SoDuTraTruocSau ?? 0m
        };
    }

    private static int XepLoai(LoaiGiaoDichCongNo loai) => loai switch
    {
        LoaiGiaoDichCongNo.BanHang => 0,
        LoaiGiaoDichCongNo.NhapHang => 0,
        LoaiGiaoDichCongNo.ThuNo => 1,
        LoaiGiaoDichCongNo.ThanhToan => 1,
        LoaiGiaoDichCongNo.TraHang => 2,
        LoaiGiaoDichCongNo.HoanTien => 3,
        LoaiGiaoDichCongNo.DieuChinh => 4,
        _ => 5
    };

    private static string NguonGiaoDichMacDinh(LoaiGiaoDichCongNo loai) => loai switch
    {
        LoaiGiaoDichCongNo.BanHang => "HOA_DON",
        LoaiGiaoDichCongNo.NhapHang => "PHIEU_NHAP",
        LoaiGiaoDichCongNo.ThuNo => "SO_QUY",
        LoaiGiaoDichCongNo.ThanhToan => "SO_QUY",
        LoaiGiaoDichCongNo.TraHang => "TRA_HANG",
        LoaiGiaoDichCongNo.HoanTien => "HOAN_TIEN",
        LoaiGiaoDichCongNo.DieuChinh => "DIEU_CHINH",
        _ => string.Empty
    };

    private static string NguonTienTheoLoai(LoaiGiaoDichCongNo loai) => loai switch
    {
        LoaiGiaoDichCongNo.BanHang or LoaiGiaoDichCongNo.ThuNo => "KHACH_HANG",
        LoaiGiaoDichCongNo.NhapHang or LoaiGiaoDichCongNo.ThanhToan => "NHA_CUNG_CAP",
        _ => string.Empty
    };
}
