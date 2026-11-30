using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using ShopHoa.Helpers;
using ShopHoa.Models;
using ShopHoa.Services;

namespace ShopHoa.Views;

public partial class ChiTietThanhToanNhaCungCapWindow : Window
{
    private readonly DatabaseService _database;
    private readonly StoreInfoService _storeInfo;
    private ChiTietThanhToanNhaCungCap _chiTiet = new();

    public ChiTietThanhToanNhaCungCapWindow()
        : this(new DatabaseService(), new ChiTietThanhToanNhaCungCap())
    {
    }

    public ChiTietThanhToanNhaCungCapWindow(
        DatabaseService database,
        ChiTietThanhToanNhaCungCap chiTiet)
    {
        _database = database;
        _storeInfo = new StoreInfoService(database.TaoKetNoiAsync);
        InitializeComponent();
        Loaded += async (_, _) => await NapThongTinTiemAsync();
        HienThiChiTiet(chiTiet);
    }

    private void HienThiChiTiet(ChiTietThanhToanNhaCungCap chiTiet)
    {
        _chiTiet = chiTiet;
        Title = $"Chi tiết thanh toán công nợ NCC — {chiTiet.MaGiaoDich}";

        TxtLoaiGiaoDich.Text = "Thanh toán nhà cung cấp";
        TxtMaPhieuThuHeader.Text = chiTiet.MaGiaoDich;
        TxtSoTienHeader.Text = chiTiet.SoTienText;

        if (chiTiet.DaHuy)
        {
            StatusBadge.Background = Brush.Parse("#FEF3F2");
            TxtTrangThaiBadge.Text = "Đã hủy";
            TxtTrangThaiBadge.Foreground = Brush.Parse("#B42318");
        }
        else
        {
            StatusBadge.Background = Brush.Parse("#E7FBF2");
            TxtTrangThaiBadge.Text = "Hoàn thành";
            TxtTrangThaiBadge.Foreground = Brush.Parse("#027A48");
        }

        TxtMaGiaoDich.Text = HienThi(chiTiet.MaGiaoDich);
        TxtTenNhaCungCap.Text = HienThi(chiTiet.TenNhaCungCap);
        TxtDonViNhan.Text = chiTiet.DonViNhan;
        TxtSoDienThoai.Text = HienThi(chiTiet.SoDienThoai);
        TxtThoiGian.Text = chiTiet.ThoiGianText;
        TxtPhuongThuc.Text = chiTiet.PhuongThucHienThi;
        TxtNguonQuy.Text = chiTiet.NguonQuyHienThi;
        TxtMaThamChieu.Text = chiTiet.MaThamChieuHienThi;
        TxtNguoiThucHien.Text = HienThi(chiTiet.NguoiThucHien);
        TxtNoiDungChiTiet.Text = HienThi(chiTiet.GiaoDich.GhiChu);

        TxtCongNoTruoc.Text = chiTiet.CongNoTruocText;
        TxtSoTienChiTiet.Text = chiTiet.SoTienText;
        TxtCongNoSau.Text = chiTiet.CongNoSauText;
        TxtTienCanTru.Text = chiTiet.TienCanTruText;
        TxtTienDu.Text = chiTiet.TienDuText;
        TxtSoDuTraTruocSau.Text = chiTiet.SoDuTraTruocSauText;
        TxtCongNoSau.Foreground = Brush.Parse(chiTiet.DaTraHet ? "#027A48" : "#D92D20");

        HuyCard.IsVisible = chiTiet.DaHuy;
        TxtNguoiHuy.Text = chiTiet.NguoiHuy;
        TxtThoiGianHuy.Text = chiTiet.ThoiGianHuyText;
        TxtLyDoHuy.Text = chiTiet.LyDoHuy;
    }

    private static string HienThi(string? giaTri)
        => string.IsNullOrWhiteSpace(giaTri) ? "—" : giaTri.Trim();

    private async Task NapThongTinTiemAsync()
    {
        try
        {
            _chiTiet.ThongTinTiem = await _storeInfo.LayThongTinKemLogoAsync();
        }
        catch
        {
            _chiTiet.ThongTinTiem = new ThongTinTiem();
        }

        var tiem = _chiTiet.ThongTinTiem;
        TxtTenCuaHang.Text = string.IsNullOrWhiteSpace(tiem.TenTiem) ? "Shop Hoa" : tiem.TenTiem.Trim();
        TxtDiaChiCuaHang.Text = tiem.DiaChiHienThi;
    }

    private void OnInClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            var duongDan = PhieuChiPrintService.LuuFileTam(_chiTiet);
            Process.Start(new ProcessStartInfo { FileName = duongDan, UseShellExecute = true });
            HienThiTrangThai("Đã mở bản in trong trình duyệt.", "#027A48");
        }
        catch (Exception ex)
        {
            HienThiLoi("Không mở được bản in: " + ex.Message);
        }
    }

    private async void OnPdfClick(object? sender, RoutedEventArgs e)
    {
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Lưu biên nhận thanh toán nhà cung cấp (PDF)",
            SuggestedFileName = PhieuChiPrintService.TaoTenFilePdf(_chiTiet.MaGiaoDich),
            DefaultExtension = "pdf",
            ShowOverwritePrompt = true,
            FileTypeChoices = [new FilePickerFileType("PDF") { Patterns = ["*.pdf"] }]
        });
        if (file is null)
            return;

        BtnPdf.IsEnabled = false;
        try
        {
            var (thanhCong, _, loi) = await PhieuChiPrintService.XuatPdfAsync(
                _chiTiet, file.Path.LocalPath);
            if (thanhCong)
            {
                HienThiTrangThai("Đã lưu file PDF biên nhận.", "#027A48");
                await NotificationWindow.ShowSuccessAsync("Đã lưu file PDF biên nhận.", "Xuất PDF", this);
            }
            else
            {
                HienThiLoi("Không xuất được PDF: " + loi);
                await NotificationWindow.ShowErrorAsync("Không xuất được PDF: " + loi, "Lỗi xuất PDF", this);
            }
        }
        catch (Exception ex)
        {
            HienThiLoi("Không xuất được PDF: " + ex.Message);
            await NotificationWindow.ShowErrorAsync("Không xuất được PDF: " + ex.Message, "Lỗi xuất PDF", this);
        }
        finally
        {
            BtnPdf.IsEnabled = true;
        }
    }

    private async void OnExcelClick(object? sender, RoutedEventArgs e)
    {
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Xuất chi tiết thanh toán công nợ nhà cung cấp ra Excel",
            SuggestedFileName = $"PhieuChi_{_chiTiet.MaGiaoDich}_{DateTime.Now:yyyyMMdd}.xlsx",
            DefaultExtension = "xlsx",
            ShowOverwritePrompt = true,
            FileTypeChoices = [new FilePickerFileType("Excel") { Patterns = ["*.xlsx"] }]
        });

        if (file is null)
            return;

        BtnExcel.IsEnabled = false;
        try
        {
            using var workbook = PhieuChiExcel.TaoWorkbook(
                _chiTiet,
                _chiTiet.TenCuaHang,
                Session.CurrentUser?.HoTen ?? Session.CurrentUser?.TenDangNhap);
            workbook.SaveAs(file.Path.LocalPath);

            HienThiTrangThai($"Đã xuất Excel: {file.Path.LocalPath}", "#027A48");
            await NotificationWindow.ShowSuccessAsync(
                $"Đã xuất chi tiết giao dịch ra Excel thành công:\n{file.Path.LocalPath}",
                "Xuất Excel hoàn tất",
                this);
        }
        catch (Exception ex)
        {
            HienThiLoi("Không xuất được Excel: " + ex.Message);
            await NotificationWindow.ShowErrorAsync(
                "Không xuất được Excel: " + ex.Message,
                "Lỗi xuất Excel",
                this);
        }
        finally
        {
            BtnExcel.IsEnabled = true;
        }
    }

    private async void OnSaoChepClick(object? sender, RoutedEventArgs e)
    {
        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard is null)
        {
            HienThiLoi("Không truy cập được bảng nhớ tạm.");
            return;
        }

        try
        {
            await clipboard.SetTextAsync(_chiTiet.TaoNoiDungSaoChep());
            HienThiTrangThai("Đã sao chép nội dung biên nhận.", "#027A48");
        }
        catch (Exception ex)
        {
            HienThiLoi("Không sao chép được: " + ex.Message);
        }
    }

    private void OnDongClick(object? sender, RoutedEventArgs e) => Close();

    private void HienThiTrangThai(string noiDung, string mau)
    {
        TxtTrangThai.Text = noiDung;
        TxtTrangThai.Foreground = Brush.Parse(mau);
    }

    private void HienThiLoi(string noiDung) => HienThiTrangThai(noiDung, "#B42318");
}
