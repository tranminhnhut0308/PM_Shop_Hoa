using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ClosedXML.Excel;
using Dapper;
using MySqlConnector;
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
            Console.WriteLine("\n>>> KIỂM THỬ ISSUE #146 (UNIT) ĐÃ ĐẠT 100% THÀNH CÔNG! <<<");
            return 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[THẤT BẠI] {ex.GetType().Name}: {ex.Message}");
            return 1;
        }
    }

    /// <summary>
    /// Kiểm thử đối chiếu thực tế trên MySQL (CHỈ ĐỌC - không thay đổi dữ liệu) cho đủ 10 kịch bản
    /// mục VII của Issue #146: khách hàng nhiều HĐ, khách hàng chưa có GD, NCC nhiều phiếu nhập,
    /// NCC chưa có GD, xuất theo tháng, toàn thời gian, chỉ danh sách, chỉ chi tiết, đầy đủ 3 sheet,
    /// đối chiếu tổng tiền khớp phần mềm, không trùng/lẫn đối tượng, và đọc lại file .xlsx thực tế.
    /// </summary>
    public static async Task<int> RunLiveDbReadOnlyAsync()
    {
        Console.WriteLine("\n==========================================================================================");
        Console.WriteLine("  KIỂM THỬ THỰC TẾ ISSUE #146 TRÊN CƠ SỞ DỮ LIỆU (READ-ONLY - 10 KỊCH BẢN)");
        Console.WriteLine("==========================================================================================");

        try
        {
            var configService = new DatabaseConfigService();
            var config = configService.Load();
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

            await using var conn = new MySqlConnection(csb.ConnectionString);
            await conn.OpenAsync();
            var db = new DatabaseService();

            // Lưu snapshot đếm tổng dữ liệu trước khi kiểm thử để chứng minh chỉ đọc (không làm thay đổi DB)
            var truoc = await conn.QuerySingleAsync<(long HdCount, decimal HdSum, long PnCount, decimal PnSum)>(
                """
                SELECT
                    (SELECT COUNT(*) FROM hoa_don_ban_hang) AS HdCount,
                    (SELECT COALESCE(SUM(khach_can_tra), 0) FROM hoa_don_ban_hang) AS HdSum,
                    (SELECT COUNT(*) FROM phieu_nhap_hang) AS PnCount,
                    (SELECT COALESCE(SUM(tong_tien_nhap), 0) FROM phieu_nhap_hang) AS PnSum;
                """);

            // Guard: XuatTheoDoiTuong = true nhưng thiếu Id -> phải trả rỗng, KHÔNG rơi về xuất tất cả
            Console.Write("[DB-0] Chặn xuất toàn bộ khi thiếu Id đối tượng... ");
            var guardReq = BaoCaoDoiTuongExportHelper.TaoYeuCauXuatExcel(new YeuCauXuatDoiTuong
            {
                Loai = LoaiXuatDoiTuong.HoaDon,
                LoaiBaoCao = LoaiBaoCaoXuat.DayDu,
                TuNgay = new DateTime(2000, 1, 1),
                DenNgay = VietnameseCalendar.Today().Date,
                MoTaKhoangThoiGian = "Toàn thời gian"
            });
            var guardKh = await db.GetHoaDonXuatExcelDataAsync(guardReq, khachHangId: null);
            var guardKh0 = await db.GetHoaDonXuatExcelDataAsync(guardReq, khachHangId: 0);
            var guardNcc = await db.GetPhieuNhapXuatExcelDataAsync(guardReq, nhaCungCapId: null);
            var guardNcc0 = await db.GetPhieuNhapXuatExcelDataAsync(guardReq, nhaCungCapId: 0);
            KiemTra(guardKh.TongQuan.Count == 0 && guardKh0.TongQuan.Count == 0
                    && guardNcc.TongQuan.Count == 0 && guardNcc0.TongQuan.Count == 0,
                "Thiếu Id đối tượng mà vẫn trả về dữ liệu!");
            Console.WriteLine("PASSED");

            // 1. Khách hàng có nhiều hóa đơn (chọn khách có >= 3 hóa đơn)
            var khNhieu = await conn.QueryFirstOrDefaultAsync<(uint Id, string Ma, string Ten, string Sdt, string DiaChi, long SoHd, DateTime NgayGanNhat)>(
                """
                SELECT kh.id AS Id, COALESCE(kh.ma_khach_hang, '') AS Ma, kh.ten_khach_hang AS Ten,
                       COALESCE(kh.so_dien_thoai, '') AS Sdt, COALESCE(kh.dia_chi, '') AS DiaChi,
                       COUNT(hd.id) AS SoHd, MAX(hd.thoi_gian_ban) AS NgayGanNhat
                FROM khach_hang kh
                INNER JOIN hoa_don_ban_hang hd ON hd.khach_hang_id = kh.id
                WHERE COALESCE(hd.trang_thai_hoa_don, 'HOAN_THANH') NOT IN ('DA_HUY', 'HUY', 'LUU_TAM')
                GROUP BY kh.id, kh.ma_khach_hang, kh.ten_khach_hang, kh.so_dien_thoai, kh.dia_chi
                HAVING COUNT(hd.id) >= 3
                ORDER BY COUNT(hd.id) DESC
                LIMIT 1;
                """);
            KiemTra(khNhieu.Id > 0, "Không tìm thấy khách hàng có >= 3 hóa đơn trong DB.");

            var thangDau = new DateTime(khNhieu.NgayGanNhat.Year, khNhieu.NgayGanNhat.Month, 1);
            var thangCuoi = thangDau.AddMonths(1).AddDays(-1);
            var allTimeStart = new DateTime(2000, 1, 1);
            var allTimeEnd = VietnameseCalendar.Today().Date.AddYears(1);

            // 1a. Xuất theo tháng (Đầy đủ 3 sheet)
            Console.Write($"[DB-1] Khách hàng '{khNhieu.Ten}' (ID={khNhieu.Id}) - Xuất theo tháng {thangDau:MM/yyyy} (Đầy đủ)... ");
            await KiemTraKhachHangDbAsync(conn, db, khNhieu.Id, khNhieu.Ma, khNhieu.Ten, khNhieu.Sdt, khNhieu.DiaChi,
                thangDau, thangCuoi, LoaiBaoCaoXuat.DayDu);
            Console.WriteLine("PASSED");

            // 1b. Xuất toàn thời gian - Chỉ danh sách & Chỉ chi tiết
            Console.Write($"[DB-2] Khách hàng '{khNhieu.Ten}' - Toàn thời gian (Chỉ danh sách & Chỉ chi tiết)... ");
            await KiemTraKhachHangDbAsync(conn, db, khNhieu.Id, khNhieu.Ma, khNhieu.Ten, khNhieu.Sdt, khNhieu.DiaChi,
                allTimeStart, allTimeEnd, LoaiBaoCaoXuat.TongQuan);
            await KiemTraKhachHangDbAsync(conn, db, khNhieu.Id, khNhieu.Ma, khNhieu.Ten, khNhieu.Sdt, khNhieu.DiaChi,
                allTimeStart, allTimeEnd, LoaiBaoCaoXuat.ChiTiet);
            Console.WriteLine("PASSED");

            // 2. Khách hàng chưa có giao dịch (hoặc trong khoảng thời gian rỗng)
            var khRong = await conn.QueryFirstOrDefaultAsync<(uint Id, string Ten)>(
                """
                SELECT kh.id AS Id, kh.ten_khach_hang AS Ten
                FROM khach_hang kh
                LEFT JOIN hoa_don_ban_hang hd
                    ON hd.khach_hang_id = kh.id
                   AND COALESCE(hd.trang_thai_hoa_don, 'HOAN_THANH') NOT IN ('DA_HUY', 'HUY', 'LUU_TAM')
                WHERE hd.id IS NULL
                LIMIT 1;
                """);
            Console.Write($"[DB-3] Khách hàng chưa có giao dịch (ID={(khRong.Id > 0 ? khRong.Id : khNhieu.Id)})... ");
            var reqKhRong = BaoCaoDoiTuongExportHelper.TaoYeuCauXuatExcel(new YeuCauXuatDoiTuong
            {
                Loai = LoaiXuatDoiTuong.HoaDon,
                LoaiBaoCao = LoaiBaoCaoXuat.DayDu,
                TuNgay = khRong.Id > 0 ? allTimeStart : new DateTime(1999, 1, 1),
                DenNgay = khRong.Id > 0 ? allTimeEnd : new DateTime(1999, 1, 2),
                MoTaKhoangThoiGian = "Khoảng rỗng"
            });
            var kqKhRong = await db.GetHoaDonXuatExcelDataAsync(reqKhRong, khachHangId: khRong.Id > 0 ? khRong.Id : khNhieu.Id);
            KiemTra(kqKhRong.TongQuan.Count == 0 && kqKhRong.ChiTiet.Count == 0 && kqKhRong.TongHop.Count == 0,
                "Khách hàng không có giao dịch phải trả về 0 dòng.");
            Console.WriteLine("PASSED");

            // 3. Nhà cung cấp có nhiều phiếu nhập
            var nccNhieu = await conn.QueryFirstOrDefaultAsync<(uint Id, string Ma, string Ten, string Sdt, string DiaChi, long SoPn, DateTime NgayGanNhat)>(
                """
                SELECT ncc.id AS Id, COALESCE(ncc.ma_nha_cung_cap, '') AS Ma, ncc.ten_nha_cung_cap AS Ten,
                       COALESCE(ncc.so_dien_thoai, '') AS Sdt, COALESCE(ncc.dia_chi, '') AS DiaChi,
                       COUNT(p.id) AS SoPn, MAX(p.thoi_gian_nhap) AS NgayGanNhat
                FROM nha_cung_cap ncc
                INNER JOIN phieu_nhap_hang p ON p.nha_cung_cap_id = ncc.id
                WHERE COALESCE(p.trang_thai, 'DA_NHAP_HANG') NOT IN ('DA_HUY', 'HUY', 'LUU_TAM')
                GROUP BY ncc.id, ncc.ma_nha_cung_cap, ncc.ten_nha_cung_cap, ncc.so_dien_thoai, ncc.dia_chi
                HAVING COUNT(p.id) >= 2
                ORDER BY COUNT(p.id) DESC
                LIMIT 1;
                """);
            KiemTra(nccNhieu.Id > 0, "Không tìm thấy nhà cung cấp có >= 2 phiếu nhập trong DB.");

            var thangNccDau = new DateTime(nccNhieu.NgayGanNhat.Year, nccNhieu.NgayGanNhat.Month, 1);
            var thangNccCuoi = thangNccDau.AddMonths(1).AddDays(-1);

            Console.Write($"[DB-4] Nhà cung cấp '{nccNhieu.Ten}' (ID={nccNhieu.Id}) - Theo tháng {thangNccDau:MM/yyyy} (Đầy đủ)... ");
            await KiemTraNhaCungCapDbAsync(conn, db, nccNhieu.Id, nccNhieu.Ma, nccNhieu.Ten, nccNhieu.Sdt, nccNhieu.DiaChi,
                thangNccDau, thangNccCuoi, LoaiBaoCaoXuat.DayDu);
            Console.WriteLine("PASSED");

            Console.Write($"[DB-5] Nhà cung cấp '{nccNhieu.Ten}' - Toàn thời gian (Chỉ danh sách & Chỉ chi tiết)... ");
            await KiemTraNhaCungCapDbAsync(conn, db, nccNhieu.Id, nccNhieu.Ma, nccNhieu.Ten, nccNhieu.Sdt, nccNhieu.DiaChi,
                allTimeStart, allTimeEnd, LoaiBaoCaoXuat.TongQuan);
            await KiemTraNhaCungCapDbAsync(conn, db, nccNhieu.Id, nccNhieu.Ma, nccNhieu.Ten, nccNhieu.Sdt, nccNhieu.DiaChi,
                allTimeStart, allTimeEnd, LoaiBaoCaoXuat.ChiTiet);
            Console.WriteLine("PASSED");

            // 4. Nhà cung cấp chưa có giao dịch
            var nccRong = await conn.QueryFirstOrDefaultAsync<(uint Id, string Ten)>(
                """
                SELECT ncc.id AS Id, ncc.ten_nha_cung_cap AS Ten
                FROM nha_cung_cap ncc
                LEFT JOIN phieu_nhap_hang p
                    ON p.nha_cung_cap_id = ncc.id
                   AND COALESCE(p.trang_thai, 'DA_NHAP_HANG') NOT IN ('DA_HUY', 'HUY', 'LUU_TAM')
                WHERE p.id IS NULL
                LIMIT 1;
                """);
            Console.Write($"[DB-6] Nhà cung cấp chưa có giao dịch (ID={(nccRong.Id > 0 ? nccRong.Id : nccNhieu.Id)})... ");
            var reqNccRong = BaoCaoDoiTuongExportHelper.TaoYeuCauXuatExcel(new YeuCauXuatDoiTuong
            {
                Loai = LoaiXuatDoiTuong.PhieuNhap,
                LoaiBaoCao = LoaiBaoCaoXuat.DayDu,
                TuNgay = nccRong.Id > 0 ? allTimeStart : new DateTime(1999, 1, 1),
                DenNgay = nccRong.Id > 0 ? allTimeEnd : new DateTime(1999, 1, 2),
                MoTaKhoangThoiGian = "Khoảng rỗng"
            });
            var kqNccRong = await db.GetPhieuNhapXuatExcelDataAsync(reqNccRong, nhaCungCapId: nccRong.Id > 0 ? nccRong.Id : nccNhieu.Id);
            KiemTra(kqNccRong.TongQuan.Count == 0 && kqNccRong.ChiTiet.Count == 0 && kqNccRong.TongHop.Count == 0,
                "Nhà cung cấp không có giao dịch phải trả về 0 dòng.");
            Console.WriteLine("PASSED");

            // 5. Đảm bảo tuyệt đối chỉ đọc - DB không thay đổi
            Console.Write("[DB-7] Xác nhận không làm thay đổi dữ liệu trong DB (read-only)... ");
            var sau = await conn.QuerySingleAsync<(long HdCount, decimal HdSum, long PnCount, decimal PnSum)>(
                """
                SELECT
                    (SELECT COUNT(*) FROM hoa_don_ban_hang) AS HdCount,
                    (SELECT COALESCE(SUM(khach_can_tra), 0) FROM hoa_don_ban_hang) AS HdSum,
                    (SELECT COUNT(*) FROM phieu_nhap_hang) AS PnCount,
                    (SELECT COALESCE(SUM(tong_tien_nhap), 0) FROM phieu_nhap_hang) AS PnSum;
                """);
            KiemTra(truoc == sau, "Dữ liệu DB đã bị thay đổi trong quá trình kiểm thử xuất báo cáo!");
            Console.WriteLine("PASSED");

            Console.WriteLine("\n>>> KIỂM THỬ THỰC TẾ ISSUE #146 TRÊN MYSQL ĐẠT 100% THÀNH CÔNG! <<<");
            return 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[THẤT BẠI] {ex.GetType().Name}: {ex.Message}");
            return 1;
        }
    }

    private static async Task KiemTraKhachHangDbAsync(
        MySqlConnection conn,
        DatabaseService db,
        uint khId,
        string ma,
        string ten,
        string sdt,
        string diaChi,
        DateTime tuNgay,
        DateTime denNgay,
        LoaiBaoCaoXuat loaiBaoCao)
    {
        var yeuCau = new YeuCauXuatDoiTuong
        {
            Loai = LoaiXuatDoiTuong.HoaDon,
            LoaiBaoCao = loaiBaoCao,
            TuNgay = tuNgay,
            DenNgay = denNgay,
            BaoGomGhiChu = true,
            MoTaKhoangThoiGian = BaoCaoDoiTuongExportHelper.MoTaKhoangThoiGian(tuNgay, denNgay)
        };
        var dbReq = BaoCaoDoiTuongExportHelper.TaoYeuCauXuatExcel(yeuCau);
        var (tongQuan, chiTiet, tongHop) = await db.GetHoaDonXuatExcelDataAsync(dbReq, khachHangId: khId);

        var expectedHd = await conn.QuerySingleAsync<(long SoHd, decimal TongThanhToan, decimal DaThanhToan, decimal ConNo)>(
            """
            SELECT COUNT(*) AS SoHd,
                   COALESCE(SUM(khach_can_tra), 0) AS TongThanhToan,
                   COALESCE(SUM(khach_da_thanh_toan), 0) AS DaThanhToan,
                   COALESCE(SUM(con_no), 0) AS ConNo
            FROM hoa_don_ban_hang
            WHERE khach_hang_id = @Id
              AND thoi_gian_ban >= @Tu AND thoi_gian_ban < @Den
              AND COALESCE(trang_thai_hoa_don, 'HOAN_THANH') NOT IN ('DA_HUY', 'HUY', 'LUU_TAM');
            """,
            new { Id = khId, Tu = tuNgay.Date, Den = denNgay.Date.AddDays(1) });

        var expectedCt = await conn.QuerySingleAsync<(long SoDong, decimal TongThanhTien)>(
            """
            SELECT COUNT(ct.id) AS SoDong,
                   COALESCE(SUM(ct.thanh_tien), 0) AS TongThanhTien
            FROM chi_tiet_hoa_don_ban_hang ct
            INNER JOIN hoa_don_ban_hang hd ON hd.id = ct.hoa_don_id
            WHERE hd.khach_hang_id = @Id
              AND hd.thoi_gian_ban >= @Tu AND hd.thoi_gian_ban < @Den
              AND COALESCE(hd.trang_thai_hoa_don, 'HOAN_THANH') NOT IN ('DA_HUY', 'HUY', 'LUU_TAM');
            """,
            new { Id = khId, Tu = tuNgay.Date, Den = denNgay.Date.AddDays(1) });

        var denKeTiep = denNgay.Date.AddDays(1);
        if (loaiBaoCao != LoaiBaoCaoXuat.ChiTiet)
        {
            KiemTra(tongQuan.Count == expectedHd.SoHd,
                $"Số hóa đơn ({tongQuan.Count}) không khớp SQL ({expectedHd.SoHd}).");
            KiemTra(tongQuan.Select(x => x.Id).Distinct().Count() == tongQuan.Count,
                "Phát hiện trùng ID hóa đơn!");
            KiemTra(tongQuan.All(x => x.NgayLapHoaDon >= tuNgay.Date && x.NgayLapHoaDon < denKeTiep),
                "Phát hiện hóa đơn nằm ngoài khoảng thời gian đã chọn!");
            KiemTra(tongQuan.Sum(x => x.TongThanhToan) == expectedHd.TongThanhToan,
                "Tổng thanh toán danh sách hóa đơn không khớp SQL.");
            KiemTra(tongQuan.Sum(x => x.DaThanhToan) == expectedHd.DaThanhToan,
                "Tổng đã thanh toán không khớp SQL.");
            KiemTra(tongQuan.Sum(x => x.ConNo) == expectedHd.ConNo,
                "Tổng còn nợ không khớp SQL.");

            // Xác minh không lấy nhầm hóa đơn của khách khác
            var ids = tongQuan.Select(x => x.Id).ToList();
            if (ids.Count > 0)
            {
                var wrongOwner = await conn.ExecuteScalarAsync<long>(
                    "SELECT COUNT(*) FROM hoa_don_ban_hang WHERE id IN @Ids AND khach_hang_id <> @KhId",
                    new { Ids = ids, KhId = khId });
                KiemTra(wrongOwner == 0, "Phát hiện hóa đơn thuộc khách hàng khác!");
            }
        }

        if (loaiBaoCao != LoaiBaoCaoXuat.TongQuan)
        {
            KiemTra(chiTiet.Count == expectedCt.SoDong,
                $"Số dòng chi tiết ({chiTiet.Count}) không khớp SQL ({expectedCt.SoDong}).");
            KiemTra(chiTiet.All(x => x.NgayLapHoaDon >= tuNgay.Date && x.NgayLapHoaDon < denKeTiep),
                "Phát hiện dòng chi tiết ngoài khoảng thời gian!");
            KiemTra(chiTiet.Sum(x => x.ThanhTien) == expectedCt.TongThanhTien,
                "Tổng thành tiền chi tiết không khớp SQL.");
        }

        var doiTuong = new ThongTinDoiTuongXuat
        {
            Id = khId, Ma = ma, Ten = ten, SoDienThoai = sdt, DiaChi = diaChi, LaKhachHang = true
        };
        using var wb = BaoCaoDoiTuongExcel.TaoHoaDonExcel(
            tongQuan, chiTiet, yeuCau, doiTuong, "VỰA HOA NHÀ HUY", "Kiểm thử", "Chi nhánh chính", tongHop);

        if (loaiBaoCao != LoaiBaoCaoXuat.ChiTiet)
        {
            var ws = wb.Worksheet("Danh sách hóa đơn")!;
            var headerRow = TimDongTieuDe(ws, "Mã hóa đơn");
            var totalRow = headerRow + tongQuan.Count + 1;
            KiemTra(Math.Abs(ws.Cell(totalRow, 8).GetDouble() - (double)expectedHd.TongThanhToan) < 0.01,
                "Tổng cộng trên Excel Sheet 1 không khớp SQL!");
            KiemTra(ws.AutoFilter.IsEnabled || tongQuan.Count == 0, "Sheet 1 phải bật AutoFilter.");
            KiemTra(ws.SheetView.SplitRow == headerRow, "Sheet 1 phải cố định dòng tiêu đề.");
        }

        if (loaiBaoCao != LoaiBaoCaoXuat.TongQuan)
        {
            var ws = wb.Worksheet("Chi tiết hóa đơn")!;
            var headerRow = TimDongTieuDe(ws, "Mã hóa đơn");
            var totalRow = headerRow + chiTiet.Count + 1;
            KiemTra(Math.Abs(ws.Cell(totalRow, 11).GetDouble() - (double)expectedCt.TongThanhTien) < 0.01,
                "Tổng thành tiền trên Excel Sheet 2 không khớp SQL!");
            KiemTra(ws.AutoFilter.IsEnabled || chiTiet.Count == 0, "Sheet 2 phải bật AutoFilter.");
            KiemTra(ws.SheetView.SplitRow == headerRow, "Sheet 2 phải cố định dòng tiêu đề.");
        }

        KiemTraFileMoLaiDuoc(wb, $"db_kh_{khId}_{loaiBaoCao}");
    }

    private static async Task KiemTraNhaCungCapDbAsync(
        MySqlConnection conn,
        DatabaseService db,
        uint nccId,
        string ma,
        string ten,
        string sdt,
        string diaChi,
        DateTime tuNgay,
        DateTime denNgay,
        LoaiBaoCaoXuat loaiBaoCao)
    {
        var yeuCau = new YeuCauXuatDoiTuong
        {
            Loai = LoaiXuatDoiTuong.PhieuNhap,
            LoaiBaoCao = loaiBaoCao,
            TuNgay = tuNgay,
            DenNgay = denNgay,
            BaoGomGhiChu = true,
            MoTaKhoangThoiGian = BaoCaoDoiTuongExportHelper.MoTaKhoangThoiGian(tuNgay, denNgay)
        };
        var dbReq = BaoCaoDoiTuongExportHelper.TaoYeuCauXuatExcel(yeuCau);
        var (tongQuan, chiTiet, tongHop) = await db.GetPhieuNhapXuatExcelDataAsync(dbReq, nhaCungCapId: nccId);

        var expectedPn = await conn.QuerySingleAsync<(long SoPn, decimal TongTienNhap, decimal DaThanhToan, decimal ConNo)>(
            """
            SELECT COUNT(*) AS SoPn,
                   COALESCE(SUM(tong_tien_nhap), 0) AS TongTienNhap,
                   COALESCE(SUM(da_thanh_toan), 0) AS DaThanhToan,
                   COALESCE(SUM(con_no), 0) AS ConNo
            FROM phieu_nhap_hang
            WHERE nha_cung_cap_id = @Id
              AND thoi_gian_nhap >= @Tu AND thoi_gian_nhap < @Den
              AND COALESCE(trang_thai, 'DA_NHAP_HANG') NOT IN ('DA_HUY', 'HUY', 'LUU_TAM');
            """,
            new { Id = nccId, Tu = tuNgay.Date, Den = denNgay.Date.AddDays(1) });

        var expectedCt = await conn.QuerySingleAsync<(long SoDong, decimal TongThanhTien)>(
            """
            SELECT COUNT(ct.id) AS SoDong,
                   COALESCE(SUM(ct.thanh_tien), 0) AS TongThanhTien
            FROM chi_tiet_phieu_nhap_hang ct
            INNER JOIN phieu_nhap_hang p ON p.id = ct.phieu_nhap_id
            WHERE p.nha_cung_cap_id = @Id
              AND p.thoi_gian_nhap >= @Tu AND p.thoi_gian_nhap < @Den
              AND COALESCE(p.trang_thai, 'DA_NHAP_HANG') NOT IN ('DA_HUY', 'HUY', 'LUU_TAM');
            """,
            new { Id = nccId, Tu = tuNgay.Date, Den = denNgay.Date.AddDays(1) });

        var denKeTiep = denNgay.Date.AddDays(1);
        if (loaiBaoCao != LoaiBaoCaoXuat.ChiTiet)
        {
            KiemTra(tongQuan.Count == expectedPn.SoPn,
                $"Số phiếu nhập ({tongQuan.Count}) không khớp SQL ({expectedPn.SoPn}).");
            KiemTra(tongQuan.Select(x => x.Id).Distinct().Count() == tongQuan.Count,
                "Phát hiện trùng ID phiếu nhập!");
            KiemTra(tongQuan.All(x => x.NgayNhapHang >= tuNgay.Date && x.NgayNhapHang < denKeTiep),
                "Phát hiện phiếu nhập nằm ngoài khoảng thời gian đã chọn!");
            KiemTra(tongQuan.Sum(x => x.TongThanhToan) == expectedPn.TongTienNhap,
                "Tổng thanh toán danh sách phiếu nhập không khớp SQL.");

            var ids = tongQuan.Select(x => x.Id).ToList();
            if (ids.Count > 0)
            {
                var wrongOwner = await conn.ExecuteScalarAsync<long>(
                    "SELECT COUNT(*) FROM phieu_nhap_hang WHERE id IN @Ids AND nha_cung_cap_id <> @NccId",
                    new { Ids = ids, NccId = nccId });
                KiemTra(wrongOwner == 0, "Phát hiện phiếu nhập thuộc nhà cung cấp khác!");
            }
        }

        if (loaiBaoCao != LoaiBaoCaoXuat.TongQuan)
        {
            KiemTra(chiTiet.Count == expectedCt.SoDong,
                $"Số dòng chi tiết nhập ({chiTiet.Count}) không khớp SQL ({expectedCt.SoDong}).");
            KiemTra(chiTiet.All(x => x.NgayNhapHang >= tuNgay.Date && x.NgayNhapHang < denKeTiep),
                "Phát hiện dòng chi tiết nhập ngoài khoảng thời gian!");
            KiemTra(chiTiet.Sum(x => x.ThanhTien) == expectedCt.TongThanhTien,
                "Tổng thành tiền chi tiết nhập không khớp SQL.");
        }

        var doiTuong = new ThongTinDoiTuongXuat
        {
            Id = nccId, Ma = ma, Ten = ten, SoDienThoai = sdt, DiaChi = diaChi, LaKhachHang = false
        };
        using var wb = BaoCaoDoiTuongExcel.TaoPhieuNhapExcel(
            tongQuan, chiTiet, yeuCau, doiTuong, "VỰA HOA NHÀ HUY", "Kiểm thử", "Chi nhánh chính", tongHop);

        if (loaiBaoCao != LoaiBaoCaoXuat.ChiTiet)
        {
            var ws = wb.Worksheet("Danh sách phiếu nhập")!;
            var headerRow = TimDongTieuDe(ws, "Mã phiếu nhập");
            var totalRow = headerRow + tongQuan.Count + 1;
            KiemTra(Math.Abs(ws.Cell(totalRow, 9).GetDouble() - (double)expectedPn.TongTienNhap) < 0.01,
                "Tổng cộng phiếu nhập trên Excel Sheet 1 không khớp SQL!");
            KiemTra(ws.AutoFilter.IsEnabled || tongQuan.Count == 0, "Sheet 1 NCC phải bật AutoFilter.");
            KiemTra(ws.SheetView.SplitRow == headerRow, "Sheet 1 NCC phải cố định dòng tiêu đề.");
        }

        if (loaiBaoCao != LoaiBaoCaoXuat.TongQuan)
        {
            var ws = wb.Worksheet("Chi tiết phiếu nhập")!;
            var headerRow = TimDongTieuDe(ws, "Mã phiếu nhập");
            var totalRow = headerRow + chiTiet.Count + 1;
            KiemTra(Math.Abs(ws.Cell(totalRow, 11).GetDouble() - (double)expectedCt.TongThanhTien) < 0.01,
                "Tổng thành tiền trên Excel Sheet 2 NCC không khớp SQL!");
            KiemTra(ws.AutoFilter.IsEnabled || chiTiet.Count == 0, "Sheet 2 NCC phải bật AutoFilter.");
            KiemTra(ws.SheetView.SplitRow == headerRow, "Sheet 2 NCC phải cố định dòng tiêu đề.");
        }

        KiemTraFileMoLaiDuoc(wb, $"db_ncc_{nccId}_{loaiBaoCao}");
    }

    private static void KiemTra(bool dieuKien, string thongDiep)
    {
        if (!dieuKien)
            throw new InvalidOperationException(thongDiep);
    }

    private static void KiemTraPreset()
    {
        Console.Write("[146-1/6] Toàn bộ preset thời gian (kể cả Chủ nhật & âm lịch)... ");
        var vm = new XuatBaoCaoDoiTuongViewModel();
        var today = VietnameseCalendar.Today().Date;

        // Mặc định chọn Tháng này
        KiemTra(vm.IsPresetThangNay
                && vm.TuNgay?.DateTime.Date == new DateTime(today.Year, today.Month, 1)
                && vm.DenNgay?.DateTime.Date == today,
            "Mặc định khi mở dialog phải chọn Tháng này.");

        // Kiểm tra TinhDauTuan cho mọi ngày trong tuần, đặc biệt Chủ nhật
        KiemTra(XuatBaoCaoDoiTuongViewModel.TinhDauTuan(new DateTime(2026, 12, 6)) == new DateTime(2026, 11, 30),
            "Chủ nhật 06/12/2026 phải tính đầu tuần là Thứ 2 30/11/2026.");
        KiemTra(XuatBaoCaoDoiTuongViewModel.TinhDauTuan(new DateTime(2026, 11, 30)) == new DateTime(2026, 11, 30),
            "Thứ 2 30/11/2026 phải tính đầu tuần là chính nó.");
        KiemTra(XuatBaoCaoDoiTuongViewModel.TinhDauTuan(new DateTime(2026, 12, 2)) == new DateTime(2026, 11, 30),
            "Thứ 4 02/12/2026 phải tính đầu tuần là Thứ 2 30/11/2026.");

        vm.ChonHomNay();
        KiemTra(vm.IsPresetHomNay && vm.TuNgay?.DateTime.Date == today && vm.DenNgay?.DateTime.Date == today, "Hôm nay sai.");

        vm.ChonTuanNay();
        var dauTuan = XuatBaoCaoDoiTuongViewModel.TinhDauTuan(today);
        KiemTra(vm.IsPresetTuanNay && vm.TuNgay?.DateTime.Date == dauTuan && vm.DenNgay?.DateTime.Date == today, "Tuần này sai.");

        vm.Chon7NgayQua();
        KiemTra(vm.IsPreset7NgayQua && vm.TuNgay?.DateTime.Date == today.AddDays(-6), "7 ngày qua sai.");

        vm.Chon30NgayQua();
        KiemTra(vm.IsPreset30NgayQua && vm.TuNgay?.DateTime.Date == today.AddDays(-29), "30 ngày qua sai.");

        vm.ChonThangNay();
        KiemTra(vm.IsPresetThangNay && vm.TuNgay?.DateTime.Date == new DateTime(today.Year, today.Month, 1), "Tháng này sai.");

        vm.ChonThangTruoc();
        var cuoiThangTruoc = new DateTime(today.Year, today.Month, 1).AddDays(-1);
        KiemTra(vm.IsPresetThangTruoc
                && vm.TuNgay?.DateTime.Date == new DateTime(cuoiThangTruoc.Year, cuoiThangTruoc.Month, 1)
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
        KiemTra(vm.IsPresetThangNayAmLich && vm.TuNgay?.DateTime.Date <= today && vm.DenNgay?.DateTime.Date == today
                && (today - vm.TuNgay!.Value.DateTime.Date).Days <= 30,
            "Tháng này (âm lịch) sai.");
        var dauThangAmHienTai = vm.TuNgay!.Value.DateTime.Date;
        vm.ChonThangTruocAmLich();
        KiemTra(vm.IsPresetThangTruocAmLich && vm.DenNgay?.DateTime.Date == dauThangAmHienTai.AddDays(-1)
                && (vm.DenNgay!.Value.DateTime.Date - vm.TuNgay!.Value.DateTime.Date).Days is >= 28 and <= 30,
            "Tháng trước (âm lịch) sai.");
        vm.ChonNamNayAmLich();
        KiemTra(vm.IsPresetNamNayAmLich && vm.TuNgay?.DateTime.Date == LunarDateHelper.BatDauNamAmLich(today)
                && vm.DenNgay?.DateTime.Date == today,
            "Năm nay (âm lịch) sai.");

        vm.ChonQuyNay();
        KiemTra(vm.IsPresetQuyNay && vm.TuNgay?.DateTime.Date == new DateTime(today.Year, ((today.Month - 1) / 3) * 3 + 1, 1),
            "Quý này sai.");

        vm.ChonQuyTruoc();
        var dauQuyNay = new DateTime(today.Year, ((today.Month - 1) / 3) * 3 + 1, 1);
        KiemTra(vm.IsPresetQuyTruoc && vm.DenNgay?.DateTime.Date == dauQuyNay.AddDays(-1),
            "Quý trước sai.");

        vm.ChonNamNay();
        KiemTra(vm.IsPresetNamNay && vm.TuNgay?.DateTime.Date == new DateTime(today.Year, 1, 1), "Năm nay sai.");

        vm.ChonNamTruoc();
        KiemTra(vm.IsPresetNamTruoc
                && vm.TuNgay?.DateTime.Date == new DateTime(today.Year - 1, 1, 1)
                && vm.DenNgay?.DateTime.Date == new DateTime(today.Year - 1, 12, 31),
            "Năm trước sai.");

        vm.ChonToanThoiGian();
        KiemTra(vm.IsPresetToanThoiGian && vm.TuNgay?.DateTime.Date == new DateTime(2000, 1, 1), "Toàn thời gian sai.");

        vm.ChonTuChon();
        KiemTra(vm.IsTuChon && vm.IsPresetTuChon, "Lựa chọn khác phải bật chế độ tự chọn.");

        // Chỉnh ngày thủ công phải tự chuyển sang Tự chọn
        vm.ChonThangNay();
        KiemTra(vm.IsPresetThangNay && !vm.IsTuChon, "Chọn lại Tháng này phải tắt Tự chọn.");
        vm.TuNgay = new DateTimeOffset(today);
        vm.DenNgay = new DateTimeOffset(today.AddDays(-3));
        KiemTra(vm.IsPresetTuChon && vm.IsTuChon, "Sửa ngày thủ công phải chuyển sang Lựa chọn khác.");

        YeuCauXuatDoiTuong? ketQua = null;
        vm.CloseAction = r => ketQua = r;
        vm.BaoGomGhiChu = false;
        vm.XacNhan();
        KiemTra(ketQua is not null && ketQua.TuNgay == today.AddDays(-3) && ketQua.DenNgay == today,
            "Xác nhận phải hoán đổi ngày nếu chọn ngược.");
        KiemTra(!ketQua!.BaoGomGhiChu, "Checkbox ghi chú phải được giữ lại.");
        Console.WriteLine("PASSED");
    }

    private static void KiemTraMappingYeCau()
    {
        Console.Write("[146-2/6] Buộc lọc theo Id đối tượng & chuẩn đặt tên file Issue #146... ");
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

        var tenFileKh = BaoCaoDoiTuongExportHelper.TaoTenFileBaoCao(
            true, "Nguyễn Văn A", yeuCau.TuNgay, yeuCau.DenNgay);
        KiemTra(tenFileKh == "BaoCao_KhachHang_Nguyễn_Văn_A_20261101_20261130.xlsx",
            $"Tên file KH sai chuẩn Issue #146: {tenFileKh}");

        var tenFileNcc = BaoCaoDoiTuongExportHelper.TaoTenFileBaoCao(
            false, "Vườn Hoa / Đà Lạt", yeuCau.TuNgay, yeuCau.DenNgay);
        KiemTra(tenFileNcc == "BaoCao_NhaCungCap_Vườn_Hoa__Đà_Lạt_20261101_20261130.xlsx",
            $"Tên file NCC sai chuẩn Issue #146: {tenFileNcc}");

        var tenFile = BaoCaoDoiTuongExportHelper.TaoTenFile("HoaDon_ChiTiet", 42, new DateTime(2026, 11, 30, 9, 5, 3));
        KiemTra(tenFile == "HoaDon_ChiTiet_ID42_20261130_090503.xlsx", $"Tên file sai: {tenFile}");
        Console.WriteLine("PASSED");
    }

    private static void KiemTraXuatHoaDon()
    {
        Console.Write("[146-3/6] Xuất hóa đơn (Sheet 1, 2, 3, bộ lọc, đóng băng, cột động, giảm giá)... ");
        var tongQuan = new List<HoaDonTongQuanXuatDong>
        {
            new() { Id = 11, MaHoaDon = "HD001", NgayLapHoaDon = new DateTime(2026, 11, 3, 9, 30, 0),
                MaTraHang = "PT001", MaKhachHang = "KH0001", TenKhachHang = "Khách A", NguoiTao = "Nhân viên 1",
                TongTienHang = 260000m, GiamGia = 10000m, TongThanhToan = 250000m, DaThanhToan = 250000m, ConNo = 0m,
                TrangThaiHoaDon = "Hoàn thành", TrangThaiThanhToan = "Đã thanh toán" },
            new() { Id = 12, MaHoaDon = "HD002", NgayLapHoaDon = new DateTime(2026, 11, 5, 15, 0, 0),
                MaKhachHang = "KH0001", TenKhachHang = "Khách A", NguoiTao = "Nhân viên 1",
                TongTienHang = 120000m, GiamGia = 0m, TongThanhToan = 120000m, DaThanhToan = 50000m, ConNo = 70000m,
                TrangThaiHoaDon = "Hoàn thành", TrangThaiThanhToan = "Thanh toán một phần" },
            new() { Id = 13, MaHoaDon = "HD003", NgayLapHoaDon = new DateTime(2026, 11, 6, 10, 0, 0),
                MaKhachHang = "KH0001", TenKhachHang = "Khách A", NguoiTao = "Nhân viên 2",
                TongTienHang = 80000m, GiamGia = 0m, TongThanhToan = 80000m, DaThanhToan = 0m, ConNo = 80000m,
                TrangThaiHoaDon = "Hoàn thành", TrangThaiThanhToan = "Chưa thanh toán" }
        };
        var chiTiet = new List<HoaDonChiTietXuatDong>
        {
            new() { HoaDonId = 11, MaHoaDon = "HD001", NgayLapHoaDon = tongQuan[0].NgayLapHoaDon, TenKhachHang = "Khách A",
                NguoiBan = "Nhân viên 1", MaHang = "SP01", TenHang = "Hoa hồng", DonViTinh = "bó",
                SoLuong = 2m, DonGiaBan = 100000m, GiamGia = 10000m, ThanhTien = 190000m, GhiChu = "Giao nhanh" },
            new() { HoaDonId = 11, MaHoaDon = "HD001", NgayLapHoaDon = tongQuan[0].NgayLapHoaDon, TenKhachHang = "Khách A",
                NguoiBan = "Nhân viên 1", MaHang = "SP02", TenHang = "Hoa ly", DonViTinh = "bó",
                SoLuong = 1m, DonGiaBan = 60000m, GiamGia = 0m, ThanhTien = 60000m },
            new() { HoaDonId = 12, MaHoaDon = "HD002", NgayLapHoaDon = tongQuan[1].NgayLapHoaDon, TenKhachHang = "Khách A",
                NguoiBan = "Nhân viên 1", MaHang = "SP03", TenHang = "Hoa cúc", DonViTinh = "bó",
                SoLuong = 3m, DonGiaBan = 40000m, GiamGia = 0m, ThanhTien = 120000m },
            new() { HoaDonId = 13, MaHoaDon = "HD003", NgayLapHoaDon = tongQuan[2].NgayLapHoaDon, TenKhachHang = "Khách A",
                NguoiBan = "Nhân viên 2", MaHang = "SP03", TenHang = "Hoa cúc", DonViTinh = "bó",
                SoLuong = 2m, DonGiaBan = 40000m, GiamGia = 0m, ThanhTien = 80000m }
        };
        var tongHop = new List<HoaDonTongHopSanPhamDong>
        {
            new() { Stt = 1, MaHang = "SP03", TenHang = "Hoa cúc", NhomHang = "Hoa tươi", DonViTinh = "bó",
                TongSoLuongBan = 5m, DoanhThu = 200000m, DoanhThuSauGiamGia = 200000m },
            new() { Stt = 2, MaHang = "SP01", TenHang = "Hoa hồng", NhomHang = "Hoa tươi", DonViTinh = "bó",
                TongSoLuongBan = 2m, DoanhThu = 200000m, DoanhThuSauGiamGia = 190000m }
        };

        var yeuCau = YeuCau(1, LoaiBaoCaoXuat.DayDu, true);
        var doiTuong = new ThongTinDoiTuongXuat
        {
            Id = 1, Ma = "KH0001", Ten = "Khách A", SoDienThoai = "0909111222",
            DiaChi = "12 Nguyễn Trãi, Cần Thơ", LaKhachHang = true
        };

        using var wb = BaoCaoDoiTuongExcel.TaoHoaDonExcel(
            tongQuan, chiTiet, yeuCau, doiTuong, "VỰA HOA", "Thu ngân", "CN 1", tongHop);
        KiemTra(wb.Worksheets.Count == 3, "Đầy đủ kèm tổng hợp phải có 3 sheet.");

        var donGian = wb.Worksheet("Danh sách hóa đơn");
        KiemTra(donGian is not null, "Thiếu sheet Danh sách hóa đơn.");
        var noiDung1 = NoiDungSheet(donGian!);
        KiemTra(noiDung1.Contains("Khách A") && noiDung1.Contains("KH0001")
                && noiDung1.Contains("0909111222") && noiDung1.Contains("12 Nguyễn Trãi"),
            "Thông tin đầu file phải đủ Tên, Mã, SĐT, Địa chỉ.");

        var headerRow = TimDongTieuDe(donGian!, "Mã hóa đơn");
        KiemTra(headerRow > 0, "Thiếu tiêu đề cột theo yêu cầu.");
        KiemTra(donGian!.Cell(headerRow, 1).GetString() == "Mã hóa đơn"
                && donGian.Cell(headerRow, 2).GetString() == "Thời gian"
                && donGian.Cell(headerRow, 3).GetString() == "Chi nhánh"
                && donGian.Cell(headerRow, 4).GetString() == "Khách hàng"
                && donGian.Cell(headerRow, 5).GetString() == "Người lập"
                && donGian.Cell(headerRow, 8).GetString() == "Tổng cộng"
                && donGian.Cell(headerRow, 11).GetString() == "Trạng thái",
            "Tên cột Sheet 1 hóa đơn sai.");
        KiemTra(CoTatCaGiaTri(donGian, "HD001", "HD002", "HD003", "Đã thanh toán", "Thanh toán một phần", "Chưa thanh toán", "PT001"),
            "Sheet 1 thiếu hóa đơn hoặc trạng thái thanh toán.");
        KiemTra(!CoTatCaGiaTri(donGian, "Khách B"), "Không được xuất dữ liệu khách hàng khác.");
        KiemTra(donGian.Cell(headerRow + 4, 8).GetDouble() == 450000d, "Tổng cộng hóa đơn sai.");
        KiemTra(donGian.Cell(headerRow + 4, 9).GetDouble() == 300000d, "Tổng đã thanh toán sai.");
        KiemTra(donGian.Cell(headerRow + 4, 10).GetDouble() == 150000d, "Tổng còn nợ sai.");
        KiemTra(donGian.Cell(headerRow + 1, 2).Style.NumberFormat.Format.Contains("dd/MM/yyyy"), "Ngày giờ phải có định dạng dd/MM/yyyy.");
        KiemTra(donGian.AutoFilter.IsEnabled, "Sheet 1 phải bật AutoFilter.");
        KiemTra(donGian.SheetView.SplitRow == headerRow, "Sheet 1 phải cố định dòng tiêu đề.");

        var chiTietSheet = wb.Worksheet("Chi tiết hóa đơn");
        KiemTra(chiTietSheet is not null, "Thiếu sheet Chi tiết hóa đơn.");
        var dongCT = TimDongTieuDe(chiTietSheet!, "Mã hóa đơn");
        KiemTra(chiTietSheet!.Cell(dongCT, 1).GetString() == "Mã hóa đơn"
                && chiTietSheet.Cell(dongCT, 2).GetString() == "Thời gian"
                && chiTietSheet.Cell(dongCT, 4).GetString() == "Tên hàng"
                && chiTietSheet.Cell(dongCT, 5).GetString() == "Đơn vị tính"
                && chiTietSheet.Cell(dongCT, 6).GetString() == "Số lượng"
                && chiTietSheet.Cell(dongCT, 7).GetString() == "Đơn giá"
                && chiTietSheet.Cell(dongCT, 8).GetString() == "Giảm giá"
                && chiTietSheet.Cell(dongCT, 9).GetString() == "VAT"
                && chiTietSheet.Cell(dongCT, 10).GetString() == "Giá bán"
                && chiTietSheet.Cell(dongCT, 11).GetString() == "Thành tiền"
                && chiTietSheet.Cell(dongCT, 14).GetString() == "Ghi chú",
            "Cột Sheet 2 chi tiết hóa đơn sai mẫu Issue #146.");
        // Kiểm tra Giá bán sau giảm giá: (2 * 100,000 - 10,000) / 2 = 95,000
        KiemTra(chiTietSheet.Cell(dongCT + 1, 10).GetDouble() == 95000d,
            "Giá bán thực tế sau giảm giá phải bằng Thành tiền / Số lượng (95,000).");
        KiemTra(chiTietSheet.Cell(dongCT + 5, 11).GetDouble() == 450000d,
            "Tổng thành tiền Sheet 2 phải khớp 450,000.");
        KiemTra(chiTietSheet.AutoFilter.IsEnabled, "Sheet 2 phải bật AutoFilter.");
        KiemTra(chiTietSheet.SheetView.SplitRow == dongCT, "Sheet 2 phải cố định dòng tiêu đề.");
        KiemTra(CoTatCaGiaTri(chiTietSheet, "SP01", "SP02", "SP03", "Hoa hồng", "Giao nhanh", "Nhân viên 1"),
            "Phải xuất đủ sản phẩm, người lập và ghi chú.");

        var tongHopSheet = wb.Worksheet("Tổng hợp");
        KiemTra(tongHopSheet is not null && tongHopSheet.AutoFilter.IsEnabled, "Sheet 3 Tổng hợp thiếu hoặc chưa bật AutoFilter.");

        KiemTraFileMoLaiDuoc(wb, "hd_146");

        // Chỉ danh sách
        using var wbDonGian = BaoCaoDoiTuongExcel.TaoHoaDonExcel(
            tongQuan, chiTiet, YeuCau(1, LoaiBaoCaoXuat.TongQuan, false), doiTuong);
        KiemTra(wbDonGian.Worksheets.Count == 1 && wbDonGian.Worksheet("Danh sách hóa đơn") is not null,
            "TongQuan chỉ được có 1 sheet Danh sách hóa đơn.");

        // Chỉ chi tiết + tắt ghi chú & VAT
        var reqItCot = YeuCau(1, LoaiBaoCaoXuat.ChiTiet, false);
        reqItCot.HienThiVat = false;
        using var wbChiTiet = BaoCaoDoiTuongExcel.TaoHoaDonExcel(
            tongQuan, chiTiet, reqItCot, doiTuong);
        KiemTra(wbChiTiet.Worksheets.Count == 1 && wbChiTiet.Worksheet("Chi tiết hóa đơn") is not null,
            "ChiTiet chỉ được có 1 sheet Chi tiết hóa đơn.");
        var wsCtItCot = wbChiTiet.Worksheet("Chi tiết hóa đơn")!;
        KiemTra(!NoiDungSheet(wsCtItCot).Contains("\nVAT\n") && !NoiDungSheet(wsCtItCot).Contains("Ghi chú"),
            "Checkbox tắt VAT / Ghi chú phải ẩn đúng cột tương ứng trên Sheet 2.");
        Console.WriteLine("PASSED");
    }

    private static void KiemTraXuatPhieuNhap()
    {
        Console.Write("[146-4/6] Xuất phiếu nhập (Sheet 1, 2, 3, chi nhánh, thanh toán, giá nhập)... ");
        var tongQuan = new List<PhieuNhapTongQuanXuatDong>
        {
            new() { Id = 21, MaPhieuNhap = "PN001", NgayNhapHang = new DateTime(2026, 11, 4, 8, 0, 0),
                MaNhaCungCap = "NCC01", TenNhaCungCap = "NCC A", NguoiTao = "Thủ kho", TongTienHang = 900000m,
                GiamGia = 20000m, ChiPhiKhac = 20000m, TongThanhToan = 900000m, DaThanhToan = 500000m, ConNo = 400000m,
                TrangThaiPhieuNhap = "Hoàn thành", TrangThaiThanhToan = "Thanh toán một phần" }
        };
        var chiTiet = new List<PhieuNhapChiTietXuatDong>
        {
            new() { PhieuNhapId = 21, MaPhieuNhap = "PN001", NgayNhapHang = tongQuan[0].NgayNhapHang,
                MaHang = "SP10", TenHang = "Phân bón A", DonViTinhNhap = "bao", SoLuongNhap = 10m,
                DonGiaNhap = 80000m, GiamGia = 20000m, ThanhTien = 780000m, TenNhaCungCap = "NCC A",
                NguoiNhap = "Thủ kho", GhiChu = "Nhập buổi sáng" },
            new() { PhieuNhapId = 21, MaPhieuNhap = "PN001", NgayNhapHang = tongQuan[0].NgayNhapHang,
                MaHang = "SP11", TenHang = "Phân bón B", DonViTinhNhap = "bao", SoLuongNhap = 2m,
                DonGiaNhap = 50000m, GiamGia = 0m, ThanhTien = 100000m, TenNhaCungCap = "NCC A",
                NguoiNhap = "Thủ kho" }
        };
        var tongHop = new List<PhieuNhapTongHopSanPhamDong>
        {
            new() { Stt = 1, MaHang = "SP10", TenHang = "Phân bón A", NhomHang = "Vật tư", DonViTinh = "bao",
                TongSoLuongNhap = 10m, TongTienNhap = 780000m }
        };
        var yeuCau = YeuCau(2, LoaiBaoCaoXuat.DayDu, true);
        var doiTuong = new ThongTinDoiTuongXuat
        {
            Id = 2, Ma = "NCC01", Ten = "NCC A", SoDienThoai = "0908333444",
            DiaChi = "Đà Lạt", LaKhachHang = false
        };

        using var wb = BaoCaoDoiTuongExcel.TaoPhieuNhapExcel(
            tongQuan, chiTiet, yeuCau, doiTuong, "VỰA HOA", "Thủ kho", "CN 1", tongHop);
        KiemTra(wb.Worksheets.Count == 3, "Phiếu nhập đầy đủ kèm tổng hợp phải có 3 sheet.");
        var donGian = wb.Worksheet("Danh sách phiếu nhập")!;
        var dong = TimDongTieuDe(donGian, "Mã phiếu nhập");
        KiemTra(donGian.Cell(dong, 3).GetString() == "Chi nhánh"
                && donGian.Cell(dong, 4).GetString() == "Nhà cung cấp"
                && donGian.Cell(dong, 5).GetString() == "Người lập"
                && donGian.Cell(dong, 9).GetString() == "Tổng cộng"
                && donGian.Cell(dong, 12).GetString() == "Trạng thái"
                && CoTatCaGiaTri(donGian, "PN001", "CN 1", "NCC A", "Thủ kho", "Thanh toán một phần"),
            "File phiếu nhập đơn giản sai.");
        KiemTra(donGian.Cell(dong + 2, 6).GetDouble() == 900000d
                && donGian.Cell(dong + 2, 7).GetDouble() == 20000d
                && donGian.Cell(dong + 2, 8).GetDouble() == 20000d
                && donGian.Cell(dong + 2, 9).GetDouble() == 900000d
                && donGian.Cell(dong + 2, 10).GetDouble() == 500000d
                && donGian.Cell(dong + 2, 11).GetDouble() == 400000d,
            "Tổng tiền hàng / giảm giá / chi phí khác / tổng cộng / thanh toán / còn nợ sai.");
        KiemTra(!CoTatCaGiaTri(donGian, "NCC B"), "Không được xuất phiếu của NCC khác.");
        KiemTra(donGian.AutoFilter.IsEnabled && donGian.SheetView.SplitRow == dong,
            "Sheet 1 phiếu nhập phải bật AutoFilter và đóng băng tiêu đề.");

        var chiTietSheet = wb.Worksheet("Chi tiết phiếu nhập")!;
        var dongCT = TimDongTieuDe(chiTietSheet, "Mã phiếu nhập");
        KiemTra(chiTietSheet.Cell(dongCT, 10).GetString() == "Giá nhập", "Cột giá nhập sai tiêu đề.");
        KiemTra(chiTietSheet.Cell(dongCT + 1, 10).GetDouble() == 78000d, "Giá nhập thực tế sau giảm giá sai.");
        KiemTra(chiTietSheet.AutoFilter.IsEnabled && chiTietSheet.SheetView.SplitRow == dongCT,
            "Sheet 2 phiếu nhập phải bật AutoFilter và đóng băng tiêu đề.");
        KiemTra(CoTatCaGiaTri(chiTietSheet, "SP10", "SP11", "Phân bón A", "Phân bón B", "Nhập buổi sáng"),
            "Phải xuất đủ các dòng sản phẩm của phiếu nhập, kèm người lập và ghi chú.");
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
            for (var cot = 1; cot <= 16; cot++)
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
