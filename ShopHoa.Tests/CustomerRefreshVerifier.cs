using Dapper;
using MySqlConnector;
using ShopHoa.Models;
using ShopHoa.Services;
using ShopHoa.ViewModels;

namespace ShopHoa.Tests;

internal static class CustomerRefreshVerifier
{
    public static async Task<int> RunAsync(string connectionString)
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();

        Session.SetCurrentUser(new NguoiDung
        {
            Id = 1,
            TenDangNhap = "tester",
            HoTen = "Customer Refresh Verifier",
            ChiNhanhId = 1,
            MaVaiTro = Quyen.QuanTri
        });

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var customerCode = $"TEST01_{suffix}";
        var customerName = $"Test 01 ({suffix})";
        var product = await connection.QueryFirstAsync(
            """
            SELECT id, ma_san_pham, ten_san_pham, gia_ban,
                   COALESCE(ton_kho_excel, 0) AS TonKho
            FROM san_pham
            WHERE COALESCE(ton_kho_excel, 0) >= 1
            ORDER BY id
            LIMIT 1;
            """);
        var productId = (uint)product.id;
        var originalStock = (decimal)product.TonKho;

        uint customerId = 0;
        uint invoiceId = 0;
        string invoiceCode = "";

        try
        {
            await connection.ExecuteAsync(
                """
                INSERT INTO khach_hang
                    (ma_khach_hang, ten_khach_hang, so_dien_thoai, trang_thai,
                     so_du_tra_truoc, ngay_tao, ngay_cap_nhat)
                VALUES
                    (@Ma, @Ten, '0988000001', 1, 0, NOW(), NOW());
                """,
                new { Ma = customerCode, Ten = customerName });
            customerId = await connection.ExecuteScalarAsync<uint>(
                "SELECT id FROM khach_hang WHERE ma_khach_hang = @Ma;",
                new { Ma = customerCode });

            await connection.ExecuteAsync(
                """
                INSERT INTO lich_su_cong_no_khach_hang
                    (khach_hang_id, chi_nhanh_id, loai_giao_dich, loai_chung_tu,
                     ma_chung_tu, ghi_no, ghi_co, so_du, thoi_gian, ghi_chu)
                VALUES
                    (@Kh, 1, 'GHI_NO_DAU_KY', 'HOA_DON', @Ma, 387000, 0, 387000,
                     NOW(), 'Test 01 - công nợ ban đầu');
                """,
                new { Kh = customerId, Ma = $"OPEN_{suffix}" });

            await connection.ExecuteAsync(
                "UPDATE san_pham SET ton_kho_excel = 10 WHERE id = @Id;",
                new { Id = productId });
            await connection.ExecuteAsync(
                "UPDATE ton_kho SET so_luong_ton = 10 WHERE san_pham_id = @Id AND chi_nhanh_id = 1;",
                new { Id = productId });

            var db = new DatabaseService();
            var receipt = await db.TaoHoaDonBanHangAsync(
                [
                    new SaleCartItem
                    {
                        SanPham = new SanPham
                        {
                            Id = productId,
                            MaSanPham = (string)product.ma_san_pham,
                            TenSanPham = (string)product.ten_san_pham,
                            GiaBan = 70_000m,
                            TonKho = 10m
                        },
                        SoLuong = 1,
                        DonGia = 70_000m
                    }
                ],
                new KhachHang
                {
                    Id = customerId,
                    MaKhachHang = customerCode,
                    TenKhachHang = customerName
                },
                discount: 0m,
                tienKhachDua: 500_000m,
                phuongThucThanhToan: "TIEN_MAT");

            invoiceId = receipt.HoaDonId;
            invoiceCode = receipt.MaHoaDon;

            Check(receipt.TongNo == -43_000m,
                $"Công nợ sau thanh toán phải -43.000đ, thực tế {receipt.TongNo:N0}đ.");

            var reopenedDb = new DatabaseService();
            var customer = await reopenedDb.GetKhachHangByIdAsync(customerId);
            Check(customer?.NoHienTai == -43_000m,
                $"Trang khách hàng phải đọc -43.000đ, thực tế {customer?.NoHienTai:N0}đ.");

            var history = await reopenedDb.GetLichSuMuaHangCuaKhachHangAsync(customerId);
            Check(history.Any(x => x.MaHoaDon == invoiceCode),
                $"Lịch sử phải chứa hóa đơn {invoiceCode}.");

            var timeline = await reopenedDb.GetCustomerDebtTimelineAsync(
                customerId, null, null, null, 1, 20, allowSyncCheck: false);
            Check(timeline.Summary.CongNoHienTai == -43_000m,
                $"Timeline phải có công nợ -43.000đ, thực tế {timeline.Summary.CongNoHienTai:N0}đ.");
            Check(timeline.Rows.Any(x => x.MaGiaoDich == invoiceCode),
                $"Timeline phải chứa hóa đơn {invoiceCode}.");

            var stats = await reopenedDb.GetThongKeMuaHangCuaKhachHangAsync(customerId);
            Check(stats.TongTienDaMua == 70_000m && stats.SoHoaDon == 1,
                $"Thống kê phải 70.000đ / 1 hóa đơn, thực tế {stats.TongTienDaMua:N0}đ / {stats.SoHoaDon}.");

            Console.WriteLine(
                $"PASS Test 01: nợ 387.000đ → hóa đơn 70.000đ → trả 500.000đ → "
                + $"đọc lại -43.000đ, lịch sử {invoiceCode}, tổng mua 70.000đ.");
            return 0;
        }
        finally
        {
            try
            {
                if (invoiceId > 0)
                {
                    await connection.ExecuteAsync(
                        "DELETE FROM chi_tiet_hoa_don_ban_hang WHERE hoa_don_id = @Id;",
                        new { Id = invoiceId });
                    await connection.ExecuteAsync(
                        "DELETE FROM phieu_chi WHERE hoa_don_ban_hang_id = @Id;",
                        new { Id = invoiceId });
                    await connection.ExecuteAsync(
                        "DELETE FROM thanh_toan WHERE hoa_don_id = @Id;",
                        new { Id = invoiceId });
                    await connection.ExecuteAsync(
                        "DELETE FROM lich_su_nhap_xuat_kho WHERE ma_chung_tu = @Ma;",
                        new { Ma = invoiceCode });
                    await connection.ExecuteAsync(
                        "DELETE FROM hoa_don_ban_hang WHERE id = @Id;",
                        new { Id = invoiceId });
                }

                if (customerId > 0)
                {
                    await connection.ExecuteAsync(
                        "DELETE FROM lich_su_tra_truoc_khach_hang WHERE khach_hang_id = @Id;",
                        new { Id = customerId });
                    await connection.ExecuteAsync(
                        "DELETE FROM lich_su_snapshot_cong_no_khach_hang WHERE khach_hang_id = @Id;",
                        new { Id = customerId });
                    await connection.ExecuteAsync(
                        "DELETE FROM lich_su_cong_no_khach_hang WHERE khach_hang_id = @Id;",
                        new { Id = customerId });
                    await connection.ExecuteAsync(
                        "DELETE FROM khach_hang WHERE id = @Id;",
                        new { Id = customerId });
                }

                await connection.ExecuteAsync(
                    "UPDATE san_pham SET ton_kho_excel = @Ton WHERE id = @Id;",
                    new { Ton = originalStock, Id = productId });
                await connection.ExecuteAsync(
                    "UPDATE ton_kho SET so_luong_ton = @Ton WHERE san_pham_id = @Id AND chi_nhanh_id = 1;",
                    new { Ton = originalStock, Id = productId });
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Cleanup Test 01 failed: {ex.Message}");
            }
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
