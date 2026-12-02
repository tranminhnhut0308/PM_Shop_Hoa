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
    [ObservableProperty] private string presetDangChon = "ThangNay";
    [ObservableProperty] private string nhanGiaBanNhap = "Giá bán / giá nhập";
    [ObservableProperty] private DateTimeOffset? tuNgay;
    [ObservableProperty] private DateTimeOffset? denNgay;
    [ObservableProperty] private string thongTinTomTat = "";

    private bool _dangDatPreset;

    public bool IsPresetHomNay => PresetDangChon == "HomNay";
    public bool IsPresetTuanNay => PresetDangChon == "TuanNay";
    public bool IsPreset7NgayQua => PresetDangChon == "7NgayQua";
    public bool IsPreset30NgayQua => PresetDangChon == "30NgayQua";
    public bool IsPresetThangNay => PresetDangChon == "ThangNay";
    public bool IsPresetThangTruoc => PresetDangChon == "ThangTruoc";
    public bool IsPresetThangNayAmLich => PresetDangChon == "ThangNayAmLich";
    public bool IsPresetThangTruocAmLich => PresetDangChon == "ThangTruocAmLich";
    public bool IsPresetQuyNay => PresetDangChon == "QuyNay";
    public bool IsPresetQuyTruoc => PresetDangChon == "QuyTruoc";
    public bool IsPresetNamNay => PresetDangChon == "NamNay";
    public bool IsPresetNamTruoc => PresetDangChon == "NamTruoc";
    public bool IsPresetNamNayAmLich => PresetDangChon == "NamNayAmLich";
    public bool IsPresetToanThoiGian => PresetDangChon == "ToanThoiGian";
    public bool IsPresetTuChon => PresetDangChon == "TuChon";

    public LoaiXuatDoiTuong Loai { get; private set; } = LoaiXuatDoiTuong.HoaDon;

    public Action<YeuCauXuatDoiTuong?>? CloseAction { get; set; }

    public XuatBaoCaoDoiTuongViewModel()
    {
        ChonThangNay();
    }

    public void KhoiTao(LoaiXuatDoiTuong loai, string tenDoiTuong)
    {
        Loai = loai;
        TenDoiTuong = string.IsNullOrWhiteSpace(tenDoiTuong) ? "" : tenDoiTuong;

        switch (loai)
        {
            case LoaiXuatDoiTuong.PhieuNhap:
                TieuDeTongQuan = "Chỉ danh sách phiếu nhập";
                TieuDeChiTiet = "Chỉ chi tiết phiếu nhập (từng sản phẩm)";
                TieuDeDayDu = "Cả danh sách phiếu nhập và chi tiết phiếu nhập (kèm tổng hợp)";
                NhanGiaBanNhap = "Giá nhập";
                break;
            case LoaiXuatDoiTuong.CongNoKhachHang:
            case LoaiXuatDoiTuong.CongNoNhaCungCap:
                TieuDeTongQuan = "Công nợ tóm tắt (mỗi giao dịch một dòng)";
                TieuDeChiTiet = "Công nợ chi tiết (theo mẫu báo cáo)";
                TieuDeDayDu = "Đầy đủ (chi tiết + tóm tắt)";
                NhanGiaBanNhap = "Giá bán/trả";
                break;
            default:
                TieuDeTongQuan = "Chỉ danh sách hóa đơn";
                TieuDeChiTiet = "Chỉ chi tiết hóa đơn (từng sản phẩm)";
                TieuDeDayDu = "Cả danh sách hóa đơn và chi tiết hóa đơn (kèm tổng hợp)";
                NhanGiaBanNhap = "Giá bán";
                break;
        }

        ChonThangNay();
    }

    partial void OnPresetDangChonChanged(string value)
    {
        OnPropertyChanged(nameof(IsPresetHomNay));
        OnPropertyChanged(nameof(IsPresetTuanNay));
        OnPropertyChanged(nameof(IsPreset7NgayQua));
        OnPropertyChanged(nameof(IsPreset30NgayQua));
        OnPropertyChanged(nameof(IsPresetThangNay));
        OnPropertyChanged(nameof(IsPresetThangTruoc));
        OnPropertyChanged(nameof(IsPresetThangNayAmLich));
        OnPropertyChanged(nameof(IsPresetThangTruocAmLich));
        OnPropertyChanged(nameof(IsPresetQuyNay));
        OnPropertyChanged(nameof(IsPresetQuyTruoc));
        OnPropertyChanged(nameof(IsPresetNamNay));
        OnPropertyChanged(nameof(IsPresetNamTruoc));
        OnPropertyChanged(nameof(IsPresetNamNayAmLich));
        OnPropertyChanged(nameof(IsPresetToanThoiGian));
        OnPropertyChanged(nameof(IsPresetTuChon));
    }

    partial void OnIsTongQuanChanged(bool value) { if (value) CapNhatTomTat(); }
    partial void OnIsChiTietChanged(bool value) { if (value) CapNhatTomTat(); }
    partial void OnIsDayDuChanged(bool value) { if (value) CapNhatTomTat(); }
    partial void OnBaoGomGhiChuChanged(bool value) => CapNhatTomTat();
    partial void OnTuNgayChanged(DateTimeOffset? value)
    {
        if (!_dangDatPreset)
        {
            IsTuChon = true;
            PresetDangChon = "TuChon";
        }
        CapNhatTomTat();
    }
    partial void OnDenNgayChanged(DateTimeOffset? value)
    {
        if (!_dangDatPreset)
        {
            IsTuChon = true;
            PresetDangChon = "TuChon";
        }
        CapNhatTomTat();
    }

    private static DateTime HomNay() => VietnameseCalendar.Today().Date;

    public static DateTime TinhDauTuan(DateTime ngay)
    {
        var d = ngay.Date;
        var offset = ((int)d.DayOfWeek + 6) % 7; // Thứ 2 = 0 ... Chủ nhật = 6
        return d.AddDays(-offset);
    }

    private static DateTimeOffset NgayVietNam(DateTime ngay)
        => new(ngay.Date, TimeSpan.FromHours(7));

    private void DatKhoang(DateTime tu, DateTime den, string preset)
    {
        _dangDatPreset = true;
        try
        {
            TuNgay = NgayVietNam(tu);
            DenNgay = NgayVietNam(den);
            IsTuChon = preset == "TuChon";
            PresetDangChon = preset;
        }
        finally
        {
            _dangDatPreset = false;
        }
        CapNhatTomTat();
    }

    [RelayCommand] public void ChonHomNay() => DatKhoang(HomNay(), HomNay(), "HomNay");

    [RelayCommand] public void ChonTuanNay()
    {
        var today = HomNay();
        DatKhoang(TinhDauTuan(today), today, "TuanNay");
    }

    [RelayCommand] public void Chon7NgayQua() => DatKhoang(HomNay().AddDays(-6), HomNay(), "7NgayQua");

    [RelayCommand] public void Chon30NgayQua() => DatKhoang(HomNay().AddDays(-29), HomNay(), "30NgayQua");

    [RelayCommand] public void ChonThangNay()
        => DatKhoang(new DateTime(HomNay().Year, HomNay().Month, 1), HomNay(), "ThangNay");

    [RelayCommand] public void ChonThangTruoc()
    {
        var dauThangNay = new DateTime(HomNay().Year, HomNay().Month, 1);
        var cuoiThangTruoc = dauThangNay.AddDays(-1);
        DatKhoang(new DateTime(cuoiThangTruoc.Year, cuoiThangTruoc.Month, 1), cuoiThangTruoc, "ThangTruoc");
    }

    [RelayCommand] public void ChonThangNayAmLich()
    {
        var (tuNgayAm, _) = LunarDateHelper.KhoangThangAmLich(HomNay());
        DatKhoang(tuNgayAm, HomNay(), "ThangNayAmLich");
    }

    [RelayCommand] public void ChonThangTruocAmLich()
    {
        var (dauThangNayAm, _) = LunarDateHelper.KhoangThangAmLich(HomNay());
        var cuoiThangTruocAm = dauThangNayAm.AddDays(-1);
        var (tuNgayAm, denNgayAm) = LunarDateHelper.KhoangThangAmLich(cuoiThangTruocAm);
        DatKhoang(tuNgayAm, denNgayAm, "ThangTruocAmLich");
    }

    [RelayCommand] public void ChonQuyNay()
    {
        var today = HomNay();
        var thangDauQuy = ((today.Month - 1) / 3) * 3 + 1;
        DatKhoang(new DateTime(today.Year, thangDauQuy, 1), today, "QuyNay");
    }

    [RelayCommand] public void ChonQuyTruoc()
    {
        var dauQuyNay = new DateTime(HomNay().Year, ((HomNay().Month - 1) / 3) * 3 + 1, 1);
        var cuoiQuyTruoc = dauQuyNay.AddDays(-1);
        var thangDauQuyTruoc = ((cuoiQuyTruoc.Month - 1) / 3) * 3 + 1;
        DatKhoang(new DateTime(cuoiQuyTruoc.Year, thangDauQuyTruoc, 1), cuoiQuyTruoc, "QuyTruoc");
    }

    [RelayCommand] public void ChonNamNay()
        => DatKhoang(new DateTime(HomNay().Year, 1, 1), HomNay(), "NamNay");

    [RelayCommand] public void ChonNamTruoc()
        => DatKhoang(new DateTime(HomNay().Year - 1, 1, 1), new DateTime(HomNay().Year - 1, 12, 31), "NamTruoc");

    [RelayCommand] public void ChonNamNayAmLich()
        => DatKhoang(LunarDateHelper.BatDauNamAmLich(HomNay()), HomNay(), "NamNayAmLich");

    [RelayCommand] public void ChonToanThoiGian()
        => DatKhoang(new DateTime(2000, 1, 1), HomNay(), "ToanThoiGian");

    [RelayCommand] public void ChonTuChon()
    {
        IsTuChon = true;
        PresetDangChon = "TuChon";
        CapNhatTomTat();
    }

    private void CapNhatTomTat()
    {
        var loai = IsTongQuan ? TieuDeTongQuan : (IsChiTiet ? TieuDeChiTiet : TieuDeDayDu);
        var tu = TuNgay?.DateTime ?? HomNay();
        var den = DenNgay?.DateTime ?? HomNay();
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
        var tu = TuNgay?.DateTime.Date ?? HomNay();
        var den = DenNgay?.DateTime.Date ?? HomNay();
        if (tu > den)
            (tu, den) = (den, tu);

        var loaiBaoCao = IsTongQuan
            ? LoaiBaoCaoXuat.TongQuan
            : (IsChiTiet ? LoaiBaoCaoXuat.ChiTiet : LoaiBaoCaoXuat.DayDu);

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
