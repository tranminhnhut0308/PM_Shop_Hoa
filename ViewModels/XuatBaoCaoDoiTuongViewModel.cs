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
    [ObservableProperty] private string tieuDeDayDu = "Đầy đủ (tổng quan + chi tiết)";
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

    /// <summary>
    /// Công nợ luôn xuất theo mẫu đầy đủ; chỉ các báo cáo hóa đơn/phiếu nhập
    /// mới cần cho người dùng chọn kiểu nội dung.
    /// </summary>
    public bool HienThiTuyChonNoiDung =>
        Loai != LoaiXuatDoiTuong.CongNoKhachHang
        && Loai != LoaiXuatDoiTuong.CongNoNhaCungCap;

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

        switch (loai)
        {
            case LoaiXuatDoiTuong.PhieuNhap:
                TieuDeTongQuan = "Danh sách phiếu nhập (thông tin cơ bản)";
                TieuDeChiTiet = "Chi tiết hàng nhập theo từng phiếu";
                TieuDeDayDu = "Đầy đủ (danh sách + chi tiết hàng nhập)";
                break;
            case LoaiXuatDoiTuong.CongNoKhachHang:
            case LoaiXuatDoiTuong.CongNoNhaCungCap:
                TieuDeTongQuan = "Công nợ tóm tắt (mỗi giao dịch một dòng)";
                TieuDeChiTiet = "Công nợ chi tiết (theo mẫu báo cáo)";
                TieuDeDayDu = "Đầy đủ (chi tiết + tóm tắt)";
                break;
            default:
                TieuDeTongQuan = "Danh sách hóa đơn (thông tin cơ bản)";
                TieuDeChiTiet = "Chi tiết sản phẩm theo từng hóa đơn";
                TieuDeDayDu = "Đầy đủ (danh sách + chi tiết sản phẩm)";
                break;
        }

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
        var loai = IsTongQuan ? TieuDeTongQuan : (IsChiTiet ? TieuDeChiTiet : TieuDeDayDu);
        var tu = TuNgay?.DateTime ?? DateTime.Today;
        var den = DenNgay?.DateTime ?? DateTime.Today;
        var tg = BaoCaoDoiTuongExportHelper.MoTaKhoangThoiGian(tu, den);
        var ghiChu = BaoGomGhiChu ? "có ghi chú" : "không ghi chú";

        ThongTinTomTat =
            $"• Đối tượng: {(string.IsNullOrWhiteSpace(TenDoiTuong) ? "đang chọn" : TenDoiTuong)}\n" +
            $"• Nội dung: {loai}\n" +
            $"• Thời gian: {tg}\n" +
            $"• Ghi chú: {ghiChu}";
    }

    [RelayCommand]
    public void XacNhan()
    {
        var tu = TuNgay?.DateTime.Date ?? DateTime.Today;
        var den = DenNgay?.DateTime.Date ?? DateTime.Today;
        if (tu > den)
            (tu, den) = (den, tu);

        var loaiBaoCao = HienThiTuyChonNoiDung
            ? (IsTongQuan
                ? LoaiBaoCaoXuat.TongQuan
                : (IsChiTiet ? LoaiBaoCaoXuat.ChiTiet : LoaiBaoCaoXuat.DayDu))
            : LoaiBaoCaoXuat.DayDu;

        CloseAction?.Invoke(new YeuCauXuatDoiTuong
        {
            Loai = Loai,
            LoaiBaoCao = loaiBaoCao,
            TuNgay = tu,
            DenNgay = den,
            BaoGomGhiChu = BaoGomGhiChu,
            HienThiDienGiai = HienThiDienGiai,
            HienThiDonViTinh = HienThiDonViTinh,
            HienThiSoLuong = HienThiSoLuong,
            HienThiDonGia = HienThiDonGia,
            HienThiGiamGia = HienThiGiamGia,
            HienThiVat = HienThiVat,
            HienThiGiaBanTra = HienThiGiaBanTra,
            HienThiThanhTien = HienThiThanhTien,
            MoTaKhoangThoiGian = BaoCaoDoiTuongExportHelper.MoTaKhoangThoiGian(tu, den)
        });
    }

    [RelayCommand]
    public void Huy() => CloseAction?.Invoke(null);
}
