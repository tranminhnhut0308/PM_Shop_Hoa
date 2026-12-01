using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using ShopHoa.Helpers;
using ShopHoa.Models;

namespace ShopHoa.Views;

public partial class ThuNoKhachHangWindow : Window
{
    private static readonly IReadOnlyList<PhuongThucOption> DanhSachPhuongThuc = new[]
    {
        new PhuongThucOption { Ma = "TIEN_MAT", Ten = "Tiền mặt" },
        new PhuongThucOption { Ma = "CHUYEN_KHOAN", Ten = "Chuyển khoản" },
        new PhuongThucOption { Ma = "THE", Ten = "Thẻ" },
        new PhuongThucOption { Ma = "VI_DIEN_TU", Ten = "Ví điện tử" }
    };

    private readonly decimal _conNo;
    private readonly decimal _soDuTraTruoc;
    private readonly uint? _nguoiThucHienIdMacDinh;
    private bool _dangDinhDangSoTien;
    private string _soTienHopLeCuoi = string.Empty;

    public ThuNoKhachHangWindow()
        : this("", "Khách hàng", 0m, 0m, Array.Empty<SoQuyLuaChonItem>(), null)
    {
    }

    public ThuNoKhachHangWindow(
        string maKhachHang,
        string tenKhachHang,
        decimal conNo,
        IReadOnlyList<SoQuyLuaChonItem>? nguoiThuOptions = null,
        uint? nguoiThucHienIdMacDinh = null)
        : this(maKhachHang, tenKhachHang, conNo, 0m, nguoiThuOptions, nguoiThucHienIdMacDinh)
    {
    }

    public ThuNoKhachHangWindow(
     string maKhachHang,
     string tenKhachHang,
     decimal conNo,
     decimal soDuTraTruoc,
     IReadOnlyList<SoQuyLuaChonItem>? nguoiThuOptions = null,
     uint? nguoiThucHienIdMacDinh = null)
    {
        InitializeComponent();

        // Thêm 2 dòng này
        TxtSoTienThu = this.FindControl<TextBox>("TxtSoTienThu")
            ?? throw new InvalidOperationException("Không tìm thấy TxtSoTienThu");

        CboPhuongThuc.ItemsSource = DanhSachPhuongThuc;
        CboPhuongThuc.SelectedIndex = 0;

        var danhSachNguoiThu = nguoiThuOptions ?? Array.Empty<SoQuyLuaChonItem>();
        CboNguoiThu.ItemsSource = danhSachNguoiThu;
        _nguoiThucHienIdMacDinh = nguoiThucHienIdMacDinh;
        CboNguoiThu.SelectedItem = danhSachNguoiThu.FirstOrDefault(option =>
            uint.TryParse(option.GiaTri, out var id) && id == nguoiThucHienIdMacDinh);

        _conNo = Math.Max(0m, conNo);
        _soDuTraTruoc = Math.Max(0m, soDuTraTruoc);

        TxtMaKhachHang.Text = string.IsNullOrWhiteSpace(maKhachHang) ? "—" : maKhachHang;
        TxtKhachHang.Text = string.IsNullOrWhiteSpace(tenKhachHang) ? "Khách lẻ" : tenKhachHang;
        TxtConNo.Text = $"{MoneyInput.Format(conNo)} đ";
        TxtSoDuTraTruocHienTai.Text = $"{MoneyInput.Format(soDuTraTruoc)} đ";

        // Không điền sẵn số tiền
        TxtSoTienThu.Text = "";
        NumericTextEdit.ApDung(
            TxtSoTienThu,
            MoneyInput.GiaTienToiDa,
            allowDecimal: false,
            tenTruong: "Số tiền thu",
            onCommit: CapNhatConNoSauThu,
            onTextChanged: _ => CapNhatConNoSauThu());

        var bayGio = DateTime.Now;
        NgayThanhToanPicker.Value = new DateTime(
            bayGio.Year, bayGio.Month, bayGio.Day,
            bayGio.Hour, bayGio.Minute, 0);

        CapNhatConNoSauThu();
    }

    private void OnConfirmClick(object? sender, RoutedEventArgs e)
    {
        if (!TryDocSoTien(TxtSoTienThu.Text, out var soTien) || soTien <= 0m)
        {
            HienLoi("Vui lòng nhập số tiền thu hợp lệ và lớn hơn 0.");
            return;
        }

        if (NgayThanhToanPicker.Value is not { } thoiGian)
        {
            HienLoi("Vui lòng nhập ngày giờ thanh toán hợp lệ theo định dạng dd/MM/yyyy HH:mm.");
            return;
        }

        var nguoiThucHienId = CboNguoiThu.SelectedItem is SoQuyLuaChonItem nguoiThu
            && uint.TryParse(nguoiThu.GiaTri, out var selectedId)
                ? selectedId
                : _nguoiThucHienIdMacDinh;

        var ketQua = new ThuNoKhachHangYeuCau
        {
            SoTien = soTien,
            PhuongThuc = (CboPhuongThuc.SelectedItem as PhuongThucOption)?.Ma ?? "TIEN_MAT",
            MaThamChieu = string.IsNullOrWhiteSpace(TxtMaThamChieu.Text)
                ? null
                : TxtMaThamChieu.Text.Trim(),
            GhiChu = string.IsNullOrWhiteSpace(TxtGhiChu.Text)
                ? null
                : TxtGhiChu.Text.Trim(),
            ThoiGian = thoiGian,
            NguoiThucHienId = nguoiThucHienId
        };

        Close(ketQua);
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e) => Close(null);

    private void CapNhatConNoSauThu()
    {
        // Chỉ đọc, không ghi ngược → an toàn với IME tiếng Việt
        var soTien = TryDocSoTien(TxtSoTienThu.Text, out var value) ? value : 0m;

        var congNoDuocThanhToan = Math.Min(soTien, _conNo);
        var tienDu = Math.Max(0m, soTien - _conNo);
        var conNoSauThu = _conNo - soTien;
        var soDuTraTruocSau = _soDuTraTruoc + tienDu;

        TxtCongNoDuocThanhToan.Text = $"{MoneyInput.Format(congNoDuocThanhToan)} đ";
        TxtTienThanhToanDu.Text = $"{MoneyInput.Format(tienDu)} đ";
        TxtConNoSauThu.Text = $"{MoneyInput.Format(conNoSauThu)} đ";
        TxtConNoSauThu.Foreground = conNoSauThu > 0m
            ? Avalonia.Media.Brush.Parse("#D64545")
            : Avalonia.Media.Brush.Parse("#087F6E");
        TxtSoDuTraTruocSau.Text = $"{MoneyInput.Format(soDuTraTruocSau)} đ";
    }

    private static bool TryDocSoTien(string? text, out decimal amount)
    {
        amount = 0m;
        if (string.IsNullOrWhiteSpace(text) || text.Contains(','))
            return false;

        return text.Any(char.IsDigit)
               && MoneyInput.TryParse(text, false, out amount, out _);
    }

    private void HienLoi(string thongDiep)
    {
        TxtLoi.Text = thongDiep;
        TxtLoi.IsVisible = true;
    }

}