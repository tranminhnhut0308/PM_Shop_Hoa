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
        string? chiNhanh = null,
        IReadOnlyList<HoaDonTongHopSanPhamDong>? tongHopSanPham = null)
    {
        var wb = new XLWorkbook();

        if (yeuCau.LoaiBaoCao != LoaiBaoCaoXuat.ChiTiet)
            GhiHoaDonDonGian(wb, tongQuan, yeuCau, doiTuong, tenCuaHang, nguoiXuat, chiNhanh);

        if (yeuCau.LoaiBaoCao != LoaiBaoCaoXuat.TongQuan)
            GhiHoaDonChiTiet(wb, chiTiet, yeuCau, doiTuong, tenCuaHang, nguoiXuat);

        if (yeuCau.LoaiBaoCao == LoaiBaoCaoXuat.DayDu && tongHopSanPham is { Count: > 0 })
            GhiHoaDonTongHop(wb, tongHopSanPham, yeuCau, doiTuong, tenCuaHang, nguoiXuat);

        return wb;
    }

    public static XLWorkbook TaoPhieuNhapExcel(
        IReadOnlyList<PhieuNhapTongQuanXuatDong> tongQuan,
        IReadOnlyList<PhieuNhapChiTietXuatDong> chiTiet,
        YeuCauXuatDoiTuong yeuCau,
        ThongTinDoiTuongXuat doiTuong,
        string? tenCuaHang = null,
        string? nguoiXuat = null,
        string? chiNhanh = null,
        IReadOnlyList<PhieuNhapTongHopSanPhamDong>? tongHopSanPham = null)
    {
        var wb = new XLWorkbook();

        if (yeuCau.LoaiBaoCao != LoaiBaoCaoXuat.ChiTiet)
            GhiPhieuNhapDonGian(wb, tongQuan, yeuCau, doiTuong, tenCuaHang, nguoiXuat, chiNhanh);

        if (yeuCau.LoaiBaoCao != LoaiBaoCaoXuat.TongQuan)
            GhiPhieuNhapChiTiet(wb, chiTiet, yeuCau, doiTuong, tenCuaHang, nguoiXuat);

        if (yeuCau.LoaiBaoCao == LoaiBaoCaoXuat.DayDu && tongHopSanPham is { Count: > 0 })
            GhiPhieuNhapTongHop(wb, tongHopSanPham, yeuCau, doiTuong, tenCuaHang, nguoiXuat);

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
        var tongHop = TongHopCongNoKy.TuSnapshot(snapshots);

        if (yeuCau.LoaiBaoCao != LoaiBaoCaoXuat.TongQuan)
            GhiCongNoChiTiet(wb, snapshots, tongHop, yeuCau, doiTuong, tenCuaHang, chiNhanh,
                diaChiCuaHang, soDienThoaiCuaHang, nguoiXuat);

        if (yeuCau.LoaiBaoCao != LoaiBaoCaoXuat.ChiTiet)
            GhiLichSuGiaoDich(wb, snapshots, tongHop, yeuCau, doiTuong, tenCuaHang, nguoiXuat);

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
        var ws = wb.Worksheets.Add("Danh sách hóa đơn");
        string[] tieuDe =
        [
            "Mã hóa đơn", "Thời gian", "Chi nhánh", "Khách hàng", "Người lập",
            "Tổng tiền hàng", "Giảm giá", "Tổng cộng", "Đã thanh toán", "Còn nợ",
            "Trạng thái", "Mã trả hàng"
        ];

        var tenChiNhanh = !string.IsNullOrWhiteSpace(chiNhanh) ? chiNhanh : (tenCuaHang ?? "");
        var dongHeader = ExcelHelper.GhiHeaderBaoCao(
            ws,
            $"DANH SÁCH HÓA ĐƠN - {doiTuong.Ten.ToUpperInvariant()}",
            $"{yeuCau.MoTaKhoangThoiGian} | Mã khách hàng: {doiTuong.Ma}",
            VietnameseCalendar.Now(), tenCuaHang, nguoiXuat, tieuDe.Length,
            ThongTinDauFile(doiTuong));
        ExcelHelper.GhiTieuDeCot(ws, dongHeader, tieuDe);

        var dong = dongHeader + 1;
        decimal tongTienHang = 0m, tongGiamGia = 0m, tongCong = 0m, tongDaThanhToan = 0m, tongConNo = 0m;
        foreach (var hd in items)
        {
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 1), hd.MaHoaDon, XLAlignmentHorizontalValues.Center);
            ExcelHelper.GhiO_NgayGio(ws.Cell(dong, 2), hd.NgayLapHoaDon);
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 3), tenChiNhanh, XLAlignmentHorizontalValues.Center);
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 4), hd.TenKhachHang);
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 5), hd.NguoiTao);
            ExcelHelper.GhiO_Tien(ws.Cell(dong, 6), hd.TongTienHang);
            ExcelHelper.GhiO_Tien(ws.Cell(dong, 7), hd.GiamGia);
            ExcelHelper.GhiO_Tien(ws.Cell(dong, 8), hd.TongThanhToan, hienThiVnd: true);
            ExcelHelper.GhiO_Tien(ws.Cell(dong, 9), hd.DaThanhToan);
            ExcelHelper.GhiO_Tien(ws.Cell(dong, 10), hd.ConNo);
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 11), TrangThaiHoaDon(hd), XLAlignmentHorizontalValues.Center);
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 12), hd.MaTraHang, XLAlignmentHorizontalValues.Center);

            if (hd.LaHoaDonDaHuy)
            {
                ws.Range(dong, 1, dong, tieuDe.Length).Style.Font.FontColor = XLColor.FromHtml("#9CA3AF");
            }
            else
            {
                tongTienHang += hd.TongTienHang;
                tongGiamGia += hd.GiamGia;
                tongCong += hd.TongThanhToan;
                tongDaThanhToan += hd.DaThanhToan;
                tongConNo += hd.ConNo;
            }
            dong++;
        }

        GhiTongCong(ws, dong, tieuDe.Length, 8, tongCong, $"TỔNG CỘNG ({items.Count(x => !x.LaHoaDonDaHuy):N0} hóa đơn)");
        ExcelHelper.GhiO_Tien(ws.Cell(dong, 6), tongTienHang);
        ExcelHelper.GhiO_Tien(ws.Cell(dong, 7), tongGiamGia);
        ExcelHelper.GhiO_Tien(ws.Cell(dong, 9), tongDaThanhToan);
        ExcelHelper.GhiO_Tien(ws.Cell(dong, 10), tongConNo);
        HoanThienBangCoBoLoc(ws, dongHeader, dong, tieuDe.Length, items.Count > 0);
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
        var cacCot = TaoCotChiTietChungTu(yeuCau);
        var tieuDe = cacCot.Select(c => TieuDeCotChiTietChungTu(c, laHoaDon: true)).ToArray();

        var dongHeader = ExcelHelper.GhiHeaderBaoCao(
            ws,
            $"CHI TIẾT HÓA ĐƠN - {doiTuong.Ten.ToUpperInvariant()}",
            $"{yeuCau.MoTaKhoangThoiGian} | Mã khách hàng: {doiTuong.Ma}",
            VietnameseCalendar.Now(), tenCuaHang, nguoiXuat, tieuDe.Length,
            ThongTinDauFile(doiTuong));
        ExcelHelper.GhiTieuDeCot(ws, dongHeader, tieuDe);

        var dong = dongHeader + 1;
        decimal tongSoLuong = 0m, tongGiamGia = 0m, tongThanhTien = 0m;
        uint? chungTuTruoc = null;
        var toNenNhe = false;

        foreach (var ct in items)
        {
            if (chungTuTruoc != ct.HoaDonId)
            {
                if (chungTuTruoc.HasValue)
                    toNenNhe = !toNenNhe;
                chungTuTruoc = ct.HoaDonId;
            }

            GhiDongChiTietTheoCot(
                ws, dong, cacCot,
                maChungTu: ct.MaHoaDon,
                thoiGian: ct.NgayLapHoaDon,
                maHang: ct.MaHang,
                tenHang: ct.TenHang,
                dvt: ct.DonViTinh,
                soLuong: ct.SoLuong,
                donGia: ct.DonGiaBan,
                giamGia: ct.GiamGia,
                thanhTien: ct.ThanhTien,
                tenDoiTuong: ct.TenKhachHang,
                nguoiLap: ct.NguoiBan,
                ghiChu: ct.GhiChu,
                daHuy: ct.LaHoaDonDaHuy,
                toNenNhe: toNenNhe);

            if (!ct.LaHoaDonDaHuy)
            {
                tongSoLuong += ct.SoLuong;
                tongGiamGia += ct.GiamGia;
                tongThanhTien += ct.ThanhTien;
            }
            dong++;
        }

        GhiTongCongChiTiet(ws, dong, cacCot, tongSoLuong, tongGiamGia, tongThanhTien);
        HoanThienBangCoBoLoc(ws, dongHeader, dong, tieuDe.Length, items.Count > 0);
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
        var ws = wb.Worksheets.Add("Danh sách phiếu nhập");
        string[] tieuDe =
        [
            "Mã phiếu nhập", "Thời gian", "Chi nhánh", "Nhà cung cấp", "Người lập",
            "Tổng tiền hàng", "Giảm giá", "Chi phí khác", "Tổng cộng", "Đã thanh toán",
            "Còn nợ", "Trạng thái"
        ];

        var tenChiNhanh = !string.IsNullOrWhiteSpace(chiNhanh) ? chiNhanh : (tenCuaHang ?? "");
        var dongHeader = ExcelHelper.GhiHeaderBaoCao(
            ws,
            $"DANH SÁCH PHIẾU NHẬP - {doiTuong.Ten.ToUpperInvariant()}",
            $"{yeuCau.MoTaKhoangThoiGian} | Mã nhà cung cấp: {doiTuong.Ma}",
            VietnameseCalendar.Now(), tenCuaHang, nguoiXuat, tieuDe.Length,
            ThongTinDauFile(doiTuong));
        ExcelHelper.GhiTieuDeCot(ws, dongHeader, tieuDe);

        var dong = dongHeader + 1;
        decimal tongTienHang = 0m, tongGiamGia = 0m, tongChiPhi = 0m, tongCong = 0m, tongDaThanhToan = 0m, tongConNo = 0m;
        foreach (var pn in items)
        {
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 1), pn.MaPhieuNhap, XLAlignmentHorizontalValues.Center);
            ExcelHelper.GhiO_NgayGio(ws.Cell(dong, 2), pn.NgayNhapHang);
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 3), tenChiNhanh, XLAlignmentHorizontalValues.Center);
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 4), pn.TenNhaCungCap);
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 5), pn.NguoiTao);
            ExcelHelper.GhiO_Tien(ws.Cell(dong, 6), pn.TongTienHang);
            ExcelHelper.GhiO_Tien(ws.Cell(dong, 7), pn.GiamGia);
            ExcelHelper.GhiO_Tien(ws.Cell(dong, 8), pn.ChiPhiKhac);
            ExcelHelper.GhiO_Tien(ws.Cell(dong, 9), pn.TongThanhToan, hienThiVnd: true);
            ExcelHelper.GhiO_Tien(ws.Cell(dong, 10), pn.DaThanhToan);
            ExcelHelper.GhiO_Tien(ws.Cell(dong, 11), pn.ConNo);
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 12), TrangThaiPhieuNhap(pn), XLAlignmentHorizontalValues.Center);

            if (pn.LaPhieuDaHuy)
            {
                ws.Range(dong, 1, dong, tieuDe.Length).Style.Font.FontColor = XLColor.FromHtml("#9CA3AF");
            }
            else
            {
                tongTienHang += pn.TongTienHang;
                tongGiamGia += pn.GiamGia;
                tongChiPhi += pn.ChiPhiKhac;
                tongCong += pn.TongThanhToan;
                tongDaThanhToan += pn.DaThanhToan;
                tongConNo += pn.ConNo;
            }
            dong++;
        }

        GhiTongCong(ws, dong, tieuDe.Length, 9, tongCong, $"TỔNG CỘNG ({items.Count(x => !x.LaPhieuDaHuy):N0} phiếu nhập)");
        ExcelHelper.GhiO_Tien(ws.Cell(dong, 6), tongTienHang);
        ExcelHelper.GhiO_Tien(ws.Cell(dong, 7), tongGiamGia);
        ExcelHelper.GhiO_Tien(ws.Cell(dong, 8), tongChiPhi);
        ExcelHelper.GhiO_Tien(ws.Cell(dong, 10), tongDaThanhToan);
        ExcelHelper.GhiO_Tien(ws.Cell(dong, 11), tongConNo);
        HoanThienBangCoBoLoc(ws, dongHeader, dong, tieuDe.Length, items.Count > 0);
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
        var ws = wb.Worksheets.Add("Chi tiết phiếu nhập");
        var cacCot = TaoCotChiTietChungTu(yeuCau);
        var tieuDe = cacCot.Select(c => TieuDeCotChiTietChungTu(c, laHoaDon: false)).ToArray();

        var dongHeader = ExcelHelper.GhiHeaderBaoCao(
            ws,
            $"CHI TIẾT PHIẾU NHẬP - {doiTuong.Ten.ToUpperInvariant()}",
            $"{yeuCau.MoTaKhoangThoiGian} | Mã nhà cung cấp: {doiTuong.Ma}",
            VietnameseCalendar.Now(), tenCuaHang, nguoiXuat, tieuDe.Length,
            ThongTinDauFile(doiTuong));
        ExcelHelper.GhiTieuDeCot(ws, dongHeader, tieuDe);

        var dong = dongHeader + 1;
        decimal tongSoLuong = 0m, tongGiamGia = 0m, tongThanhTien = 0m;
        uint? chungTuTruoc = null;
        var toNenNhe = false;

        foreach (var ct in items)
        {
            if (chungTuTruoc != ct.PhieuNhapId)
            {
                if (chungTuTruoc.HasValue)
                    toNenNhe = !toNenNhe;
                chungTuTruoc = ct.PhieuNhapId;
            }

            GhiDongChiTietTheoCot(
                ws, dong, cacCot,
                maChungTu: ct.MaPhieuNhap,
                thoiGian: ct.NgayNhapHang,
                maHang: ct.MaHang,
                tenHang: ct.TenHang,
                dvt: ct.DonViTinhNhap,
                soLuong: ct.SoLuongNhap,
                donGia: ct.DonGiaNhap,
                giamGia: ct.GiamGia,
                thanhTien: ct.ThanhTien,
                tenDoiTuong: ct.TenNhaCungCap,
                nguoiLap: ct.NguoiNhap,
                ghiChu: ct.GhiChu,
                daHuy: ct.LaPhieuDaHuy,
                toNenNhe: toNenNhe);

            if (!ct.LaPhieuDaHuy)
            {
                tongSoLuong += ct.SoLuongNhap;
                tongGiamGia += ct.GiamGia;
                tongThanhTien += ct.ThanhTien;
            }
            dong++;
        }

        GhiTongCongChiTiet(ws, dong, cacCot, tongSoLuong, tongGiamGia, tongThanhTien);
        HoanThienBangCoBoLoc(ws, dongHeader, dong, tieuDe.Length, items.Count > 0);
        ExcelHelper.ThietLapTrangIn(ws, XLPageOrientation.Landscape);
    }

    // =====================================================================
    // CÔNG NỢ (dùng snapshot của Issue #142)
    // =====================================================================

    private enum CotCongNoXuat
    {
        ThoiGian,
        MaChungTu,
        DienGiai,
        DonViTinh,
        SoLuong,
        DonGia,
        GiamGia,
        Vat,
        GiaBanTra,
        ThanhTien,
        GhiChu
    }

    private static List<CotCongNoXuat> TaoCotCongNo(YeuCauXuatDoiTuong yeuCau)
    {
        var cot = new List<CotCongNoXuat> { CotCongNoXuat.ThoiGian, CotCongNoXuat.MaChungTu };
        if (yeuCau.HienThiDienGiai) cot.Add(CotCongNoXuat.DienGiai);
        if (yeuCau.HienThiDonViTinh) cot.Add(CotCongNoXuat.DonViTinh);
        if (yeuCau.HienThiSoLuong) cot.Add(CotCongNoXuat.SoLuong);
        if (yeuCau.HienThiDonGia) cot.Add(CotCongNoXuat.DonGia);
        if (yeuCau.HienThiGiamGia) cot.Add(CotCongNoXuat.GiamGia);
        if (yeuCau.HienThiVat) cot.Add(CotCongNoXuat.Vat);
        if (yeuCau.HienThiGiaBanTra) cot.Add(CotCongNoXuat.GiaBanTra);
        if (yeuCau.HienThiThanhTien) cot.Add(CotCongNoXuat.ThanhTien);
        if (yeuCau.BaoGomGhiChu) cot.Add(CotCongNoXuat.GhiChu);
        return cot;
    }

    private static string TieuDeCotCongNo(CotCongNoXuat cot) => cot switch
    {
        CotCongNoXuat.ThoiGian => "Thời gian",
        CotCongNoXuat.MaChungTu => "Mã",
        CotCongNoXuat.DienGiai => "Diễn giải",
        CotCongNoXuat.DonViTinh => "DVT",
        CotCongNoXuat.SoLuong => "SL",
        CotCongNoXuat.DonGia => "Đơn giá",
        CotCongNoXuat.GiamGia => "Giảm giá",
        CotCongNoXuat.Vat => "VAT",
        CotCongNoXuat.GiaBanTra => "Giá bán/trả",
        CotCongNoXuat.ThanhTien => "Thành tiền",
        _ => "Ghi chú"
    };

    private static string GhiChuGiaoDich(SnapshotCongNo row)
    {
        var ghiChu = string.IsNullOrWhiteSpace(row.GhiChu) ? "" : row.GhiChu;
        if (row.LaHoaDon)
            return ghiChu;
        var nguon = row.NguonTienThanhToan == "SO_DU_TRA_TRUOC"
            ? "Dùng số dư trả trước"
            : row.NguonTienHienThi == "—" ? "" : $"Nguồn: {row.NguonTienHienThi}";
        return string.IsNullOrWhiteSpace(nguon) ? ghiChu : string.IsNullOrWhiteSpace(ghiChu) ? nguon : $"{ghiChu}; {nguon}";
    }

    private static void GhiCongNoChiTiet(
        XLWorkbook wb,
        IReadOnlyList<SnapshotCongNo> snapshots,
        TongHopCongNoKy tongHop,
        YeuCauXuatDoiTuong yeuCau,
        ThongTinDoiTuongXuat doiTuong,
        string? tenCuaHang,
        string? chiNhanh,
        string? diaChiCuaHang,
        string? soDienThoaiCuaHang,
        string? nguoiXuat)
    {
        var ws = wb.Worksheets.Add("Công nợ chi tiết");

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
            $"Người xuất: {nguoiXuat ?? "Hệ thống"}   |   Ngày xuất: {VietnameseCalendar.Now():dd/MM/yyyy HH:mm}");
        dong++;

        GhiDongThongTin(ws, dong++, $"Tên {doiTuong.TieuDeDoiTuong}: {doiTuong.Ten}", bold: true);
        GhiDongThongTin(ws, dong++, $"Mã {doiTuong.TieuDeDoiTuong}: {doiTuong.Ma}");
        GhiDongThongTin(ws, dong++, $"Số điện thoại: {(string.IsNullOrWhiteSpace(doiTuong.SoDienThoai) ? "—" : doiTuong.SoDienThoai)}");
        if (!string.IsNullOrWhiteSpace(doiTuong.DiaChi))
            GhiDongThongTin(ws, dong++, $"Địa chỉ: {doiTuong.DiaChi}");
        dong++;

        dong = GhiTongQuanCongNo(ws, dong, tongHop, doiTuong.LaKhachHang);

        var cacCot = TaoCotCongNo(yeuCau);
        var tieuDe = cacCot.Select(TieuDeCotCongNo).ToArray();
        var soCotBang = tieuDe.Length;
        var dongBang = dong;
        ExcelHelper.GhiTieuDeCot(ws, dongBang, tieuDe);
        dong++;

        foreach (var row in SapXepGiaoDich(snapshots))
        {
            var giaTri = row.LaHoaDon ? row.TongTienHoaDon : row.SoTienThanhToan;
            var dienGiai = row.LoaiGiaoDichHienThi;
            if (!row.LaHoaDon && !string.IsNullOrWhiteSpace(row.NguonTienThanhToan))
                dienGiai += $" ({row.NguonTienHienThi})";

            for (var cot = 0; cot < cacCot.Count; cot++)
            {
                var o = ws.Cell(dong, cot + 1);
                switch (cacCot[cot])
                {
                    case CotCongNoXuat.ThoiGian:
                        ExcelHelper.GhiO_NgayGio(o, row.ThoiGian);
                        break;
                    case CotCongNoXuat.MaChungTu:
                        ExcelHelper.GhiO_Chu(o, row.MaChungTu, XLAlignmentHorizontalValues.Center);
                        break;
                    case CotCongNoXuat.DienGiai:
                        ExcelHelper.GhiO_Chu(o, dienGiai);
                        break;
                    case CotCongNoXuat.GiaBanTra:
                    case CotCongNoXuat.ThanhTien:
                        ExcelHelper.GhiO_Tien(o, giaTri, hienThiVnd: true);
                        break;
                    case CotCongNoXuat.GhiChu:
                        ExcelHelper.GhiO_Chu(o, GhiChuGiaoDich(row));
                        break;
                    default:
                        ExcelHelper.GhiO_Chu(o, "—", XLAlignmentHorizontalValues.Center);
                        break;
                }
            }
            dong++;
        }

        var viTriThanhTien = cacCot.IndexOf(CotCongNoXuat.ThanhTien);
        var viTriGiaBanTra = cacCot.IndexOf(CotCongNoXuat.GiaBanTra);
        var cotTong = Math.Max(2, (viTriThanhTien >= 0 ? viTriThanhTien : viTriGiaBanTra) + 1);
        GhiTongCong(ws, dong, soCotBang, cotTong, tongHop.PhatSinhTang + tongHop.PhatSinhGiam, "TỔNG PHÁT SINH");
        dong += 2;

        ws.Cell(dong, 1).Value = "Người lập biểu";
        ws.Cell(dong, Math.Max(2, soCotBang)).Value = "Đại diện cửa hàng";
        ws.Range(dong, 1, dong, soCotBang).Style.Font.Bold = true;

        ExcelHelper.HoanThienTrang(ws, dongBang, dong, soCotBang, batAutoFilter: false);
        ExcelHelper.ThietLapTrangIn(ws, XLPageOrientation.Landscape);
    }

    /// <summary>
    /// Lịch sử giao dịch công nợ: số dư lũy kế lấy trực tiếp từ snapshot của từng giao dịch,
    /// không áp số dư hiện tại cho các giao dịch cũ.
    /// </summary>
    private static void GhiLichSuGiaoDich(
        XLWorkbook wb,
        IReadOnlyList<SnapshotCongNo> snapshots,
        TongHopCongNoKy tongHop,
        YeuCauXuatDoiTuong yeuCau,
        ThongTinDoiTuongXuat doiTuong,
        string? tenCuaHang,
        string? nguoiXuat)
    {
        var ws = wb.Worksheets.Add("Công nợ");
        var tenCotDu = doiTuong.LaKhachHang ? "Dư nợ khách hàng" : "Dư nợ nhà cung cấp";
        var tenCotThanhToan = doiTuong.LaKhachHang ? "Tiền khách đã thanh toán" : "Tiền đã thanh toán";
        string[] tieuDe =
        [
            "Mã phiếu", "Thời gian", "Loại giao dịch", "Giá trị giao dịch",
            tenCotThanhToan, "Tiền dùng từ số dư trả trước",
            $"{tenCotDu} sau giao dịch", "Số dư trả trước sau giao dịch", "Ghi chú"
        ];

        var dong = 1;
        GhiDongThongTin(ws, dong++, (tenCuaHang ?? "VỰA HOA NHÀ HUY").ToUpperInvariant(), bold: true, size: 12);
        GhiDongThongTin(ws, dong++, $"{yeuCau.MoTaKhoangThoiGian} | {doiTuong.TieuDeDoiTuong}: {doiTuong.Ten} (Mã: {doiTuong.Ma})");
        dong = GhiTongQuanCongNo(ws, dong, tongHop, doiTuong.LaKhachHang);

        var dongHeader = dong;
        ExcelHelper.GhiTieuDeCot(ws, dongHeader, tieuDe);
        dong++;

        decimal tongGiaTriGiaoDich = 0m;
        foreach (var row in SapXepGiaoDich(snapshots))
        {
            var giaTri = row.LaHoaDon ? row.TongTienHoaDon : row.SoTienThanhToan;
            tongGiaTriGiaoDich += giaTri;
            var dungTraTruoc = !row.LaHoaDon && row.NguonTienThanhToan == "SO_DU_TRA_TRUOC";
            var tienDaThanhToan = !row.LaHoaDon && !dungTraTruoc ? row.SoTienThanhToan : 0m;
            var tienTraTruoc = dungTraTruoc ? row.SoTienThanhToan : 0m;

            ExcelHelper.GhiO_Chu(ws.Cell(dong, 1), row.MaChungTu, XLAlignmentHorizontalValues.Center);
            ExcelHelper.GhiO_NgayGio(ws.Cell(dong, 2), row.ThoiGian);
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 3), row.LoaiGiaoDichHienThi, XLAlignmentHorizontalValues.Center);
            ExcelHelper.GhiO_Tien(ws.Cell(dong, 4), giaTri, hienThiVnd: true);
            ExcelHelper.GhiO_Tien(ws.Cell(dong, 5), tienDaThanhToan, hienThiVnd: true);
            ExcelHelper.GhiO_Tien(ws.Cell(dong, 6), tienTraTruoc, hienThiVnd: true);
            ExcelHelper.GhiO_Tien(ws.Cell(dong, 7), row.CongNoSau, hienThiVnd: true);
            ExcelHelper.GhiO_Tien(ws.Cell(dong, 8), row.SoDuTraTruocSau, hienThiVnd: true);
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 9), yeuCau.BaoGomGhiChu ? GhiChuGiaoDich(row) : "");
            dong++;
        }

        GhiTongCong(ws, dong, tieuDe.Length, 4, tongGiaTriGiaoDich, "TỔNG CỘNG");
        ExcelHelper.HoanThienTrang(ws, dongHeader, dong, tieuDe.Length);
        ExcelHelper.ThietLapTrangIn(ws, XLPageOrientation.Landscape);
    }

    private static IOrderedEnumerable<SnapshotCongNo> SapXepGiaoDich(IEnumerable<SnapshotCongNo> snapshots)
        => snapshots
            .OrderBy(x => x.ThoiGian)
            .ThenBy(x => x.MaChungTu, StringComparer.Ordinal);

    private static int GhiTongQuanCongNo(
        IXLWorksheet ws, int dong, TongHopCongNoKy tongHop, bool laKhachHang)
    {
        var tieuDe = ws.Cell(dong, 1);
        tieuDe.Value = "TỔNG QUAN CÔNG NỢ";
        tieuDe.Style.Font.Bold = true;
        tieuDe.Style.Font.FontColor = XLColor.FromHtml(ExcelHelper.MauChuDao);
        dong++;

        if (laKhachHang)
        {
            GhiCapGiaTri(ws, dong++, "Nợ đầu kỳ", tongHop.NoDauKy);
            GhiCapGiaTri(ws, dong++, "Phát sinh tăng", tongHop.PhatSinhTang);
            GhiCapGiaTri(ws, dong++, "Phát sinh giảm", tongHop.PhatSinhGiam);
            GhiCapGiaTri(ws, dong++, "Tổng tiền đã thanh toán", tongHop.TongThanhToan);
            GhiCapGiaTri(ws, dong++, "Dư nợ cuối kỳ", tongHop.NoCuoiKy, nhanDam: true);
        }
        else
        {
            GhiCapGiaTri(ws, dong++, "Nợ đầu kỳ", tongHop.NoDauKy);
            GhiCapGiaTri(ws, dong++, "Tổng giá trị hàng nhập", tongHop.PhatSinhTang);
            GhiCapGiaTri(ws, dong++, "Các khoản điều chỉnh", tongHop.DieuChinh);
            GhiCapGiaTri(ws, dong++, "Tổng tiền đã thanh toán", tongHop.TongThanhToan);
            GhiCapGiaTri(ws, dong++, "Nợ cuối kỳ", tongHop.NoCuoiKy, nhanDam: true);
        }
        GhiCapGiaTri(ws, dong++, "Số dư trả trước", tongHop.SoDuTraTruoc);
        dong++;
        return dong;
    }

    // =====================================================================
    // TỔNG HỢP (sheet thứ 3 khi xuất đầy đủ)
    // =====================================================================

    private static void GhiHoaDonTongHop(
        XLWorkbook wb,
        IReadOnlyList<HoaDonTongHopSanPhamDong> items,
        YeuCauXuatDoiTuong yeuCau,
        ThongTinDoiTuongXuat doiTuong,
        string? tenCuaHang,
        string? nguoiXuat)
    {
        var ws = wb.Worksheets.Add("Tổng hợp");
        string[] tieuDe =
        [
            "STT", "Mã hàng", "Tên hàng", "Nhóm hàng", "ĐVT",
            "Tổng số lượng", "Doanh thu", "Doanh thu sau giảm giá"
        ];

        var dongHeader = ExcelHelper.GhiHeaderBaoCao(
            ws,
            $"TỔNG HỢP SẢN PHẨM - {doiTuong.Ten.ToUpperInvariant()}",
            yeuCau.MoTaKhoangThoiGian,
            VietnameseCalendar.Now(), tenCuaHang, nguoiXuat, tieuDe.Length,
            ThongTinDauFile(doiTuong));
        ExcelHelper.GhiTieuDeCot(ws, dongHeader, tieuDe);

        var dong = dongHeader + 1;
        decimal tongSoLuong = 0m, tongDoanhThu = 0m, tongSauGiam = 0m;
        foreach (var item in items)
        {
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 1), item.Stt, XLAlignmentHorizontalValues.Center);
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 2), item.MaHang, XLAlignmentHorizontalValues.Center);
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 3), item.TenHang);
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 4), item.NhomHang);
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 5), item.DonViTinh, XLAlignmentHorizontalValues.Center);
            ExcelHelper.GhiO_SoLuong(ws.Cell(dong, 6), item.TongSoLuongBan);
            ExcelHelper.GhiO_Tien(ws.Cell(dong, 7), item.DoanhThu);
            ExcelHelper.GhiO_Tien(ws.Cell(dong, 8), item.DoanhThuSauGiamGia);

            tongSoLuong += item.TongSoLuongBan;
            tongDoanhThu += item.DoanhThu;
            tongSauGiam += item.DoanhThuSauGiamGia;
            dong++;
        }

        GhiTongCong(ws, dong, tieuDe.Length, 8, tongSauGiam, "TỔNG CỘNG");
        ExcelHelper.GhiO_SoLuong(ws.Cell(dong, 6), tongSoLuong);
        ExcelHelper.GhiO_Tien(ws.Cell(dong, 7), tongDoanhThu);
        HoanThienBangCoBoLoc(ws, dongHeader, dong, tieuDe.Length, items.Count > 0);
        ExcelHelper.ThietLapTrangIn(ws, XLPageOrientation.Landscape);
    }

    private static void GhiPhieuNhapTongHop(
        XLWorkbook wb,
        IReadOnlyList<PhieuNhapTongHopSanPhamDong> items,
        YeuCauXuatDoiTuong yeuCau,
        ThongTinDoiTuongXuat doiTuong,
        string? tenCuaHang,
        string? nguoiXuat)
    {
        var ws = wb.Worksheets.Add("Tổng hợp");
        string[] tieuDe =
        [
            "STT", "Mã hàng", "Tên hàng", "Nhóm hàng", "ĐVT",
            "Tổng số lượng nhập", "Tổng tiền nhập"
        ];

        var dongHeader = ExcelHelper.GhiHeaderBaoCao(
            ws,
            $"TỔNG HỢP HÀNG NHẬP - {doiTuong.Ten.ToUpperInvariant()}",
            yeuCau.MoTaKhoangThoiGian,
            VietnameseCalendar.Now(), tenCuaHang, nguoiXuat, tieuDe.Length,
            ThongTinDauFile(doiTuong));
        ExcelHelper.GhiTieuDeCot(ws, dongHeader, tieuDe);

        var dong = dongHeader + 1;
        decimal tongSoLuong = 0m, tongTien = 0m;
        foreach (var item in items)
        {
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 1), item.Stt, XLAlignmentHorizontalValues.Center);
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 2), item.MaHang, XLAlignmentHorizontalValues.Center);
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 3), item.TenHang);
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 4), item.NhomHang);
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 5), item.DonViTinh, XLAlignmentHorizontalValues.Center);
            ExcelHelper.GhiO_SoLuong(ws.Cell(dong, 6), item.TongSoLuongNhap);
            ExcelHelper.GhiO_Tien(ws.Cell(dong, 7), item.TongTienNhap);

            tongSoLuong += item.TongSoLuongNhap;
            tongTien += item.TongTienNhap;
            dong++;
        }

        GhiTongCong(ws, dong, tieuDe.Length, 7, tongTien, "TỔNG CỘNG");
        ExcelHelper.GhiO_SoLuong(ws.Cell(dong, 6), tongSoLuong);
        HoanThienBangCoBoLoc(ws, dongHeader, dong, tieuDe.Length, items.Count > 0);
        ExcelHelper.ThietLapTrangIn(ws, XLPageOrientation.Landscape);
    }

    private static string ThongTinDauFile(ThongTinDoiTuongXuat doiTuong)
    {
        var dienThoai = string.IsNullOrWhiteSpace(doiTuong.SoDienThoai) ? "—" : doiTuong.SoDienThoai;
        var diaChi = string.IsNullOrWhiteSpace(doiTuong.DiaChi) ? "—" : doiTuong.DiaChi;
        return $"{doiTuong.TieuDeDoiTuong}: {doiTuong.Ten} | Mã: {doiTuong.Ma} | SĐT: {dienThoai} | Địa chỉ: {diaChi}";
    }

    // =====================================================================
    // TIỆN ÍCH GHI Ô
    // =====================================================================

    private enum CotChiTietChungTu
    {
        MaChungTu,
        ThoiGian,
        MaHang,
        TenHang,
        DonViTinh,
        SoLuong,
        DonGia,
        GiamGia,
        Vat,
        GiaBanNhap,
        ThanhTien,
        DoiTuong,
        NguoiLap,
        GhiChu
    }

    private static List<CotChiTietChungTu> TaoCotChiTietChungTu(YeuCauXuatDoiTuong yeuCau)
    {
        var cot = new List<CotChiTietChungTu>
        {
            CotChiTietChungTu.MaChungTu,
            CotChiTietChungTu.ThoiGian
        };
        if (yeuCau.HienThiDienGiai)
        {
            cot.Add(CotChiTietChungTu.MaHang);
            cot.Add(CotChiTietChungTu.TenHang);
        }
        if (yeuCau.HienThiDonViTinh) cot.Add(CotChiTietChungTu.DonViTinh);
        if (yeuCau.HienThiSoLuong) cot.Add(CotChiTietChungTu.SoLuong);
        if (yeuCau.HienThiDonGia) cot.Add(CotChiTietChungTu.DonGia);
        if (yeuCau.HienThiGiamGia) cot.Add(CotChiTietChungTu.GiamGia);
        if (yeuCau.HienThiVat) cot.Add(CotChiTietChungTu.Vat);
        if (yeuCau.HienThiGiaBanTra) cot.Add(CotChiTietChungTu.GiaBanNhap);
        if (yeuCau.HienThiThanhTien) cot.Add(CotChiTietChungTu.ThanhTien);
        cot.Add(CotChiTietChungTu.DoiTuong);
        cot.Add(CotChiTietChungTu.NguoiLap);
        if (yeuCau.BaoGomGhiChu) cot.Add(CotChiTietChungTu.GhiChu);
        return cot;
    }

    private static string TieuDeCotChiTietChungTu(CotChiTietChungTu cot, bool laHoaDon) => cot switch
    {
        CotChiTietChungTu.MaChungTu => laHoaDon ? "Mã hóa đơn" : "Mã phiếu nhập",
        CotChiTietChungTu.ThoiGian => "Thời gian",
        CotChiTietChungTu.MaHang => "Mã hàng",
        CotChiTietChungTu.TenHang => "Tên hàng",
        CotChiTietChungTu.DonViTinh => "Đơn vị tính",
        CotChiTietChungTu.SoLuong => "Số lượng",
        CotChiTietChungTu.DonGia => "Đơn giá",
        CotChiTietChungTu.GiamGia => "Giảm giá",
        CotChiTietChungTu.Vat => "VAT",
        CotChiTietChungTu.GiaBanNhap => laHoaDon ? "Giá bán" : "Giá nhập",
        CotChiTietChungTu.ThanhTien => "Thành tiền",
        CotChiTietChungTu.DoiTuong => laHoaDon ? "Khách hàng" : "Nhà cung cấp",
        CotChiTietChungTu.NguoiLap => "Người lập",
        _ => "Ghi chú"
    };

    private static string TrangThaiHoaDon(HoaDonTongQuanXuatDong hd)
        => hd.LaHoaDonDaHuy ? "Đã hủy" : $"{hd.TrangThaiHoaDon} / {hd.TrangThaiThanhToan}";

    private static string TrangThaiPhieuNhap(PhieuNhapTongQuanXuatDong pn)
        => pn.LaPhieuDaHuy
            ? "Đã hủy"
            : string.IsNullOrWhiteSpace(pn.TrangThaiThanhToan)
                ? pn.TrangThaiPhieuNhap
                : $"{pn.TrangThaiPhieuNhap} / {pn.TrangThaiThanhToan}";

    private static decimal TinhGiaThucTe(decimal donGia, decimal soLuong, decimal thanhTien)
        => soLuong > 0m
            ? Math.Round(thanhTien / soLuong, 2, MidpointRounding.AwayFromZero)
            : donGia;

    private static void GhiDongChiTietTheoCot(
        IXLWorksheet ws,
        int dong,
        IReadOnlyList<CotChiTietChungTu> cacCot,
        string maChungTu,
        DateTime thoiGian,
        string maHang,
        string tenHang,
        string dvt,
        decimal soLuong,
        decimal donGia,
        decimal giamGia,
        decimal thanhTien,
        string tenDoiTuong,
        string nguoiLap,
        string ghiChu,
        bool daHuy,
        bool toNenNhe)
    {
        var giaThucTe = TinhGiaThucTe(donGia, soLuong, thanhTien);
        for (var i = 0; i < cacCot.Count; i++)
        {
            var o = ws.Cell(dong, i + 1);
            switch (cacCot[i])
            {
                case CotChiTietChungTu.MaChungTu:
                    ExcelHelper.GhiO_Chu(o, maChungTu, XLAlignmentHorizontalValues.Center);
                    break;
                case CotChiTietChungTu.ThoiGian:
                    ExcelHelper.GhiO_NgayGio(o, thoiGian);
                    break;
                case CotChiTietChungTu.MaHang:
                    ExcelHelper.GhiO_Chu(o, maHang, XLAlignmentHorizontalValues.Center);
                    break;
                case CotChiTietChungTu.TenHang:
                    ExcelHelper.GhiO_Chu(o, tenHang);
                    break;
                case CotChiTietChungTu.DonViTinh:
                    ExcelHelper.GhiO_Chu(o, dvt, XLAlignmentHorizontalValues.Center);
                    break;
                case CotChiTietChungTu.SoLuong:
                    ExcelHelper.GhiO_SoLuong(o, soLuong);
                    break;
                case CotChiTietChungTu.DonGia:
                    ExcelHelper.GhiO_Tien(o, donGia);
                    break;
                case CotChiTietChungTu.GiamGia:
                    ExcelHelper.GhiO_Tien(o, giamGia);
                    break;
                case CotChiTietChungTu.Vat:
                    ExcelHelper.GhiO_Tien(o, 0m);
                    break;
                case CotChiTietChungTu.GiaBanNhap:
                    ExcelHelper.GhiO_Tien(o, giaThucTe);
                    break;
                case CotChiTietChungTu.ThanhTien:
                    ExcelHelper.GhiO_Tien(o, thanhTien, hienThiVnd: true);
                    break;
                case CotChiTietChungTu.DoiTuong:
                    ExcelHelper.GhiO_Chu(o, tenDoiTuong);
                    break;
                case CotChiTietChungTu.NguoiLap:
                    ExcelHelper.GhiO_Chu(o, nguoiLap);
                    break;
                default:
                    ExcelHelper.GhiO_Chu(o, daHuy ? $"Đã hủy. {ghiChu}".Trim() : ghiChu);
                    break;
            }
        }

        if (daHuy)
        {
            ws.Range(dong, 1, dong, cacCot.Count).Style.Font.FontColor = XLColor.FromHtml("#9CA3AF");
        }
        else if (toNenNhe)
        {
            ws.Range(dong, 1, dong, cacCot.Count).Style.Fill.BackgroundColor = XLColor.FromHtml("#F4FAF8");
        }
    }

    private static void GhiTongCongChiTiet(
        IXLWorksheet ws,
        int dong,
        IReadOnlyList<CotChiTietChungTu> cacCot,
        decimal tongSoLuong,
        decimal tongGiamGia,
        decimal tongThanhTien)
    {
        ws.Cell(dong, 1).Value = "TỔNG CỘNG";
        for (var i = 0; i < cacCot.Count; i++)
        {
            var col = i + 1;
            switch (cacCot[i])
            {
                case CotChiTietChungTu.SoLuong:
                    ExcelHelper.GhiO_SoLuong(ws.Cell(dong, col), tongSoLuong);
                    break;
                case CotChiTietChungTu.GiamGia:
                    ExcelHelper.GhiO_Tien(ws.Cell(dong, col), tongGiamGia);
                    break;
                case CotChiTietChungTu.ThanhTien:
                    ExcelHelper.GhiO_Tien(ws.Cell(dong, col), tongThanhTien, hienThiVnd: true);
                    break;
            }
        }
        ExcelHelper.DinhDangDongTongCong(ws, dong, 1, cacCot.Count);
    }

    private static void HoanThienBangCoBoLoc(
        IXLWorksheet ws,
        int dongHeader,
        int dongTongCong,
        int soCot,
        bool coDuLieu)
    {
        // Đặt AutoFilter trên vùng dữ liệu (không gồm dòng TỔNG CỘNG để khi sắp xếp không đẩy dòng tổng lên giữa bảng).
        var dongCuoiDuLieu = dongTongCong - 1;
        if (coDuLieu && dongCuoiDuLieu > dongHeader)
        {
            ws.Range(dongHeader, 1, dongCuoiDuLieu, soCot).SetAutoFilter();
        }
        ExcelHelper.HoanThienTrang(ws, dongHeader, dongTongCong, soCot, batAutoFilter: false);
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
