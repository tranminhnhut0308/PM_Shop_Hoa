namespace ShopHoa.Models;

using Avalonia.Media;

public sealed class HoaDonBanHangReceipt
{
    /// <summary>Khoá chính của hóa đơn trong database (0 nghĩa là chưa lưu).</summary>
    public uint HoaDonId { get; set; }

    public string MaHoaDon { get; set; } = "";
    public bool LaHoaDonTongHop { get; set; }
    public string TrangThaiHoaDon { get; set; } = "HOAN_THANH";

    public bool LaHoaDonDaHuy =>
        string.Equals(TrangThaiHoaDon, "DA_HUY", StringComparison.OrdinalIgnoreCase)
        || string.Equals(TrangThaiHoaDon, "HUY", StringComparison.OrdinalIgnoreCase);

    public DateTime ThoiGianBan { get; set; }
    public uint? KhachHangId { get; set; }
    public string TenKhachHang { get; set; } = "Khách lẻ";
    public string TenNhanVien { get; set; } = "";
    public List<HoaDonBanHangReceiptItem> Items { get; set; } = [];
    public decimal TongTienHang { get; set; }
    public decimal GiamGia { get; set; }
    public decimal KhachCanTra { get; set; }
    public decimal KhachDaThanhToan { get; set; }
    public decimal TienKhachDua { get; set; }

    /// <summary>Tiền thực sự thu cho đơn hàng, không bao gồm khoản trả nợ cũ.</summary>
    public decimal TienThanhToanDonHang { get; set; }

    /// <summary>Tổng tiền thực khách đưa (không bao gồm tiền thối).</summary>
    public decimal TienThucNhan { get; set; }

    /// <summary>Phần tiền khách trả dư được tự động cấn trừ vào công nợ cũ.</summary>
    public decimal TienDuCanTruCongNo { get; set; }

    public bool CoTienDuCanTruCongNo => TienDuCanTruCongNo > 0;

    public decimal TienThoi { get; set; }
    public decimal ConNo { get; set; }
    public string TrangThaiThanhToan { get; set; } = "";

    /// <summary>
    /// Ảnh công nợ của khách hàng ngay trước khi giao dịch này được ghi nhận.
    /// Chỉ có giá trị với hóa đơn gắn hồ sơ khách hàng trong database.
    /// </summary>
    public decimal? NoCu { get; set; }

    public bool CoNoCuDuong => (NoCu ?? 0m) > 0m;
    public bool CoSoDuTraTruocDauHoaDon => SoDuTraTruocDauHoaDon > 0m;
    public decimal SoDuTraTruocDauHoaDon =>
        SoDuTraTruocTruoc > 0m ? SoDuTraTruocTruoc : Math.Max(0m, -(NoCu ?? 0m));
    public decimal TienTraTruocSuDungHienThi =>
        TienTraTruocSuDung > 0m
            ? TienTraTruocSuDung
            : Math.Min(SoDuTraTruocDauHoaDon, Math.Max(0m, KhachCanTra));
    public decimal TienCanTraSauCanTru =>
        Math.Max(0m, KhachCanTra - TienTraTruocSuDungHienThi);
    public decimal TongNoTruocThanhToan =>
        Math.Max(0m, (NoCu ?? 0m) + KhachCanTra);

    public string DienGiaiCongNo => (TongNo ?? 0m) < 0m
        ? $"Ghi chú: Khách còn dư {Math.Abs(TongNo!.Value):N0} đ; cửa hàng còn nợ khách."
        : (TongNo ?? 0m) > 0m
            ? $"Ghi chú: Khách còn nợ {TongNo!.Value:N0} đ."
            : "Ghi chú: Khách đã thanh toán đủ.";

    public IBrush NoCuForeground => MauCongNo(NoCu ?? 0m);

    /// <summary>
    /// Tổng công nợ của khách hàng ngay sau khi giao dịch này được ghi nhận.
    /// </summary>
    public decimal? TongNo { get; set; }

    public IBrush TongNoForeground => MauCongNo(TongNo ?? 0m);

    private static IBrush MauCongNo(decimal value) =>
        Brush.Parse(value > 0m ? "#D64545" : value < 0m ? "#15803D" : "#163F38");

    public bool HienThiCongNo =>
        KhachHangId is > 0 && NoCu.HasValue && TongNo.HasValue;

    public decimal SoDuTraTruocTruoc { get; set; }
    public decimal TienTraTruocSuDung { get; set; }
    public decimal SoDuTraTruocSau { get; set; }

    public bool HienThiTraTruoc =>
        KhachHangId is > 0 && (SoDuTraTruocTruoc > 0 || TienTraTruocSuDung > 0 || SoDuTraTruocSau > 0);

    public string? SoDienThoai { get; set; }
    public string? DiaChi { get; set; }
    public bool InKemThongTin { get; set; }

    /// <summary>
    /// Số điện thoại khách hàng: luôn hiển thị dòng SĐT của khách trên hóa đơn theo yêu cầu.
    /// </summary>
    public bool HienThiSoDienThoaiKhachHang => true;

    /// <summary>
    /// Địa chỉ khách hàng chỉ hiện khi có dữ liệu và người dùng không tắt trong
    /// "Cài đặt hóa đơn in".
    /// </summary>
    public bool HienThiDiaChiKhachHang =>
        ThongTinTiem.HienThiDiaChiKhachHang && !string.IsNullOrWhiteSpace(DiaChi);

    /// <summary>Giữ tên cũ cho giao diện xem trước: có ít nhất một dòng liên hệ.</summary>
    public bool HienThiThongTinLienHe => true;

    public string SoDienThoaiHienThi => string.IsNullOrWhiteSpace(SoDienThoai) ? "—" : SoDienThoai.Trim();
    public string DiaChiHienThi => string.IsNullOrWhiteSpace(DiaChi) ? "" : DiaChi.Trim();

    /// <summary>Ghi chú riêng của hóa đơn (yêu cầu riêng của khách...).</summary>
    public string? GhiChu { get; set; }

    public bool CoGhiChu => !string.IsNullOrWhiteSpace(GhiChu);

    /// <summary>
    /// Mã phiếu Thu trong sổ quỹ đã sinh kèm hóa đơn này (ví dụ "PT0004").
    /// Rỗng khi khách chưa trả đồng nào nên không có dòng tiền vào quỹ.
    /// </summary>
    public string MaPhieuThu { get; set; } = "";

    /// <summary>Tiền thối đã lưu xuống database (cột thu_khac).</summary>
    public decimal ThuKhac { get; set; }

    /// <summary>
    /// Các cảnh báo phát sinh khi lưu đơn (bán vượt tồn kho, sản phẩm chưa có
    /// số tồn...). Hóa đơn vẫn được lưu nhưng người dùng phải được báo rõ.
    /// </summary>
    public List<string> CanhBao { get; set; } = [];

    public bool CoCanhBao => CanhBao.Count > 0;

    /// <summary>
    /// Thông tin tiệm in lên đầu hóa đơn, lấy từ
    /// <see cref="Services.StoreInfoService"/>. Luôn có giá trị (không null) để
    /// hóa đơn không bao giờ trắng phần đầu, kể cả khi đọc lỗi.
    /// </summary>
    public ThongTinTiem ThongTinTiem { get; set; } = new();

    // ============================================================
    // THÔNG TIN HỦY HÓA ĐƠN & LIÊN KẾT HÓA ĐƠN GỐC / THAY THẾ
    // ============================================================

    public string? LyDoHuy { get; set; }
    public uint? NguoiHuyId { get; set; }
    public string? TenNguoiHuy { get; set; }
    public DateTime? ThoiGianHuy { get; set; }
    public string? TrangThaiGiaoHangKhiHuy { get; set; }
    public bool DaHoanKhoKhiHuy { get; set; }
    public string? PhuongAnTienKhiHuy { get; set; }
    public decimal SoTienHoanKhiHuy { get; set; }
    public string? MaPhieuChiHoan { get; set; }
    public uint? HoaDonGocId { get; set; }
    public string? MaHoaDonGoc { get; set; }
    public uint? HoaDonThayTheId { get; set; }
    public string? MaHoaDonThayThe { get; set; }

    public bool CoHoaDonGoc => !string.IsNullOrWhiteSpace(MaHoaDonGoc);
    public bool CoHoaDonThayThe => !string.IsNullOrWhiteSpace(MaHoaDonThayThe);
    public bool CoPhieuChiHoan => !string.IsNullOrWhiteSpace(MaPhieuChiHoan);

    public string TenNguoiHuyHienThi =>
        string.IsNullOrWhiteSpace(TenNguoiHuy) ? "Hệ thống" : TenNguoiHuy;

    public string ThoiGianHuyText =>
        ThoiGianHuy.HasValue ? ThoiGianHuy.Value.ToString("dd/MM/yyyy HH:mm") : "Chưa ghi nhận";

    public string TrangThaiGiaoHangKhiHuyHienThi => TrangThaiGiaoHangKhiHuy switch
    {
        "CHUA_GIAO" => "Chưa xuất hàng (Đã hoàn lại tồn kho)",
        "DA_GIAO_DA_NHAN_LAI" => "Hàng đã giao - Đã nhận lại hàng trả về (Đã cộng lại kho)",
        "DA_GIAO_KHACH_GIU" => "Hàng đã giao - Khách vẫn giữ hàng (Không cộng lại kho)",
        _ => DaHoanKhoKhiHuy ? "Đã hoàn lại tồn kho" : "Không hoàn lại tồn kho"
    };

    public string PhuongAnTienKhiHuyHienThi => PhuongAnTienKhiHuy switch
    {
        "HOAN_TIEN" => !string.IsNullOrWhiteSpace(MaPhieuChiHoan)
            ? $"Hoàn tiền cho khách ({SoTienHoanKhiHuy:N0} đ — Phiếu chi {MaPhieuChiHoan})"
            : $"Hoàn tiền cho khách ({SoTienHoanKhiHuy:N0} đ)",
        "CHUYEN_TRA_TRUOC" => $"Chuyển {KhachDaThanhToan:N0} đ thành khoản khách trả trước / cấn trừ công nợ",
        _ => "Không phát sinh hoàn tiền (Hóa đơn chưa thu tiền)"
    };

    /// <summary>Danh sách các giao dịch sổ quỹ / công nợ / kho liên quan đến hóa đơn.</summary>
    public List<GiaoDichLienQuanHoaDonItem> GiaoDichLienQuans { get; set; } = [];

    public bool CoGiaoDichLienQuan => GiaoDichLienQuans.Count > 0;
}

public sealed class HoaDonBanHangReceiptItem
{
    public uint Id { get; set; }
    public uint SanPhamId { get; set; }
    public string? MaSanPham { get; set; }
    public string TenSanPham { get; set; } = "";
    public string? GhiChu { get; set; }
    public string DonViTinh { get; set; } = "Bó";
    public decimal SoLuong { get; set; }
    public decimal DonGia { get; set; }
    public decimal GiamGia { get; set; }
    public decimal ThanhTien { get; set; }
}

public sealed class GiaoDichLienQuanHoaDonItem
{
    public string LoaiGiaoDich { get; set; } = "";
    public string MaGiaoDich { get; set; } = "";
    public decimal SoTien { get; set; }
    public string PhuongThuc { get; set; } = "";
    public DateTime ThoiGian { get; set; }
    public string NoiDung { get; set; } = "";

    public string ThoiGianText => ThoiGian.ToString("dd/MM/yyyy HH:mm");
    public string SoTienText => SoTien > 0 ? $"{SoTien:N0} đ" : "";
    public string HienThiTomTat =>
        string.IsNullOrWhiteSpace(SoTienText)
            ? $"[{LoaiGiaoDich}] {MaGiaoDich} ({ThoiGianText}): {NoiDung}"
            : $"[{LoaiGiaoDich}] {MaGiaoDich} — {SoTienText} ({ThoiGianText}): {NoiDung}";
}
