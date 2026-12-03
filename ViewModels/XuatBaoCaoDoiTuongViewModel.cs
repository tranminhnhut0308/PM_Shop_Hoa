using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShopHoa.Helpers;
using ShopHoa.Models;
using ShopHoa.Services;

namespace ShopHoa.ViewModels;

/// <summary>Cửa sổ thiết lập xuất báo cáo cho từng khách hàng / nhà cung cấp (Issue #146).</summary>
public partial class XuatBaoCaoDoiTuongViewModel : ObservableObject
{
    [ObservableProperty] private string tieuDe = "Xuất file";
    [ObservableProperty] private string tenDoiTuong = "";
    [ObservableProperty] private string tieuDeTongQuan = "Danh sách chứng từ đơn giản";
    [ObservableProperty] private string tieuDeChiTiet = "Chi tiết từng chứng từ";
    [ObservableProperty] private string tieuDeDayDu = "Đầy đủ tất cả thông tin";
    [ObservableProperty] private bool isTongQuan;
    [ObservableProperty] private bool isChiTiet;
    [ObservableProperty] private bool isDayDu = true;
    [ObservableProperty] private bool baoGomGhiChu = true;
    [ObservableProperty] private bool hienThiDienGiai = true;
    [ObservableProperty] private bool hienThiDonViTinh = true;
    [ObservableProperty] private bool hienThiSoLuong = true;
    [ObservableProperty] private bool hienThiDonGia = true;
    [ObservableProperty] private bool hienThiGiamGia = true;
    [ObservableProperty] private bool hienThiVat = true;
    [ObservableProperty] private bool hienThiGiaBanTra = true;
    [ObservableProperty] private bool hienThiThanhTien = true;
    [ObservableProperty] private bool isTuChon;
    [ObservableProperty] private DateTimeOffset? tuNgay;
    [ObservableProperty] private DateTimeOffset? denNgay;
    [ObservableProperty] private string thongTinTomTat = "";

    public LoaiXuatDoiTuong Loai { get; private set; } = LoaiXuatDoiTuong.HoaDon;

    /// <summary>Giữ lại cho tương thích với các caller cũ; cửa sổ không còn hiển thị lựa chọn nội dung.</summary>
    public bool HienThiTuyChonNoiDung => false;

    public Action<YeuCauXuatDoiTuong?>? CloseAction { get; set; }

    public XuatBaoCaoDoiTuongViewModel()
    {
        ChonThangNay();
    }

    public void KhoiTao(LoaiXuatDoiTuong loai, string tenDoiTuong)
    {
        Loai = loai;
        TenDoiTuong = string.IsNullOrWhiteSpace(tenDoiTuong) ? "" : tenDoiTuong;
        OnPropertyChanged(nameof(HienThiTuyChonNoiDung));

        TieuDeDayDu = "Đầy đủ tất cả thông tin";

        ChonThangNay();
    }

    partial void OnIsTongQuanChanged(bool value) { if (value) CapNhatTomTat(); }
    partial void OnIsChiTietChanged(bool value) { if (value) CapNhatTomTat(); }
    partial void OnIsDayDuChanged(bool value) { if (value) CapNhatTomTat(); }
    partial void OnBaoGomGhiChuChanged(bool value) => CapNhatTomTat();
    partial void OnTuNgayChanged(DateTimeOffset? value) => CapNhatTomTat();
    partial void OnDenNgayChanged(DateTimeOffset? value) => CapNhatTomTat();

    private void DatKhoang(DateTime tu, DateTime den)
    {
        TuNgay = new DateTimeOffset(tu.Date);
        DenNgay = new DateTimeOffset(den.Date);
        CapNhatTomTat();
    }

    [RelayCommand] public void ChonHomNay() => DatKhoang(DateTime.Today, DateTime.Today);

    [RelayCommand] public void ChonTuanNay()
    {
        var today = DateTime.Today;
        var dauTuan = today.AddDays(-(int)today.DayOfWeek + (int)DayOfWeek.Monday);
        DatKhoang(dauTuan, today);
    }

    [RelayCommand] public void Chon7NgayQua() => DatKhoang(DateTime.Today.AddDays(-6), DateTime.Today);

    [RelayCommand] public void Chon30NgayQua() => DatKhoang(DateTime.Today.AddDays(-29), DateTime.Today);

    [RelayCommand] public void ChonThangNay()
        => DatKhoang(new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1), DateTime.Today);

    [RelayCommand] public void ChonThangTruoc()
    {
        var dauThangNay = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        var cuoiThangTruoc = dauThangNay.AddDays(-1);
        DatKhoang(new DateTime(cuoiThangTruoc.Year, cuoiThangTruoc.Month, 1), cuoiThangTruoc);
    }

    [RelayCommand] public void ChonThangNayAmLich()
    {
        var (tuNgayAm, _) = LunarDateHelper.KhoangThangAmLich(DateTime.Today);
        DatKhoang(tuNgayAm, DateTime.Today);
    }

    [RelayCommand] public void ChonThangTruocAmLich()
    {
        var (dauThangNayAm, _) = LunarDateHelper.KhoangThangAmLich(DateTime.Today);
        var cuoiThangTruocAm = dauThangNayAm.AddDays(-1);
        var (tuNgayAm, denNgayAm) = LunarDateHelper.KhoangThangAmLich(cuoiThangTruocAm);
        DatKhoang(tuNgayAm, denNgayAm);
    }

    [RelayCommand] public void ChonQuyNay()
    {
        var thang = DateTime.Today.Month;
        var thangDauQuy = ((thang - 1) / 3) * 3 + 1;
        DatKhoang(new DateTime(DateTime.Today.Year, thangDauQuy, 1), DateTime.Today);
    }

    [RelayCommand] public void ChonNamNay()
        => DatKhoang(new DateTime(DateTime.Today.Year, 1, 1), DateTime.Today);

    [RelayCommand] public void ChonNamNayAmLich()
        => DatKhoang(LunarDateHelper.BatDauNamAmLich(DateTime.Today), DateTime.Today);

    [RelayCommand] public void ChonToanThoiGian()
        => DatKhoang(new DateTime(2000, 1, 1), DateTime.Today);

    [RelayCommand] public void ChonTuChon()
    {
        IsTuChon = true;
        CapNhatTomTat();
    }

    private void CapNhatTomTat()
    {
        var tu = TuNgay?.DateTime ?? DateTime.Today;
        var den = DenNgay?.DateTime ?? DateTime.Today;
        var tg = BaoCaoDoiTuongExportHelper.MoTaKhoangThoiGian(tu, den);

        ThongTinTomTat =
            $"• Đối tượng: {(string.IsNullOrWhiteSpace(TenDoiTuong) ? "đang chọn" : TenDoiTuong)}\n" +
            $"• Nội dung: Đầy đủ tất cả thông tin\n" +
            $"• Thời gian: {tg}";
    }

    [RelayCommand]
    public void XacNhan()
    {
        var tu = TuNgay?.DateTime.Date ?? DateTime.Today;
        var den = DenNgay?.DateTime.Date ?? DateTime.Today;
        if (tu > den)
            (tu, den) = (den, tu);

        CloseAction?.Invoke(new YeuCauXuatDoiTuong
        {
            Loai = Loai,
            LoaiBaoCao = LoaiBaoCaoXuat.DayDu,
            TuNgay = tu,
            DenNgay = den,
            BaoGomGhiChu = true,
            HienThiDienGiai = true,
            HienThiDonViTinh = true,
            HienThiSoLuong = true,
            HienThiDonGia = true,
            HienThiGiamGia = true,
            HienThiVat = true,
            HienThiGiaBanTra = true,
            HienThiThanhTien = true,
            MoTaKhoangThoiGian = BaoCaoDoiTuongExportHelper.MoTaKhoangThoiGian(tu, den)
        });
    }

    [RelayCommand]
    public void Huy() => CloseAction?.Invoke(null);
}
