using System;
using System.Collections.Generic;
using System.Linq;
using ClosedXML.Excel;
using ShopHoa.Helpers;
using ShopHoa.Models;

namespace ShopHoa.Services;

/// <summary>
/// Dựng file Excel báo cáo riêng cho MỘT khách hàng / nhà cung cấp (Issue #146).
/// Mọi dữ liệu truyền vào đã được DatabaseService lọc theo Id của đối tượng đang chọn.
/// </summary>
public static class BaoCaoDoiTuongExcel
{
    public static XLWorkbook TaoHoaDonExcel(
        IReadOnlyList<HoaDonTongQuanXuatDong> tongQuan,
        IReadOnlyList<HoaDonChiTietXuatDong> chiTiet,
        YeuCauXuatDoiTuong yeuCau,
        ThongTinDoiTuongXuat doiTuong,
        string? tenCuaHang = null,
        string? nguoiXuat = null,
        string? chiNhanh = null)
    {
        var wb = new XLWorkbook();

        if (yeuCau.LoaiBaoCao != LoaiBaoCaoXuat.ChiTiet)
            GhiHoaDonDonGian(wb, tongQuan, yeuCau, doiTuong, tenCuaHang, nguoiXuat, chiNhanh);

        if (yeuCau.LoaiBaoCao != LoaiBaoCaoXuat.TongQuan)
            GhiHoaDonChiTiet(wb, chiTiet, yeuCau, doiTuong, tenCuaHang, nguoiXuat);

        return wb;
    }

    public static XLWorkbook TaoPhieuNhapExcel(
        IReadOnlyList<PhieuNhapTongQuanXuatDong> tongQuan,
        IReadOnlyList<PhieuNhapChiTietXuatDong> chiTiet,
        YeuCauXuatDoiTuong yeuCau,
        ThongTinDoiTuongXuat doiTuong,
        string? tenCuaHang = null,
        string? nguoiXuat = null,
        string? chiNhanh = null)
    {
        var wb = new XLWorkbook();

        if (yeuCau.LoaiBaoCao != LoaiBaoCaoXuat.ChiTiet)
            GhiPhieuNhapDonGian(wb, tongQuan, yeuCau, doiTuong, tenCuaHang, nguoiXuat, chiNhanh);

        if (yeuCau.LoaiBaoCao != LoaiBaoCaoXuat.TongQuan)
            GhiPhieuNhapChiTiet(wb, chiTiet, yeuCau, doiTuong, tenCuaHang, nguoiXuat);

        return wb;
    }

    public static XLWorkbook TaoCongNoExcel(
        IReadOnlyList<SnapshotCongNo> snapshots,
        YeuCauXuatDoiTuong yeuCau,
        ThongTinDoiTuongXuat doiTuong,
        string? tenCuaHang = null,
        string? chiNhanh = null,
        string? diaChiCuaHang = null,
        string? soDienThoaiCuaHang = null,
        string? nguoiXuat = null)
    {
        var wb = new XLWorkbook();

        if (yeuCau.LoaiBaoCao != LoaiBaoCaoXuat.TongQuan)
            GhiCongNoChiTiet(wb, snapshots, yeuCau, doiTuong, tenCuaHang, chiNhanh,
                diaChiCuaHang, soDienThoaiCuaHang, nguoiXuat);

        if (yeuCau.LoaiBaoCao != LoaiBaoCaoXuat.ChiTiet)
            GhiCongNoDonGian(wb, snapshots, yeuCau, doiTuong, tenCuaHang, nguoiXuat);

        return wb;
    }

    // =====================================================================
    // HÓA ĐƠN
    // =====================================================================

    private static void GhiHoaDonDonGian(
        XLWorkbook wb,
        IReadOnlyList<HoaDonTongQuanXuatDong> items,
        YeuCauXuatDoiTuong yeuCau,
        ThongTinDoiTuongXuat doiTuong,
        string? tenCuaHang,
        string? nguoiXuat,
        string? chiNhanh)
    {
        var ws = wb.Worksheets.Add("Hóa đơn");
        string[] tieuDe =
        [
            "Mã hóa đơn", "Thời gian", "Chi nhánh", "Khách hàng",
            "Người lập", "Tổng cộng", "Trạng thái"
        ];

        var dongHeader = ExcelHelper.GhiHeaderBaoCao(
            ws,
            $"DANH SÁCH HÓA ĐƠN - {doiTuong.Ten.ToUpperInvariant()}",
            $"{yeuCau.MoTaKhoangThoiGian} | Mã khách hàng: {doiTuong.Ma}",
            DateTime.Now, tenCuaHang, nguoiXuat, tieuDe.Length);
        ExcelHelper.GhiTieuDeCot(ws, dongHeader, tieuDe);

        var dong = dongHeader + 1;
        decimal tongCong = 0m;
        foreach (var hd in items)
        {
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 1), hd.MaHoaDon, XLAlignmentHorizontalValues.Center);
            ExcelHelper.GhiO_NgayGio(ws.Cell(dong, 2), hd.NgayLapHoaDon);
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 3), chiNhanh ?? "", XLAlignmentHorizontalValues.Center);
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 4), hd.TenKhachHang);
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 5), hd.NguoiTao);
            ExcelHelper.GhiO_Tien(ws.Cell(dong, 6), hd.TongThanhToan, hienThiVnd: true);
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 7), TrangThaiHoaDon(hd), XLAlignmentHorizontalValues.Center);

            if (!hd.LaHoaDonDaHuy)
                tongCong += hd.TongThanhToan;
            dong++;
        }

        GhiTongCong(ws, dong, tieuDe.Length, 6, tongCong, "TỔNG CỘNG");
        ExcelHelper.HoanThienTrang(ws, dongHeader, dong, tieuDe.Length);
        ExcelHelper.ThietLapTrangIn(ws, XLPageOrientation.Landscape);
    }

    private static void GhiHoaDonChiTiet(
        XLWorkbook wb,
        IReadOnlyList<HoaDonChiTietXuatDong> items,
        YeuCauXuatDoiTuong yeuCau,
        ThongTinDoiTuongXuat doiTuong,
        string? tenCuaHang,
        string? nguoiXuat)
    {
        var ws = wb.Worksheets.Add("Chi tiết hóa đơn");
        var coGhiChu = yeuCau.BaoGomGhiChu;
        var tieuDe = TaoTieuDeChiTiet(coGhiChu);

        var dongHeader = ExcelHelper.GhiHeaderBaoCao(
            ws,
            $"CHI TIẾT HÓA ĐƠN - {doiTuong.Ten.ToUpperInvariant()}",
            $"{yeuCau.MoTaKhoangThoiGian} | Mã khách hàng: {doiTuong.Ma}",
            DateTime.Now, tenCuaHang, nguoiXuat, tieuDe.Length);
        ExcelHelper.GhiTieuDeCot(ws, dongHeader, tieuDe);

        var dong = dongHeader + 1;
        decimal tongCong = 0m;
        decimal tongSoLuong = 0m;

        foreach (var nhom in items.GroupBy(x => x.MaHoaDon))
        {
            var dongNhom = nhom.First();
            GhiDongNhom(ws, dong, tieuDe.Length,
                $"HÓA ĐƠN {nhom.Key}  |  {dongNhom.NgayLapHoaDon:dd/MM/yyyy HH:mm}  |  {dongNhom.TenKhachHang}");
            dong++;

            decimal tienNhom = 0m, slNhom = 0m;
            foreach (var ct in nhom)
            {
                GhiDongHangChiTiet(ws, dong, tieuDe.Length, coGhiChu,
                    ct.NgayLapHoaDon, ct.MaHoaDon, "Bán hàng", ct.MaHang, ct.TenHang,
                    ct.DonViTinh, ct.SoLuong, ct.DonGiaBan, ct.GiamGia, ct.ThanhTien, ct.GhiChu,
                    ct.LaHoaDonDaHuy);

                if (!ct.LaHoaDonDaHuy)
                {
                    tienNhom += ct.ThanhTien;
                    slNhom += ct.SoLuong;
                }
                dong++;
            }

            GhiTongNhom(ws, dong, tieuDe.Length, tienNhom, slNhom);
            dong++;

            tongCong += tienNhom;
            tongSoLuong += slNhom;
        }

        GhiTongCong(ws, dong, tieuDe.Length, 12, tongCong, $"TỔNG CỘNG ({tongSoLuong:N0} SL)");
        ExcelHelper.HoanThienTrang(ws, dongHeader, dong, tieuDe.Length, batAutoFilter: false);
        ExcelHelper.ThietLapTrangIn(ws, XLPageOrientation.Landscape);
    }

    // =====================================================================
    // PHIẾU NHẬP
    // =====================================================================

    private static void GhiPhieuNhapDonGian(
        XLWorkbook wb,
        IReadOnlyList<PhieuNhapTongQuanXuatDong> items,
        YeuCauXuatDoiTuong yeuCau,
        ThongTinDoiTuongXuat doiTuong,
        string? tenCuaHang,
        string? nguoiXuat,
        string? chiNhanh)
    {
        var ws = wb.Worksheets.Add("Phiếu nhập");
        string[] tieuDe =
        [
            "Mã phiếu nhập", "Thời gian", "Chi nhánh", "Nhà cung cấp",
            "Người lập", "Tổng cộng", "Trạng thái"
        ];

        var dongHeader = ExcelHelper.GhiHeaderBaoCao(
            ws,
            $"DANH SÁCH PHIẾU NHẬP - {doiTuong.Ten.ToUpperInvariant()}",
            $"{yeuCau.MoTaKhoangThoiGian} | Mã nhà cung cấp: {doiTuong.Ma}",
            DateTime.Now, tenCuaHang, nguoiXuat, tieuDe.Length);
        ExcelHelper.GhiTieuDeCot(ws, dongHeader, tieuDe);

        var dong = dongHeader + 1;
        decimal tongCong = 0m;
        foreach (var pn in items)
        {
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 1), pn.MaPhieuNhap, XLAlignmentHorizontalValues.Center);
            ExcelHelper.GhiO_NgayGio(ws.Cell(dong, 2), pn.NgayNhapHang);
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 3), chiNhanh ?? "", XLAlignmentHorizontalValues.Center);
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 4), pn.TenNhaCungCap);
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 5), pn.NguoiTao);
            ExcelHelper.GhiO_Tien(ws.Cell(dong, 6), pn.TongThanhToan, hienThiVnd: true);
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 7), pn.TrangThaiPhieuNhap, XLAlignmentHorizontalValues.Center);

            if (!pn.LaPhieuDaHuy)
                tongCong += pn.TongThanhToan;
            dong++;
        }

        GhiTongCong(ws, dong, tieuDe.Length, 6, tongCong, "TỔNG CỘNG");
        ExcelHelper.HoanThienTrang(ws, dongHeader, dong, tieuDe.Length);
        ExcelHelper.ThietLapTrangIn(ws, XLPageOrientation.Landscape);
    }

    private static void GhiPhieuNhapChiTiet(
        XLWorkbook wb,
        IReadOnlyList<PhieuNhapChiTietXuatDong> items,
        YeuCauXuatDoiTuong yeuCau,
        ThongTinDoiTuongXuat doiTuong,
        string? tenCuaHang,
        string? nguoiXuat)
    {
        var ws = wb.Worksheets.Add("Chi tiết hàng nhập");
        var coGhiChu = yeuCau.BaoGomGhiChu;
        var tieuDe = TaoTieuDeChiTiet(coGhiChu);

        var dongHeader = ExcelHelper.GhiHeaderBaoCao(
            ws,
            $"CHI TIẾT HÀNG NHẬP - {doiTuong.Ten.ToUpperInvariant()}",
            $"{yeuCau.MoTaKhoangThoiGian} | Mã nhà cung cấp: {doiTuong.Ma}",
            DateTime.Now, tenCuaHang, nguoiXuat, tieuDe.Length);
        ExcelHelper.GhiTieuDeCot(ws, dongHeader, tieuDe);

        var dong = dongHeader + 1;
        decimal tongCong = 0m;
        decimal tongSoLuong = 0m;

        foreach (var nhom in items.GroupBy(x => x.MaPhieuNhap))
        {
            var dongNhom = nhom.First();
            GhiDongNhom(ws, dong, tieuDe.Length,
                $"PHIẾU NHẬP {nhom.Key}  |  {dongNhom.NgayNhapHang:dd/MM/yyyy HH:mm}  |  {dongNhom.TenNhaCungCap}");
            dong++;

            decimal tienNhom = 0m, slNhom = 0m;
            foreach (var ct in nhom)
            {
                GhiDongHangChiTiet(ws, dong, tieuDe.Length, coGhiChu,
                    ct.NgayNhapHang, ct.MaPhieuNhap, "Nhập hàng", ct.MaHang, ct.TenHang,
                    ct.DonViTinhNhap, ct.SoLuongNhap, ct.DonGiaNhap, ct.GiamGia, ct.ThanhTien, "",
                    ct.LaPhieuDaHuy);

                if (!ct.LaPhieuDaHuy)
                {
                    tienNhom += ct.ThanhTien;
                    slNhom += ct.SoLuongNhap;
                }
                dong++;
            }

            GhiTongNhom(ws, dong, tieuDe.Length, tienNhom, slNhom);
            dong++;

            tongCong += tienNhom;
            tongSoLuong += slNhom;
        }

        GhiTongCong(ws, dong, tieuDe.Length, 12, tongCong, $"TỔNG CỘNG ({tongSoLuong:N0} SL)");
        ExcelHelper.HoanThienTrang(ws, dongHeader, dong, tieuDe.Length, batAutoFilter: false);
        ExcelHelper.ThietLapTrangIn(ws, XLPageOrientation.Landscape);
    }

    // =====================================================================
    // CÔNG NỢ (dùng snapshot của Issue #142)
    // =====================================================================

    private static void GhiCongNoChiTiet(
        XLWorkbook wb,
        IReadOnlyList<SnapshotCongNo> snapshots,
        YeuCauXuatDoiTuong yeuCau,
        ThongTinDoiTuongXuat doiTuong,
        string? tenCuaHang,
        string? chiNhanh,
        string? diaChiCuaHang,
        string? soDienThoaiCuaHang,
        string? nguoiXuat)
    {
        var ws = wb.Worksheets.Add("Công nợ chi tiết");
        var tongHop = TongHopCongNoKy.TuSnapshot(snapshots);
        var coGhiChu = yeuCau.BaoGomGhiChu;

        var dong = 1;
        GhiDongThongTin(ws, dong++, (tenCuaHang ?? "VỰA HOA NHÀ HUY").ToUpperInvariant(), bold: true, size: 12);
        GhiDongThongTin(ws, dong++, $"Chi nhánh: {chiNhanh ?? "Chi nhánh 1"}");
        GhiDongThongTin(ws, dong++, $"Địa chỉ: {diaChiCuaHang ?? "—"}    SĐT: {soDienThoaiCuaHang ?? "—"}");

        var tieuDeBaoCao = doiTuong.LaKhachHang
            ? "CÔNG NỢ CHI TIẾT KHÁCH HÀNG"
            : "CÔNG NỢ CHI TIẾT NHÀ CUNG CẤP";
        GhiDongThongTin(ws, dong++, tieuDeBaoCao, bold: true, size: 15, mau: ExcelHelper.MauChuDao);
        GhiDongThongTin(ws, dong++, $"Khoảng thời gian: {yeuCau.MoTaKhoangThoiGian}");
        GhiDongThongTin(ws, dong++,
            $"Người xuất: {nguoiXuat ?? "Hệ thống"}   |   Ngày xuất: {DateTime.Now:dd/MM/yyyy HH:mm}");
        dong++;

        GhiDongThongTin(ws, dong++, $"Tên {doiTuong.TieuDeDoiTuong}: {doiTuong.Ten}", bold: true);
        GhiDongThongTin(ws, dong++, $"Mã {doiTuong.TieuDeDoiTuong}: {doiTuong.Ma}");
        GhiDongThongTin(ws, dong++, $"Số điện thoại: {(string.IsNullOrWhiteSpace(doiTuong.SoDienThoai) ? "—" : doiTuong.SoDienThoai)}");
        if (!string.IsNullOrWhiteSpace(doiTuong.DiaChi))
            GhiDongThongTin(ws, dong++, $"Địa chỉ: {doiTuong.DiaChi}");
        dong++;

        var oTongQuan = ws.Cell(dong, 1);
        oTongQuan.Value = "TỔNG QUAN CÔNG NỢ";
        oTongQuan.Style.Font.Bold = true;
        oTongQuan.Style.Font.FontColor = XLColor.FromHtml(ExcelHelper.MauChuDao);
        dong++;

        GhiCapGiaTri(ws, dong++, "Nợ đầu kỳ", tongHop.NoDauKy);
        GhiCapGiaTri(ws, dong++, "Phát sinh tăng", tongHop.PhatSinhTang);
        GhiCapGiaTri(ws, dong++, "Phát sinh giảm", tongHop.PhatSinhGiam);
        GhiCapGiaTri(ws, dong++, "Nợ cuối kỳ", tongHop.NoCuoiKy, nhanDam: true);
        GhiCapGiaTri(ws, dong++, "Số dư trả trước", tongHop.SoDuTraTruoc);
        dong++;

        var tieuDe = coGhiChu
            ? new[]
            {
                "Thời gian", "Mã", "Diễn giải", "DVT", "SL", "Đơn giá", "Giảm giá",
                "VAT", "Giá bán/trả", "Thành tiền", "Ghi chú"
            }
            : new[]
            {
                "Thời gian", "Mã", "Diễn giải", "DVT", "SL", "Đơn giá", "Giảm giá",
                "VAT", "Giá bán/trả", "Thành tiền"
            };
        var soCotBang = tieuDe.Length;
        var dongBang = dong;
        ExcelHelper.GhiTieuDeCot(ws, dongBang, tieuDe);
        dong++;

        foreach (var row in snapshots
                     .OrderBy(x => x.ThoiGian)
                     .ThenBy(x => x.MaChungTu, StringComparer.Ordinal))
        {
            ExcelHelper.GhiO_NgayGio(ws.Cell(dong, 1), row.ThoiGian);
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 2), row.MaChungTu, XLAlignmentHorizontalValues.Center);
            var dienGiai = row.LoaiGiaoDichHienThi;
            if (!row.LaHoaDon && !string.IsNullOrWhiteSpace(row.NguonTienThanhToan))
                dienGiai += $" ({row.NguonTienHienThi})";
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 3), dienGiai);
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 4), "—", XLAlignmentHorizontalValues.Center);
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 5), "—", XLAlignmentHorizontalValues.Center);
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 6), "—", XLAlignmentHorizontalValues.Center);
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 7), "—", XLAlignmentHorizontalValues.Center);
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 8), "—", XLAlignmentHorizontalValues.Center);
            var giaTri = row.LaHoaDon ? row.TongTienHoaDon : row.SoTienThanhToan;
            ExcelHelper.GhiO_Tien(ws.Cell(dong, 9), giaTri, hienThiVnd: true);
            ExcelHelper.GhiO_Tien(ws.Cell(dong, 10), giaTri, hienThiVnd: true);
            if (coGhiChu)
                ExcelHelper.GhiO_Chu(ws.Cell(dong, 11), $"Dư nợ sau: {row.CongNoSau:N0} đ");
            dong++;
        }

        GhiTongCong(ws, dong, soCotBang, 10, tongHop.PhatSinhTang + tongHop.PhatSinhGiam, "TỔNG PHÁT SINH");
        dong += 2;

        ws.Cell(dong, 2).Value = "Người lập biểu";
        ws.Cell(dong, 8).Value = "Đại diện cửa hàng";
        ws.Range(dong, 2, dong, 3).Merge();
        ws.Range(dong, 8, dong, 9).Merge();
        ws.Range(dong, 2, dong, soCotBang).Style.Font.Bold = true;

        ExcelHelper.HoanThienTrang(ws, dongBang, dong, soCotBang, batAutoFilter: false);
        ExcelHelper.ThietLapTrangIn(ws, XLPageOrientation.Landscape);
    }

    private static void GhiCongNoDonGian(
        XLWorkbook wb,
        IReadOnlyList<SnapshotCongNo> snapshots,
        YeuCauXuatDoiTuong yeuCau,
        ThongTinDoiTuongXuat doiTuong,
        string? tenCuaHang,
        string? nguoiXuat)
    {
        var ws = wb.Worksheets.Add("Công nợ");
        var tenCotDu = doiTuong.LaKhachHang ? "Dư nợ khách hàng" : "Dư nợ nhà cung cấp";
        string[] tieuDe = ["Mã phiếu", "Thời gian", "Loại", "Giá trị", tenCotDu];

        var dongHeader = ExcelHelper.GhiHeaderBaoCao(
            ws,
            $"CÔNG NỢ {doiTuong.TieuDeDoiTuong.ToUpperInvariant()} - {doiTuong.Ten.ToUpperInvariant()}",
            $"{yeuCau.MoTaKhoangThoiGian} | Mã: {doiTuong.Ma}",
            DateTime.Now, tenCuaHang, nguoiXuat, tieuDe.Length);
        ExcelHelper.GhiTieuDeCot(ws, dongHeader, tieuDe);

        var dong = dongHeader + 1;
        foreach (var row in snapshots
                     .OrderBy(x => x.ThoiGian)
                     .ThenBy(x => x.MaChungTu, StringComparer.Ordinal))
        {
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 1), row.MaChungTu, XLAlignmentHorizontalValues.Center);
            ExcelHelper.GhiO_NgayGio(ws.Cell(dong, 2), row.ThoiGian);
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 3), row.LoaiGiaoDichHienThi, XLAlignmentHorizontalValues.Center);
            var giaTri = row.LaHoaDon ? row.TongTienHoaDon : row.SoTienThanhToan;
            ExcelHelper.GhiO_Tien(ws.Cell(dong, 4), giaTri, hienThiVnd: true);
            ExcelHelper.GhiO_Tien(ws.Cell(dong, 5), row.CongNoSau, hienThiVnd: true);
            dong++;
        }

        ExcelHelper.HoanThienTrang(ws, dongHeader, dong, tieuDe.Length);
        ExcelHelper.ThietLapTrangIn(ws, XLPageOrientation.Landscape);
    }

    // =====================================================================
    // TIỆN ÍCH GHI Ô
    // =====================================================================

    private static string[] TaoTieuDeChiTiet(bool coGhiChu)
    {
        var tieuDe = new List<string>
        {
            "Thời gian", "Mã hóa đơn", "Loại", "Mã hàng", "Tên hàng", "DVT", "SL",
            "Đơn giá", "Giảm giá", "VAT", "Giá bán/trả", "Thành tiền"
        };
        if (coGhiChu)
            tieuDe.Add("Ghi chú");
        return [.. tieuDe];
    }

    private static string TrangThaiHoaDon(HoaDonTongQuanXuatDong hd)
        => hd.LaHoaDonDaHuy ? "Đã hủy" : $"{hd.TrangThaiHoaDon} / {hd.TrangThaiThanhToan}";

    private static void GhiDongHangChiTiet(
        IXLWorksheet ws, int dong, int soCot, bool coGhiChu,
        DateTime thoiGian, string maChungTu, string loai, string maHang, string tenHang,
        string dvt, decimal soLuong, decimal donGia, decimal giamGia, decimal thanhTien,
        string ghiChu, bool daHuy)
    {
        ExcelHelper.GhiO_NgayGio(ws.Cell(dong, 1), thoiGian);
        ExcelHelper.GhiO_Chu(ws.Cell(dong, 2), maChungTu, XLAlignmentHorizontalValues.Center);
        ExcelHelper.GhiO_Chu(ws.Cell(dong, 3), loai, XLAlignmentHorizontalValues.Center);
        ExcelHelper.GhiO_Chu(ws.Cell(dong, 4), maHang, XLAlignmentHorizontalValues.Center);
        ExcelHelper.GhiO_Chu(ws.Cell(dong, 5), tenHang);
        ExcelHelper.GhiO_Chu(ws.Cell(dong, 6), dvt, XLAlignmentHorizontalValues.Center);
        ExcelHelper.GhiO_SoLuong(ws.Cell(dong, 7), soLuong);
        ExcelHelper.GhiO_Tien(ws.Cell(dong, 8), donGia);
        ExcelHelper.GhiO_Tien(ws.Cell(dong, 9), giamGia);
        ExcelHelper.GhiO_Chu(ws.Cell(dong, 10), "—", XLAlignmentHorizontalValues.Center);
        ExcelHelper.GhiO_Tien(ws.Cell(dong, 11), donGia);
        ExcelHelper.GhiO_Tien(ws.Cell(dong, 12), thanhTien, hienThiVnd: true);
        if (coGhiChu)
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 13), daHuy ? $"Đã hủy. {ghiChu}" : ghiChu);

        if (daHuy)
            ws.Range(dong, 1, dong, soCot).Style.Font.FontColor = XLColor.FromHtml("#9CA3AF");
    }

    private static void GhiDongNhom(IXLWorksheet ws, int dong, int soCot, string noiDung)
    {
        var o = ws.Cell(dong, 1);
        o.Value = noiDung;
        o.Style.Font.Bold = true;
        o.Style.Font.FontColor = XLColor.FromHtml(ExcelHelper.MauChuDao);
        o.Style.Fill.BackgroundColor = XLColor.FromHtml(ExcelHelper.MauNenNhe);
        ws.Range(dong, 1, dong, soCot).Merge();
        ws.Row(dong).Height = 20;
    }

    private static void GhiTongNhom(IXLWorksheet ws, int dong, int soCot, decimal tien, decimal soLuong)
    {
        var o = ws.Cell(dong, 1);
        o.Value = "Tổng chứng từ";
        o.Style.Font.Bold = true;
        o.Style.Font.Italic = true;
        ExcelHelper.GhiO_SoLuong(ws.Cell(dong, 7), soLuong);
        ExcelHelper.GhiO_Tien(ws.Cell(dong, 12), tien, hienThiVnd: true);
        var range = ws.Range(dong, 1, dong, soCot);
        range.Style.Fill.BackgroundColor = XLColor.FromHtml(ExcelHelper.MauNenThe);
        range.Style.Font.Bold = true;
    }

    private static void GhiTongCong(
        IXLWorksheet ws, int dong, int soCot, int cotTien, decimal tongTien, string nhan)
    {
        var o = ws.Cell(dong, 1);
        o.Value = nhan;
        ExcelHelper.GhiO_Tien(ws.Cell(dong, cotTien), tongTien, hienThiVnd: true);
        ExcelHelper.DinhDangDongTongCong(ws, dong, 1, soCot);
    }

    private static void GhiDongThongTin(
        IXLWorksheet ws, int dong, string noiDung,
        bool bold = false, double size = 11, string? mau = null)
    {
        var o = ws.Cell(dong, 1);
        o.Value = noiDung;
        o.Style.Font.Bold = bold;
        o.Style.Font.FontSize = size;
        if (!string.IsNullOrWhiteSpace(mau))
            o.Style.Font.FontColor = XLColor.FromHtml(mau);
    }

    private static void GhiCapGiaTri(
        IXLWorksheet ws, int dong, string nhan, decimal giaTri, bool nhanDam = false)
    {
        var o = ws.Cell(dong, 1);
        o.Value = nhan;
        o.Style.Font.Bold = nhanDam;
        ExcelHelper.GhiO_Tien(ws.Cell(dong, 2), giaTri, hienThiVnd: true);
        if (nhanDam)
            ws.Cell(dong, 2).Style.Font.Bold = true;
    }
}
