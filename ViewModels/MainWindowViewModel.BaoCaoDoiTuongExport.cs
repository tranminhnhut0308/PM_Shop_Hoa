using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.Input;
using ShopHoa.Helpers;
using ShopHoa.Models;
using ShopHoa.Services;
using ShopHoa.Views;

namespace ShopHoa.ViewModels;

/// <summary>
/// Xuất báo cáo riêng cho từng khách hàng / nhà cung cấp (Issue #146).
/// Mọi truy vấn đều nhận Id của đối tượng đang chọn, không bao giờ lọc bằng tên hiển thị.
/// </summary>
public partial class MainWindowViewModel
{
    [RelayCommand]
    private async Task XuatBaoCaoKhachHangAsync(KhachHangRowViewModel? row)
    {
        if (!await KiemTraQuyenAsync(PermissionKeys.CustomersExport, "Bạn không có quyền xuất dữ liệu khách hàng."))
            return;

        var khachHang = row?.Customer;
        if (khachHang is null || khachHang.Id == 0)
            return;

        var cuaSo = OwnerWindow ?? ReportExportService.LayCuaSoChinh();
        if (cuaSo is null)
            return;

        var yeuCau = await XuatBaoCaoDoiTuongWindow.ShowDialogAsync(
            cuaSo, LoaiXuatDoiTuong.HoaDon, khachHang.TenKhachHang);
        if (yeuCau is null)
            return;

        try
        {
            StatusMessage = "Đang tải hóa đơn của khách hàng để xuất Excel...";

            var yeuCauDb = BaoCaoDoiTuongExportHelper.TaoYeuCauXuatExcel(yeuCau);
            var (tongQuan, chiTiet, _) = await _db.GetHoaDonXuatExcelDataAsync(
                yeuCauDb,
                khachHangId: khachHang.Id,
                trangThaiThanhToan: null,
                trangThaiHoaDon: null,
                nhanVienId: null,
                khachLe: false);

            var soBanGhi = yeuCau.LoaiBaoCao switch
            {
                LoaiBaoCaoXuat.TongQuan => tongQuan.Count,
                LoaiBaoCaoXuat.ChiTiet => chiTiet.Count,
                _ => tongQuan.Count
            };

            if (soBanGhi == 0)
            {
                await ShowMessageAsync("Xuất file",
                    $"Khách hàng \"{khachHang.TenKhachHang}\" không có hóa đơn nào trong khoảng thời gian đã chọn.");
                StatusMessage = "Không có hóa đơn để xuất cho khách hàng này.";
                return;
            }

            var doiTuong = TaoThongTinKhachHang(khachHang);
            var tenLoai = yeuCau.LoaiBaoCao switch
            {
                LoaiBaoCaoXuat.TongQuan => "TongQuan",
                LoaiBaoCaoXuat.ChiTiet => "ChiTiet",
                _ => "DayDu"
            };

            await ReportExportService.ExportReportAsync(
                cuaSo,
                $"Hóa đơn - {khachHang.TenKhachHang}",
                BaoCaoDoiTuongExportHelper.TaoTenFile(
                    $"HoaDon_{tenLoai}", khachHang.TenKhachHang, yeuCau.TuNgay, yeuCau.DenNgay),
                () => BaoCaoDoiTuongExcel.TaoHoaDonExcel(
                    tongQuan, chiTiet, yeuCau, doiTuong,
                    LayTenCuaHang(), LayNguoiXuat(), Session.CurrentUser?.TenChiNhanh),
                recordCount: soBanGhi,
                statusCallback: msg => StatusMessage = msg,
                reportPeriod: yeuCau.MoTaKhoangThoiGian);
        }
        catch (Exception ex)
        {
            StatusMessage = "Xuất file thất bại: " + ex.Message;
            await ShowMessageAsync("Xuất file thất bại", $"Không thể xuất hóa đơn của khách hàng.\n\nChi tiết lỗi:\n{ex.Message}");
        }
    }

    [RelayCommand]
    private async Task XuatCongNoKhachHangAsync(KhachHangRowViewModel? row)
    {
        if (!await KiemTraQuyenAsync(PermissionKeys.CustomersExport, "Bạn không có quyền xuất dữ liệu khách hàng."))
            return;

        var khachHang = row?.Customer;
        if (khachHang is null || khachHang.Id == 0)
            return;

        var cuaSo = OwnerWindow ?? ReportExportService.LayCuaSoChinh();
        if (cuaSo is null)
            return;

        var yeuCau = await XuatBaoCaoDoiTuongWindow.ShowDialogAsync(
            cuaSo, LoaiXuatDoiTuong.CongNoKhachHang, khachHang.TenKhachHang);
        if (yeuCau is null)
            return;

        try
        {
            StatusMessage = "Đang tải lịch sử công nợ của khách hàng...";

            await _db.RecalculateDebtSnapshotsAsync(true, khachHang.Id, null);
            var snapshots = await _db.GetDebtSnapshotsAsync(
                laKhachHang: true,
                doiTacId: khachHang.Id,
                tuNgay: yeuCau.TuNgay,
                denNgay: yeuCau.DenNgay,
                keyword: null,
                page: 1,
                pageSize: int.MaxValue);

            if (snapshots.Count == 0)
            {
                await ShowMessageAsync("Xuất file",
                    $"Khách hàng \"{khachHang.TenKhachHang}\" không có giao dịch công nợ nào trong khoảng thời gian đã chọn.");
                StatusMessage = "Không có dữ liệu công nợ để xuất cho khách hàng này.";
                return;
            }

            var tongHop = TongHopCongNoKy.TuSnapshot(snapshots);
            var tenLoai = yeuCau.LoaiBaoCao switch
            {
                LoaiBaoCaoXuat.TongQuan => "TomTat",
                LoaiBaoCaoXuat.ChiTiet => "ChiTiet",
                _ => "DayDu"
            };

            await ReportExportService.ExportReportAsync(
                cuaSo,
                $"Công nợ khách hàng - {khachHang.TenKhachHang}",
                BaoCaoDoiTuongExportHelper.TaoTenFile(
                    $"CongNoKH_{tenLoai}", khachHang.TenKhachHang, yeuCau.TuNgay, yeuCau.DenNgay),
                () => BaoCaoDoiTuongExcel.TaoCongNoExcel(
                    snapshots, yeuCau, TaoThongTinKhachHang(khachHang),
                    LayTenCuaHang(), Session.CurrentUser?.TenChiNhanh,
                    ThongTinTiem.DiaChi, ThongTinTiem.SoDienThoai, LayNguoiXuat()),
                recordCount: tongHop.SoGiaoDich,
                statusCallback: msg => StatusMessage = msg,
                reportPeriod: yeuCau.MoTaKhoangThoiGian);
        }
        catch (Exception ex)
        {
            StatusMessage = "Xuất file công nợ thất bại: " + ex.Message;
            await ShowMessageAsync("Xuất file thất bại", $"Không thể xuất công nợ của khách hàng.\n\nChi tiết lỗi:\n{ex.Message}");
        }
    }

    [RelayCommand]
    private async Task XuatBaoCaoNhaCungCapAsync(NhaCungCapRowViewModel? row)
    {
        if (!await KiemTraQuyenAsync(PermissionKeys.SuppliersExport, "Bạn không có quyền xuất dữ liệu nhà cung cấp."))
            return;

        var nhaCungCap = row?.Supplier;
        if (nhaCungCap is null || nhaCungCap.Id == 0)
            return;

        var cuaSo = OwnerWindow ?? ReportExportService.LayCuaSoChinh();
        if (cuaSo is null)
            return;

        var yeuCau = await XuatBaoCaoDoiTuongWindow.ShowDialogAsync(
            cuaSo, LoaiXuatDoiTuong.PhieuNhap, nhaCungCap.TenNhaCungCap);
        if (yeuCau is null)
            return;

        try
        {
            StatusMessage = "Đang tải phiếu nhập của nhà cung cấp để xuất Excel...";

            var yeuCauDb = BaoCaoDoiTuongExportHelper.TaoYeuCauXuatExcel(yeuCau);
            var (tongQuan, chiTiet, _) = await _db.GetPhieuNhapXuatExcelDataAsync(
                yeuCauDb,
                nhaCungCapId: nhaCungCap.Id,
                trangThaiThanhToan: null,
                trangThaiPhieu: null);

            var soBanGhi = yeuCau.LoaiBaoCao switch
            {
                LoaiBaoCaoXuat.TongQuan => tongQuan.Count,
                LoaiBaoCaoXuat.ChiTiet => chiTiet.Count,
                _ => tongQuan.Count
            };

            if (soBanGhi == 0)
            {
                await ShowMessageAsync("Xuất file",
                    $"Nhà cung cấp \"{nhaCungCap.TenNhaCungCap}\" không có phiếu nhập nào trong khoảng thời gian đã chọn.");
                StatusMessage = "Không có phiếu nhập để xuất cho nhà cung cấp này.";
                return;
            }

            var doiTuong = TaoThongTinNhaCungCap(nhaCungCap);
            var tenLoai = yeuCau.LoaiBaoCao switch
            {
                LoaiBaoCaoXuat.TongQuan => "TongQuan",
                LoaiBaoCaoXuat.ChiTiet => "ChiTiet",
                _ => "DayDu"
            };

            await ReportExportService.ExportReportAsync(
                cuaSo,
                $"Phiếu nhập - {nhaCungCap.TenNhaCungCap}",
                BaoCaoDoiTuongExportHelper.TaoTenFile(
                    $"PhieuNhap_{tenLoai}", nhaCungCap.TenNhaCungCap, yeuCau.TuNgay, yeuCau.DenNgay),
                () => BaoCaoDoiTuongExcel.TaoPhieuNhapExcel(
                    tongQuan, chiTiet, yeuCau, doiTuong,
                    LayTenCuaHang(), LayNguoiXuat(), Session.CurrentUser?.TenChiNhanh),
                recordCount: soBanGhi,
                statusCallback: msg => StatusMessage = msg,
                reportPeriod: yeuCau.MoTaKhoangThoiGian);
        }
        catch (Exception ex)
        {
            StatusMessage = "Xuất file thất bại: " + ex.Message;
            await ShowMessageAsync("Xuất file thất bại", $"Không thể xuất phiếu nhập của nhà cung cấp.\n\nChi tiết lỗi:\n{ex.Message}");
        }
    }

    [RelayCommand]
    private async Task XuatCongNoNhaCungCapAsync(NhaCungCapRowViewModel? row)
    {
        if (!await KiemTraQuyenAsync(PermissionKeys.SuppliersExport, "Bạn không có quyền xuất dữ liệu nhà cung cấp."))
            return;

        var nhaCungCap = row?.Supplier;
        if (nhaCungCap is null || nhaCungCap.Id == 0)
            return;

        var cuaSo = OwnerWindow ?? ReportExportService.LayCuaSoChinh();
        if (cuaSo is null)
            return;

        var yeuCau = await XuatBaoCaoDoiTuongWindow.ShowDialogAsync(
            cuaSo, LoaiXuatDoiTuong.CongNoNhaCungCap, nhaCungCap.TenNhaCungCap);
        if (yeuCau is null)
            return;

        try
        {
            StatusMessage = "Đang tải lịch sử công nợ của nhà cung cấp...";

            await _db.RecalculateDebtSnapshotsAsync(false, nhaCungCap.Id, null);
            var snapshots = await _db.GetDebtSnapshotsAsync(
                laKhachHang: false,
                doiTacId: nhaCungCap.Id,
                tuNgay: yeuCau.TuNgay,
                denNgay: yeuCau.DenNgay,
                keyword: null,
                page: 1,
                pageSize: int.MaxValue);

            if (snapshots.Count == 0)
            {
                await ShowMessageAsync("Xuất file",
                    $"Nhà cung cấp \"{nhaCungCap.TenNhaCungCap}\" không có giao dịch công nợ nào trong khoảng thời gian đã chọn.");
                StatusMessage = "Không có dữ liệu công nợ để xuất cho nhà cung cấp này.";
                return;
            }

            var tongHop = TongHopCongNoKy.TuSnapshot(snapshots);
            var tenLoai = yeuCau.LoaiBaoCao switch
            {
                LoaiBaoCaoXuat.TongQuan => "TomTat",
                LoaiBaoCaoXuat.ChiTiet => "ChiTiet",
                _ => "DayDu"
            };

            await ReportExportService.ExportReportAsync(
                cuaSo,
                $"Công nợ nhà cung cấp - {nhaCungCap.TenNhaCungCap}",
                BaoCaoDoiTuongExportHelper.TaoTenFile(
                    $"CongNoNCC_{tenLoai}", nhaCungCap.TenNhaCungCap, yeuCau.TuNgay, yeuCau.DenNgay),
                () => BaoCaoDoiTuongExcel.TaoCongNoExcel(
                    snapshots, yeuCau, TaoThongTinNhaCungCap(nhaCungCap),
                    LayTenCuaHang(), Session.CurrentUser?.TenChiNhanh,
                    ThongTinTiem.DiaChi, ThongTinTiem.SoDienThoai, LayNguoiXuat()),
                recordCount: tongHop.SoGiaoDich,
                statusCallback: msg => StatusMessage = msg,
                reportPeriod: yeuCau.MoTaKhoangThoiGian);
        }
        catch (Exception ex)
        {
            StatusMessage = "Xuất file công nợ thất bại: " + ex.Message;
            await ShowMessageAsync("Xuất file thất bại", $"Không thể xuất công nợ của nhà cung cấp.\n\nChi tiết lỗi:\n{ex.Message}");
        }
    }

    private static ThongTinDoiTuongXuat TaoThongTinKhachHang(KhachHang kh) => new()
    {
        Id = kh.Id,
        Ten = kh.TenKhachHang,
        Ma = kh.MaKhachHang ?? "",
        SoDienThoai = kh.SoDienThoai ?? "",
        DiaChi = TaoDiaChiDayDu(kh),
        LaKhachHang = true
    };

    private static ThongTinDoiTuongXuat TaoThongTinNhaCungCap(NhaCungCap ncc) => new()
    {
        Id = ncc.Id,
        Ten = ncc.TenNhaCungCap,
        Ma = ncc.MaNhaCungCap ?? "",
        SoDienThoai = ncc.SoDienThoai ?? "",
        DiaChi = string.Join(", ", new[]
        {
            ncc.DiaChi, ncc.PhuongXa, ncc.QuanHuyen, ncc.TinhThanh
        }.Where(x => !string.IsNullOrWhiteSpace(x))),
        LaKhachHang = false
    };

    private string LayTenCuaHang()
        => string.IsNullOrWhiteSpace(ThongTinTiem.TenTiem) ? "VỰA HOA NHÀ HUY" : ThongTinTiem.TenTiem;

    private static string LayNguoiXuat()
        => Session.CurrentUser?.HoTen ?? Session.CurrentUser?.TenDangNhap ?? "Hệ thống";
}
