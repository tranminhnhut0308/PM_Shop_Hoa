using System;
using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Interactivity;
using ShopHoa.Controls;
using ShopHoa.Models;

namespace ShopHoa.Views;

public partial class ThanhToanCongNoNhaCungCapWindow : Window
{
    private static readonly IReadOnlyList<PhuongThucOption> PhuongThucOptions =
    [
        new PhuongThucOption { Ma = "TIEN_MAT", Ten = "Tiền mặt" },
        new PhuongThucOption { Ma = "CHUYEN_KHOAN", Ten = "Chuyển khoản" },
        new PhuongThucOption { Ma = "THE", Ten = "Thẻ" },
        new PhuongThucOption { Ma = "VI_DIEN_TU", Ten = "Ví điện tử" }
    ];

    private readonly decimal _conNo;
    private readonly decimal _soDuTraTruoc;

    public ThanhToanCongNoNhaCungCapWindow()
        : this("", "Nhà cung cấp", 0m, 0m, "")
    {
    }

    public ThanhToanCongNoNhaCungCapWindow(
        string maNhaCungCap,
        string tenNhaCungCap,
        decimal conNo,
        string nguoiThucHien)
        : this(maNhaCungCap, tenNhaCungCap, conNo, 0m, nguoiThucHien)
    {
    }

    public ThanhToanCongNoNhaCungCapWindow(
        string maNhaCungCap,
        string tenNhaCungCap,
        decimal conNo,
        decimal soDuTraTruoc,
        string nguoiThucHien)
    {
        InitializeComponent();

        _conNo = Math.Max(0m, conNo);
        _soDuTraTruoc = Math.Max(0m, soDuTraTruoc);

        TxtMaNhaCungCap.Text = maNhaCungCap;
        TxtNhaCungCap.Text = tenNhaCungCap;
        TxtCongNo.Text = $"{conNo:N0} đ";
        TxtSoDuTraTruocHienTai.Text = $"{soDuTraTruoc:N0} đ";
        TxtNguoiThucHien.Text = nguoiThucHien;

        CboPhuongThuc.ItemsSource = PhuongThucOptions;
        CboPhuongThuc.SelectedIndex = 0;

        TxtSoTienThanhToan.Value = 0m;
        TxtSoTienThanhToan.ValueChanged += (_, _) => CapNhatCongNoSau();

        var bayGio = DateTime.Now;
        NgayThanhToanPicker.Value = new DateTime(
            bayGio.Year, bayGio.Month, bayGio.Day,
            bayGio.Hour, bayGio.Minute, 0);

        CapNhatCongNoSau();
    }

    private void OnConfirmClick(object? sender, RoutedEventArgs e)
    {
        var btn = sender as Button;

        TxtSoTienThanhToan.CommitInput();
        var amount = TxtSoTienThanhToan.Value;
        if (amount <= 0m)
        {
            HienLoi("Vui lòng nhập số tiền thanh toán hợp lệ và lớn hơn 0.");
            return;
        }

        if (NgayThanhToanPicker.Value is not { } thoiGian)
        {
            HienLoi("Vui lòng nhập ngày giờ thanh toán hợp lệ theo định dạng dd/MM/yyyy HH:mm.");
            return;
        }

        if (btn != null)
            btn.IsEnabled = false;

        try
        {
            Close(new ThanhToanCongNoNhaCungCapYeuCau
            {
                SoTien = amount,
                PhuongThuc = (CboPhuongThuc.SelectedItem as PhuongThucOption)?.Ma ?? "TIEN_MAT",
                MaThamChieu = string.IsNullOrWhiteSpace(TxtMaThamChieu.Text)
                    ? null
                    : TxtMaThamChieu.Text.Trim(),
                GhiChu = string.IsNullOrWhiteSpace(TxtGhiChu.Text)
                    ? null
                    : TxtGhiChu.Text.Trim(),
                ThoiGian = thoiGian
            });
        }
        catch
        {
            if (btn != null)
                btn.IsEnabled = true;
            throw;
        }
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e) => Close(null);

    private void CapNhatCongNoSau()
    {
        var amount = TxtSoTienThanhToan.Value;

        var congNoDuocThanhToan = Math.Min(amount, _conNo);
        var tienDu = Math.Max(0m, amount - _conNo);
        var conNoSau = Math.Max(0m, _conNo - amount);
        var soDuTraTruocSau = _soDuTraTruoc + tienDu;

        TxtCongNoDuocThanhToan.Text = $"{congNoDuocThanhToan:N0} đ";
        TxtTienThanhToanDu.Text = $"{tienDu:N0} đ";
        TxtCongNoSau.Text = $"{conNoSau:N0} đ";
        TxtCongNoSau.Foreground = conNoSau > 0m
            ? Avalonia.Media.Brush.Parse("#D64545")
            : Avalonia.Media.Brush.Parse("#087F6E");

        TxtSoDuTraTruocSau.Text = $"{soDuTraTruocSau:N0} đ";
    }



    private void HienLoi(string message)
    {
        TxtLoi.Text = message;
        TxtLoi.IsVisible = true;
    }
}