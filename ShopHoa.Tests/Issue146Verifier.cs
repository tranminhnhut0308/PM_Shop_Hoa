using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClosedXML.Excel;
using ShopHoa.Helpers;
using ShopHoa.Models;
using ShopHoa.Services;
using ShopHoa.ViewModels;

namespace ShopHoa.Tests;

/// <summary>Kiểm thử xuất báo cáo riêng cho từng khách hàng / nhà cung cấp (Issue #146).</summary>
internal static class Issue146Verifier
{
    public static int Run()
    {
        Console.WriteLine("\n==========================================================================================");
        Console.WriteLine("  KIỂM THỬ ISSUE #146: XUẤT BÁO CÁO THEO TỪNG KHÁCH HÀNG / NHÀ CUNG CẤP");
        Console.WriteLine("==========================================================================================");

        try
        {
            KiemTraPreset();
            KiemTraMappingYeCau();
            KiemTraXuatHoaDon();
            KiemTraXuatPhieuNhap();
            KiemTraXuatCongNo();
            KiemTraDuLieuRong();
            Console.WriteLine("\n>>> KIỂM THỬ ISSUE #146 ĐÃ ĐẠT 100% THÀNH CÔNG! <<<");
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

    private static void KiemTraPreset()
    {
        Console.Write("[146-1/6] Ten preset khoảng thời gian... ");
        var vm = new XuatBaoCaoDoiTuongViewModel();
        var today = DateTime.Today;

        vm.ChonHomNay();
        KiemTra(vm.TuNgay?.DateTime.Date == today && vm.DenNgay?.DateTime.Date == today, "Hôm nay sai.");

        vm.ChonTuanNay();
        var dauTuan = today.AddDays(-(int)today.DayOfWeek + (int)DayOfWeek.Monday);
        KiemTra(vm.TuNgay?.DateTime.Date == dauTuan && vm.DenNgay?.DateTime.Date == today, "Tuần này sai.");

        vm.Chon7NgayQua();
        KiemTra(vm.TuNgay?.DateTime.Date == today.AddDays(-6), "7 ngày qua sai.");

        vm.Chon30NgayQua();
        KiemTra(vm.TuNgay?.DateTime.Date == today.AddDays(-29), "30 ngày qua sai.");

        vm.ChonThangNay();
        KiemTra(vm.TuNgay?.DateTime.Date == new DateTime(today.Year, today.Month, 1), "Tháng này sai.");

        vm.ChonThangTruoc();
        var cuoiThangTruoc = new DateTime(today.Year, today.Month, 1).AddDays(-1);
        KiemTra(vm.TuNgay?.DateTime.Date == new DateTime(cuoiThangTruoc.Year, cuoiThangTruoc.Month, 1)
                && vm.DenNgay?.DateTime.Date == cuoiThangTruoc, "Tháng trước sai.");

        vm.ChonQuyNay();
        KiemTra(vm.TuNgay?.DateTime.Date == new DateTime(today.Year, ((today.Month - 1) / 3) * 3 + 1, 1),
            "Quý này sai.");

        vm.ChonNamNay();
        KiemTra(vm.TuNgay?.DateTime.Date == new DateTime(today.Year, 1, 1), "Năm nay sai.");

        vm.ChonToanThoiGian();
        KiemTra(vm.TuNgay?.DateTime.Date == new DateTime(2000, 1, 1), "Toàn thời gian sai.");

        vm.ChonTuChon();
        KiemTra(vm.IsTuChon, "Lựa chọn khác phải bật chế độ tự chọn.");

        YeuCauXuatDoiTuong? ketQua = null;
        vm.CloseAction = r => ketQua = r;
        vm.TuNgay = new DateTimeOffset(today);
        vm.DenNgay = new DateTimeOffset(today.AddDays(-3));
        vm.BaoGomGhiChu = false;
        vm.XacNhan();
        KiemTra(ketQua is not null && ketQua.TuNgay == today.AddDays(-3) && ketQua.DenNgay == today,
            "Xác nhận phải hoán đổi ngày nếu chọn ngược.");
        KiemTra(!ketQua!.BaoGomGhiChu, "Checkbox ghi chú phải được giữ lại.");
        Console.WriteLine("PASSED");
    }

    private static void KiemTraMappingYeCau()
    {
        Console.Write("[146-2/6] Buộc lọc theo Id đối tượng khi sinh yêu cầu DB... ");
        var yeuCau = new YeuCauXuatDoiTuong
        {
            Loai = LoaiXuatDoiTuong.HoaDon,
            LoaiBaoCao = LoaiBaoCaoXuat.ChiTiet,
            TuNgay = new DateTime(2026, 11, 1),
            DenNgay = new DateTime(2026, 11, 30),
            BaoGomGhiChu = true,
            MoTaKhoangThoiGian = "Tháng 11"
        };
        var db = BaoCaoDoiTuongExportHelper.TaoYeuCauXuatExcel(yeuCau);
        KiemTra(db.PhamViLoc == PhamViLocXuat.TheoBoLocHienTai,
            "Phải dùng TheoBoLocHienTai để DatabaseService áp điều kiện Id.");
        KiemTra(db.LoaiBaoCao == LoaiBaoCaoXuat.ChiTiet && db.TuNgay == yeuCau.TuNgay && db.DenNgay == yeuCau.DenNgay,
            "Loại báo cáo / khoảng thời gian bị sai khi ánh xạ.");

        var tenFile = BaoCaoDoiTuongExportHelper.TaoTenFile("HoaDon_ChiTiet", 42, new DateTime(2026, 11, 30, 9, 5, 3));
        KiemTra(tenFile == "HoaDon_ChiTiet_ID42_20261130_090503.xlsx", $"Tên file sai: {tenFile}");
        Console.WriteLine("PASSED");
    }

    private static void KiemTraXuatHoaDon()
    {
        Console.Write("[146-3/6] Xuất hóa đơn đơn giản + chi tiết (nhiều hóa đơn, nhiều sản phẩm)... ");
        var tongQuan = new List<HoaDonTongQuanXuatDong>
        {
            new() { Id = 11, MaHoaDon = "HD001", NgayLapHoaDon = new DateTime(2026, 11, 3, 9, 30, 0),
                MaKhachHang = "KH0001", TenKhachHang = "Khách A", NguoiTao = "Nhân viên 1",
                TongThanhToan = 250000m, TrangThaiHoaDon = "Hoàn thành", TrangThaiThanhToan = "Đã thanh toán" },
            new() { Id = 12, MaHoaDon = "HD002", NgayLapHoaDon = new DateTime(2026, 11, 5, 15, 0, 0),
                MaKhachHang = "KH0001", TenKhachHang = "Khách A", NguoiTao = "Nhân viên 1",
                TongThanhToan = 120000m, TrangThaiHoaDon = "Hoàn thành", TrangThaiThanhToan = "Chưa thanh toán" }
        };
        var chiTiet = new List<HoaDonChiTietXuatDong>
        {
            new() { HoaDonId = 11, MaHoaDon = "HD001", NgayLapHoaDon = tongQuan[0].NgayLapHoaDon, TenKhachHang = "Khách A",
                MaHang = "SP01", TenHang = "Hoa hồng", DonViTinh = "bó", SoLuong = 2m, DonGiaBan = 100000m, ThanhTien = 200000m, GhiChu = "Giao nhanh" },
            new() { HoaDonId = 11, MaHoaDon = "HD001", NgayLapHoaDon = tongQuan[0].NgayLapHoaDon, TenKhachHang = "Khách A",
                MaHang = "SP02", TenHang = "Hoa ly", DonViTinh = "bó", SoLuong = 1m, DonGiaBan = 50000m, ThanhTien = 50000m },
            new() { HoaDonId = 12, MaHoaDon = "HD002", NgayLapHoaDon = tongQuan[1].NgayLapHoaDon, TenKhachHang = "Khách A",
                MaHang = "SP03", TenHang = "Hoa cúc", DonViTinh = "bó", SoLuong = 3m, DonGiaBan = 40000m, ThanhTien = 120000m }
        };
        var yeuCau = YeuCau(1, LoaiBaoCaoXuat.DayDu, true);
        var doiTuong = new ThongTinDoiTuongXuat { Id = 1, Ma = "KH0001", Ten = "Khách A", LaKhachHang = true };

        using var wb = BaoCaoDoiTuongExcel.TaoHoaDonExcel(tongQuan, chiTiet, yeuCau, doiTuong, "VỰA HOA", "Thu ngân", "CN 1");
        KiemTra(wb.Worksheets.Count == 2, "Đầy đủ phải có 2 sheet.");
        var donGian = wb.Worksheet("Hóa đơn");
        KiemTra(donGian is not null, "Thiếu sheet danh sách hóa đơn.");
        var headerRow = TimDongTieuDe(donGian!, "Mã hóa đơn");
        KiemTra(headerRow > 0, "Thiếu tiêu đề cột theo yêu cầu.");
        KiemTra(donGian!.Cell(headerRow, 1).GetString() == "Mã hóa đơn"
                && donGian.Cell(headerRow, 2).GetString() == "Thời gian"
                && donGian.Cell(headerRow, 3).GetString() == "Chi nhánh"
                && donGian.Cell(headerRow, 4).GetString() == "Khách hàng"
                && donGian.Cell(headerRow, 5).GetString() == "Người lập"
                && donGian.Cell(headerRow, 6).GetString() == "Tổng cộng"
                && donGian.Cell(headerRow, 7).GetString() == "Trạng thái", "Tên cột file đơn giản sai.");
        KiemTra(CoTatCaGiaTri(donGian, "HD001", "HD002", "Khách A"), "File đơn giản thiếu hóa đơn của đối tượng.");
        KiemTra(!CoTatCaGiaTri(donGian, "Khách B"), "Không được xuất dữ liệu khách hàng khác.");
        KiemTra(donGian.Cell(headerRow + 3, 6).GetDouble() == 370000d, "Tổng cộng sai.");
        KiemTra(donGian.Cell(headerRow + 1, 2).Style.NumberFormat.Format.Contains("dd/MM/yyyy"), "Ngày giờ phải có định dạng dd/MM/yyyy.");

        var chiTietSheet = wb.Worksheet("Chi tiết hóa đơn");
        KiemTra(chiTietSheet is not null, "Thiếu sheet chi tiết.");
        var dongCT = TimDongTieuDe(chiTietSheet!, "Thời gian");
        KiemTra(chiTietSheet!.Cell(dongCT, 3).GetString() == "Loại"
                && chiTietSheet.Cell(dongCT, 10).GetString() == "VAT"
                && chiTietSheet.Cell(dongCT, 11).GetString() == "Giá bán/trả"
                && chiTietSheet.Cell(dongCT, 13).GetString() == "Ghi chú", "Cột chi tiết sai mẫu.");
        KiemTra(CoTatCaGiaTri(chiTietSheet, "SP01", "SP02", "SP03", "Hoa hồng", "Giao nhanh"),
            "Phải xuất đủ 3 sản phẩm của 2 hóa đơn.");
        KiemTra(!CoTatCaGiaTri(chiTietSheet, "Khách B"), "Chi tiết không được lấy hóa đơn khách khác.");

        KiemTraFileMoLaiDuoc(wb, "hd_146");

        using var wbDonGian = BaoCaoDoiTuongExcel.TaoHoaDonExcel(
            tongQuan, chiTiet, YeuCau(1, LoaiBaoCaoXuat.TongQuan, false), doiTuong);
        KiemTra(wbDonGian.Worksheets.Count == 1 && wbDonGian.Worksheet("Hóa đơn") is not null,
            "TongQuan chỉ được có 1 sheet.");

        using var wbChiTiet = BaoCaoDoiTuongExcel.TaoHoaDonExcel(
            tongQuan, chiTiet, YeuCau(1, LoaiBaoCaoXuat.ChiTiet, false), doiTuong);
        KiemTra(wbChiTiet.Worksheets.Count == 1 && wbChiTiet.Worksheet("Chi tiết hóa đơn") is not null,
            "ChiTiet chỉ được có 1 sheet.");
        var dongKhongGhiChu = TimDongTieuDe(wbChiTiet.Worksheet("Chi tiết hóa đơn")!, "Thời gian");
        KiemTra(wbChiTiet.Worksheet("Chi tiết hóa đơn")!.Cell(dongKhongGhiChu, 13).GetString() == "",
            "Khi tắt ghi chú thì không được ghi cột ghi chú.");
        Console.WriteLine("PASSED");
    }

    private static void KiemTraXuatPhieuNhap()
    {
        Console.Write("[146-4/6] Xuất phiếu nhập đơn giản + chi tiết hàng nhập... ");
        var tongQuan = new List<PhieuNhapTongQuanXuatDong>
        {
            new() { Id = 21, MaPhieuNhap = "PN001", NgayNhapHang = new DateTime(2026, 11, 4, 8, 0, 0),
                MaNhaCungCap = "NCC01", TenNhaCungCap = "NCC A", NguoiTao = "Thủ kho", TongThanhToan = 900000m,
                TrangThaiPhieuNhap = "Hoàn thành" }
        };
        var chiTiet = new List<PhieuNhapChiTietXuatDong>
        {
            new() { PhieuNhapId = 21, MaPhieuNhap = "PN001", NgayNhapHang = tongQuan[0].NgayNhapHang,
                MaHang = "SP10", TenHang = "Phân bón A", DonViTinhNhap = "bao", SoLuongNhap = 10m,
                DonGiaNhap = 80000m, ThanhTien = 800000m },
            new() { PhieuNhapId = 21, MaPhieuNhap = "PN001", NgayNhapHang = tongQuan[0].NgayNhapHang,
                MaHang = "SP11", TenHang = "Phân bón B", DonViTinhNhap = "bao", SoLuongNhap = 2m,
                DonGiaNhap = 50000m, ThanhTien = 100000m }
        };
        var yeuCau = YeuCau(2, LoaiBaoCaoXuat.DayDu, true);
        var doiTuong = new ThongTinDoiTuongXuat { Id = 2, Ma = "NCC01", Ten = "NCC A", LaKhachHang = false };

        using var wb = BaoCaoDoiTuongExcel.TaoPhieuNhapExcel(tongQuan, chiTiet, yeuCau, doiTuong, "VỰA HOA", "Thủ kho", "CN 1");
        KiemTra(wb.Worksheets.Count == 2, "Phiếu nhập đầy đủ phải có 2 sheet.");
        var donGian = wb.Worksheet("Phiếu nhập")!;
        var dong = TimDongTieuDe(donGian, "Mã phiếu nhập");
        KiemTra(donGian.Cell(dong, 4).GetString() == "Nhà cung cấp" && CoTatCaGiaTri(donGian, "PN001", "NCC A"),
            "File phiếu nhập đơn giản sai.");
        KiemTra(!CoTatCaGiaTri(donGian, "NCC B"), "Không được xuất phiếu của NCC khác.");

        var chiTietSheet = wb.Worksheet("Chi tiết hàng nhập")!;
        KiemTra(CoTatCaGiaTri(chiTietSheet, "SP10", "SP11", "Phân bón A", "Phân bón B"),
            "Phải xuất đủ các dòng sản phẩm của phiếu nhập.");
        KiemTraFileMoLaiDuoc(wb, "pn_146");
        Console.WriteLine("PASSED");
    }

    private static void KiemTraXuatCongNo()
    {
        Console.Write("[146-5/6] Xuất công nợ từ snapshot #142 (thanh toán dư, trả trước, backdate)... ");
        var giaoDich = new List<GiaoDichCongNo>
        {
            new() { Id = 1, MaChungTu = "HD001", Loai = LoaiGiaoDichCongNo.BanHang,
                ThoiGian = new DateTime(2026, 10, 1, 9, 0, 0), TongTienHoaDon = 1000000m },
            new() { Id = 2, MaChungTu = "PT001", Loai = LoaiGiaoDichCongNo.ThuNo,
                ThoiGian = new DateTime(2026, 10, 5, 10, 0, 0), SoTienThanhToan = 1200000m },
            new() { Id = 3, MaChungTu = "HD002", Loai = LoaiGiaoDichCongNo.BanHang,
                ThoiGian = new DateTime(2026, 11, 2, 11, 0, 0), TongTienHoaDon = 300000m }
        };
        var snapshot = DebtSnapshotCalculator.TinhLai(giaoDich).TatCaSnapshot;
        var tongHop = TongHopCongNoKy.TuSnapshot(snapshot);
        KiemTra(tongHop.NoDauKy == 0m && tongHop.NoCuoiKy == 100000m && tongHop.SoDuTraTruoc == 0m,
            $"Snapshot sai: nợ cuối {tongHop.NoCuoiKy}, trả trước {tongHop.SoDuTraTruoc}.");
        KiemTra(tongHop.NoDauKy + tongHop.PhatSinhTang - tongHop.PhatSinhGiam == tongHop.NoCuoiKy,
            "Phát sinh tăng/giảm phải khớp số dư đầu/cuối kỳ.");

        var yeuCau = YeuCau(3, LoaiBaoCaoXuat.DayDu, true);
        var doiTuong = new ThongTinDoiTuongXuat
        {
            Id = 3, Ma = "KH0003", Ten = "Khách C", SoDienThoai = "0909123456",
            DiaChi = "1 Đường A, Cần Thơ", LaKhachHang = true
        };

        using var wb = BaoCaoDoiTuongExcel.TaoCongNoExcel(
            snapshot, yeuCau, doiTuong, "VỰA HOA", "CN 1", "45 Trần Bình Trọng", "0909123456", "Kế toán");
        KiemTra(wb.Worksheets.Count == 2, "Đầy đủ phải có sheet chi tiết và tóm tắt.");

        var chiTiet = wb.Worksheet("Công nợ chi tiết")!;
        var noiDung = NoiDungSheet(chiTiet);
        KiemTra(noiDung.Contains("VỰA HOA") && noiDung.Contains("CN 1")
                && noiDung.Contains("45 Trần Bình Trọng") && noiDung.Contains("0909123456"),
            "Phần đầu file phải có tên/chi nhánh/địa chỉ/SĐT cửa hàng.");
        KiemTra(noiDung.Contains("CÔNG NỢ CHI TIẾT KHÁCH HÀNG") && noiDung.Contains("Khách C")
                && noiDung.Contains("KH0003"), "Tiêu đề và thông tin đối tượng sai.");
        KiemTra(noiDung.Contains("Nợ đầu kỳ") && noiDung.Contains("Phát sinh tăng")
                && noiDung.Contains("Phát sinh giảm") && noiDung.Contains("Nợ cuối kỳ")
                && noiDung.Contains("Số dư trả trước"), "Thiếu phần tổng quan công nợ.");
        var dongBang = TimDongTieuDe(chiTiet, "Diễn giải");
        KiemTra(chiTiet.Cell(dongBang, 9).GetString() == "Giá bán/trả"
                && chiTiet.Cell(dongBang, 10).GetString() == "Thành tiền"
                && chiTiet.Cell(dongBang, 11).GetString() == "Ghi chú", "Cột chi tiết công nợ sai mẫu.");
        KiemTra(CoTatCaGiaTri(chiTiet, "HD001", "PT001", "HD002", "Phiếu Thu", "Bán hàng")
                && !CoTatCaGiaTri(chiTiet, "Khách D"), "Chi tiết công nợ sai đối tượng/giao dịch.");
        KiemTra(noiDung.Contains("Người lập biểu") && noiDung.Contains("Đại diện cửa hàng"),
            "Thiếu phần xác nhận.");

        var tomTat = wb.Worksheet("Công nợ")!;
        var dongTomTat = TimDongTieuDe(tomTat, "Mã phiếu");
        KiemTra(tomTat.Cell(dongTomTat, 4).GetString() == "Giá trị"
                && tomTat.Cell(dongTomTat, 5).GetString() == "Dư nợ khách hàng", "Cột công nợ tóm tắt sai.");
        KiemTra(tomTat.Cell(dongTomTat + 3, 5).GetDouble() == (double)tongHop.NoCuoiKy,
            "Dư nợ trong file tóm tắt phải khớp snapshot cuối kỳ.");
        KiemTraFileMoLaiDuoc(wb, "congno_146");

        var ncc = new ThongTinDoiTuongXuat { Id = 4, Ma = "NCC09", Ten = "NCC B", LaKhachHang = false };
        using var wbNcc = BaoCaoDoiTuongExcel.TaoCongNoExcel(
            snapshot, YeuCau(4, LoaiBaoCaoXuat.DayDu, false), ncc);
        KiemTra(NoiDungSheet(wbNcc.Worksheet("Công nợ chi tiết")!).Contains("CÔNG NỢ CHI TIẾT NHÀ CUNG CẤP"),
            "Tiêu đề công nợ NCC sai.");
        KiemTra(wbNcc.Worksheet("Công nợ")!.Cell(TimDongTieuDe(wbNcc.Worksheet("Công nợ")!, "Mã phiếu"), 5)
            .GetString() == "Dư nợ nhà cung cấp", "Tên cột dư nợ NCC sai.");
        Console.WriteLine("PASSED");
    }

    private static void KiemTraDuLieuRong()
    {
        Console.Write("[146-6/6] Đối tượng không có dữ liệu... ");
        var yeuCau = YeuCau(5, LoaiBaoCaoXuat.DayDu, true);
        var doiTuong = new ThongTinDoiTuongXuat { Id = 5, Ten = "Khách rỗng", Ma = "KH0005", LaKhachHang = true };

        using var wbHd = BaoCaoDoiTuongExcel.TaoHoaDonExcel(
            [], [], yeuCau, doiTuong);
        using var wbCn = BaoCaoDoiTuongExcel.TaoCongNoExcel(
            [], yeuCau, doiTuong);
        KiemTra(wbHd.Worksheets.Count == 2 && wbCn.Worksheets.Count == 2,
            "Dữ liệu rỗng vẫn phải tạo được workbook có cấu trúc đúng.");
        KiemTraFileMoLaiDuoc(wbHd, "rong_hd_146");
        KiemTraFileMoLaiDuoc(wbCn, "rong_cn_146");
        Console.WriteLine("PASSED");
    }

    private static YeuCauXuatDoiTuong YeuCau(uint id, LoaiBaoCaoXuat loai, bool ghiChu) => new()
    {
        Loai = id % 2 == 0 ? LoaiXuatDoiTuong.PhieuNhap : LoaiXuatDoiTuong.HoaDon,
        LoaiBaoCao = loai,
        TuNgay = new DateTime(2026, 10, 1),
        DenNgay = new DateTime(2026, 11, 30),
        BaoGomGhiChu = ghiChu,
        MoTaKhoangThoiGian = "Từ 01/10/2026 đến 30/11/2026"
    };

    private static int TimDongTieuDe(IXLWorksheet sheet, string tenCot)
    {
        for (var dong = 1; dong <= 40; dong++)
        {
            for (var cot = 1; cot <= 14; cot++)
            {
                if (sheet.Cell(dong, cot).GetString() == tenCot)
                    return dong;
            }
        }
        return -1;
    }

    private static bool CoTatCaGiaTri(IXLWorksheet sheet, params string[] giaTri)
    {
        var noiDung = NoiDungSheet(sheet);
        return giaTri.All(noiDung.Contains);
    }

    private static string NoiDungSheet(IXLWorksheet sheet)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var cell in sheet.CellsUsed())
            sb.Append(cell.GetString()).Append('\n');
        return sb.ToString();
    }

    private static void KiemTraFileMoLaiDuoc(XLWorkbook workbook, string ten)
    {
        var duongDan = Path.Combine(Path.GetTempPath(), $"shophoa_146_{ten}_{Guid.NewGuid():N}.xlsx");
        var soSheet = workbook.Worksheets.Count;
        try
        {
            using (workbook)
                workbook.SaveAs(duongDan);

            KiemTra(new FileInfo(duongDan).Length > 0, "File Excel phải được ghi ra đĩa.");
            using var doc = new XLWorkbook(duongDan);
            KiemTra(doc.Worksheets.Count == soSheet,
                "File sau khi mở lại phải giữ nguyên số sheet.");
        }
        finally
        {
            if (File.Exists(duongDan))
                File.Delete(duongDan);
        }
    }
}
