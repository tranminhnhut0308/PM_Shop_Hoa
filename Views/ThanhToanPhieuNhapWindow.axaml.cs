using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Interactivity;
using ShopHoa.Helpers;
using ShopHoa.Models;

namespace ShopHoa.Views;

public partial class ThanhToanPhieuNhapWindow : Window
{
    private static readonly IReadOnlyList<PhuongThucOption> DanhSachPhuongThuc = new[]
    {
        new PhuongThucOption { Ma = "TIEN_MAT", Ten = "Tiền mặt" },
        new PhuongThucOption { Ma = "CHUYEN_KHOAN", Ten = "Chuyển khoản" },
        new PhuongThucOption { Ma = "THE", Ten = "Thẻ" },
        new PhuongThucOption { Ma = "VI_DIEN_TU", Ten = "Ví điện tử" }
    };

    private readonly decimal _tongTienNhap;
    private readonly decimal _conNo;

    public ThanhToanPhieuNhapWindow()
        : this(new PhieuNhapHang())
    {
    }

    public ThanhToanPhieuNhapWindow(PhieuNhapHang phieu)
        : this(
            phieu.TenNhaCungCap,
            phieu.TongTienNhap,
            phieu.DaThanhToan,
            phieu.ConNo,
            phieu.PhuongThucThanhToan)
    {
    }

    public ThanhToanPhieuNhapWindow(PhieuNhapHangDetail detail)
        : this(
            detail.TenNhaCungCap,
            detail.TongTienNhap,
            detail.DaThanhToan,
            detail.ConNo,
            detail.PhuongThucThanhToan)
    {
    }

    private ThanhToanPhieuNhapWindow(
        string? tenNhaCungCap,
        decimal tongTienNhap,
        decimal daThanhToan,
        decimal conNo,
        string? phuongThuc)
    {
        InitializeComponent();

        CboPhuongThuc.ItemsSource = DanhSachPhuongThuc;
        CboPhuongThuc.SelectedIndex = TimChiSoPhuongThuc(phuongThuc);
        NgayThanhToanBox.Value = System.DateTime.Today;

        _tongTienNhap = tongTienNhap;
        _conNo = conNo;

        TxtNhaCungCap.Text = string.IsNullOrWhiteSpace(tenNhaCungCap)
            ? "Không có nhà cung cấp"
            : tenNhaCungCap;
        TxtTongTien.Text = $"{MoneyInput.Format(tongTienNhap)} đ";
        TxtDaThanhToan.Text = $"{MoneyInput.Format(daThanhToan)} đ";
        TxtConNo.Text = $"{MoneyInput.Format(conNo)} đ";

        // Mặc định thanh toán hết phần còn nợ cho tiện.
        TienThanhToanBox.Value = conNo > 0m ? conNo : 0m;
    }

    private static int TimChiSoPhuongThuc(string? ma)
    {
        if (string.IsNullOrWhiteSpace(ma))
            return 0;

        for (var i = 0; i < DanhSachPhuongThuc.Count; i++)
        {
            if (string.Equals(DanhSachPhuongThuc[i].Ma, ma.Trim(), System.StringComparison.OrdinalIgnoreCase))
                return i;
        }

        return 0;
    }

    private void OnConfirmClick(object? sender, RoutedEventArgs e)
    {
        TienThanhToanBox.CommitInput();
        var soTien = TienThanhToanBox.Value;

        if (soTien <= 0)
        {
            HienLoi("Số tiền thanh toán phải lớn hơn 0.");
            return;
        }

        if (soTien > _conNo)
        {
            HienLoi($"Số tiền thanh toán ({MoneyInput.Format(soTien)} đ) "
                + $"vượt quá công nợ còn lại ({MoneyInput.Format(_conNo)} đ).");
            return;
        }

        if (_tongTienNhap <= 0 && _conNo <= 0)
        {
            HienLoi("Phiếu nhập không còn công nợ để thanh toán.");
            return;
        }

        if (NgayThanhToanBox.Value is not { } ngayThanhToan)
        {
            HienLoi("Vui lòng nhập ngày thanh toán hợp lệ theo định dạng dd/MM/yyyy.");
            return;
        }

        var bayGio = System.DateTime.Now;
        var thoiGianThanhToan = new System.DateTime(
            ngayThanhToan.Year, ngayThanhToan.Month, ngayThanhToan.Day,
            bayGio.Hour, bayGio.Minute, bayGio.Second);

        var ketQua = new ThanhToanPhieuNhapYeuCau
        {
            SoTien = soTien,
            PhuongThuc = (CboPhuongThuc.SelectedItem as PhuongThucOption)?.Ma ?? "TIEN_MAT",
            ThoiGian = thoiGianThanhToan,
            GhiChu = string.IsNullOrWhiteSpace(TxtGhiChu.Text) ? null : TxtGhiChu.Text.Trim()
        };

        Close(ketQua);
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e)
    {
        Close(null);
    }

    private void HienLoi(string thongDiep)
    {
        TxtLoi.Text = thongDiep;
        TxtLoi.IsVisible = true;
    }
}
