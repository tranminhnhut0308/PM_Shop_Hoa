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
            GhiPhieuNhapDonGian(wb, tongQuan, yeuCau, doiTuong, tenCuaHang, nguoiXuat);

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
        var ws = wb.Worksheets.Add("Hóa đơn");
        string[] tieuDe =
        [
            "Mã hóa đơn", "Thời gian", "Chi nhánh", "Khách hàng",
            "Người bán", "Tổng cộng", "Trạng thái", "Mã trả hàng"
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
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 8), hd.MaTraHang, XLAlignmentHorizontalValues.Center);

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
        var tieuDe = TaoTieuDeChiTiet(coGhiChu, laHoaDon: true);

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
                    ct.LaHoaDonDaHuy, ct.TenKhachHang, ct.NguoiBan);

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
        string? nguoiXuat)
    {
        var ws = wb.Worksheets.Add("Phiếu nhập");
        string[] tieuDe =
        [
            "Mã phiếu nhập", "Thời gian", "Nhà cung cấp", "Nhân viên nhập",
            "Tổng tiền hàng", "Chi phí khác", "Tổng thanh toán", "Trạng thái"
        ];

        var dongHeader = ExcelHelper.GhiHeaderBaoCao(
            ws,
            $"DANH SÁCH PHIẾU NHẬP - {doiTuong.Ten.ToUpperInvariant()}",
            $"{yeuCau.MoTaKhoangThoiGian} | Mã nhà cung cấp: {doiTuong.Ma}",
            DateTime.Now, tenCuaHang, nguoiXuat, tieuDe.Length);
        ExcelHelper.GhiTieuDeCot(ws, dongHeader, tieuDe);

        var dong = dongHeader + 1;
        decimal tongTienHang = 0m, tongChiPhi = 0m, tongCong = 0m;
        foreach (var pn in items)
        {
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 1), pn.MaPhieuNhap, XLAlignmentHorizontalValues.Center);
            ExcelHelper.GhiO_NgayGio(ws.Cell(dong, 2), pn.NgayNhapHang);
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 3), pn.TenNhaCungCap);
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 4), pn.NguoiTao);
            ExcelHelper.GhiO_Tien(ws.Cell(dong, 5), pn.TongTienHang, hienThiVnd: true);
            ExcelHelper.GhiO_Tien(ws.Cell(dong, 6), pn.ChiPhiKhac, hienThiVnd: true);
            ExcelHelper.GhiO_Tien(ws.Cell(dong, 7), pn.TongThanhToan, hienThiVnd: true);
            ExcelHelper.GhiO_Chu(ws.Cell(dong, 8), pn.TrangThaiPhieuNhap, XLAlignmentHorizontalValues.Center);

            if (!pn.LaPhieuDaHuy)
            {
                tongTienHang += pn.TongTienHang;
                tongChiPhi += pn.ChiPhiKhac;
                tongCong += pn.TongThanhToan;
            }
            dong++;
        }

        GhiTongCong(ws, dong, tieuDe.Length, 7, tongCong, "TỔNG CỘNG");
        ExcelHelper.GhiO_Tien(ws.Cell(dong, 5), tongTienHang, hienThiVnd: true);
        ExcelHelper.GhiO_Tien(ws.Cell(dong, 6), tongChiPhi, hienThiVnd: true);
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
        var tieuDe = TaoTieuDeChiTiet(coGhiChu, laHoaDon: false);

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
                    ct.DonViTinhNhap, ct.SoLuongNhap, ct.DonGiaNhap, ct.GiamGia, ct.ThanhTien, ct.GhiChu,
                    ct.LaPhieuDaHuy, ct.TenNhaCungCap, ct.NguoiNhap);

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
            $"Người xuất: {nguoiXuat ?? "Hệ thống"}   |   Ngày xuất: {DateTime.Now:dd/MM/yyyy HH:mm}");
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

        foreach (var row in SapXepGiaoDich(snapshots))
        {
            var giaTri = row.LaHoaDon ? row.TongTienHoaDon : row.SoTienThanhToan;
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

        ExcelHelper.HoanThienTrang(ws, dongHeader, dong, tieuDe.Length);
        ExcelHelper.ThietLapTrangIn(ws, XLPageOrientation.Landscape);
    }

    private static IOrderedEnumerable<SnapshotCongNo> SapXepGiaoDich(IEnumerable<SnapshotCongNo> snapshots)
        => snapshots
            .OrderBy(x => x.ThoiGian)
            .ThenBy(x => x.LaHoaDon ? 0 : 1)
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
    // TIỆN ÍCH GHI Ô
    // =====================================================================

    private static string[] TaoTieuDeChiTiet(bool coGhiChu, bool laHoaDon)
    {
        var tieuDe = new List<string>
        {
            "Thời gian", laHoaDon ? "Mã hóa đơn" : "Mã phiếu nhập", "Loại", "Mã hàng", "Tên hàng",
            "DVT", "SL", "Đơn giá", "Giảm giá", "VAT", "Giá bán/trả", "Thành tiền",
            laHoaDon ? "Tên khách hàng" : "Nhà cung cấp",
            laHoaDon ? "Người bán" : "Người nhập"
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
        string ghiChu, bool daHuy, string tenDoiTuong = "", string nguoiBan = "")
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
        ExcelHelper.GhiO_Chu(ws.Cell(dong, 13), tenDoiTuong);
        ExcelHelper.GhiO_Chu(ws.Cell(dong, 14), nguoiBan);
        if (coGhiChu)
            ExcelHelper.GhiO_Chu(ws.Cell(dong, soCot), daHuy ? $"Đã hủy. {ghiChu}" : ghiChu);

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
