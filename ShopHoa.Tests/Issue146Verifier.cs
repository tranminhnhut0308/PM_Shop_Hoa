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

        KiemTra(LunarDateHelper.TryDoiDuongSangAm(new DateTime(2026, 2, 17), out var tet2026)
                && tet2026.Nam == 2026 && tet2026.Thang == 1 && tet2026.Ngay == 1,
            "Chuyển dương sang âm lịch sai (Tết 2026 là 17/02/2026).");
        KiemTra(LunarDateHelper.TryDoiDuongSangAm(new DateTime(2025, 1, 29), out var tet2025)
                && tet2025.Nam == 2025 && tet2025.Thang == 1 && tet2025.Ngay == 1,
            "Tết 2025 phải là 29/01/2025.");
        KiemTra(LunarDateHelper.TryDoiDuongSangAm(new DateTime(2027, 2, 6), out var tet2027)
                && tet2027.Nam == 2027 && tet2027.Thang == 1 && tet2027.Ngay == 1,
            "Tết 2027 phải là 06/02/2027.");
        KiemTra(LunarDateHelper.BatDauNamAmLich(new DateTime(2026, 2, 17)) == new DateTime(2026, 2, 17),
            "Ngày đầu năm âm lịch sai.");

        vm.ChonThangNayAmLich();
        KiemTra(vm.TuNgay?.DateTime.Date <= today && vm.DenNgay?.DateTime.Date == today
                && (today - vm.TuNgay!.Value.DateTime.Date).Days <= 30,
            "Tháng này (âm lịch) sai.");
        var dauThangAmHienTai = vm.TuNgay!.Value.DateTime.Date;
        vm.ChonThangTruocAmLich();
        KiemTra(vm.DenNgay?.DateTime.Date == dauThangAmHienTai.AddDays(-1)
                && (vm.DenNgay!.Value.DateTime.Date - vm.TuNgay!.Value.DateTime.Date).Days is >= 28 and <= 30,
            "Tháng trước (âm lịch) sai.");
        vm.ChonNamNayAmLich();
        KiemTra(vm.TuNgay?.DateTime.Date == LunarDateHelper.BatDauNamAmLich(today)
                && vm.DenNgay?.DateTime.Date == today,
            "Năm nay (âm lịch) sai.");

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
        KiemTra(db.PhamViLoc == PhamViLocXuat.TheoBoLocHienTai && db.XuatTheoDoiTuong,
            "Phải bật XuatTheoDoiTuong để DatabaseService bắt buộc lọc theo Id.");
        KiemTra(db.LoaiBaoCao == LoaiBaoCaoXuat.ChiTiet && db.TuNgay == yeuCau.TuNgay && db.DenNgay == yeuCau.DenNgay,
            "Loại báo cáo / khoảng thời gian bị sai khi ánh xạ.");

        var tenFile = BaoCaoDoiTuongExportHelper.TaoTenFile("HoaDon_ChiTiet", 42, new DateTime(2026, 11, 30, 9, 5, 3));
        KiemTra(tenFile == "HoaDon_ChiTiet_ID42_20261130_090503.xlsx", $"Tên file sai: {tenFile}");
        var tenFileTheoDoiTuong = BaoCaoDoiTuongExportHelper.TaoTenFile(
            "HoaDon_ChiTiet", "Khách A / B", yeuCau.TuNgay, yeuCau.DenNgay, new DateTime(2026, 11, 30, 9, 5, 3));
        KiemTra(tenFileTheoDoiTuong == "HoaDon_ChiTiet_Khách_A__B_20261101-20261130_20261130_090503.xlsx",
            $"Tên file theo đối tượng sai: {tenFileTheoDoiTuong}");
        Console.WriteLine("PASSED");
    }

    private static void KiemTraXuatHoaDon()
    {
        Console.Write("[146-3/6] Xuất hóa đơn đơn giản + chi tiết (nhiều hóa đơn, nhiều sản phẩm)... ");
        var tongQuan = new List<HoaDonTongQuanXuatDong>
        {
            new() { Id = 11, MaHoaDon = "HD001", NgayLapHoaDon = new DateTime(2026, 11, 3, 9, 30, 0),
                MaTraHang = "PT001", MaKhachHang = "KH0001", TenKhachHang = "Khách A", NguoiTao = "Nhân viên 1",
                TongThanhToan = 250000m, TrangThaiHoaDon = "Hoàn thành", TrangThaiThanhToan = "Đã thanh toán" },
            new() { Id = 12, MaHoaDon = "HD002", NgayLapHoaDon = new DateTime(2026, 11, 5, 15, 0, 0),
                MaKhachHang = "KH0001", TenKhachHang = "Khách A", NguoiTao = "Nhân viên 1",
                TongThanhToan = 120000m, TrangThaiHoaDon = "Hoàn thành", TrangThaiThanhToan = "Chưa thanh toán" }
        };
        var chiTiet = new List<HoaDonChiTietXuatDong>
        {
            new() { HoaDonId = 11, MaHoaDon = "HD001", NgayLapHoaDon = tongQuan[0].NgayLapHoaDon, TenKhachHang = "Khách A",
                NguoiBan = "Nhân viên 1", MaHang = "SP01", TenHang = "Hoa hồng", DonViTinh = "bó",
                SoLuong = 2m, DonGiaBan = 100000m, ThanhTien = 200000m, GhiChu = "Giao nhanh" },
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
                && donGian.Cell(headerRow, 5).GetString() == "Người bán"
                && donGian.Cell(headerRow, 6).GetString() == "Tổng cộng"
                && donGian.Cell(headerRow, 7).GetString() == "Trạng thái"
                && donGian.Cell(headerRow, 8).GetString() == "Mã trả hàng", "Tên cột file đơn giản sai.");
        KiemTra(CoTatCaGiaTri(donGian, "HD001", "HD002", "Khách A", "PT001"), "File đơn giản thiếu hóa đơn/mã trả hàng của đối tượng.");
        KiemTra(!CoTatCaGiaTri(donGian, "Khách B"), "Không được xuất dữ liệu khách hàng khác.");
        KiemTra(donGian.Cell(headerRow + 3, 6).GetDouble() == 370000d, "Tổng cộng sai.");
        KiemTra(donGian.Cell(headerRow + 1, 2).Style.NumberFormat.Format.Contains("dd/MM/yyyy"), "Ngày giờ phải có định dạng dd/MM/yyyy.");

        var chiTietSheet = wb.Worksheet("Chi tiết hóa đơn");
        KiemTra(chiTietSheet is not null, "Thiếu sheet chi tiết.");
        var dongCT = TimDongTieuDe(chiTietSheet!, "Thời gian");
        KiemTra(chiTietSheet!.Cell(dongCT, 3).GetString() == "Loại"
                && chiTietSheet.Cell(dongCT, 10).GetString() == "VAT"
                && chiTietSheet.Cell(dongCT, 11).GetString() == "Giá bán/trả"
                && chiTietSheet.Cell(dongCT, 13).GetString() == "Tên khách hàng"
                && chiTietSheet.Cell(dongCT, 14).GetString() == "Người bán"
                && chiTietSheet.Cell(dongCT, 15).GetString() == "Ghi chú", "Cột chi tiết sai mẫu.");
        KiemTra(CoTatCaGiaTri(chiTietSheet, "SP01", "SP02", "SP03", "Hoa hồng", "Giao nhanh", "Nhân viên 1"),
            "Phải xuất đủ 3 sản phẩm của 2 hóa đơn, kèm tên khách hàng và người bán.");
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
        KiemTra(wbChiTiet.Worksheet("Chi tiết hóa đơn")!.Cell(dongKhongGhiChu, 15).GetString() == "",
            "Khi tắt ghi chú thì không được ghi cột ghi chú.");
        Console.WriteLine("PASSED");
    }

    private static void KiemTraXuatPhieuNhap()
    {
        Console.Write("[146-4/6] Xuất phiếu nhập đơn giản + chi tiết hàng nhập... ");
        var tongQuan = new List<PhieuNhapTongQuanXuatDong>
        {
            new() { Id = 21, MaPhieuNhap = "PN001", NgayNhapHang = new DateTime(2026, 11, 4, 8, 0, 0),
                MaNhaCungCap = "NCC01", TenNhaCungCap = "NCC A", NguoiTao = "Thủ kho", TongTienHang = 880000m,
                ChiPhiKhac = 20000m, TongThanhToan = 900000m, TrangThaiPhieuNhap = "Hoàn thành" }
        };
        var chiTiet = new List<PhieuNhapChiTietXuatDong>
        {
            new() { PhieuNhapId = 21, MaPhieuNhap = "PN001", NgayNhapHang = tongQuan[0].NgayNhapHang,
                MaHang = "SP10", TenHang = "Phân bón A", DonViTinhNhap = "bao", SoLuongNhap = 10m,
                DonGiaNhap = 80000m, ThanhTien = 800000m, TenNhaCungCap = "NCC A",
                NguoiNhap = "Thủ kho", GhiChu = "Nhập buổi sáng" },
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
        KiemTra(donGian.Cell(dong, 3).GetString() == "Nhà cung cấp"
                && donGian.Cell(dong, 5).GetString() == "Tổng tiền hàng"
                && donGian.Cell(dong, 6).GetString() == "Chi phí khác"
                && donGian.Cell(dong, 7).GetString() == "Tổng thanh toán"
                && CoTatCaGiaTri(donGian, "PN001", "NCC A", "Thủ kho"),
            "File phiếu nhập đơn giản sai.");
        KiemTra(donGian.Cell(dong + 2, 5).GetDouble() == 880000d
                && donGian.Cell(dong + 2, 6).GetDouble() == 20000d
                && donGian.Cell(dong + 2, 7).GetDouble() == 900000d,
            "Tổng tiền hàng / chi phí khác / tổng thanh toán sai.");
        KiemTra(!CoTatCaGiaTri(donGian, "NCC B"), "Không được xuất phiếu của NCC khác.");

        var chiTietSheet = wb.Worksheet("Chi tiết hàng nhập")!;
        KiemTra(CoTatCaGiaTri(chiTietSheet, "SP10", "SP11", "Phân bón A", "Phân bón B", "Nhập buổi sáng"),
            "Phải xuất đủ các dòng sản phẩm của phiếu nhập, kèm người nhập và ghi chú.");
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
                && noiDung.Contains("Phát sinh giảm") && noiDung.Contains("Tổng tiền đã thanh toán")
                && noiDung.Contains("Dư nợ cuối kỳ") && noiDung.Contains("Số dư trả trước"),
            "Thiếu phần tổng quan công nợ.");
        KiemTra(tongHop.TongThanhToan == 1200000m && tongHop.DieuChinh == 0m,
            "Tổng thanh toán / điều chỉnh công nợ sai.");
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
        KiemTra(tomTat.Cell(dongTomTat, 4).GetString() == "Giá trị giao dịch"
                && tomTat.Cell(dongTomTat, 5).GetString() == "Tiền khách đã thanh toán"
                && tomTat.Cell(dongTomTat, 6).GetString() == "Tiền dùng từ số dư trả trước"
                && tomTat.Cell(dongTomTat, 7).GetString() == "Dư nợ khách hàng sau giao dịch"
                && tomTat.Cell(dongTomTat, 8).GetString() == "Số dư trả trước sau giao dịch"
                && tomTat.Cell(dongTomTat, 9).GetString() == "Ghi chú", "Cột lịch sử giao dịch công nợ sai.");
        KiemTra(tomTat.Cell(dongTomTat + 2, 5).GetDouble() == 1200000d,
            "Tiền thanh toán phải lấy theo từng giao dịch.");
        KiemTra(tomTat.Cell(dongTomTat + 3, 7).GetDouble() == (double)tongHop.NoCuoiKy,
            "Dư nợ lũy kế phải khớp snapshot của từng thời điểm, không lấy số dư hiện tại.");
        KiemTraFileMoLaiDuoc(wb, "congno_146");

        var yeuCauItCot = YeuCau(3, LoaiBaoCaoXuat.DayDu, true);
        yeuCauItCot.HienThiDienGiai = false;
        yeuCauItCot.HienThiDonViTinh = false;
        yeuCauItCot.HienThiSoLuong = false;
        yeuCauItCot.HienThiDonGia = false;
        yeuCauItCot.HienThiGiamGia = false;
        yeuCauItCot.HienThiVat = false;
        yeuCauItCot.HienThiGiaBanTra = false;
        yeuCauItCot.HienThiThanhTien = false;
        using var wbItCot = BaoCaoDoiTuongExcel.TaoCongNoExcel(snapshot, yeuCauItCot, doiTuong);
        var chiTietItCot = wbItCot.Worksheet("Công nợ chi tiết")!;
        var dongItCot = TimDongTieuDe(chiTietItCot, "Thời gian");
        KiemTra(chiTietItCot.Cell(dongItCot, 3).GetString() == "Ghi chú"
                && chiTietItCot.Cell(dongItCot, 4).GetString() == "",
            "Checkbox tắt cột chi tiết không có tác dụng.");

        var ncc = new ThongTinDoiTuongXuat { Id = 4, Ma = "NCC09", Ten = "NCC B", LaKhachHang = false };
        using var wbNcc = BaoCaoDoiTuongExcel.TaoCongNoExcel(
            snapshot, YeuCau(4, LoaiBaoCaoXuat.DayDu, false), ncc);
        var noiDungNcc = NoiDungSheet(wbNcc.Worksheet("Công nợ chi tiết")!);
        KiemTra(noiDungNcc.Contains("CÔNG NỢ CHI TIẾT NHÀ CUNG CẤP")
                && noiDungNcc.Contains("Tổng giá trị hàng nhập") && noiDungNcc.Contains("Các khoản điều chỉnh"),
            "Tiêu đề/tổng quan công nợ NCC sai.");
        KiemTra(wbNcc.Worksheet("Công nợ")!.Cell(TimDongTieuDe(wbNcc.Worksheet("Công nợ")!, "Mã phiếu"), 7)
            .GetString() == "Dư nợ nhà cung cấp sau giao dịch", "Tên cột dư nợ NCC sai.");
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
