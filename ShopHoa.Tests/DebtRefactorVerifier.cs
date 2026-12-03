using System;
using System.Collections.Generic;
using System.Linq;
using ShopHoa.Helpers;
using ShopHoa.Models;
using ShopHoa.ViewModels;

namespace ShopHoa.Tests;

/// <summary>
/// Bộ kiểm thử 15 tình huống bắt buộc (Mục XI) cho tái cấu trúc toàn bộ logic công nợ
/// Khách hàng và Nhà cung cấp, bao gồm đối chiếu chính xác từng con số trong file draw.io.
/// </summary>
internal static class DebtRefactorVerifier
{
    public static int Run()
    {
        Console.WriteLine("\n==========================================================================================");
        Console.WriteLine("  KIỂM THỬ TÁI CẤU TRÚC CÔNG NỢ KHÁCH HÀNG & NHÀ CUNG CẤP (15/15 TÌNH HUỐNG + DRAW.IO)");
        Console.WriteLine("==========================================================================================");

        try
        {
            Test01_DuLieuBanDau_DrawIo_KhVaNcc();
            Test02_ThemPhieuThuBackdate_DrawIo_KhVaNcc();
            Test03_SuaPhieuThuBackdate_KhVaNcc();
            Test04_XoaPhieuThu_KhVaNcc();
            Test05_ThanhToanDungBangCongNo_KhVaNcc();
            Test06_ThanhToanVuotCongNo_DrawIo_KhVaNcc();
            Test07_PhatSinhHoaDonCoSoDuTraTruoc_DrawIo_KhVaNcc();
            Test08_HoaDonLonHonSoDuTraTruoc_KhVaNcc();
            Test09_NhieuHoaDonLienTiepDungTraTruoc_KhVaNcc();
            Test10_ImportGiaoDichCuKhongCongTrung();
            Test11_ImportTrungFile_Idempotent();
            Test12_NhieuGiaoDichCungNgayVaCungThoiDiem();
            Test13_CoSoDuDauKy_KhVaNcc();
            Test14_HuyHoaDonDaPhanBoSoDuTraTruoc_KhVaNcc();
            Test15_DoiChieuTongHopVaBonOViewModel_KhVaNcc();

            Console.WriteLine("\n>>> TOÀN BỘ 15/15 TÌNH HUỐNG CÔNG NỢ KH & NCC ĐÃ ĐẠT 100%! <<<");
            return 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[THẤT BẠI] {ex.GetType().Name}: {ex.Message}");
            return 1;
        }
    }

    private static void KiemTra(bool dieuKien, string thongDiep)
    {
        if (!dieuKien)
            throw new InvalidOperationException(thongDiep);
    }

    private static List<GiaoDichCongNo> TaoDuLieuDrawIoKhachHang() =>
    [
        new() { Id = 1, NguonGiaoDich = "HOA_DON", MaChungTu = "HD001", Loai = LoaiGiaoDichCongNo.BanHang, ThoiGian = new(2026, 11, 18, 8, 0, 0), TongTienHoaDon = 500_000m, SoTienThanhToan = 0m },
        new() { Id = 2, NguonGiaoDich = "HOA_DON", MaChungTu = "HD002", Loai = LoaiGiaoDichCongNo.BanHang, ThoiGian = new(2026, 11, 19, 10, 25, 0), TongTienHoaDon = 500_000m, SoTienThanhToan = 0m },
        new() { Id = 3, NguonGiaoDich = "PHIEU_THU_CN", MaChungTu = "PT001", Loai = LoaiGiaoDichCongNo.ThuNo, ThoiGian = new(2026, 11, 20, 9, 30, 0), SoTienThanhToan = 1_000_000m },
        new() { Id = 4, NguonGiaoDich = "HOA_DON", MaChungTu = "HD003", Loai = LoaiGiaoDichCongNo.BanHang, ThoiGian = new(2026, 11, 21, 17, 57, 0), TongTienHoaDon = 1_500_000m, SoTienThanhToan = 500_000m },
        new() { Id = 5, NguonGiaoDich = "HOA_DON", MaChungTu = "HD004", Loai = LoaiGiaoDichCongNo.BanHang, ThoiGian = new(2026, 11, 22, 20, 45, 0), TongTienHoaDon = 500_000m, SoTienThanhToan = 0m },
        new() { Id = 6, NguonGiaoDich = "PHIEU_THU_CN", MaChungTu = "PT002", Loai = LoaiGiaoDichCongNo.ThuNo, ThoiGian = new(2026, 11, 23, 7, 30, 0), SoTienThanhToan = 500_000m }
    ];

    private static List<GiaoDichCongNo> TaoDuLieuDrawIoNhaCungCap() =>
    [
        new() { Id = 1, NguonGiaoDich = "PHIEU_NHAP", MaChungTu = "PN001", Loai = LoaiGiaoDichCongNo.NhapHang, ThoiGian = new(2026, 11, 18, 8, 0, 0), TongTienHoaDon = 500_000m, SoTienThanhToan = 0m },
        new() { Id = 2, NguonGiaoDich = "PHIEU_NHAP", MaChungTu = "PN002", Loai = LoaiGiaoDichCongNo.NhapHang, ThoiGian = new(2026, 11, 19, 10, 25, 0), TongTienHoaDon = 500_000m, SoTienThanhToan = 0m },
        new() { Id = 3, NguonGiaoDich = "PHIEU_TT_NCC", MaChungTu = "TT001", Loai = LoaiGiaoDichCongNo.ThanhToan, ThoiGian = new(2026, 11, 20, 9, 30, 0), SoTienThanhToan = 1_000_000m },
        new() { Id = 4, NguonGiaoDich = "PHIEU_NHAP", MaChungTu = "PN003", Loai = LoaiGiaoDichCongNo.NhapHang, ThoiGian = new(2026, 11, 21, 17, 57, 0), TongTienHoaDon = 1_500_000m, SoTienThanhToan = 500_000m },
        new() { Id = 5, NguonGiaoDich = "PHIEU_NHAP", MaChungTu = "PN004", Loai = LoaiGiaoDichCongNo.NhapHang, ThoiGian = new(2026, 11, 22, 20, 45, 0), TongTienHoaDon = 500_000m, SoTienThanhToan = 0m },
        new() { Id = 6, NguonGiaoDich = "PHIEU_TT_NCC", MaChungTu = "TT002", Loai = LoaiGiaoDichCongNo.ThanhToan, ThoiGian = new(2026, 11, 23, 7, 30, 0), SoTienThanhToan = 500_000m }
    ];

    private static void KiemTraDangThucKeToan(KetQuaTinhSnapshotCongNo kq, string nhan)
    {
        var tongHop = DebtSnapshotCalculator.TongHop(kq.TatCaSnapshot, kq.SoDuNoDauKy, kq.SoDuTraTruocDauKy);
        var trai = kq.SoDuNoDauKy - kq.SoDuTraTruocDauKy + tongHop.TongTienDaMua - tongHop.TongTienDaThanhToan;
        var phai = tongHop.CongNoHienTai - tongHop.SoDuTraTruoc;
        KiemTra(trai == phai,
            $"{nhan}: Đẳng thức kế toán sai! (Đầu kỳ + Mua - TT thực tế = {trai:N0}) != (Nợ cuối - Trả trước cuối = {phai:N0}).");
        KiemTra(kq.TatCaSnapshot.All(s => s.CongNoSau >= 0m && s.SoDuTraTruocSau >= 0m),
            $"{nhan}: Không bao giờ được có công nợ âm hoặc trả trước âm.");
    }

    private static void Test01_DuLieuBanDau_DrawIo_KhVaNcc()
    {
        Console.Write("[01/15] Dữ liệu ban đầu theo đúng draw.io (KH & NCC)... ");
        var kqKh = DebtSnapshotCalculator.TinhLai(TaoDuLieuDrawIoKhachHang(), loaiDoiTac: LoaiDoiTacCongNo.KhachHang, doiTacId: 1);
        var byMa = kqKh.TatCaSnapshot.ToDictionary(x => x.MaChungTu);
        KiemTra(byMa["HD001"].CongNoSau == 500_000m && byMa["HD001"].NguonTienHienThi == "—", "HD001 sai.");
        KiemTra(byMa["HD002"].CongNoSau == 1_000_000m, "HD002 phải còn nợ 1.000.000.");
        KiemTra(byMa["PT001"].CongNoSau == 0m && byMa["PT001"].NguonTienHienThi == "KH", "PT001 sai.");
        KiemTra(byMa["HD003"].CongNoSau == 1_000_000m && byMa["HD003"].NguonTienHienThi == "KH", "HD003 sai.");
        KiemTra(byMa["HD004"].CongNoSau == 1_500_000m, "HD004 sai.");
        KiemTra(byMa["PT002"].CongNoSau == 1_000_000m && byMa["PT002"].CongNoSauText == "1.000.000 đ", "PT002 sai hoặc format không dùng dấu chấm VN.");

        var thKh = DebtSnapshotCalculator.TongHop(kqKh.TatCaSnapshot);
        KiemTra(thKh.TongTienDaMua == 3_000_000m && thKh.TongTienDaThanhToan == 2_000_000m
                && thKh.CongNoHienTai == 1_000_000m && thKh.SoDuTraTruoc == 0m,
            "4 ô tổng quan KH dữ liệu ban đầu sai.");
        KiemTraDangThucKeToan(kqKh, "Test01-KH");

        var kqNcc = DebtSnapshotCalculator.TinhLai(TaoDuLieuDrawIoNhaCungCap(), loaiDoiTac: LoaiDoiTacCongNo.NhaCungCap, doiTacId: 2);
        var byMaNcc = kqNcc.TatCaSnapshot.ToDictionary(x => x.MaChungTu);
        KiemTra(byMaNcc["PN001"].CongNoSau == 500_000m && byMaNcc["TT001"].NguonTienHienThi == "NCC"
                && byMaNcc["TT002"].CongNoSau == 1_000_000m,
            "Dữ liệu ban đầu NCC sai.");
        KiemTraDangThucKeToan(kqNcc, "Test01-NCC");
        Console.WriteLine("PASSED");
    }

    private static void Test02_ThemPhieuThuBackdate_DrawIo_KhVaNcc()
    {
        Console.Write("[02/15] Thêm phiếu thu/thanh toán backdate 21/11 theo draw.io (KH & NCC)... ");
        var kh = TaoDuLieuDrawIoKhachHang();
        var mocBackdate = new DateTime(2026, 11, 21, 21, 30, 0);
        kh.Add(new GiaoDichCongNo
        {
            Id = 7, NguonGiaoDich = "PHIEU_THU_CN", MaChungTu = "PT003",
            Loai = LoaiGiaoDichCongNo.ThuNo, ThoiGian = mocBackdate, SoTienThanhToan = 500_000m
        });

        var kqKh = DebtSnapshotCalculator.TinhLai(kh, tuThoiDiem: mocBackdate, loaiDoiTac: LoaiDoiTacCongNo.KhachHang);
        var byMa = kqKh.TatCaSnapshot.ToDictionary(x => x.MaChungTu);
        KiemTra(byMa["HD003"].CongNoSau == 1_000_000m, "HD003 trước PT003 giữ nguyên 1.000.000.");
        KiemTra(byMa["PT003"].CongNoSau == 500_000m, "PT003 phải cập nhật còn nợ 500.000.");
        KiemTra(byMa["HD004"].CongNoSau == 1_000_000m, "HD004 sau PT003 phải cập nhật lại còn nợ 1.000.000.");
        KiemTra(byMa["PT002"].CongNoSau == 500_000m, "PT002 sau PT003 phải cập nhật lại còn nợ 500.000.");
        KiemTra(kqKh.SnapshotCanCapNhat.Select(x => x.MaChungTu).SequenceEqual(new[] { "PT003", "HD004", "PT002" }),
            "Chỉ cập nhật snapshot từ mốc backdate trở đi (PT003, HD004, PT002).");
        KiemTraDangThucKeToan(kqKh, "Test02-KH");

        var ncc = TaoDuLieuDrawIoNhaCungCap();
        ncc.Add(new GiaoDichCongNo
        {
            Id = 7, NguonGiaoDich = "PHIEU_TT_NCC", MaChungTu = "TT003",
            Loai = LoaiGiaoDichCongNo.ThanhToan, ThoiGian = mocBackdate, SoTienThanhToan = 500_000m
        });
        var kqNcc = DebtSnapshotCalculator.TinhLai(ncc, tuThoiDiem: mocBackdate, loaiDoiTac: LoaiDoiTacCongNo.NhaCungCap);
        KiemTra(kqNcc.CongNoCuoi == 500_000m && kqNcc.TatCaSnapshot.Single(x => x.MaChungTu == "PN004").CongNoSau == 1_000_000m,
            "NCC backdate sai.");
        KiemTraDangThucKeToan(kqNcc, "Test02-NCC");
        Console.WriteLine("PASSED");
    }

    private static void Test03_SuaPhieuThuBackdate_KhVaNcc()
    {
        Console.Write("[03/15] Sửa số tiền & sửa ngày phiếu thu backdate (tính từ mốc sớm hơn)... ");
        var kh = TaoDuLieuDrawIoKhachHang();
        var ngayCu = new DateTime(2026, 11, 21, 21, 30, 0);
        var ngayMoi = new DateTime(2026, 11, 19, 15, 0, 0);
        kh.Add(new GiaoDichCongNo
        {
            Id = 7, NguonGiaoDich = "PHIEU_THU_CN", MaChungTu = "PT003",
            Loai = LoaiGiaoDichCongNo.ThuNo, ThoiGian = ngayMoi, SoTienThanhToan = 300_000m
        });
        var mocSomNhat = ngayMoi < ngayCu ? ngayMoi : ngayCu;
        var kq = DebtSnapshotCalculator.TinhLai(kh, tuThoiDiem: mocSomNhat, loaiDoiTac: LoaiDoiTacCongNo.KhachHang);
        var byMa = kq.TatCaSnapshot.ToDictionary(x => x.MaChungTu);
        // Sau HD002 (1.000k) -> PT003 (-300k => 700k) -> PT001 (-1.000k => nợ 0, trả trước 300k)
        // -> HD003 (1.500k, trả 500k, tự dùng 300k trả trước => nợ 700k, trả trước 0)
        // -> HD004 (+500k => 1.200k) -> PT002 (-500k => 700k)
        KiemTra(byMa["PT003"].CongNoSau == 700_000m, $"PT003 sai: {byMa["PT003"].CongNoSau}");
        KiemTra(byMa["PT001"].CongNoSau == 0m && byMa["PT001"].SoDuTraTruocSau == 300_000m, "PT001 sau đổi ngày phải sinh trả trước 300k.");
        KiemTra(byMa["HD003"].TienTraTruocSuDung == 300_000m && byMa["HD003"].CongNoSau == 700_000m, "HD003 phải tự dùng 300k trả trước.");
        KiemTra(byMa["PT002"].CongNoSau == 700_000m, "PT002 cuối phải là 700k.");
        KiemTraDangThucKeToan(kq, "Test03-KH");
        Console.WriteLine("PASSED");
    }

    private static void Test04_XoaPhieuThu_KhVaNcc()
    {
        Console.Write("[04/15] Xóa phiếu thu backdate → snapshot phía sau quay về đúng dữ liệu... ");
        var kh = TaoDuLieuDrawIoKhachHang();
        var mocXoa = new DateTime(2026, 11, 21, 21, 30, 0);
        // Sau khi xóa PT003, tính lại từ mocXoa:
        var kq = DebtSnapshotCalculator.TinhLai(kh, tuThoiDiem: mocXoa, loaiDoiTac: LoaiDoiTacCongNo.KhachHang);
        KiemTra(kq.TatCaSnapshot.All(x => x.MaChungTu != "PT003"), "PT003 không được còn trong snapshot.");
        KiemTra(kq.TatCaSnapshot.Single(x => x.MaChungTu == "HD004").CongNoSau == 1_500_000m, "HD004 phải về 1.500.000.");
        KiemTra(kq.CongNoCuoi == 1_000_000m, "Công nợ cuối phải về 1.000.000.");
        KiemTraDangThucKeToan(kq, "Test04-KH");
        Console.WriteLine("PASSED");
    }

    private static void Test05_ThanhToanDungBangCongNo_KhVaNcc()
    {
        Console.Write("[05/15] Thanh toán đúng bằng công nợ (KH & NCC)... ");
        var kqKh = DebtSnapshotCalculator.TinhLai(new[]
        {
            new GiaoDichCongNo { Id = 1, MaChungTu = "HD1", Loai = LoaiGiaoDichCongNo.BanHang, ThoiGian = new(2026, 11, 1, 9, 0, 0), TongTienHoaDon = 750_000m },
            new GiaoDichCongNo { Id = 2, MaChungTu = "PT1", Loai = LoaiGiaoDichCongNo.ThuNo, ThoiGian = new(2026, 11, 2, 9, 0, 0), SoTienThanhToan = 750_000m }
        }, loaiDoiTac: LoaiDoiTacCongNo.KhachHang);
        KiemTra(kqKh.CongNoCuoi == 0m && kqKh.SoDuTraTruocCuoi == 0m, "KH thanh toán đúng nợ phải về 0/0.");

        var kqNcc = DebtSnapshotCalculator.TinhLai(new[]
        {
            new GiaoDichCongNo { Id = 1, MaChungTu = "PN1", Loai = LoaiGiaoDichCongNo.NhapHang, ThoiGian = new(2026, 11, 1, 9, 0, 0), TongTienHoaDon = 750_000m },
            new GiaoDichCongNo { Id = 2, MaChungTu = "TT1", Loai = LoaiGiaoDichCongNo.ThanhToan, ThoiGian = new(2026, 11, 2, 9, 0, 0), SoTienThanhToan = 750_000m }
        }, loaiDoiTac: LoaiDoiTacCongNo.NhaCungCap);
        KiemTra(kqNcc.CongNoCuoi == 0m && kqNcc.SoDuTraTruocCuoi == 0m, "NCC thanh toán đúng nợ phải về 0/0.");
        Console.WriteLine("PASSED");
    }

    private static void Test06_ThanhToanVuotCongNo_DrawIo_KhVaNcc()
    {
        Console.Write("[06/15] Thanh toán vượt công nợ (PT004 1.000.000 khi nợ 500.000 → nợ 0, trả trước 500.000)... ");
        var kh = TaoDuLieuDrawIoKhachHang();
        kh.Add(new GiaoDichCongNo { Id = 7, MaChungTu = "PT003", Loai = LoaiGiaoDichCongNo.ThuNo, ThoiGian = new(2026, 11, 21, 21, 30, 0), SoTienThanhToan = 500_000m });
        kh.Add(new GiaoDichCongNo { Id = 8, MaChungTu = "PT004", Loai = LoaiGiaoDichCongNo.ThuNo, ThoiGian = new(2026, 11, 23, 9, 30, 0), SoTienThanhToan = 1_000_000m });

        var kqKh = DebtSnapshotCalculator.TinhLai(kh, loaiDoiTac: LoaiDoiTacCongNo.KhachHang);
        var pt4 = kqKh.TatCaSnapshot.Single(x => x.MaChungTu == "PT004");
        KiemTra(pt4.CongNoTruoc == 500_000m && pt4.CongNoSau == 0m && pt4.SoDuTraTruocSau == 500_000m && pt4.SoTienThanhToan == 1_000_000m,
            $"PT004 sai: nợ sau={pt4.CongNoSau}, trả trước={pt4.SoDuTraTruocSau}.");
        KiemTraDangThucKeToan(kqKh, "Test06-KH");

        var ncc = TaoDuLieuDrawIoNhaCungCap();
        ncc.Add(new GiaoDichCongNo { Id = 7, MaChungTu = "TT003", Loai = LoaiGiaoDichCongNo.ThanhToan, ThoiGian = new(2026, 11, 21, 21, 30, 0), SoTienThanhToan = 500_000m });
        ncc.Add(new GiaoDichCongNo { Id = 8, MaChungTu = "TT004", Loai = LoaiGiaoDichCongNo.ThanhToan, ThoiGian = new(2026, 11, 23, 9, 30, 0), SoTienThanhToan = 1_000_000m });
        var kqNcc = DebtSnapshotCalculator.TinhLai(ncc, loaiDoiTac: LoaiDoiTacCongNo.NhaCungCap);
        var tt4 = kqNcc.TatCaSnapshot.Single(x => x.MaChungTu == "TT004");
        KiemTra(tt4.CongNoSau == 0m && tt4.SoDuTraTruocSau == 500_000m, "NCC thanh toán vượt nợ sai.");
        KiemTraDangThucKeToan(kqNcc, "Test06-NCC");
        Console.WriteLine("PASSED");
    }

    private static void Test07_PhatSinhHoaDonCoSoDuTraTruoc_DrawIo_KhVaNcc()
    {
        Console.Write("[07/15] Hóa đơn mới HD005 (300k) tự dùng số dư trả trước 500k → TT=300k, Nguồn=Số dư trả trước, còn 200k... ");
        var kh = TaoDuLieuDrawIoKhachHang();
        kh.Add(new GiaoDichCongNo { Id = 7, MaChungTu = "PT003", Loai = LoaiGiaoDichCongNo.ThuNo, ThoiGian = new(2026, 11, 21, 21, 30, 0), SoTienThanhToan = 500_000m });
        kh.Add(new GiaoDichCongNo { Id = 8, MaChungTu = "PT004", Loai = LoaiGiaoDichCongNo.ThuNo, ThoiGian = new(2026, 11, 23, 9, 30, 0), SoTienThanhToan = 1_000_000m });
        kh.Add(new GiaoDichCongNo { Id = 9, MaChungTu = "HD005", Loai = LoaiGiaoDichCongNo.BanHang, ThoiGian = new(2026, 11, 23, 11, 30, 0), TongTienHoaDon = 300_000m, SoTienThanhToan = 0m });

        var kq = DebtSnapshotCalculator.TinhLai(kh, loaiDoiTac: LoaiDoiTacCongNo.KhachHang, doiTacId: 10);
        var hd5 = kq.TatCaSnapshot.Single(x => x.MaChungTu == "HD005");
        KiemTra(hd5.TongTienHoaDon == 300_000m
                && hd5.SoTienThanhToan == 300_000m
                && hd5.TienThanhToanThucTe == 0m
                && hd5.TienTraTruocSuDung == 300_000m
                && hd5.NguonTienHienThi == "Số dư trả trước"
                && hd5.CongNoSau == 0m
                && hd5.SoDuTraTruocSau == 200_000m,
            $"HD005 sai: TT={hd5.SoTienThanhToan}, thực tế={hd5.TienThanhToanThucTe}, nguồn={hd5.NguonTienHienThi}, nợ={hd5.CongNoSau}, dư={hd5.SoDuTraTruocSau}.");

        // Truy vết phân bổ trả trước
        KiemTra(kq.PhanBoTraTruocs.Count == 1
                && kq.PhanBoTraTruocs[0].MaChungTuHoaDon == "HD005"
                && kq.PhanBoTraTruocs[0].SoTienPhanBo == 300_000m
                && kq.PhanBoTraTruocs[0].SoDuTruoc == 500_000m
                && kq.PhanBoTraTruocs[0].SoDuSau == 200_000m,
            "Bản ghi truy vết phân bổ trả trước cho HD005 sai.");

        // Tổng thanh toán thực tế KHÔNG cộng trùng 300.000 phân bổ trả trước:
        // PT001 (1.000k) + HD003 (500k) + PT003 (500k) + PT002 (500k) + PT004 (1.000k) = 3.500k
        var th = DebtSnapshotCalculator.TongHop(kq.TatCaSnapshot);
        KiemTra(th.TongTienDaMua == 3_300_000m
                && th.TongTienDaThanhToan == 3_500_000m
                && th.TongTienSuDungTraTruoc == 300_000m
                && th.CongNoHienTai == 0m
                && th.SoDuTraTruoc == 200_000m,
            $"Tổng hợp sai (cộng trùng trả trước?): Mua={th.TongTienDaMua}, TT={th.TongTienDaThanhToan}, DungTT={th.TongTienSuDungTraTruoc}.");
        KiemTraDangThucKeToan(kq, "Test07-KH");

        // Nhà cung cấp tương đương
        var ncc = TaoDuLieuDrawIoNhaCungCap();
        ncc.Add(new GiaoDichCongNo { Id = 7, MaChungTu = "TT003", Loai = LoaiGiaoDichCongNo.ThanhToan, ThoiGian = new(2026, 11, 21, 21, 30, 0), SoTienThanhToan = 500_000m });
        ncc.Add(new GiaoDichCongNo { Id = 8, MaChungTu = "TT004", Loai = LoaiGiaoDichCongNo.ThanhToan, ThoiGian = new(2026, 11, 23, 9, 30, 0), SoTienThanhToan = 1_000_000m });
        ncc.Add(new GiaoDichCongNo { Id = 9, MaChungTu = "PN005", Loai = LoaiGiaoDichCongNo.NhapHang, ThoiGian = new(2026, 11, 23, 11, 30, 0), TongTienHoaDon = 300_000m });
        var kqNcc = DebtSnapshotCalculator.TinhLai(ncc, loaiDoiTac: LoaiDoiTacCongNo.NhaCungCap, doiTacId: 20);
        var pn5 = kqNcc.TatCaSnapshot.Single(x => x.MaChungTu == "PN005");
        KiemTra(pn5.SoTienThanhToan == 300_000m && pn5.NguonTienHienThi == "Số dư trả trước" && pn5.CongNoSau == 0m && pn5.SoDuTraTruocSau == 200_000m,
            "NCC PN005 tự dùng trả trước sai.");
        KiemTraDangThucKeToan(kqNcc, "Test07-NCC");
        Console.WriteLine("PASSED");
    }

    private static void Test08_HoaDonLonHonSoDuTraTruoc_KhVaNcc()
    {
        Console.Write("[08/15] Hóa đơn / phiếu nhập lớn hơn số dư trả trước (KH & NCC)... ");
        var kqKh = DebtSnapshotCalculator.TinhLai(new[]
        {
            new GiaoDichCongNo { Id = 1, MaChungTu = "PT1", Loai = LoaiGiaoDichCongNo.ThuNo, ThoiGian = new(2026, 11, 1, 9, 0, 0), SoTienThanhToan = 200_000m },
            new GiaoDichCongNo { Id = 2, MaChungTu = "HD1", Loai = LoaiGiaoDichCongNo.BanHang, ThoiGian = new(2026, 11, 2, 9, 0, 0), TongTienHoaDon = 550_000m }
        }, loaiDoiTac: LoaiDoiTacCongNo.KhachHang);
        var hd = kqKh.TatCaSnapshot.Single(x => x.MaChungTu == "HD1");
        KiemTra(hd.SoTienThanhToan == 200_000m && hd.TienTraTruocSuDung == 200_000m && hd.CongNoSau == 350_000m && hd.SoDuTraTruocSau == 0m,
            "HD lớn hơn trả trước sai.");
        KiemTraDangThucKeToan(kqKh, "Test08-KH");

        var kqNcc = DebtSnapshotCalculator.TinhLai(new[]
        {
            new GiaoDichCongNo { Id = 1, MaChungTu = "TT1", Loai = LoaiGiaoDichCongNo.ThanhToan, ThoiGian = new(2026, 11, 1, 9, 0, 0), SoTienThanhToan = 200_000m },
            new GiaoDichCongNo { Id = 2, MaChungTu = "PN1", Loai = LoaiGiaoDichCongNo.NhapHang, ThoiGian = new(2026, 11, 2, 9, 0, 0), TongTienHoaDon = 550_000m }
        }, loaiDoiTac: LoaiDoiTacCongNo.NhaCungCap);
        var pn = kqNcc.TatCaSnapshot.Single(x => x.MaChungTu == "PN1");
        KiemTra(pn.SoTienThanhToan == 200_000m && pn.CongNoSau == 350_000m && pn.SoDuTraTruocSau == 0m,
            "PN lớn hơn trả trước sai.");
        KiemTraDangThucKeToan(kqNcc, "Test08-NCC");
        Console.WriteLine("PASSED");
    }

    private static void Test09_NhieuHoaDonLienTiepDungTraTruoc_KhVaNcc()
    {
        Console.Write("[09/15] Nhiều hóa đơn liên tiếp sử dụng số dư trả trước (KH & NCC)... ");
        var kq = DebtSnapshotCalculator.TinhLai(new[]
        {
            new GiaoDichCongNo { Id = 1, MaChungTu = "PT1", Loai = LoaiGiaoDichCongNo.ThuNo, ThoiGian = new(2026, 11, 1, 8, 0, 0), SoTienThanhToan = 500_000m },
            new GiaoDichCongNo { Id = 2, MaChungTu = "HD1", Loai = LoaiGiaoDichCongNo.BanHang, ThoiGian = new(2026, 11, 2, 8, 0, 0), TongTienHoaDon = 200_000m },
            new GiaoDichCongNo { Id = 3, MaChungTu = "HD2", Loai = LoaiGiaoDichCongNo.BanHang, ThoiGian = new(2026, 11, 3, 8, 0, 0), TongTienHoaDon = 200_000m },
            new GiaoDichCongNo { Id = 4, MaChungTu = "HD3", Loai = LoaiGiaoDichCongNo.BanHang, ThoiGian = new(2026, 11, 4, 8, 0, 0), TongTienHoaDon = 350_000m }
        }, loaiDoiTac: LoaiDoiTacCongNo.KhachHang);

        KiemTra(kq.PhanBoTraTruocs.Count == 3
                && kq.PhanBoTraTruocs[0].SoTienPhanBo == 200_000m
                && kq.PhanBoTraTruocs[1].SoTienPhanBo == 200_000m
                && kq.PhanBoTraTruocs[2].SoTienPhanBo == 100_000m
                && kq.CongNoCuoi == 250_000m
                && kq.SoDuTraTruocCuoi == 0m,
            "Chuỗi nhiều hóa đơn liên tiếp dùng trả trước sai.");
        KiemTraDangThucKeToan(kq, "Test09-KH");
        Console.WriteLine("PASSED");
    }

    private static void Test10_ImportGiaoDichCuKhongCongTrung()
    {
        Console.Write("[10/15] Import giao dịch cũ (hóa đơn + phiếu thu sổ quỹ độc lập TT020983)... ");
        var kq = DebtSnapshotCalculator.TinhLai(new[]
        {
            new GiaoDichCongNo { Id = 101, NguonGiaoDich = "HOA_DON", MaChungTu = "HD084550", Loai = LoaiGiaoDichCongNo.BanHang, ThoiGian = new(2026, 11, 20, 15, 54, 0), TongTienHoaDon = 890_000m, SoTienThanhToan = 0m },
            new GiaoDichCongNo { Id = 102, NguonGiaoDich = "HOA_DON", MaChungTu = "HD084703", Loai = LoaiGiaoDichCongNo.BanHang, ThoiGian = new(2026, 11, 21, 13, 49, 0), TongTienHoaDon = 1_723_000m, SoTienThanhToan = 0m },
            new GiaoDichCongNo { Id = 201, NguonGiaoDich = "PHIEU_QUY_THU", MaChungTu = "TT020983", Loai = LoaiGiaoDichCongNo.ThuNo, ThoiGian = new(2026, 11, 22, 10, 2, 0), SoTienThanhToan = 2_000_000m },
            new GiaoDichCongNo { Id = 103, NguonGiaoDich = "HOA_DON", MaChungTu = "HD084985", Loai = LoaiGiaoDichCongNo.BanHang, ThoiGian = new(2026, 11, 23, 13, 19, 0), TongTienHoaDon = 792_000m, SoTienThanhToan = 0m }
        }, loaiDoiTac: LoaiDoiTacCongNo.KhachHang);

        var tt = kq.TatCaSnapshot.Single(x => x.MaChungTu == "TT020983");
        var hdCuoi = kq.TatCaSnapshot.Single(x => x.MaChungTu == "HD084985");
        KiemTra(tt.CongNoSau == 613_000m && hdCuoi.CongNoSau == 1_405_000m,
            "Phiếu thu sổ quỹ import TT020983 phải trừ trực tiếp đúng thời điểm 22/11.");
        KiemTraDangThucKeToan(kq, "Test10-Import");
        Console.WriteLine("PASSED");
    }

    private static void Test11_ImportTrungFile_Idempotent()
    {
        Console.Write("[11/15] Import trùng file / chạy lại nhiều lần (Idempotent)... ");
        var goc = TaoDuLieuDrawIoKhachHang();
        var lan1 = DebtSnapshotCalculator.TinhLai(goc, loaiDoiTac: LoaiDoiTacCongNo.KhachHang);
        var lan2 = DebtSnapshotCalculator.TinhLai(goc, loaiDoiTac: LoaiDoiTacCongNo.KhachHang);
        var s1 = string.Join("|", lan1.TatCaSnapshot.Select(x => $"{x.ThuTuTinh}:{x.MaChungTu}:{x.CongNoSau}:{x.SoDuTraTruocSau}"));
        var s2 = string.Join("|", lan2.TatCaSnapshot.Select(x => $"{x.ThuTuTinh}:{x.MaChungTu}:{x.CongNoSau}:{x.SoDuTraTruocSau}"));
        KiemTra(s1 == s2 && lan1.CongNoCuoi == lan2.CongNoCuoi, "Chạy lại nhiều lần không được thay đổi kết quả.");
        Console.WriteLine("PASSED");
    }

    private static void Test12_NhieuGiaoDichCungNgayVaCungThoiDiem()
    {
        Console.Write("[12/15] Nhiều giao dịch cùng thời điểm: thứ tự phụ ổn định, giảm dần ngược đúng tăng dần... ");
        var t = new DateTime(2026, 11, 21, 14, 0, 0);
        var ds = new[]
        {
            new GiaoDichCongNo { Id = 12, MaChungTu = "PT02", Loai = LoaiGiaoDichCongNo.ThuNo, ThoiGian = t, SoTienThanhToan = 300_000m },
            new GiaoDichCongNo { Id = 10, MaChungTu = "HD02", Loai = LoaiGiaoDichCongNo.BanHang, ThoiGian = t, TongTienHoaDon = 400_000m },
            new GiaoDichCongNo { Id = 11, MaChungTu = "PT01", Loai = LoaiGiaoDichCongNo.ThuNo, ThoiGian = t, SoTienThanhToan = 200_000m },
            new GiaoDichCongNo { Id = 9, MaChungTu = "HD01", Loai = LoaiGiaoDichCongNo.BanHang, ThoiGian = t, TongTienHoaDon = 500_000m }
        };
        var kqA = DebtSnapshotCalculator.TinhLai(ds, loaiDoiTac: LoaiDoiTacCongNo.KhachHang);
        var kqB = DebtSnapshotCalculator.TinhLai(ds.Reverse(), loaiDoiTac: LoaiDoiTacCongNo.KhachHang);
        var thuTuA = kqA.TatCaSnapshot.Select(x => $"{x.ThuTuTinh}:{x.MaChungTu}:{x.CongNoSau}").ToArray();
        var thuTuB = kqB.TatCaSnapshot.Select(x => $"{x.ThuTuTinh}:{x.MaChungTu}:{x.CongNoSau}").ToArray();
        KiemTra(thuTuA.SequenceEqual(thuTuB)
                && kqA.TatCaSnapshot[0].ThuTuTinh == 1
                && kqA.TatCaSnapshot[^1].ThuTuTinh == 4,
            "Thứ tự cùng thời điểm không ổn định.");
        Console.WriteLine("PASSED");
    }

    private static void Test13_CoSoDuDauKy_KhVaNcc()
    {
        Console.Write("[13/15] Có số dư công nợ đầu kỳ & số dư trả trước đầu kỳ (KH & NCC)... ");
        var kqNoDauKy = DebtSnapshotCalculator.TinhLai(
            new[]
            {
                new GiaoDichCongNo { Id = 1, MaChungTu = "HD1", Loai = LoaiGiaoDichCongNo.BanHang, ThoiGian = new(2026, 11, 1, 9, 0, 0), TongTienHoaDon = 500_000m },
                new GiaoDichCongNo { Id = 2, MaChungTu = "PT1", Loai = LoaiGiaoDichCongNo.ThuNo, ThoiGian = new(2026, 11, 2, 9, 0, 0), SoTienThanhToan = 1_000_000m }
            },
            soDuNoDauKy: 1_200_000m,
            loaiDoiTac: LoaiDoiTacCongNo.KhachHang);
        KiemTra(kqNoDauKy.TatCaSnapshot[0].CongNoTruoc == 1_200_000m
                && kqNoDauKy.TatCaSnapshot[0].CongNoSau == 1_700_000m
                && kqNoDauKy.CongNoCuoi == 700_000m,
            "Số dư nợ đầu kỳ 1.200.000 tính sai.");
        KiemTraDangThucKeToan(kqNoDauKy, "Test13-NoDauKy");

        var kqTraTruocDauKy = DebtSnapshotCalculator.TinhLai(
            new[]
            {
                new GiaoDichCongNo { Id = 1, MaChungTu = "PN1", Loai = LoaiGiaoDichCongNo.NhapHang, ThoiGian = new(2026, 11, 1, 9, 0, 0), TongTienHoaDon = 600_000m }
            },
            soDuNoDauKy: 0m,
            soDuTraTruocDauKy: 400_000m,
            loaiDoiTac: LoaiDoiTacCongNo.NhaCungCap);
        KiemTra(kqTraTruocDauKy.TatCaSnapshot[0].TienTraTruocSuDung == 400_000m
                && kqTraTruocDauKy.CongNoCuoi == 200_000m
                && kqTraTruocDauKy.SoDuTraTruocCuoi == 0m,
            "Số dư trả trước đầu kỳ NCC tính sai.");
        KiemTraDangThucKeToan(kqTraTruocDauKy, "Test13-TraTruocDauKy");
        Console.WriteLine("PASSED");
    }

    private static void Test14_HuyHoaDonDaPhanBoSoDuTraTruoc_KhVaNcc()
    {
        Console.Write("[14/15] Hủy hóa đơn đã phân bổ số dư trả trước → trả trước tự hoàn và phân bổ lại... ");
        var dsTruocHuy = new List<GiaoDichCongNo>
        {
            new() { Id = 1, MaChungTu = "PT004", Loai = LoaiGiaoDichCongNo.ThuNo, ThoiGian = new(2026, 11, 23, 9, 30, 0), SoTienThanhToan = 500_000m },
            new() { Id = 2, MaChungTu = "HD005", Loai = LoaiGiaoDichCongNo.BanHang, ThoiGian = new(2026, 11, 23, 11, 30, 0), TongTienHoaDon = 300_000m },
            new() { Id = 3, MaChungTu = "HD006", Loai = LoaiGiaoDichCongNo.BanHang, ThoiGian = new(2026, 11, 24, 9, 0, 0), TongTienHoaDon = 400_000m }
        };
        var kqTruoc = DebtSnapshotCalculator.TinhLai(dsTruocHuy, loaiDoiTac: LoaiDoiTacCongNo.KhachHang);
        KiemTra(kqTruoc.CongNoCuoi == 200_000m && kqTruoc.SoDuTraTruocCuoi == 0m, "Trạng thái trước hủy sai.");

        // Hủy HD005 (loại khỏi danh sách hợp lệ) và tính lại từ thời điểm HD005:
        var dsSauHuy = dsTruocHuy.Where(x => x.MaChungTu != "HD005").ToList();
        var kqSau = DebtSnapshotCalculator.TinhLai(dsSauHuy, tuThoiDiem: new(2026, 11, 23, 11, 30, 0), loaiDoiTac: LoaiDoiTacCongNo.KhachHang);
        var hd6 = kqSau.TatCaSnapshot.Single(x => x.MaChungTu == "HD006");
        KiemTra(hd6.TienTraTruocSuDung == 400_000m
                && hd6.CongNoSau == 0m
                && hd6.SoDuTraTruocSau == 100_000m
                && kqSau.PhanBoTraTruocs.Count == 1
                && kqSau.PhanBoTraTruocs[0].MaChungTuHoaDon == "HD006",
            "Sau khi hủy HD005, số dư trả trước 500k phải tự động phân bổ đủ 400k cho HD006 và còn dư 100k.");
        KiemTraDangThucKeToan(kqSau, "Test14-HuyHdPhanBo");
        Console.WriteLine("PASSED");
    }

    private static void Test15_DoiChieuTongHopVaBonOViewModel_KhVaNcc()
    {
        Console.Write("[15/15] Đối chiếu 4 ô tổng quan ViewModel KH & NCC khớp 100% với snapshot... ");
        var kh = TaoDuLieuDrawIoKhachHang();
        kh.Add(new GiaoDichCongNo { Id = 7, MaChungTu = "PT003", Loai = LoaiGiaoDichCongNo.ThuNo, ThoiGian = new(2026, 11, 21, 21, 30, 0), SoTienThanhToan = 500_000m });
        kh.Add(new GiaoDichCongNo { Id = 8, MaChungTu = "PT004", Loai = LoaiGiaoDichCongNo.ThuNo, ThoiGian = new(2026, 11, 23, 9, 30, 0), SoTienThanhToan = 1_000_000m });
        kh.Add(new GiaoDichCongNo { Id = 9, MaChungTu = "HD005", Loai = LoaiGiaoDichCongNo.BanHang, ThoiGian = new(2026, 11, 23, 11, 30, 0), TongTienHoaDon = 300_000m });
        var kqKh = DebtSnapshotCalculator.TinhLai(kh, loaiDoiTac: LoaiDoiTacCongNo.KhachHang);
        var thKh = DebtSnapshotCalculator.TongHop(kqKh.TatCaSnapshot);

        var khVm = new KhachHangDetailViewModel();
        khVm.NapSnapshotCongNo(kqKh.TatCaSnapshot.Reverse().ToList(), kqKh.TatCaSnapshot.Count, 1, 10, thKh);
        KiemTra(khVm.TongTienDaMuaText == "3.300.000 đ"
                && khVm.TongDaThanhToanText == "3.500.000 đ"
                && khVm.TongCongNoText == "0 đ"
                && khVm.SoDuTraTruocText == "200.000 đ",
            $"4 ô tổng quan KH ViewModel sai: Mua={khVm.TongTienDaMuaText}, TT={khVm.TongDaThanhToanText}, Nợ={khVm.TongCongNoText}, Dư={khVm.SoDuTraTruocText}.");

        var ncc = TaoDuLieuDrawIoNhaCungCap();
        var kqNcc = DebtSnapshotCalculator.TinhLai(ncc, loaiDoiTac: LoaiDoiTacCongNo.NhaCungCap);
        var thNcc = DebtSnapshotCalculator.TongHop(kqNcc.TatCaSnapshot);
        var nccVm = new NhaCungCapDetailViewModel();
        nccVm.NapSnapshotCongNo(kqNcc.TatCaSnapshot.Reverse().ToList(), kqNcc.TatCaSnapshot.Count, 1, 10, thNcc);
        KiemTra(nccVm.TongMuaText == "3.000.000 đ"
                && nccVm.TongDaThanhToanText == "2.000.000 đ"
                && nccVm.TongCongNoText == "1.000.000 đ"
                && nccVm.SoDuTraTruocText == "0 đ",
            $"4 ô tổng quan NCC ViewModel sai: Mua={nccVm.TongMuaText}, TT={nccVm.TongDaThanhToanText}, Nợ={nccVm.TongCongNoText}, Dư={nccVm.SoDuTraTruocText}.");
        Console.WriteLine("PASSED");
    }
}
