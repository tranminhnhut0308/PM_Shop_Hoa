using System;
using System.Collections.Generic;
using ClosedXML.Excel;
using ShopHoa.Models;
using ShopHoa.Services;

namespace ShopHoa.Tests;

internal static class BaoCaoCongNoKhachHangVerifier
{
    public static int Run()
    {
        var report = new BaoCaoCongNoKhachHang
        {
            MaKhachHang = "KH001",
            TenKhachHang = "Khách hàng kiểm thử",
            SoDienThoai = "0900000000",
            ChiNhanh = "Chi nhánh trung tâm",
            TuNgay = new DateTime(2026, 12, 1),
            DenNgay = new DateTime(2026, 12, 31),
            NoDauKy = 100m,
            PhatSinhNo = 250m,
            PhatSinhCo = 50m,
            GiaoDich = new List<BaoCaoCongNoKhachHangDong>
            {
                new() { ThoiGian = new DateTime(2026, 12, 2, 10, 0, 0), MaChungTu = "HD001", DienGiai = "Bán hàng", GhiNo = 250m, LaDongChungTu = true },
                new() { MaSanPham = "SP001", DienGiai = "Hoa kiểm thử", DonViTinh = "bó", SoLuong = 1m, DonGia = 250m, ThanhTien = 250m },
                new() { MaSanPham = "SP002", DienGiai = "Lá kiểm thử", DonViTinh = "cành", SoLuong = 2m, DonGia = 30m, GiamGia = 5m, ThanhTien = 55m },
                new() { MaSanPham = "SP003", DienGiai = "Nơ kiểm thử", DonViTinh = "cái", SoLuong = 3m, DonGia = 15m, ThanhTien = 45m },
                new() { ThoiGian = new DateTime(2026, 12, 3, 11, 0, 0), MaChungTu = "PT001", DienGiai = "Thanh toán công nợ", GhiCo = 50m, LaDongChungTu = true }
            }
        };

        if (report.NoCuoiKy != 300m)
            return Fail("Công thức nợ cuối kỳ không đúng.");

        using var workbook = BaoCaoKhachHangExcel.TaoWorkbookCongNoChiTiet(
            report,
            ThongTinTiem.TaoMacDinh(),
            "Chi nhánh trung tâm",
            "Người lập");

        if (workbook.Worksheets.Count != 1)
            return Fail($"Workbook của một khách hàng phải có 1 sheet, thực tế {workbook.Worksheets.Count}.");

        var detail = workbook.Worksheets.Worksheet("KH001");
        if (detail.Cell(3, 1).Value.ToString() != "Địa chỉ: 101 đường Trần Bình Trọng, NK, TPCT"
            || detail.Cell(4, 1).Value.ToString() != "Điện thoại: 0357 886 765")
        {
            return Fail("Thông tin cửa hàng chưa được đặt đúng tại A1-A4.");
        }
        if (detail.Cell(15, 1).Value.ToString() != "Thời gian"
            || detail.Cell(15, 11).Value.ToString() != "Ghi nợ"
            || detail.Cell(15, 12).Value.ToString() != "Ghi có")
        {
            return Fail("Thiếu hoặc sai tiêu đề bảng chi tiết công nợ.");
        }

        if (detail.Cell(11, 4).Value.ToString() != "Phát sinh tăng"
            || detail.Cell(11, 7).Value.ToString() != "Phát sinh giảm"
            || detail.Cell(11, 10).Value.ToString() != "Nợ cuối kỳ"
            || detail.Cell(12, 4).GetValue<decimal>() != 250m
            || detail.Cell(12, 7).GetValue<decimal>() != 50m
            || detail.Cell(12, 10).GetValue<decimal>() != 300m)
        {
            return Fail("Bảng tổng hợp tăng/giảm/cuối kỳ không đúng.");
        }

        if (detail.Cell(16, 11).GetValue<decimal>() != 250m
            || detail.Cell(17, 11).GetValue<decimal>() != 0m
            || detail.Cell(17, 2).Value.ToString() != "SP001"
            || detail.Cell(18, 2).Value.ToString() != "SP002"
            || detail.Cell(19, 2).Value.ToString() != "SP003"
            || detail.Cell(20, 12).GetValue<decimal>() != 50m)
        {
            return Fail("Thiếu chi tiết sản phẩm hoặc tiền ghi nợ/ghi có bị cộng trùng.");
        }

        if (detail.Cell(17, 10).GetValue<decimal>() != 250m
            || detail.Cell(18, 10).GetValue<decimal>() != 55m
            || detail.Cell(19, 10).GetValue<decimal>() != 45m
            || detail.Cell(20, 3).Value.ToString() != "Thanh toán công nợ")
        {
            return Fail("Sai dữ liệu thành tiền hoặc dòng thanh toán công nợ.");
        }

        Console.WriteLine("Báo cáo công nợ chi tiết khách hàng: công thức, bố cục, nhóm hóa đơn và không cộng trùng đạt.");
        return 0;
    }

    private static int Fail(string message)
    {
        Console.WriteLine("[Báo cáo công nợ khách hàng] " + message);
        return 1;
    }
}
