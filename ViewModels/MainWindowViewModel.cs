using System.Collections.ObjectModel;
using System.Diagnostics;
using Avalonia.Platform.Storage;
using ClosedXML.Excel;
using System.Threading;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShopHoa.Helpers;
using ShopHoa.Models;
using ShopHoa.Services;
using ShopHoa.Views;
using System.Globalization;

namespace ShopHoa.ViewModels;

public partial class MainWindowViewModel : ObservableObject
{
    private readonly DatabaseService _db = new();
    private CancellationTokenSource? _customerSearchCts;
    private int _customerLoadVersion;
    private Task? _customerLoadTask;
    private CancellationTokenSource? _productSearchCts;
    private string _productSearchCompositionText = string.Empty;
    private string _customerSearchCompositionText = string.Empty;
    private string _supplierSearchCompositionText = string.Empty;
    private string _invoiceSearchCompositionText = string.Empty;
    private string _baoCaoPhieuNhapSearchCompositionText = string.Empty;
    private string _soQuySearchCompositionText = string.Empty;
    private CancellationTokenSource? _saleSearchCts;
    private CancellationTokenSource? _saleCustomerSearchCts;
    private long _saleCustomerSearchSeq;
    private bool _goiYKhachHangDong;
    private string _saleCustomerKeywordHienTai = string.Empty;
    private string _saleSearchCompositionText = string.Empty;
    private string _lastScheduledSaleSearchKeyword = string.Empty;
    private CancellationTokenSource? _phieuNhapProductSearchCts;
    private long _phieuNhapProductSearchSeq;
    private string _importProductSearchCompositionText = string.Empty;
    private string _lastScheduledImportProductSearchKeyword = string.Empty;
    private CancellationTokenSource? _phieuNhapSupplierSearchCts;
    private int _phieuNhapSupplierSearchVersion;
    private bool _dangHoanThanhPhieuNhap;
    private string _importSupplierSearchCompositionText = string.Empty;
    private string _saleSearchKeywordDaTim = string.Empty;
    private string _phieuNhapKeywordDaTim = string.Empty;
    private int _productLoadVersion;

    internal static void HuyAnToan(CancellationTokenSource? cts)
    {
        if (cts is null)
            return;

        try
        {
            if (!cts.IsCancellationRequested)
                cts.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    internal static CancellationTokenSource ThayTheVaHuyCts(ref CancellationTokenSource? field)
    {
        var next = new CancellationTokenSource();
        var previous = Interlocked.Exchange(ref field, next);
        HuyAnToan(previous);
        return next;
    }

    internal static void HuyTruongCts(ref CancellationTokenSource? field)
    {
        var previous = Interlocked.Exchange(ref field, null);
        HuyAnToan(previous);
    }

    internal static void ThuHoiVaDisposeCts(ref CancellationTokenSource? field, CancellationTokenSource cts)
    {
        Interlocked.CompareExchange(ref field, null, cts);
        try
        {
            cts.Dispose();
        }
        catch (ObjectDisposedException)
        {
        }
    }
    private Window? _ownerWindow;
    public Window? OwnerWindow
    {
        get => _ownerWindow;
        set
        {
            _ownerWindow = value;
            if (Dashboard != null)
                Dashboard.OwnerWindow = value;
        }
    }
    private bool _customersLoaded;
    private bool _invoicesLoaded;
    private bool _overviewLoaded;
    private bool _customerNhomOptionsLoaded;
    private CancellationTokenSource? _baoCaoPhieuNhapSearchCts;
    private int _baoCaoPhieuNhapLoadVersion;
    private bool _baoCaoPhieuNhapLoaded;
    private bool _baoCaoCuoiNgayLoaded;
    private bool _baoCaoBanHangLoaded;
    private bool _baoCaoHangHoaLoaded;
    private bool _baoCaoKhachHangLoaded;
    private bool _baoCaoNhaCungCapLoaded;

    /// <summary>
    /// Màn "Tổng quan" có ViewModel riêng. Giữ một instance sống suốt phiên để
    /// giữ nguyên bộ lọc người dùng đang chọn khi chuyển sang màn khác rồi quay lại.
    /// </summary>
    public DashboardViewModel Dashboard { get; }

    /// <summary>
    /// Màn "Báo cáo cuối ngày" cũng giữ một instance sống suốt phiên để nhớ ngày
    /// đang xem giữa các lần chuyển màn.
    /// </summary>
    /// <summary>Màn "Báo cáo bán hàng" cũng giữ một instance sống suốt phiên.</summary>
    public BaoCaoBanHangViewModel BaoCaoBanHang { get; }

    /// <summary>Màn "Báo cáo hàng hóa" cũng giữ một instance sống suốt phiên.</summary>
    public BaoCaoHangHoaViewModel BaoCaoHangHoa { get; }

    /// <summary>Màn "Báo cáo khách hàng" cũng giữ một instance sống suốt phiên.</summary>
    public BaoCaoKhachHangViewModel BaoCaoKhachHang { get; }

    /// <summary>Màn "Báo cáo nhà cung cấp" cũng giữ một instance sống suốt phiên.</summary>
    public BaoCaoNhaCungCapViewModel BaoCaoNhaCungCap { get; }

    public BaoCaoCuoiNgayViewModel BaoCaoCuoiNgay { get; }

    /// <summary>
    /// Nguồn dữ liệu thông tin tiệm dùng chung. Mọi mẫu hóa đơn và màn "Thông
    /// tin tiệm" đều đọc/ghi qua đúng service này nên không tự tạo bản sao riêng.
    /// </summary>
    private readonly StoreInfoService _storeInfo;

    /// <summary>Màn "Thông tin tiệm". Giữ instance sống suốt phiên như các màn khác.</summary>
    public ThongTinTiemViewModel ThongTinTiem { get; }

    public MainWindowViewModel()
    {
        Dashboard = new DashboardViewModel(_db)
        {
            MoChungTuCallback = MoChungTuTuNhatKyAsync
        };
        _storeInfo = new StoreInfoService(_db.TaoKetNoiAsync);
        BaoCaoBanHang = new BaoCaoBanHangViewModel(_db);
        BaoCaoHangHoa = new BaoCaoHangHoaViewModel(_db);
        BaoCaoKhachHang = new BaoCaoKhachHangViewModel(_db);
        BaoCaoNhaCungCap = new BaoCaoNhaCungCapViewModel(_db);

        if (!CanViewDashboard)
        {
            if (CanViewProducts) SelectedMenu = "Hàng hóa";
            else if (CanViewCustomers) SelectedMenu = "Khách hàng";
            else if (CanViewInvoices) SelectedMenu = "Hóa đơn";
            else if (CanViewSuppliers) SelectedMenu = "Nhà cung cấp";
            else if (CanViewPurchases) SelectedMenu = "Phiếu nhập hàng";
            else if (CanViewCashBook) SelectedMenu = "Sổ quỹ";
            else if (CanViewReports) SelectedMenu = "Báo cáo";
            else if (CanCreatePurchase) SelectedMenu = "Nhập hàng";
            else SelectedMenu = "";
        }

        BaoCaoCuoiNgay = new BaoCaoCuoiNgayViewModel(_db)
        {
            // Cửa sổ chính chỉ có sau khi ViewModel được tạo, nên các callback
            // đọc nó theo thời điểm dùng thay vì chụp giá trị lúc khởi tạo.
            LayCuaSoChinh = () => OwnerWindow,
            CapNhatTrangThai = message => StatusMessage = message,
            HienThiHopNhat = (tieuDe, noiDung) => ShowMessageAsync(tieuDe, noiDung)
        };

        ThongTinTiem = new ThongTinTiemViewModel(_storeInfo)
        {
            LayCuaSoChinh = () => OwnerWindow,
            CapNhatTrangThai = message => StatusMessage = message,
            HienThiHopNhat = (tieuDe, noiDung) => ShowMessageAsync(tieuDe, noiDung),
            // Nút Lưu khoá theo quyền SettingsEdit: người chỉ được xem thì vẫn
            // thấy thông tin hiện tại nhưng không sửa được.
            CoTheChinhSua = () => CanEditStoreInfo
        };

        // Giỏ hàng thêm/bớt dòng thì trạng thái nút "Thanh toán" phải cập nhật
        // theo, nếu không nút sẽ mở khi giỏ hàng vẫn còn trống.
        SaleCart.CollectionChanged += (_, _) => OnPropertyChanged(nameof(CanThanhToan));

        // Giữ dòng đang chọn luôn hợp lệ khi danh sách kết quả tìm kiếm thay đổi.
        ProductSearchResults.CollectionChanged += (_, _) =>
        {
            if (SaleSearchSelectedIndex >= ProductSearchResults.Count)
                SaleSearchSelectedIndex = ProductSearchResults.Count - 1;
            else if (SaleSearchSelectedIndex < 0
                     && ProductSearchResults.Count > 0
                     && !IsSaleSearchResultsClosed)
                SaleSearchSelectedIndex = 0;

            OnPropertyChanged(nameof(IsSaleSearchEmpty));
            OnPropertyChanged(nameof(SaleSearchSelectedProduct));
            OnPropertyChanged(nameof(HienThiKetQuaTimKiemBanHang));
            OnPropertyChanged(nameof(HienThiThongBaoKhongTimThayBanHang));
        };

        PhieuNhapProductSuggestions.CollectionChanged += (_, _) =>
        {
            if (PhieuNhapSearchSelectedIndex >= PhieuNhapProductSuggestions.Count)
                PhieuNhapSearchSelectedIndex = PhieuNhapProductSuggestions.Count - 1;
            else if (PhieuNhapSearchSelectedIndex < 0
                     && PhieuNhapProductSuggestions.Count > 0
                     && !IsPhieuNhapSuggestionsClosed)
                PhieuNhapSearchSelectedIndex = 0;

            OnPropertyChanged(nameof(HasPhieuNhapSuggestions));
            OnPropertyChanged(nameof(PhieuNhapSelectedProduct));
            OnPropertyChanged(nameof(HienThiGoiYPhieuNhap));
            OnPropertyChanged(nameof(HienThiThongBaoKhongTimThayNhapHang));
        };

        // Mặc định phương thức thanh toán bán hàng là Tiền mặt
        selectedSalePaymentMethod = SalePaymentMethods[0];

        // Gọi load danh sách nhóm sản phẩm tự động khi ViewModel khởi tạo
        _ = LoadNhomSanPhamAsync();
    }

    /// <summary>
    /// Đọc thông tin tiệm để đưa vào hóa đơn. Gọi mỗi lần mở hóa đơn nên hóa
    /// đơn luôn thấy thông tin vừa sửa ở màn "Thông tin tiệm".
    /// </summary>
    private async Task<ThongTinTiem> LayThongTinTiemChoHoaDonAsync()
        => await _storeInfo.LayThongTinKemLogoAsync();

    [ObservableProperty] private string selectedMenu = "Tổng quan";
    [ObservableProperty] private int selectedDataTabIndex = 0;
    [ObservableProperty] private string selectedReportKey = "";
    [ObservableProperty] private string statusMessage = "Sẵn sàng";
    [ObservableProperty] private bool isImporting;
    [ObservableProperty]
    private string importStatus = "";
    [ObservableProperty] private string importTitle = "Đang nhập dữ liệu";
    [ObservableProperty] private string importFileName = "";
    [ObservableProperty] private string importCountsText = "";
    [ObservableProperty] private bool importHasCounts;

    /// <summary>
    /// Thanh tiến độ xác định 0-100 cho các luồng import biết trước tổng số
    /// đơn vị công việc. Luồng không biết trước thì để false để hiện thanh
    /// chạy vô hạn như cũ.
    /// </summary>
    [ObservableProperty] private bool importHasProgress;
    [ObservableProperty] private double importProgress;
    [ObservableProperty] private bool coBanCapNhatMoi;
    [ObservableProperty] private string phienBanMoiText = "";
    [ObservableProperty] private string productSearch = "";
    [ObservableProperty] private string customerSearch = "";
    [ObservableProperty] private string invoiceSearch = "";
    [ObservableProperty] private string supplierSearch = "";
    [ObservableProperty] private string productFilter = "";
    private bool _sortByPrice;

    public ObservableCollection<SanPham> SanPhams { get; } = new();

    /// <summary>
    /// Tổng số hàng hóa trong database khớp từ khóa đang gõ.
    /// Được MySQL đếm trên toàn bộ bảng san_pham, không phụ thuộc số dòng đang hiển thị.
    /// </summary>
    [ObservableProperty] private int productTotalCount;

    public string EffectiveProductSearchKeyword =>
        !string.IsNullOrEmpty(_productSearchCompositionText)
            ? _productSearchCompositionText
            : ProductSearch;

    public bool IsSanPhamListEmpty => SanPhams.Count == 0;

    /// <summary>Dòng tiêu đề hiển thị khi bảng hàng hóa rỗng, đổi theo từ khóa đang tìm.</summary>
    public string SanPhamEmptyText =>
        string.IsNullOrWhiteSpace(EffectiveProductSearchKeyword)
            ? "Chưa có hàng hóa nào trong hệ thống"
            : $"Không tìm thấy hàng hóa với từ khóa \"{EffectiveProductSearchKeyword.Trim()}\"";

    public string SanPhamEmptyHint =>
        string.IsNullOrWhiteSpace(EffectiveProductSearchKeyword)
            ? "Bấm “＋ Nhập hàng” hoặc “⇩ Nhập file” để thêm hàng hóa."
            : "Thử từ khóa khác hoặc xóa nội dung ô tìm kiếm.";

    /// <summary>
    /// Ô tìm kiếm hàng hóa bind TwoWay nên khi người dùng gõ thì SearchText đổi.
    /// Tự tìm lại ngay ở đây, không cần nhấn Enter và không cần bấm nút tìm kiếm.
    /// </summary>
    partial void OnProductSearchChanged(string value)
    {
        _productSearchCompositionText = string.Empty;
        OnPropertyChanged(nameof(EffectiveProductSearchKeyword));
        OnPropertyChanged(nameof(SanPhamEmptyText));
        OnPropertyChanged(nameof(SanPhamEmptyHint));

        TimKiemSanPhamTuDong();
    }

    public void XuLyThayDoiTuKhoaTimKiemSanPham(string text)
    {
        var current = text ?? string.Empty;
        if (string.Equals(EffectiveProductSearchKeyword, current, StringComparison.Ordinal))
            return;

        _productSearchCompositionText = current;
        OnPropertyChanged(nameof(EffectiveProductSearchKeyword));
        OnPropertyChanged(nameof(SanPhamEmptyText));
        OnPropertyChanged(nameof(SanPhamEmptyHint));

        TimKiemSanPhamTuDong();
    }

    /// <summary>Các dòng khách hàng của trang hiện tại (đã phân trang).</summary>
    public ObservableCollection<KhachHangRowViewModel> CustomerRows { get; } = new();

    public ObservableCollection<HoaDon> HoaDons { get; } = new();
    public ObservableCollection<SanPham> ProductSearchResults { get; } = new();
    public ObservableCollection<SaleCartItem> SaleCart { get; } = new();
    public ObservableCollection<ProductOption> SaleDonViTinhOptions { get; } = new();
    public ObservableCollection<KhachHang> SaleCustomerSuggestions { get; } = new();
    [ObservableProperty] private int saleCustomerSuggestionIndex = -1;
    [ObservableProperty] private bool isDangTimKhachHangBan;
    public IReadOnlyList<string> DiscountModes { get; } = ["Số tiền", "Phần trăm"];

    [ObservableProperty] private string saleSearchText = "";
    [ObservableProperty] private int saleSearchSelectedIndex = -1;
    [ObservableProperty] private bool isSaleSearchResultsClosed;
    [ObservableProperty] private bool isSearchingSaleProducts;
    [ObservableProperty] private bool isSalesPanelVisible;

    /// <summary>
    /// Từ khóa tìm kiếm bán hàng thực tế đang hiển thị, bao gồm cả chuỗi composition/preedit tiếng Việt
    /// khi đang gõ bằng IME chưa ấn Space.
    /// </summary>
    public string EffectiveSaleSearchKeyword =>
        !string.IsNullOrEmpty(_saleSearchCompositionText)
            ? _saleSearchCompositionText
            : SaleSearchText;

    partial void OnSaleSearchTextChanged(string value)
    {
        var current = value ?? string.Empty;
        _saleSearchCompositionText = string.Empty;
        if (string.IsNullOrWhiteSpace(current))
        {
            HuyTimKiemHoaBan();
            IsSearchingSaleProducts = false;
            ProductSearchResults.Clear();
            _saleSearchKeywordDaTim = string.Empty;
            _lastScheduledSaleSearchKeyword = string.Empty;
            SaleSearchSelectedIndex = -1;
        }

        OnPropertyChanged(nameof(EffectiveSaleSearchKeyword));
        OnPropertyChanged(nameof(IsSaleSearchEmpty));
        OnPropertyChanged(nameof(HienThiKetQuaTimKiemBanHang));
        OnPropertyChanged(nameof(HienThiThongBaoKhongTimThayBanHang));
        OnPropertyChanged(nameof(SaleSearchSelectedProduct));

        if (!string.IsNullOrWhiteSpace(current)
            && string.Equals(_lastScheduledSaleSearchKeyword, current, StringComparison.Ordinal))
        {
            return;
        }

        _lastScheduledSaleSearchKeyword = current;
        _ = TimKiemHoaBanAsync(current);
    }

    /// <summary>
    /// Xử lý cập nhật từ khóa tìm kiếm khi người dùng đang gõ tiếng Việt có dấu qua IME (chưa ấn Space)
    /// hoặc khi nội dung ô tìm kiếm thay đổi từ các sự kiện nhập liệu.
    /// </summary>
    public void XuLyThayDoiTuKhoaTimKiemBanHang(string text)
    {
        var current = text ?? string.Empty;
        _saleSearchCompositionText = current;

        if (string.IsNullOrWhiteSpace(current))
        {
            HuyTimKiemHoaBan();
            IsSearchingSaleProducts = false;
            ProductSearchResults.Clear();
            _saleSearchKeywordDaTim = string.Empty;
            _lastScheduledSaleSearchKeyword = string.Empty;
            SaleSearchSelectedIndex = -1;
        }

        OnPropertyChanged(nameof(EffectiveSaleSearchKeyword));
        OnPropertyChanged(nameof(IsSaleSearchEmpty));
        OnPropertyChanged(nameof(HienThiKetQuaTimKiemBanHang));
        OnPropertyChanged(nameof(HienThiThongBaoKhongTimThayBanHang));
        OnPropertyChanged(nameof(SaleSearchSelectedProduct));

        if (!string.IsNullOrWhiteSpace(current)
            && string.Equals(_lastScheduledSaleSearchKeyword, current, StringComparison.Ordinal))
        {
            return;
        }

        _lastScheduledSaleSearchKeyword = current;
        _ = TimKiemHoaBanAsync(current);
    }

    partial void OnIsSearchingSaleProductsChanged(bool value)
    {
        OnPropertyChanged(nameof(HienThiThongBaoKhongTimThayBanHang));
    }

    partial void OnSaleSearchSelectedIndexChanged(int value) =>
        OnPropertyChanged(nameof(SaleSearchSelectedProduct));

    partial void OnIsSaleSearchResultsClosedChanged(bool value)
    {
        OnPropertyChanged(nameof(HienThiKetQuaTimKiemBanHang));
        OnPropertyChanged(nameof(HienThiThongBaoKhongTimThayBanHang));
    }

    partial void OnIsSalesPanelVisibleChanged(bool value)
    {
        OnPropertyChanged(nameof(IsNhapHangSelected));
    }
    [ObservableProperty] private string saleCustomerName = "Khách lẻ";
    [ObservableProperty] private string saleCustomerPhone = "";
    [ObservableProperty] private string saleCustomerAddress = "";
    [ObservableProperty] private bool saleCanGiaoHang;
    [ObservableProperty] private bool saleInKemSdtDiaChi;

    partial void OnSaleCanGiaoHangChanged(bool value)
    {
        if (value)
            SaleInKemSdtDiaChi = true;
    }

    /// <summary>Ghi chú riêng của hóa đơn (yêu cầu riêng của khách...).</summary>
    [ObservableProperty] private string saleGhiChu = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TienCanThanhToanSauCanTru))]
    [NotifyPropertyChangedFor(nameof(TongNoSauThanhToanDonHang))]
    private decimal saleTotal;
    [ObservableProperty] private decimal saleSubtotal;
    [ObservableProperty] private decimal saleDiscountInput;
    [ObservableProperty] private decimal saleDiscountAmount;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TongNoSauThanhToanDonHang))]
    private decimal tienKhachDua = 0;

    [ObservableProperty]
    private decimal tienThoi = 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CoTienCanTruCongNo))]
    private decimal tienCanTruCongNo = 0;

    public bool CoTienCanTruCongNo => TienCanTruCongNo > 0;
    public decimal SoDuTraTruocSaleKhachHang => SelectedSaleCustomer is { Id: > 0, NoHienTai: < 0 }
        ? -SelectedSaleCustomer.NoHienTai
        : 0m;
    public bool CoSoDuTraTruocSaleKhachHang => SoDuTraTruocSaleKhachHang > 0m;
    public decimal TienCanThanhToanSauCanTru => Math.Max(0m, SaleTotal - SoDuTraTruocSaleKhachHang);
    public decimal TongNoSauThanhToanDonHang =>
        (SelectedSaleCustomer is { Id: > 0 } kh ? kh.NoHienTai : 0m)
        + Math.Max(0m, SaleTotal) - Math.Max(0m, TienKhachDua);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TienCongNoForeground))]
    private decimal tienCongNo = 0;

    public IBrush TienCongNoForeground => TienCongNo > 0m
        ? Brush.Parse("#D64545")
        : TienCongNo < 0m ? Brush.Parse("#15803D") : Brush.Parse("#163F38");

    [ObservableProperty]
    private string trangThaiThanhToan = "";
    [ObservableProperty] private string saleDiscountMode = "Số tiền";
    [ObservableProperty] private NhaCungCap? selectedNhaCungCap;
    [ObservableProperty] private KhachHang? selectedSaleCustomer;

    public IReadOnlyList<PhuongThucOption> SalePaymentMethods { get; } = new[]
    {
        new PhuongThucOption { Ma = "TIEN_MAT", Ten = "Tiền mặt" },
        new PhuongThucOption { Ma = "CHUYEN_KHOAN", Ten = "Chuyển khoản" },
        new PhuongThucOption { Ma = "THE", Ten = "Thẻ" },
        new PhuongThucOption { Ma = "VI_DIEN_TU", Ten = "Ví điện tử" }
    };

    [ObservableProperty] private PhuongThucOption? selectedSalePaymentMethod;

    private bool _isUserManualTienKhachDua;
    private bool _isUpdatingTienKhachDuaInternally;

    /// <summary>
    /// Đang bán cho "Khách lẻ" (không gắn hồ sơ khách hàng) hay không.
    /// <para>
    /// Khách lẻ KHÔNG được phép ghi nợ nên bắt buộc thanh toán đủ. Nhận diện theo
    /// hồ sơ khách hàng (SelectedSaleCustomer rỗng hoặc chưa có Id), tuyệt đối không
    /// dựa vào tên hiển thị vì tên có thể trùng với khách hàng thật.
    /// </para>
    /// </summary>
    public bool LaKhachLe => SelectedSaleCustomer is null || SelectedSaleCustomer.Id == 0;

    public bool CoNoKhachHangBan => SelectedSaleCustomer is { Id: > 0, NoHienTai: > 0 };
    public decimal NoCuSaleKhachHang => SelectedSaleCustomer is { Id: > 0 } kh ? kh.NoHienTai : 0m;
    public string CongNoBanText => LaKhachLe
        ? string.Empty
        : $"Công nợ: {NoCuSaleKhachHang:N0} đ";
    public IBrush NoCuSaleKhachHangForeground => NoCuSaleKhachHang > 0m
        ? Brush.Parse("#D64545")
        : NoCuSaleKhachHang < 0m ? Brush.Parse("#15803D") : Brush.Parse("#163F38");
    public string NoKhachHangBanText => SelectedSaleCustomer is { Id: > 0, NoHienTai: > 0 }
        ? $"Công nợ: {SelectedSaleCustomer.NoHienTai:N0} đ"
        : string.Empty;

    public bool CoTraTruocKhachHangBan => SelectedSaleCustomer is { Id: > 0, NoHienTai: < 0 };
    public string TraTruocKhachHangBanText => SelectedSaleCustomer is { Id: > 0, NoHienTai: < 0 }
        ? $"Số dư trả trước: {-SelectedSaleCustomer.NoHienTai:N0} đ"
        : string.Empty;

    /// <summary>
    /// Đổi khách hàng bán (kể cả về "Khách lẻ") phải tính lại tiền và kiểm tra lại
    /// công nợ, tránh trường hợp đang nợ của khách cũ rồi đổi sang khách lẻ mà vẫn lưu.
    /// </summary>
    partial void OnSelectedSaleCustomerChanged(KhachHang? value)
    {
        OnPropertyChanged(nameof(LaKhachLe));
        OnPropertyChanged(nameof(CoNoKhachHangBan));
        OnPropertyChanged(nameof(NoCuSaleKhachHang));
        OnPropertyChanged(nameof(CongNoBanText));
        OnPropertyChanged(nameof(NoCuSaleKhachHangForeground));
        OnPropertyChanged(nameof(NoKhachHangBanText));
        OnPropertyChanged(nameof(CoTraTruocKhachHangBan));
        OnPropertyChanged(nameof(TraTruocKhachHangBanText));
        OnPropertyChanged(nameof(SoDuTraTruocSaleKhachHang));
        OnPropertyChanged(nameof(CoSoDuTraTruocSaleKhachHang));
        OnPropertyChanged(nameof(TienCanThanhToanSauCanTru));
        OnPropertyChanged(nameof(TongNoSauThanhToanDonHang));

        // Đổi khách hàng phải đặt lại tiền khách đưa theo mặc định của loại khách mới,
        // không giữ số tiền của khách trước để tránh sai công nợ (Issue #102).
        _isUserManualTienKhachDua = false;
        _isUpdatingTienKhachDuaInternally = true;
        TienKhachDua = TienKhachDuaMacDinh();
        _isUpdatingTienKhachDuaInternally = false;

        RecalculatePayment();
    }

    // =========================================================
    // TRẠNG THÁI ĐƠN HÀNG ĐANG BÁN
    // =========================================================

    /// <summary>
    /// Khoá chống bấm nút "Thanh toán" nhiều lần / gọi lệnh chồng nhau.
    /// Trước đây lệnh thanh toán không có cờ này nên bấm hai lần là tạo hai hóa đơn.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanThanhToan))]
    [NotifyPropertyChangedFor(nameof(TrangThaiXuLyThanhToan))]
    private bool isThanhToanDangXuLy;

    /// <summary>Có thể bấm "Thanh toán" hay không (có hàng + có quyền thanh toán).</summary>
    public bool CanThanhToan => !IsThanhToanDangXuLy
                                && SaleCart.Count > 0
                                && Quyen.HasPermission(Session.CurrentUser, PermissionKeys.SalesPayment);

    /// <summary>Chữ hiển thị trên nút thanh toán khi đang xử lý.</summary>
    public string TrangThaiXuLyThanhToan =>
        IsThanhToanDangXuLy ? "Đang lưu..." : "Thanh toán";

    /// <summary>Mã hóa đơn của đơn đang bán (xem trước, do database sinh khi lưu).</summary>
    [ObservableProperty] private string saleMaHoaDonHienThi = "";

    private const double MinUiZoomScale = 0.70;
    private const double MaxUiZoomScale = 1.50;
    private const double UiZoomStep = 0.05;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UiZoomPercentText))]
    private double uiZoomScale = LoadSavedUiZoomScale();

    public string UiZoomPercentText => $"{Math.Round(UiZoomScale * 100):0}%";

    partial void OnUiZoomScaleChanged(double value)
    {
        var clamped = Math.Clamp(Math.Round(value, 2), MinUiZoomScale, MaxUiZoomScale);
        if (Math.Abs(clamped - value) > 0.0001)
        {
            UiZoomScale = clamped;
            return;
        }
        SaveUiZoomScale(clamped);
    }

    [RelayCommand]
    private void ZoomIn() => UiZoomScale = Math.Min(MaxUiZoomScale, Math.Round(UiZoomScale + UiZoomStep, 2));

    [RelayCommand]
    private void ZoomOut() => UiZoomScale = Math.Max(MinUiZoomScale, Math.Round(UiZoomScale - UiZoomStep, 2));

    [RelayCommand]
    private void ResetZoom() => UiZoomScale = 1.0;

    private static string GetUiZoomConfigPath() =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ShopHoa",
            "ui_zoom.txt");

    private static double LoadSavedUiZoomScale()
    {
        try
        {
            var path = GetUiZoomConfigPath();
            if (File.Exists(path)
                && double.TryParse(File.ReadAllText(path).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var scale))
            {
                return Math.Clamp(Math.Round(scale, 2), MinUiZoomScale, MaxUiZoomScale);
            }
        }
        catch
        {
            // Bỏ qua lỗi đọc file cấu hình zoom cục bộ.
        }
        return 1.0;
    }

    private static void SaveUiZoomScale(double scale)
    {
        try
        {
            var path = GetUiZoomConfigPath();
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            File.WriteAllText(path, scale.ToString("0.00", CultureInfo.InvariantCulture));
        }
        catch
        {
            // Bỏ qua lỗi ghi file cấu hình zoom cục bộ.
        }
    }

    // =========================================================
    // DANH SÁCH KHÁCH HÀNG: PHÂN TRANG + MỞ RỘNG CHI TIẾT
    // =========================================================

    /// <summary>Trang đang xem (bắt đầu từ 1).</summary>
    [ObservableProperty] private int customerPage = 1;

    /// <summary>Số khách hàng hiển thị trên một trang.</summary>
    [ObservableProperty] private int customerPageSize = 20;

    /// <summary>Tổng số khách hàng khớp điều kiện tìm kiếm (trên toàn database).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CustomerTotalPages))]
    [NotifyPropertyChangedFor(nameof(CustomerRangeText))]
    [NotifyPropertyChangedFor(nameof(CanCustomerTrangTruoc))]
    [NotifyPropertyChangedFor(nameof(CanCustomerTrangSau))]
    [NotifyPropertyChangedFor(nameof(HasCustomerRows))]
    [NotifyPropertyChangedFor(nameof(IsCustomerListEmpty))]
    private int customerTotalCount;

    /// <summary>
    /// Tổng số khách hàng đang có trong hệ thống, không phụ thuộc từ khóa tìm kiếm.
    /// Đây là con số hiển thị trên thẻ "Tổng khách hàng".
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CustomerRangeText))]
    private int customerAllCount;

    /// <summary>Số khách hàng mới phát sinh trong khoảng số ngày gần nhất.</summary>
    [ObservableProperty] private int customerNewCount;

    /// <summary>
    /// Chữ dưới thẻ "Khách hàng mới". Lấy từ đúng hằng số mà query dùng để đếm
    /// để chữ này không bao giờ lệch với số liệu đang hiển thị.
    /// </summary>
    public string CustomerNewCountCaption =>
        $"Phát sinh trong {DatabaseService.SoNgayKhachMoiMacDinh} ngày gần nhất";

    /// <summary>Tổng nợ hiện tại của toàn bộ khách hàng (cùng cách tính với cột tiền trong bảng).</summary>
    [ObservableProperty] private decimal customerTotalDebt;

    /// <summary>Tổng tiền bán của toàn bộ khách hàng.</summary>
    [ObservableProperty] private decimal customerTotalSales;

    // =========================================================
    // BỘ LỌC DANH SÁCH KHÁCH HÀNG (NHÓM + TÌNH TRẠNG CÔNG NỢ)
    // =========================================================

    /// <summary>Các nhóm khách hàng cho ô lọc; dòng đầu tiên là "Tất cả nhóm khách hàng" (Id = 0).</summary>
    public ObservableCollection<NhomKhachHang> CustomerNhomOptions { get; } = new();

    /// <summary>Id nhóm khách hàng đang lọc. 0 = tất cả các nhóm.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CustomerHasFilter))]
    [NotifyPropertyChangedFor(nameof(CustomerFilterButtonText))]
    private NhomKhachHang? selectedCustomerNhom;

    /// <summary>Giá trị bộ lọc công nợ, dùng chung hằng số CongNoTatCa/CongNoConNo/CongNoKhongConNo.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CustomerHasFilter))]
    [NotifyPropertyChangedFor(nameof(CustomerFilterButtonText))]
    private string? customerCongNoFilter = CongNoTatCa;

    public const string TrangThaiDangHoatDong = "danghoatdong";
    public const string TrangThaiNgungHoatDong = "ngunghoatdong";
    public const string TrangThaiTatCaFilter = "tatca";

    /// <summary>Lọc theo trạng thái hoạt động: danghoatdong / ngunghoatdong / tatca</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CustomerHasFilter))]
    [NotifyPropertyChangedFor(nameof(CustomerFilterButtonText))]
    private string? customerTrangThaiFilter = TrangThaiDangHoatDong;

    [ObservableProperty] private bool isCustomerFilterPanelOpen;

    /// <summary>Bộ lọc đang có điều kiện khác mặc định (để hiện nút "Xóa").</summary>
    public bool CustomerHasFilter =>
        SelectedCustomerNhom is { Id: > 0 }
        || (!string.IsNullOrWhiteSpace(CustomerCongNoFilter) && CustomerCongNoFilter != CongNoTatCa)
        || (!string.IsNullOrWhiteSpace(CustomerTrangThaiFilter) && CustomerTrangThaiFilter != TrangThaiDangHoatDong);

    /// <summary>
    /// Nhãn nút bộ lọc, ghi rõ điều kiện đang áp dụng:
    /// "Bộ lọc", "Bộ lọc (VIP)", "Bộ lọc (Còn nợ)", "Bộ lọc (VIP, Còn nợ)", ...
    /// </summary>
    public string CustomerFilterButtonText
    {
        get
        {
            var dieuKien = new List<string>();

            if (SelectedCustomerNhom is { Id: > 0 })
                dieuKien.Add(SelectedCustomerNhom.TenNhom);

            switch (CustomerCongNoFilter)
            {
                case CongNoConNo:
                    dieuKien.Add("Còn nợ");
                    break;
                case CongNoKhongConNo:
                    dieuKien.Add("Không còn nợ");
                    break;
            }

            switch (CustomerTrangThaiFilter)
            {
                case TrangThaiNgungHoatDong:
                    dieuKien.Add("Ngừng hoạt động");
                    break;
                case TrangThaiTatCaFilter:
                    dieuKien.Add("Tất cả trạng thái");
                    break;
            }

            return dieuKien.Count == 0
                ? "Bộ lọc"
                : $"Bộ lọc ({string.Join(", ", dieuKien)})";
        }
    }

    /// <summary>Mũi tên trên nút mở/đóng menu bộ lọc.</summary>
    public string CustomerFilterArrowText => IsCustomerFilterPanelOpen ? "▲" : "▼";

    partial void OnIsCustomerFilterPanelOpenChanged(bool value)
        => OnPropertyChanged(nameof(CustomerFilterArrowText));

    /// <summary>Nạp nhóm khách hàng cho ô lọc (gọi một lần khi mở màn khách hàng).</summary>
    public async Task LoadCustomerNhomOptionsAsync()
    {
        var nhoms = await LoadNhomKhachHangOptionsAsync();

        // Nhóm đang lọc có thể bị vô hiệu: đưa về "tất cả nhóm" thay vì giữ giá trị mù.
        if (SelectedCustomerNhom is { Id: > 0 } && nhoms.All(n => n.Id != SelectedCustomerNhom.Id))
            SelectedCustomerNhom = null;

        CustomerNhomOptions.Clear();
        CustomerNhomOptions.Add(new NhomKhachHang { Id = 0, TenNhom = "Tất cả nhóm khách hàng" });

        foreach (var nhom in nhoms)
            CustomerNhomOptions.Add(nhom);
    }

    /// <summary>Bấm "Áp dụng" trong menu lọc: quay về trang 1 rồi tải lại danh sách.</summary>
    [RelayCommand]
    private async Task ApplyCustomerFilterAsync()
    {
        CustomerPage = 1;

        await LoadCustomersAsync();
    }

    /// <summary>Bấm "Xóa" trong menu lọc: reset về mặc định rồi tải lại danh sách.</summary>
    [RelayCommand]
    private async Task ClearCustomerFilterAsync()
    {
        CustomerCongNoFilter = CongNoTatCa;
        CustomerTrangThaiFilter = TrangThaiDangHoatDong;
        SelectedCustomerNhom = null;
        CustomerPage = 1;

        await LoadCustomersAsync();
    }

    /// <summary>Checkbox "chọn tất cả" của bảng danh sách.</summary>
    [ObservableProperty] private bool isAllCustomerRowsSelected;

    /// <summary>Đang áp trạng thái "chọn tất cả" xuống các dòng, tránh cập nhật ngược.</summary>
    private bool _dangApDungChonTatCa;

    [ObservableProperty] private bool isLoadingCustomers;

    /// <summary>Id của khách hàng đang mở vùng chi tiết. null = không có khách hàng nào đang mở.</summary>
    [ObservableProperty] private uint? selectedCustomerId;

    /// <summary>Dòng khách hàng đang mở chi tiết.</summary>
    [ObservableProperty] private KhachHangRowViewModel? selectedCustomer;

    public int CustomerTotalPages =>
        CustomerPageSize <= 0
            ? 0
            : (int)Math.Ceiling(CustomerTotalCount / (double)CustomerPageSize);

    public string EffectiveCustomerSearchKeyword =>
        !string.IsNullOrEmpty(_customerSearchCompositionText)
            ? _customerSearchCompositionText
            : CustomerSearch;

    /// <summary>
    /// Ví dụ không tìm kiếm: "1 - 20 trong 850 khách hàng".
    /// Khi đang tìm kiếm: "1 - 20 trong 29 khách hàng tìm theo \"Thủy\" (tổng 850)".
    /// </summary>
    public string CustomerRangeText
    {
        get
        {
            var dangTimKiem = !string.IsNullOrWhiteSpace(EffectiveCustomerSearchKeyword);

            if (CustomerTotalCount == 0)
                return dangTimKiem
                    ? $"0 khách hàng tìm theo \"{EffectiveCustomerSearchKeyword.Trim()}\" (tổng {CustomerAllCount:N0})"
                    : "0 khách hàng";

            var from = (CustomerPage - 1) * CustomerPageSize + 1;
            var to = Math.Min(from + CustomerPageSize - 1, CustomerTotalCount);

            if (dangTimKiem)
                return $"{from} - {to} trong {CustomerTotalCount:N0} khách hàng tìm theo \"{EffectiveCustomerSearchKeyword.Trim()}\" (tổng {CustomerAllCount:N0})";

            return $"{from} - {to} trong {CustomerTotalCount:N0} khách hàng";
        }
    }

    public bool HasCustomerRows => CustomerRows.Count > 0;

    public bool IsCustomerListEmpty => CustomerRows.Count == 0;

    /// <summary>Thông báo khi danh sách rỗng, thay đổi theo từ khóa đang tìm.</summary>
    public string CustomerEmptyText =>
        string.IsNullOrWhiteSpace(EffectiveCustomerSearchKeyword)
            ? "Chưa có khách hàng nào trong hệ thống"
            : $"Không tìm thấy khách hàng với từ khóa \"{EffectiveCustomerSearchKeyword.Trim()}\"";

    public string CustomerEmptyHint =>
        string.IsNullOrWhiteSpace(EffectiveCustomerSearchKeyword)
            ? "Bấm “＋ Thêm mới” để tạo khách hàng đầu tiên."
            : "Thử từ khóa khác hoặc xóa nội dung ô tìm kiếm.";

    partial void OnCustomerSearchChanged(string value)
    {
        _customerSearchCompositionText = string.Empty;
        OnPropertyChanged(nameof(EffectiveCustomerSearchKeyword));
        OnPropertyChanged(nameof(CustomerEmptyText));
        OnPropertyChanged(nameof(CustomerEmptyHint));
    }

    public void XuLyThayDoiTuKhoaTimKiemKhachHang(string text)
    {
        var current = text ?? string.Empty;
        if (string.Equals(EffectiveCustomerSearchKeyword, current, StringComparison.Ordinal))
            return;

        _customerSearchCompositionText = current;
        OnPropertyChanged(nameof(EffectiveCustomerSearchKeyword));
        OnPropertyChanged(nameof(CustomerEmptyText));
        OnPropertyChanged(nameof(CustomerEmptyHint));

        TimKiemKhachHangTuDong();
    }

    public bool CanCustomerTrangTruoc => CustomerPage > 1;

    public bool CanCustomerTrangSau => CustomerPage < CustomerTotalPages;

    public string CustomerTotalDebtText => MoneyInput.Format(CustomerTotalDebt) + " đ";

    public string CustomerTotalSalesText => MoneyInput.Format(CustomerTotalSales) + " đ";

    /// <summary>Số khách hàng đang được tick trên trang hiện tại.</summary>
    public int CustomerSelectedCount => CustomerRows.Count(row => row.IsSelected);

    public string CustomerSelectedCountText =>
        CustomerSelectedCount == 0
            ? "Chưa chọn khách hàng nào"
            : $"Đã chọn {CustomerSelectedCount:N0} khách hàng";

    public bool HasSelectedCustomerRows => CustomerSelectedCount > 0;

    /// <summary>
    /// Khi người dùng tick ô "chọn tất cả" ở tiêu đề bảng thì áp dụng
    /// trạng thái đó cho tất cả dòng của trang đang xem.
    /// </summary>
    partial void OnIsAllCustomerRowsSelectedChanged(bool value)
    {
        if (_dangApDungChonTatCa || CustomerRows.Count == 0)
            return;

        // Cờ này tránh việc từng dòng báo lại ngược lại làm đảo trạng thái
        // của ô "chọn tất cả" giữa chừng lúc đang áp dụng.
        _dangApDungChonTatCa = true;

        try
        {
            foreach (var row in CustomerRows)
                row.IsSelected = value;
        }
        finally
        {
            _dangApDungChonTatCa = false;
        }

        CapNhatTrangThaiChonCustomer();
    }

    /// <summary>Tick/bỏ tick toàn bộ khách hàng của trang đang xem.</summary>
    [RelayCommand]
    private void ChonTatCaCustomerRows()
        => IsAllCustomerRowsSelected = !IsAllCustomerRowsSelected;

    /// <summary>Bỏ tick toàn bộ khách hàng đang chọn.</summary>
    [RelayCommand]
    private void BoChonTatCaCustomerRows()
    {
        foreach (var row in CustomerRows)
            row.IsSelected = false;

        IsAllCustomerRowsSelected = false;
        CapNhatTrangThaiChonCustomer();
    }

    private void CapNhatTrangThaiChonCustomer()
    {
        OnPropertyChanged(nameof(CustomerSelectedCount));
        OnPropertyChanged(nameof(CustomerSelectedCountText));
        OnPropertyChanged(nameof(HasSelectedCustomerRows));
    }

    /// <summary>Khách hàng đang mở chi tiết (dạng model, phục vụ nghiệp vụ).</summary>
    public KhachHang? ExpandedCustomer => SelectedCustomer?.Customer;

    partial void OnCustomerPageChanged(int value)
    {
        OnPropertyChanged(nameof(CustomerTotalPages));
        OnPropertyChanged(nameof(CustomerRangeText));
        OnPropertyChanged(nameof(CanCustomerTrangTruoc));
        OnPropertyChanged(nameof(CanCustomerTrangSau));
    }

    partial void OnCustomerPageSizeChanged(int value)
    {
        if (CustomerPage != 1)
            CustomerPage = 1;

        OnPropertyChanged(nameof(CustomerTotalPages));
        OnPropertyChanged(nameof(CustomerRangeText));
        OnPropertyChanged(nameof(CanCustomerTrangTruoc));
        OnPropertyChanged(nameof(CanCustomerTrangSau));
    }

    partial void OnSelectedCustomerChanged(KhachHangRowViewModel? value)
        => OnPropertyChanged(nameof(ExpandedCustomer));

    [RelayCommand]
    private void ChonKhachHangBan(KhachHang? customer)
    {
        if (customer is null)
            return;

        SelectedSaleCustomer = customer;
        SaleCustomerName = customer.TenKhachHang;
        SaleCustomerPhone = customer.SoDienThoai ?? "";
        SaleCustomerAddress = TaoDiaChiDayDu(customer);   // ← sửa dòng này
        DatLaiTrangThaiGoiYKhachHangBan();
    }

    [RelayCommand]
    private void ChonKhachLe()
    {
        SelectedSaleCustomer = null;
        SaleCustomerName = "Khách lẻ";
        SaleCustomerPhone = "";
        SaleCustomerAddress = "";
        DatLaiTrangThaiGoiYKhachHangBan();
    }

    [RelayCommand]
    private async Task MoDanhSachKhachBanAsync()
    {
        DatLaiTrangThaiGoiYKhachHangBan();
        _goiYKhachHangDong = false;
        ThongBaoGoiYKhachHangThayDoi();

        try
        {
            foreach (var customer in (await _db.GetKhachHangAsync()).Take(50))
                SaleCustomerSuggestions.Add(customer);

            if (_goiYKhachHangDong)
                return;

            if (SaleCustomerSuggestions.Count > 0)
                SaleCustomerSuggestionIndex = 0;
            ThongBaoGoiYKhachHangThayDoi();
        }
        catch (Exception ex)
        {
            StatusMessage = "Không thể tải danh sách khách hàng: " + ex.Message;
        }
    }

    /// <summary>
    /// Thêm khách hàng ngay trong màn Bán hàng: mở form khách hàng đang có,
    /// lưu bằng DatabaseService hiện tại rồi tự chọn khách vừa tạo cho hóa đơn đang bán.
    /// </summary>
    [RelayCommand]
    private async Task ThemKhachHangBanAsync()
    {
        if (OwnerWindow is null)
            return;

        if (!await KiemTraQuyenAsync(PermissionKeys.CustomersCreate, "Bạn không có quyền thêm khách hàng."))
            return;

        try
        {
            var maKhachHangMoi = await _db.TaoMaKhachHangMoiAsync();

            var editor = new KhachHangEditorWindow(
                new KhachHang
                {
                    Id = 0,
                    MaKhachHang = maKhachHangMoi,
                    TenKhachHang = "",
                    LoaiKhachHang = "CA_NHAN",
                    TrangThai = true
                },
                await LoadNhomKhachHangOptionsAsync(),
                isEditMode: false,
                trungSoDienThoaiAsync: KiemTraTrungSoDienThoaiAsync);

            // Người dùng hủy: giữ nguyên khách hàng và hóa đơn hiện tại.
            if (!await editor.ShowDialog<bool>(OwnerWindow))
                return;

            var newId = await _db.ThemKhachHangAsync(editor.Customer);

            // Đọc lại bản ghi từ database để có Id và các giá trị do database sinh.
            var khachHangMoi = await _db.GetKhachHangByIdAsync(newId) ?? editor.Customer;
            khachHangMoi.Id = newId;

            // Tự chọn khách vừa tạo: phải gán khách trước rồi mới đổi tên
            // để ô "Khách hàng" không làm mất lựa chọn.
            SelectedSaleCustomer = khachHangMoi;
            SaleCustomerName = khachHangMoi.TenKhachHang;
            SaleCustomerPhone = khachHangMoi.SoDienThoai ?? "";
            SaleCustomerAddress = TaoDiaChiDayDu(khachHangMoi);
            DatLaiTrangThaiGoiYKhachHangBan();

            StatusMessage = $"Đã thêm khách hàng: {khachHangMoi.TenKhachHang}";
        }
        catch (Exception ex)
        {
            StatusMessage = "Không thể thêm khách hàng: " + ex.Message;
        }
    }

    /// <summary>
    /// Kiểm tra số điện thoại đã tồn tại chưa (dùng cho form thêm khách trong Bán hàng).
    /// </summary>
    private Task<bool> KiemTraTrungSoDienThoaiAsync(string? soDienThoai, uint khachHangId)
        => _db.KiemTraTrungSoDienThoaiAsync(soDienThoai, khachHangId);

    /// <summary>
    /// Tìm kiếm khách hàng (nút "Tìm kiếm"): luôn quay về trang đầu.
    /// </summary>
    [RelayCommand]
    private async Task TimKiemKhachHangAsync()
    {
        CustomerPage = 1;

        await LoadCustomersAsync();
    }

    /// <summary>
    /// Tải lại trang đầu sau khi người dùng đổi số bản ghi mỗi trang.
    /// </summary>
    public async Task TaiLaiDanhSachKhachHangAsync()
    {
        // Giao dịch mới đã commit thì mọi dữ liệu đang giữ trong ViewModel
        // phải được coi là hết hạn; lần tải sau luôn đọc lại từ database.
        _customersLoaded = false;
        await TimKiemKhachHangAsync();
    }

    /// <summary>
    /// Tìm kiếm realtime khi người dùng gõ: chống debounce 350ms
    /// để không gọi database liên tục.
    /// </summary>
    public void TimKiemKhachHangTuDong()
    {
        var cts = ThayTheVaHuyCts(ref _customerSearchCts);
        _ = DebounceCustomerSearchAsync(cts);
    }

    private async Task DebounceCustomerSearchAsync(CancellationTokenSource cts)
    {
        var token = cts.Token;
        try
        {
            await Task.Delay(350, token);

            if (token.IsCancellationRequested)
                return;

            await TimKiemKhachHangAsync();
        }
        catch (OperationCanceledException)
        {
            // Người dùng gõ tiếp -> huỷ lần tìm kiếm cũ
        }
        finally
        {
            ThuHoiVaDisposeCts(ref _customerSearchCts, cts);
        }
    }

    // =========================================================
    // MỞ / ĐÓNG VÙNG CHI TIẾT NGAY DƯỚI DÒNG
    // =========================================================

    /// <summary>
    /// Người dùng click vào một dòng khách hàng:
    /// click khác dòng đang mở -> chuyển sang dòng mới (đóng dòng cũ, mở dòng mới);
    /// click đúng dòng đang mở -> đóng lại. Chỉ một khách hàng mở tại một thời điểm.
    /// </summary>
    [RelayCommand]
    private async Task MoRongDongKhachHangAsync(KhachHangRowViewModel? row)
    {
        if (row is null)
            return;

        if (SelectedCustomerId == row.CustomerId)
        {
            DongChiTietKhachHang();

            StatusMessage = "Đã đóng chi tiết khách hàng";

            return;
        }

        await MoChiTietKhachHangAsync(row);
    }

    private async Task LamMoiKhachHangSauGiaoDichAsync(uint? khachHangId, bool moLaiTabCongNo)
    {
        var dangMoKhachHangNay = khachHangId is > 0 && SelectedCustomerId == khachHangId.Value;
        var tabDangMo = dangMoKhachHangNay ? SelectedCustomer?.Detail?.SelectedTab : null;

        // Không cập nhật số liệu bằng bản ghi customer cũ trong RAM. Hủy trạng thái
        // đã tải để danh sách, thống kê đầu trang và chi tiết cùng đọc lại database.
        _customersLoaded = false;
        await LoadCustomersAsync();

        // Báo cáo khách hàng là một ViewModel sống suốt phiên; nếu không tải lại,
        // người dùng có thể thấy số liệu cũ dù trang Quản lý khách hàng đã đúng.
        if (_baoCaoKhachHangLoaded || SelectedReportKey == "khach-hang")
            await BaoCaoKhachHang.TaiLaiAsync();

        if (khachHangId is > 0)
        {
            var refreshedRow = CustomerRows.FirstOrDefault(r => r.CustomerId == khachHangId.Value);

            if (refreshedRow is null
                && moLaiTabCongNo
                && string.Equals(CustomerCongNoFilter, CongNoConNo, StringComparison.OrdinalIgnoreCase))
            {
                CustomerCongNoFilter = CongNoTatCa;
                await LoadCustomersAsync();
                refreshedRow = CustomerRows.FirstOrDefault(r => r.CustomerId == khachHangId.Value);
            }

            if (refreshedRow is not null && (moLaiTabCongNo || dangMoKhachHangNay))
            {
                await MoChiTietKhachHangAsync(refreshedRow);
                if (refreshedRow.Detail is not null)
                {
                    refreshedRow.Detail.SelectedTab = moLaiTabCongNo
                        ? "congno"
                        : (string.IsNullOrWhiteSpace(tabDangMo) ? "thongtin" : tabDangMo);
                }
            }

            if (SelectedSaleCustomer?.Id == khachHangId.Value)
            {
                var updatedSaleCustomer = await _db.GetKhachHangByIdAsync(khachHangId.Value);
                if (updatedSaleCustomer is not null)
                    SelectedSaleCustomer = updatedSaleCustomer;
            }
        }
    }

    private async Task MoChiTietKhachHangAsync(KhachHangRowViewModel row)
    {
        // Đóng vùng chi tiết của khách hàng đang mở trước (nếu có)
        if (SelectedCustomer is not null && SelectedCustomer.CustomerId != row.CustomerId)
        {
            SelectedCustomer.IsExpanded = false;
            SelectedCustomer.Detail = null;
        }

        var detail = row.Detail ?? new KhachHangDetailViewModel();
        row.Detail = detail;
        detail.SelectedTab = "thongtin";
        detail.IsLoading = true;

        SelectedCustomer = row;
        SelectedCustomerId = row.CustomerId;
        row.IsExpanded = true;

        StatusMessage = $"Đang tải chi tiết {row.TenKhachHang}...";

        try
        {
            // Chỉ đọc đúng dữ liệu của khách hàng đang xem
            var full = await _db.GetKhachHangByIdAsync(row.CustomerId);

            if (full is null)
            {
                detail.IsLoading = false;
                StatusMessage = "Không tìm thấy khách hàng trong database";

                return;
            }

            if (SelectedCustomerId != row.CustomerId)
                return;

            row.NapLai(full);
            detail.Customer = full;

            var historyTask = _db.GetLichSuMuaHangCuaKhachHangAsync(row.CustomerId);
            var statsTask = _db.GetThongKeMuaHangCuaKhachHangAsync(row.CustomerId);
            var traTruocTask = _db.GetLichSuTraTruocKhachHangAsync(row.CustomerId);

            await Task.WhenAll(historyTask, statsTask, traTruocTask);

            if (SelectedCustomerId != row.CustomerId)
                return;

            detail.NapLichSuMuaHang(await historyTask);
            detail.NapLichSuTraTruoc(await traTruocTask);
            detail.ThongKe = await statsTask;
            await TaiSnapshotCongNoKhachHangAsync(1, allowSyncCheck: true);
            detail.IsLoading = false;

            StatusMessage = full.TenKhachHang;
        }
        catch (Exception ex)
        {
            detail.IsLoading = false;
            StatusMessage = "Không thể tải chi tiết khách hàng: " + ex.Message;
        }
    }

    private int _customerDebtLoadVersion;

    public Task DoiKichThuocTrangCongNoKhachHangAsync(int pageSize)
    {
        var chuan = pageSize is 20 or 50 or 100 ? pageSize : 20;
        return TaiSnapshotCongNoKhachHangAsync(1, allowSyncCheck: false, overridePageSize: chuan);
    }

    private async Task TaiSnapshotCongNoKhachHangAsync(
        int page,
        bool allowSyncCheck = false,
        int? overridePageSize = null)
    {
        var detail = SelectedCustomer?.Detail;
        var khachHangId = SelectedCustomerId;
        if (detail is null || khachHangId is null || khachHangId.Value == 0)
            return;

        var loadVersion = ++_customerDebtLoadVersion;
        var pageSize = overridePageSize ?? (detail.SnapshotPageSize > 0 ? detail.SnapshotPageSize : 20);
        var requestedPage = Math.Max(1, page);

        try
        {
            var timeline = await _db.GetCustomerDebtTimelineAsync(
                khachHangId.Value,
                detail.SnapshotTuNgay,
                detail.SnapshotDenNgay,
                null,
                requestedPage,
                pageSize,
                allowSyncCheck: allowSyncCheck,
                sapXepTangDan: detail.SnapshotSapXepTangDan,
                loaiFilter: detail.SnapshotLoaiFilter);

            if (loadVersion != _customerDebtLoadVersion
                || SelectedCustomerId != khachHangId.Value
                || !ReferenceEquals(SelectedCustomer?.Detail, detail))
            {
                return;
            }

            var totalPages = Math.Max(1, (int)Math.Ceiling(timeline.TotalCount / (double)Math.Max(1, pageSize)));
            if (requestedPage > totalPages)
            {
                requestedPage = totalPages;
                timeline = await _db.GetCustomerDebtTimelineAsync(
                    khachHangId.Value,
                    detail.SnapshotTuNgay,
                    detail.SnapshotDenNgay,
                    null,
                    requestedPage,
                    pageSize,
                    allowSyncCheck: false,
                    sapXepTangDan: detail.SnapshotSapXepTangDan,
                    loaiFilter: detail.SnapshotLoaiFilter);

                if (loadVersion != _customerDebtLoadVersion
                    || SelectedCustomerId != khachHangId.Value
                    || !ReferenceEquals(SelectedCustomer?.Detail, detail))
                {
                    return;
                }
            }

            detail.NapTimeline(
                timeline.Rows,
                timeline.TotalCount,
                requestedPage,
                pageSize,
                timeline.Summary);

            // Snapshot vừa tải là nguồn dữ liệu mới nhất, cần đồng bộ lại dòng danh sách
            // đang mở để không còn lệch giữa "Nợ hiện tại" bên ngoài và trong chi tiết.
            if (timeline.Summary is { TongSoGiaoDich: > 0 } summary
                && SelectedCustomer is { CustomerId: var selectedId }
                && selectedId == khachHangId.Value)
            {
                SelectedCustomer.CapNhatSoLieuCongNo(
                    summary.CongNoHienTai,
                    summary.TongTienDaMua,
                    SelectedCustomer.TongBanTruTraHang);
            }
        }
        catch (Exception ex)
        {
            if (loadVersion == _customerDebtLoadVersion && SelectedCustomerId == khachHangId.Value)
            {
                StatusMessage = $"Không tải được lịch sử công nợ: {ex.Message}";
            }
            SafeLog.WriteError("Loi tai snapshot cong no khach hang", ex);
        }
    }

    [RelayCommand]
    private Task CustomerSnapshotDaoChieuSapXepAsync()
    {
        var detail = SelectedCustomer?.Detail;
        if (detail is null)
            return Task.CompletedTask;

        detail.DaoChieuSapXepSnapshot();
        return TaiSnapshotCongNoKhachHangAsync(1, allowSyncCheck: false);
    }

    [RelayCommand]
    private Task CustomerSnapshotLocLoaiAsync(string? loai)
    {
        var detail = SelectedCustomer?.Detail;
        if (detail is null)
            return Task.CompletedTask;

        detail.DatLocLoaiSnapshot(loai);
        return TaiSnapshotCongNoKhachHangAsync(1, allowSyncCheck: false);
    }

    [RelayCommand]
    private Task CustomerSnapshotLocThoiGianAsync(string? period)
    {
        var detail = SelectedCustomer?.Detail;
        if (detail is null)
            return Task.CompletedTask;

        detail.DatLocThoiGianSnapshot(period);
        return TaiSnapshotCongNoKhachHangAsync(1, allowSyncCheck: false);
    }

    [RelayCommand]
    private Task CustomerSnapshotTrangDauAsync() => TaiSnapshotCongNoKhachHangAsync(1, allowSyncCheck: false);

    [RelayCommand]
    private Task CustomerSnapshotTrangTruocAsync()
    {
        var detail = SelectedCustomer?.Detail;
        return detail is null
            ? Task.CompletedTask
            : TaiSnapshotCongNoKhachHangAsync(Math.Max(1, detail.SnapshotPage - 1), allowSyncCheck: false);
    }

    [RelayCommand]
    private Task CustomerSnapshotTrangSauAsync()
    {
        var detail = SelectedCustomer?.Detail;
        return detail is null
            ? Task.CompletedTask
            : TaiSnapshotCongNoKhachHangAsync(Math.Min(detail.SnapshotTotalPages, detail.SnapshotPage + 1), allowSyncCheck: false);
    }

    [RelayCommand]
    private Task CustomerSnapshotTrangCuoiAsync()
    {
        var detail = SelectedCustomer?.Detail;
        return detail is null
            ? Task.CompletedTask
            : TaiSnapshotCongNoKhachHangAsync(detail.SnapshotTotalPages, allowSyncCheck: false);
    }

    [RelayCommand]
    private async Task XemChiTietSnapshotKhachHangAsync(SnapshotCongNo? snapshot)
    {
        if (snapshot is null || OwnerWindow is null)
            return;

        if (snapshot.LaHoaDon)
        {
            await XemHoaDonAsync(new HoaDon { MaHoaDon = snapshot.MaChungTu });
            return;
        }

        if ((snapshot.Loai == LoaiGiaoDichCongNo.ThuNo
             || snapshot.LoaiGiaoDichHienThi == "Thanh toán công nợ")
            && SelectedCustomerId is uint khachHangId)
        {
            var chiTiet = await _db.GetChiTietThanhToanKhachHangTheoMaAsync(
                snapshot.MaChungTu, khachHangId, snapshot);
            if (chiTiet is not null)
            {
                await new ChiTietThanhToanKhachHangWindow(_db, chiTiet).ShowDialog(OwnerWindow);
                return;
            }
        }

        await new ConfirmationWindow(
                "Chi tiết giao dịch công nợ khách hàng",
                NoiDungChiTietSnapshot(snapshot, true),
                "Đóng")
            .ShowDialog(OwnerWindow);
    }

    [RelayCommand]
    private async Task XemChiTietTimelineKhachHangAsync(LichSuCongNoKhachHangRow? row)
    {
        if (row is null || OwnerWindow is null || !row.CoTheMoChiTiet)
            return;

        if (row.LaHoaDon)
        {
            await XemHoaDonAsync(new HoaDon { MaHoaDon = row.MaGiaoDich });
            return;
        }

        if (SelectedCustomerId is uint khachHangId)
        {
            var chiTiet = await _db.GetChiTietThanhToanKhachHangTheoMaAsync(row.MaGiaoDich, khachHangId);
            if (chiTiet is not null)
            {
                await new ChiTietThanhToanKhachHangWindow(_db, chiTiet).ShowDialog(OwnerWindow);
                return;
            }
        }

        await new ConfirmationWindow(
                "Chi tiết giao dịch công nợ khách hàng",
                $"Mã giao dịch: {row.MaGiaoDich}\n"
                + $"Thời gian: {row.ThoiGianText}\n"
                + $"Loại: {row.LoaiGiaoDich}\n"
                + $"Nội dung: {row.NoiDung}\n"
                + $"Đã thanh toán: {row.SoTienThanhToanText}\n"
                + $"Còn nợ sau giao dịch: {row.CongNoSauText}\n"
                + $"Số dư trả trước sau giao dịch: {row.SoDuTraTruocSauText}",
                "Đóng")
            .ShowDialog(OwnerWindow);
    }

    [RelayCommand]
    private async Task XemChiTietSnapshotNhaCungCapAsync(SnapshotCongNo? snapshot)
    {
        if (snapshot is null || OwnerWindow is null)
            return;

        if (snapshot.LaHoaDon)
        {
            var phieuNhapId = snapshot.GiaoDichId > 0
                ? (uint)snapshot.GiaoDichId
                : ExpandedSupplierRow?.Detail?.PhieuNhapHangs
                    .FirstOrDefault(x => string.Equals(x.MaPhieuNhap, snapshot.MaChungTu, StringComparison.OrdinalIgnoreCase))?.Id ?? 0;

            if (phieuNhapId > 0)
            {
                await HienThiChiTietPhieuNhapAsync(phieuNhapId, snapshot.MaChungTu);
                return;
            }
        }

        if (snapshot.Loai == LoaiGiaoDichCongNo.ThanhToan)
        {
            var nhaCungCapId = ExpandedSupplierRow?.SupplierId;
            if (nhaCungCapId is uint supplierId && supplierId > 0)
            {
                var records = await _db.GetLichSuThanhToanCongNoNhaCungCapAsync(
                    supplierId, null, null, snapshot.MaChungTu, 10, 0);
                var record = records.FirstOrDefault(x =>
                    string.Equals(x.MaGiaoDich, snapshot.MaChungTu, StringComparison.OrdinalIgnoreCase));
                if (record is not null)
                {
                    var chiTiet = ChiTietThanhToanNhaCungCap.Tao(record, snapshot);
                    var supplier = await _db.GetNhaCungCapByIdAsync(supplierId);
                    chiTiet.SoDienThoai = supplier?.SoDienThoai ?? "";
                    await new ChiTietThanhToanNhaCungCapWindow(_db, chiTiet).ShowDialog(OwnerWindow);
                    return;
                }
            }
        }

        await new ConfirmationWindow(
                "Chi tiết giao dịch công nợ nhà cung cấp",
                NoiDungChiTietSnapshot(snapshot, false),
                "Đóng")
            .ShowDialog(OwnerWindow);
    }

    private static string NoiDungChiTietSnapshot(SnapshotCongNo snapshot, bool laKhachHang)
    {
        return $"Mã chứng từ: {snapshot.MaChungTu}\n"
            + $"Thời gian: {snapshot.ThoiGianHienThi}\n"
            + $"Loại giao dịch: {snapshot.LoaiGiaoDichHienThi}\n"
            + $"Tổng tiền hóa đơn: {snapshot.TongTienHoaDonText}\n"
            + $"Số tiền thanh toán: {snapshot.SoTienThanhToanText}\n"
            + $"Nguồn tiền thanh toán: {snapshot.NguonTienHienThi}\n"
            + $"Công nợ trước giao dịch: {snapshot.CongNoTruoc:N0} đ\n"
            + $"Công nợ sau giao dịch: {snapshot.CongNoSauText}\n"
            + $"Số dư trả trước sau giao dịch: {snapshot.SoDuTraTruocSauText}\n"
            + $"Đối tác: {(laKhachHang ? "Khách hàng" : "Nhà cung cấp")}";
    }

    private void DongChiTietKhachHang()
    {
        if (SelectedCustomer is not null)
        {
            SelectedCustomer.IsExpanded = false;
            SelectedCustomer.Detail = null;
        }

        SelectedCustomer = null;
        SelectedCustomerId = null;
    }

    // =========================================================
    // PHÂN TRANG DANH SÁCH KHÁCH HÀNG
    // =========================================================

    [RelayCommand]
    private async Task CustomerTrangDauAsync()
    {
        CustomerPage = 1;

        await LoadCustomersAsync();
    }

    [RelayCommand]
    private async Task CustomerTrangCuoiAsync()
    {
        CustomerPage = Math.Max(1, CustomerTotalPages);

        await LoadCustomersAsync();
    }

    [RelayCommand]
    private async Task CustomerTrangTruocAsync()
    {
        if (CustomerPage > 1)
            CustomerPage--;

        await LoadCustomersAsync();
    }

    [RelayCommand]
    private async Task CustomerTrangSauAsync()
    {
        if (CustomerPage < CustomerTotalPages)
            CustomerPage++;

        await LoadCustomersAsync();
    }

    [RelayCommand]
    private async Task ThemMoiKhachHangAsync()
    {
        if (!await KiemTraQuyenAsync(PermissionKeys.CustomersCreate, "Bạn không có quyền thêm khách hàng."))
        {
            return;
        }
        if (OwnerWindow is null)
            return;

        try
        {
            var maKhachHangMoi = await _db.TaoMaKhachHangMoiAsync();

            var editor = new KhachHangEditorWindow(
                new KhachHang
                {
                    Id = 0,
                    MaKhachHang = maKhachHangMoi,
                    TenKhachHang = "",
                    LoaiKhachHang = "CA_NHAN",
                    TrangThai = true
                },
                await LoadNhomKhachHangOptionsAsync(),
                isEditMode: false);

            if (!await editor.ShowDialog<bool>(OwnerWindow))
                return;

            var newId = await _db.ThemKhachHangAsync(editor.Customer);

            editor.Customer.Id = newId;

            // Khách mới tên không rỗng, có thể nằm ở trang khác -> tải lại trang đầu
            CustomerPage = 1;
            await LoadCustomersAsync();

            StatusMessage = $"Đã thêm khách hàng: {editor.Customer.TenKhachHang}";
        }
        catch (Exception ex)
        {
            StatusMessage = "Không thể thêm khách hàng: " + ex.Message;
        }
    }

    [RelayCommand]
    private async Task ThemKhachHangTuFileAsync()
    {
        if (!await KiemTraQuyenAsync(PermissionKeys.CustomersImport, "Bạn không có quyền import khách hàng."))
        {
            return;
        }
        if (OwnerWindow is null || IsImporting)
            return;

        var files = await OwnerWindow.StorageProvider.OpenFilePickerAsync(
            new FilePickerOpenOptions
            {
                Title = "Chọn file danh sách khách hàng",
                AllowMultiple = false,
                FileTypeFilter =
                [
                    new FilePickerFileType("Excel / CSV")
                    {
                        Patterns = ["*.xlsx", "*.xls", "*.csv"]
                    }
                ]
            });

        var file = files.FirstOrDefault();
        if (file is null)
        {
            StatusMessage = "Bạn chưa chọn file để nhập khách hàng hàng loạt.";
            return;
        }

        try
        {
            IsImporting = true;
            StatusMessage = $"⏳ Đã chọn file \"{file.Name}\". Đang đọc dữ liệu...";
            await Task.Yield();

            var doc = await Task.Run(() => _db.DocKhachHangTuFile(file.Path.LocalPath));

            if (doc.KhachHangs.Count == 0)
            {
                StatusMessage = $"❌ File \"{file.Name}\" không có dữ liệu khách hàng hợp lệ.";
                return;
            }

            StatusMessage =
                $"⏳ Đã đọc {doc.SoDongExcel:N0} dòng, hợp lệ {doc.SoKhachHangHopLe:N0} khách hàng. Đang kiểm tra dữ liệu trùng...";
            await Task.Yield();

            // Chỉ nạp mã và số điện thoại đang có để đếm trùng, không tải cả danh sách lên giao diện.
            var existingKeys = await _db.LayKhoaTrungKhopKhachHangAsync();
            var duplicateCustomers = doc.KhachHangs
                .Where(customer => IsDuplicateCustomer(customer, existingKeys))
                .ToList();

            bool replaceExisting = false;

            if (duplicateCustomers.Count > 0)
            {
                var replace = await ShowConfirmationAsync(
                    "Khách hàng bị trùng",
                    $"Phát hiện {duplicateCustomers.Count:N0} khách hàng trong file đã tồn tại.\n\nBạn muốn giữ dữ liệu khách hàng cũ hay thay thế bằng dữ liệu trong file?",
                    "Thay thế",
                    "Giữ khách hàng cũ");

                replaceExisting = replace;

                StatusMessage = replaceExisting
                    ? "⏳ Đã chọn thay thế. Đang nhập và cập nhật dữ liệu..."
                    : "⏳ Đã chọn giữ dữ liệu cũ. Đang bỏ qua khách hàng trùng và nhập khách hàng mới...";
            }
            else
            {
                StatusMessage = $"⏳ Không có khách hàng trùng. Đang nhập {doc.SoKhachHangHopLe:N0} khách hàng...";
            }

            await Task.Yield();

            var result = await Task.Run(() =>
                _db.ImportKhachHangTuFileAsync(file.Path.LocalPath, doc, replaceExisting));

            StatusMessage = "⏳ Đang làm mới danh sách khách hàng...";

            // Xóa từ khóa tìm kiếm còn sót lại để thẻ "Tổng khách hàng" và bảng
            // hiển thị đúng toàn bộ khách hàng sau khi nhập.
            CustomerSearch = string.Empty;
            CustomerPage = 1;
            await LoadCustomersAsync();

            var thongBao = new System.Text.StringBuilder();
            thongBao.Append($"✅ {file.Name}: đọc {result.SoDongExcel:N0} dòng, "
                            + $"thêm mới {result.SoThemMoi:N0}, cập nhật {result.SoCapNhat:N0}");

            if (result.SoBoQua > 0)
                thongBao.Append($", giữ nguyên {result.SoBoQua:N0}");

            thongBao.Append($", lỗi {result.SoLoi:N0}");

            if (result.SoNhomKhachHangKhongKhop > 0)
                thongBao.Append($" | {result.SoNhomKhachHangKhongKhop:N0} nhóm khách hàng chưa có trong phần mềm");

            if (result.SoNguoiTaoKhongKhop > 0)
                thongBao.Append($" | {result.SoNguoiTaoKhongKhop:N0} người tạo chưa có tài khoản");

            thongBao.Append($" ({result.ThoiGian.TotalSeconds:F1}s)");

            StatusMessage = thongBao.ToString();
        }
        catch (Exception ex)
        {
            StatusMessage = "❌ Không thể nhập khách hàng từ file: " + ex.Message;
        }
        finally
        {
            IsImporting = false;
        }
    }

    private static bool IsDuplicateCustomer(KhachHang customer, IReadOnlySet<string> existingKeys)
    {
        var code = customer.MaKhachHang?.Trim();
        var phone = customer.SoDienThoai?.Trim();

        if (!string.IsNullOrWhiteSpace(code) && existingKeys.Contains("ma:" + code))
            return true;

        return !string.IsNullOrWhiteSpace(phone) && existingKeys.Contains("dt:" + phone);
    }

    [RelayCommand]
    private async Task XuatFileKhachHangAsync()
    {
        if (!await KiemTraQuyenAsync(PermissionKeys.CustomersExport, "Bạn không có quyền export khách hàng."))
            return;

        if (OwnerWindow is null)
            return;

        var tenFileMacDinh = $"DanhSachKhachHang_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";
        var file = await OwnerWindow.StorageProvider.SaveFilePickerAsync(
            new FilePickerSaveOptions
            {
                Title = "Xuất danh sách khách hàng",
                SuggestedFileName = tenFileMacDinh,
                DefaultExtension = "xlsx",
                ShowOverwritePrompt = true,
                FileTypeChoices =
                [
                    new FilePickerFileType("Excel")
                    {
                        Patterns = ["*.xlsx"]
                    }
                ]
            });

        if (file is null)
        {
            StatusMessage = "Bạn đã hủy xuất file.";
            return;
        }

        try
        {
            StatusMessage = "Đang xuất danh sách khách hàng...";

            var trangThaiKhachHang = CustomerTrangThaiFilter switch
            {
                TrangThaiNgungHoatDong => 0,
                TrangThaiTatCaFilter => -1,
                _ => 1
            };

            var (danhSach, _) = await _db.GetKhachHangPagedAsync(
                CustomerSearch,
                1,
                int.MaxValue,
                false,
                SelectedCustomerNhom?.Id ?? 0,
                CustomerCongNoFilter,
                trangThaiKhachHang);

            if (danhSach.Count == 0)
            {
                await ShowMessageAsync(
                    "Xuất file thất bại",
                    "Không có khách hàng nào khớp điều kiện đang xem\n" +
                    "nên không thể xuất file.");
                StatusMessage = "Không có dữ liệu để xuất.";
                return;
            }

            await using var stream = await file.OpenWriteAsync();
            await Task.Run(() =>
            {
                using var workbook = new XLWorkbook();
                GhiSheetKhachHang(workbook, danhSach);
                workbook.SaveAs(stream);
            });

            StatusMessage = $"Đã xuất {danhSach.Count:N0} khách hàng ra file {tenFileMacDinh}.";
            await ShowMessageAsync(
                "Xuất file thành công",
                $"Đã xuất {danhSach.Count:N0} khách hàng.\n\nFile:\n{file.Name}");
        }
        catch (Exception ex)
        {
            StatusMessage = "Xuất file thất bại: " + ex.Message;
            await ShowMessageAsync(
                "Xuất file thất bại",
                $"Không thể xuất danh sách khách hàng.\n\nChi tiết lỗi:\n{ex.Message}");
        }
    }

    private static void GhiSheetKhachHang(
        XLWorkbook workbook,
        IReadOnlyList<KhachHang> danhSach)
    {
        var sheet = workbook.Worksheets.Add("Khách hàng");
        var tieuDeCot = new (string Ten, double DoRong)[]
        {
            ("Mã khách hàng", 18),
            ("Tên khách hàng", 32),
            ("Điện thoại", 16),
            ("Email", 28),
            ("Địa chỉ", 36),
            ("Nhóm khách hàng", 22),
            ("Nợ hiện tại", 18),
            ("Tổng bán", 18),
            ("Tổng bán trừ trả hàng", 24),
            ("Ngày tạo", 20)
        };

        for (var cot = 0; cot < tieuDeCot.Length; cot++)
        {
            var cell = sheet.Cell(1, cot + 1);
            cell.Value = tieuDeCot[cot].Ten;
            cell.Style.Font.Bold = true;
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#164B40");
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        }

        sheet.SheetView.FreezeRows(1);
        sheet.Row(1).Height = 22;
        sheet.Range(1, 1, danhSach.Count + 1, tieuDeCot.Length).SetAutoFilter();

        for (var i = 0; i < danhSach.Count; i++)
        {
            var khachHang = danhSach[i];
            var dong = i + 2;
            sheet.Cell(dong, 1).Value = khachHang.MaKhachHang;
            sheet.Cell(dong, 2).Value = khachHang.TenKhachHang;
            sheet.Cell(dong, 3).Value = khachHang.SoDienThoai ?? "";
            sheet.Cell(dong, 4).Value = khachHang.Email ?? "";
            sheet.Cell(dong, 5).Value = khachHang.DiaChi ?? "";
            sheet.Cell(dong, 6).Value = khachHang.NhomKhachHang ?? "";
            sheet.Cell(dong, 7).Value = khachHang.NoHienTai;
            sheet.Cell(dong, 8).Value = khachHang.TongBan;
            sheet.Cell(dong, 9).Value = khachHang.TongBanTruTraHang;
            if (khachHang.NgayTao.HasValue)
                sheet.Cell(dong, 10).Value = khachHang.NgayTao.Value;
        }

        for (var cot = 0; cot < tieuDeCot.Length; cot++)
            sheet.Column(cot + 1).Width = tieuDeCot[cot].DoRong;

        sheet.Range(2, 7, danhSach.Count + 1, 9).Style.NumberFormat.Format = "#,##0";
        sheet.Range(2, 7, danhSach.Count + 1, 9).Style.Alignment.Horizontal =
            XLAlignmentHorizontalValues.Right;
        sheet.Column(10).Style.DateFormat.Format = "dd/MM/yyyy";
    }

    /// <summary>
    /// Nút "Chỉnh sửa" ở cuối vùng chi tiết: mở form sửa khách hàng đang chọn.
    /// Sau khi lưu chỉ refresh lại đúng dòng đó, không tải lại cả ứng dụng.
    /// </summary>
    [RelayCommand]
    private async Task SuaKhachHangAsync(KhachHangRowViewModel? row)
    {
        if (!await KiemTraQuyenAsync(PermissionKeys.CustomersEdit, "Bạn không có quyền sửa khách hàng."))
        {
            return;
        }
        if (row is null || OwnerWindow is null)
            return;

        var customer = await _db.GetKhachHangByIdAsync(row.CustomerId);

        if (customer is null)
        {
            StatusMessage = "Không tìm thấy khách hàng để sửa";

            return;
        }

        var editor = new KhachHangEditorWindow(
            customer,
            await LoadNhomKhachHangOptionsAsync(),
            isEditMode: true);

        if (!await editor.ShowDialog<bool>(OwnerWindow))
            return;

        try
        {
            await _db.CapNhatKhachHangAsync(editor.Customer);

            // Refresh đúng dòng vừa sửa, vùng chi tiết vẫn mở
            var updated = await _db.GetKhachHangByIdAsync(row.CustomerId);

            if (updated is null)
            {
                await LoadCustomersAsync();

                return;
            }

            row.NapLai(updated);

            if (row.Detail is not null)
                row.Detail.Customer = updated;

            StatusMessage = $"Đã cập nhật khách hàng: {updated.TenKhachHang}";
        }
        catch (Exception ex)
        {
            StatusMessage = "Không thể cập nhật khách hàng: " + ex.Message;
        }
    }

    private async Task<IReadOnlyList<NhomKhachHang>> LoadNhomKhachHangOptionsAsync()
    {
        try
        {
            return await _db.GetNhomKhachHangAsync();
        }
        catch
        {
            return Array.Empty<NhomKhachHang>();
        }
    }

    /// <summary>
    /// Nút "Xóa" ở cuối vùng chi tiết: xác nhận trước, xóa xong cập nhật
    /// danh sách ngay mà không tải lại toàn bộ ứng dụng.
    /// </summary>
    /// <summary>
    /// ISSUE #95: Xóa hoặc chuyển khách hàng sang ngừng hoạt động theo hướng an toàn dữ liệu.
    /// Chỉ tài khoản Admin mới có quyền thực hiện.
    /// </summary>
    [RelayCommand]
    private async Task XoaKhachHangAsync(KhachHangRowViewModel? row)
    {
        if (!Quyen.IsAdmin(Session.CurrentUser))
        {
            await ShowMessageAsync("Quyền truy cập", "Chỉ tài khoản Quản trị (Admin) mới có quyền thực hiện thao tác xóa hoặc ngừng hoạt động khách hàng.");
            return;
        }

        if (row is null)
            return;

        var customerId = row.CustomerId;
        var tenKhachHang = row.TenKhachHang;

        try
        {
            var kiemTra = await _db.KiemTraXoaKhachHangAsync(customerId);

            if (kiemTra.CongNoHienTai > 0 || kiemTra.SoDuTraTruoc > 0)
            {
                var thongBaoCongNo = kiemTra.CongNoHienTai > 0
                    ? $"hiện đang còn công nợ {kiemTra.CongNoHienTai:N0} đ"
                    : $"hiện đang còn số dư trả trước {kiemTra.SoDuTraTruoc:N0} đ";

                var confirmed = await ShowConfirmationAsync(
                    "Không thể xóa vĩnh viễn (Còn công nợ)",
                    $"Khách hàng \"{tenKhachHang}\" {thongBaoCongNo}.\n\n" +
                    "Hệ thống KHÔNG CHO PHÉP XÓA VĨNH VIỄN để bảo toàn dữ liệu thu hồi công nợ.\n\n" +
                    "Bạn có muốn chuyển khách hàng này sang trạng thái \"NGỪNG HOẠT ĐỘNG\" không?\n" +
                    "(Khách hàng sẽ không hiển thị khi bán hàng mới nhưng vẫn giữ nguyên toàn bộ lịch sử để tiếp tục theo dõi và thu nợ).");

                if (!confirmed)
                    return;

                await _db.XoaKhachHangSafeAsync(customerId, xacNhanNgungHoatDong: true);
                StatusMessage = $"Đã chuyển khách hàng \"{tenKhachHang}\" sang trạng thái ngừng hoạt động.";
            }
            else if (kiemTra.CoDuLieuGiaoDich)
            {
                var confirmed = await ShowConfirmationAsync(
                    "Không thể xóa vĩnh viễn (Đã có giao dịch)",
                    $"Khách hàng \"{tenKhachHang}\" đã phát sinh {kiemTra.SoHoaDonHoacPhieuNhap} hóa đơn và {kiemTra.SoGiaoDichLienQuan} giao dịch liên quan.\n\n" +
                    "Để bảo toàn tính toàn vẹn của sổ sách kế toán và chứng từ lịch sử, hệ thống KHÔNG XÓA VĨNH VIỄN bản ghi này.\n\n" +
                    "Bạn có muốn chuyển khách hàng sang trạng thái \"NGỪNG HOẠT ĐỘNG\" không?\n" +
                    "(Khách hàng sẽ ẩn khỏi danh sách bán hàng nhưng vẫn xem được trong báo cáo và lịch sử cũ).");

                if (!confirmed)
                    return;

                await _db.XoaKhachHangSafeAsync(customerId, xacNhanNgungHoatDong: true);
                StatusMessage = $"Đã chuyển khách hàng \"{tenKhachHang}\" sang trạng thái ngừng hoạt động.";
            }
            else
            {
                var confirmed = await ShowConfirmationAsync(
                    "Xác nhận xóa vĩnh viễn khách hàng",
                    $"Khách hàng \"{tenKhachHang}\" chưa phát sinh bất kỳ giao dịch nào trong hệ thống.\n\n" +
                    "Bạn có chắc chắn muốn XÓA VĨNH VIỄN khách hàng này khỏi cơ sở dữ liệu không?\n" +
                    "(Thao tác này sẽ xóa hoàn toàn và không thể hoàn tác).");

                if (!confirmed)
                    return;

                var ketQua = await _db.XoaKhachHangSafeAsync(customerId, xacNhanNgungHoatDong: false);
                if (ketQua == KetQuaXoaDoiTac.DaXoaVinhVien)
                {
                    StatusMessage = $"Đã xóa vĩnh viễn khách hàng \"{tenKhachHang}\" khỏi hệ thống.";
                }
                else
                {
                    StatusMessage = $"Đã chuyển khách hàng \"{tenKhachHang}\" sang trạng thái ngừng hoạt động.";
                }
            }

            var suggestion = SaleCustomerSuggestions
                .FirstOrDefault(item => item.Id == customerId);
            if (suggestion is not null)
                SaleCustomerSuggestions.Remove(suggestion);

            if (SelectedSaleCustomer?.Id == customerId)
                ChonKhachLe();

            if (SelectedCustomerId == customerId)
                DongChiTietKhachHang();

            CustomerRows.Remove(row);

            OnPropertyChanged(nameof(HasCustomerRows));
            OnPropertyChanged(nameof(IsCustomerListEmpty));
            OnPropertyChanged(nameof(CustomerRangeText));
            OnPropertyChanged(nameof(CanCustomerTrangSau));

            if (CustomerRows.Count == 0 && CustomerPage > 1)
                CustomerPage--;

            await LoadCustomersAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = "Không thể xóa hoặc ngừng hoạt động khách hàng: " + ex.Message;
            await ShowMessageAsync("Lỗi", StatusMessage);
        }
    }

    /// <summary>
    /// ISSUE #95: Kích hoạt lại khách hàng đã bị ngừng hoạt động. Chỉ Admin mới được thực hiện.
    /// </summary>
    [RelayCommand]
    private async Task KichHoatLaiKhachHangAsync(KhachHangRowViewModel? row)
    {
        if (!Quyen.IsAdmin(Session.CurrentUser))
        {
            await ShowMessageAsync("Quyền truy cập", "Chỉ tài khoản Quản trị (Admin) mới có quyền kích hoạt lại khách hàng.");
            return;
        }

        if (row is null)
            return;

        var confirmed = await ShowConfirmationAsync(
            "Kích hoạt lại khách hàng",
            $"Bạn có muốn kích hoạt lại khách hàng \"{row.TenKhachHang}\" để tiếp tục hoạt động và giao dịch không?");

        if (!confirmed)
            return;

        try
        {
            await _db.KichHoatLaiKhachHangAsync(row.CustomerId);
            StatusMessage = $"Đã kích hoạt lại khách hàng \"{row.TenKhachHang}\".";
            await LoadCustomersAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = "Không thể kích hoạt lại khách hàng: " + ex.Message;
            await ShowMessageAsync("Lỗi", StatusMessage);
        }
    }

    private bool _isInitialized;

    // =========================================================
    // THÔNG TIN NGƯỜI DÙNG ĐANG ĐĂNG NHẬP
    // Lấy từ Session, không gắn cứng tài khoản nào trong giao diện.
    // =========================================================

    public string TenDangNhapHienThi =>
        string.IsNullOrWhiteSpace(Session.CurrentUser?.TenDangNhap)
            ? "Chưa đăng nhập"
            : Session.CurrentUser!.TenDangNhap;

    public string HoTenHienThi =>
        string.IsNullOrWhiteSpace(Session.CurrentUser?.HoTen)
            ? TenDangNhapHienThi
            : Session.CurrentUser!.HoTen;

    public string NgayBanHienTai => DateTime.Now.ToString("dd/MM/yyyy");
    public string GioBanHienTai => DateTime.Now.ToString("HH:mm");

    public string VaiTroHienThi =>
        string.IsNullOrWhiteSpace(Session.CurrentUser?.VaiTro)
            ? "Nhân viên"
            : Session.CurrentUser!.VaiTro;

    public string ChuiChuCaiHienThi
    {
        get
        {
            var name = Session.CurrentUser is null
                ? ""
                : (Session.CurrentUser.HoTen ?? "").Trim();

            if (string.IsNullOrEmpty(name))
            {
                name = Session.CurrentUser?.TenDangNhap?.Trim() ?? "";
            }

            if (string.IsNullOrEmpty(name))
                return "?";

            return name[..1].ToUpperInvariant();
        }
    }

    public string ChaoMungNguoiDung =>
        $"Chào mừng trở lại, {HoTenHienThi}";

    public bool DaDangNhap => Session.IsLoggedIn;

    // =========================================================
    // ĐĂNG XUẤT
    // =========================================================

    /// <summary>
    /// Kết thúc phiên hiện tại rồi mở lại cửa sổ đăng nhập.
    ///
    /// - Không đụng tới database nên tài khoản vẫn còn nguyên.
    /// - Xoá thông tin đăng nhập đã ghi nhớ để lần sau mở app
    ///   KHÔNG tự động đăng nhập lại (đúng như Chrome/Firefox).
    ///   Checkbox "Ghi nhớ đăng nhập" vẫn được giữ, chỉ mất credential.
    /// </summary>
    [RelayCommand]
    private async Task DangXuatAsync()
    {
        if (Session.IsLoggedIn &&
            OwnerWindow is not null)
        {
            var confirm = new ConfirmationWindow(
                "Đăng xuất",
                "Bạn có chắc chắn muốn đăng xuất?",
                "Đăng xuất",
                "Hủy");

            var confirmed = await confirm.ShowDialog<bool>(OwnerWindow);

            if (!confirmed)
                return;
        }

        var currentUser = Session.CurrentUser;
        if (currentUser is not null)
        {
            await _db.LogSubAccountActivityAsync(
                "Đăng xuất",
                "HE_THONG",
                currentUser.Id,
                currentUser.TenDangNhap,
                $"Tài khoản {currentUser.TenDangNhap} ({currentUser.HoTen}) đăng xuất khỏi hệ thống",
                actingUser: currentUser);
        }

        Session.Logout();

        new LoginCredentialStore().Clear();

        if (OwnerWindow is not null)
        {
            var loginWindow = new LoginWindow();

            loginWindow.Show();

            OwnerWindow.Close();
        }
    }

    public async Task InitializeAsync()
    {
        RaiseAllCanProperties();

        OnPropertyChanged(nameof(TenDangNhapHienThi));
        OnPropertyChanged(nameof(HoTenHienThi));
        OnPropertyChanged(nameof(VaiTroHienThi));
        OnPropertyChanged(nameof(ChuiChuCaiHienThi));
        OnPropertyChanged(nameof(ChaoMungNguoiDung));
        OnPropertyChanged(nameof(DaDangNhap));

        if (_isInitialized)
            return;

        _isInitialized = true;
        await LoadAsync();
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        StatusMessage = "Đang tải dữ liệu...";

        // Nạp dữ liệu màn hình đang chọn mặc định (Tổng quan hoặc màn hình theo phân quyền)
        var error = await LoadSafelyAsync(SelectedMenu, () => LoadSelectedSectionAsync(SelectedMenu));

        // Nạp trước danh mục sản phẩm nếu màn hình hiện tại chưa phải Hàng hóa
        if (SelectedMenu != "Hàng hóa")
        {
            _ = LoadSafelyAsync("sản phẩm", LoadProductsAsync);
        }

        _ = LoadSafelyAsync("đơn vị tính bán hàng", () => EnsureSaleDonViTinhOptionsAsync());

        StatusMessage = error is null
            ? "Sẵn sàng"
            : $"Đã mở {SelectedMenu}. Lỗi: {error}";
    }

    private static async Task<string?> LoadSafelyAsync(
        string dataName,
        Func<Task> load)
    {
        try
        {
            await load();
            return null;
        }
        catch (Exception ex)
        {
            return dataName + ": " + ex.Message;
        }
    }
    private async Task LoadSelectedSectionAsync(string menu)
    {
        if (!CoQuyenTruyCapMenu(menu))
            return;

        try
        {
            switch (menu)
            {
                case "Tổng quan":
                    await LoadOverviewAsync();
                    _overviewLoaded = true;
                    break;

                case "Khách hàng":
                    await LoadCustomersAsync();
                    _customersLoaded = true;
                    break;

                case "Hóa đơn":
                    // Mỗi lần vào Hóa đơn đều đọc lại database
                    await LoadInvoicesAsync();
                    _invoicesLoaded = true;
                    break;

                case "Nhà cung cấp":
                    await LoadSuppliersAsync();
                    break;

                case "Phiếu nhập hàng":
                    // Chỉ tải lần đầu khi vào màn hoặc khi vừa có phiếu nhập mới,
                    // các lần sau giữ nguyên trang/bộ lọc đang xem.
                    if (!_baoCaoPhieuNhapLoaded)
                    {
                        _baoCaoPhieuNhapLoaded = true;
                        await LoadBaoCaoPhieuNhapAsync();
                    }
                    break;

                case "Nhập hàng":
                    // Mở màn hình Lập phiếu nhập hàng và giữ nguyên dữ liệu phiếu nháp
                    // đang thao tác (chỉ khởi tạo phiếu mới khi chưa có phiếu đang soạn).
                    await MoPhieuNhapHangAsync();
                    break;

                case "Sổ quỹ":
                    await TaiSoQuyBoLocOptionsAsync();
                    await TaiLaiSoQuyAsync();
                    break;

                case "Thông tin tiệm":
                    // Luôn đọc lại database mỗi lần mở màn để thấy đúng thông
                    // tin đã lưu, kể cả khi vừa sửa xong ở phiên trước.
                    await ThongTinTiem.TaiLaiCommand.ExecuteAsync(null);
                    break;

                case "Báo cáo":
                    // Báo cáo chưa chọn mục nào (hoặc mục đang chọn đã bị ẩn do thiếu
                    // quyền) thì mở mặc định báo cáo đầu tiên mà người dùng được xem.
                    if (string.IsNullOrEmpty(SelectedReportKey)
                        || BaoCaoMenuItems.All(i => !i.IsVisible || i.Key != SelectedReportKey))
                    {
                        SelectedReportKey = BaoCaoMenuItems.FirstOrDefault(i => i.IsVisible)?.Key ?? "";
                    }

                    // Báo cáo bán hàng cũng chỉ tải lần đầu; các lần sau giữ nguyên
                    // khoảng thời gian người dùng đang xem.
                    if (SelectedReportKey == "ban-hang" && !_baoCaoBanHangLoaded)
                    {
                        _baoCaoBanHangLoaded = true;
                        await BaoCaoBanHang.TaiLaiAsync();
                    }

                    // Báo cáo hàng hóa cũng chỉ tải lần đầu; các lần sau giữ nguyên
                    // bộ lọc người dùng đang xem.
                    if (SelectedReportKey == "hang-hoa" && !_baoCaoHangHoaLoaded)
                    {
                        _baoCaoHangHoaLoaded = true;
                        await BaoCaoHangHoa.TaiLaiAsync();
                    }

                    // Báo cáo khách hàng cũng chỉ tải lần đầu; các lần sau giữ
                    // nguyên bộ lọc người dùng đang xem.
                    if (SelectedReportKey == "khach-hang" && !_baoCaoKhachHangLoaded)
                    {
                        _baoCaoKhachHangLoaded = true;
                        await BaoCaoKhachHang.TaiLaiAsync();
                    }

                    // Báo cáo nhà cung cấp cũng chỉ tải lần đầu; các lần sau giữ
                    // nguyên bộ lọc người dùng đang xem.
                    if (SelectedReportKey == "nha-cung-cap" && !_baoCaoNhaCungCapLoaded)
                    {
                        _baoCaoNhaCungCapLoaded = true;
                        await BaoCaoNhaCungCap.TaiLaiAsync();
                    }

                    break;
            }

            StatusMessage = $"Đã tải {menu.ToLowerInvariant()}";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Không thể tải {menu}: {ex.Message}";
        }
    }
    private async Task LoadProductsAsync()
    {
        // Dùng chung version guard với tìm kiếm: nếu người dùng gõ từ khóa ngay
        // lúc vừa vào màn hình thì kết quả tải đầu tiên bị bỏ, không ghi đè
        // danh sách đang lọc theo từ khóa.
        var version = ++_productLoadVersion;

        var (products, tongSoKhop) = await _db.GetSanPhamPagedAsync(
            EffectiveProductSearchKeyword,
            1,
            DatabaseService.SoDongSanPhamToiDa);

        if (version != _productLoadVersion)
            return;

        SanPhams.Clear();
        foreach (var item in products)
        {
            if (!string.IsNullOrWhiteSpace(item.HinhAnh) && File.Exists(item.HinhAnh))
                item.HinhAnhBitmap = new Bitmap(item.HinhAnh);

            SanPhams.Add(item);
        }

        ProductTotalCount = tongSoKhop;

        OnPropertyChanged(nameof(IsSanPhamListEmpty));
    }

    private async Task LoadOverviewAsync()
    {
        // Dashboard tự tải số liệu của nó (COUNT/SUM/GROUP BY ở tầng SQL).
        // Các danh sách dùng chung với các tab khác không còn cần nạp ở đây
        // vì màn Tổng quan không hiển thị chúng nữa.
        await Dashboard.TaiDuLieuAsync();
    }

    /// <summary>
    /// Làm mới số liệu Tổng quan sau khi ghi xong một nghiệp vụ (bán hàng, nhập
    /// hàng, ghi sổ quỹ). Chỉ nạp lại khi màn đang mở để không tốn truy vấn
    /// nền, nhưng dữ liệu vẫn luôn sẵn sàng khi người dùng quay lại màn này.
    /// </summary>
    public async Task LamMoiTongQuanNeuDangMoAsync()
    {
        if (IsTongQuanSelected)
            await Dashboard.TaiDuLieuAsync();
    }

    /// <summary>
    /// Tải trang khách hàng hiện tại.
    /// Chỉ đọc đúng dữ liệu của trang đang xem (LIMIT/OFFSET) nên không bị nghẽn
    /// khi database có hàng nghìn khách hàng.
    /// </summary>
    private async Task LoadCustomersAsync()
    {
        // Chờ lần tải đang chạy xong để không bỏ sót từ khóa tìm kiếm mới nhất
        if (_customerLoadTask is { IsCompleted: false })
        {
            try
            {
                await _customerLoadTask;
            }
            catch
            {
                // Lỗi của lần tải trước đã được báo trong hàm bên trong
            }
        }

        _customerLoadTask = LoadCustomersCoreAsync();

        await _customerLoadTask;
    }

    private async Task LoadCustomersCoreAsync()
    {
        IsLoadingCustomers = true;

        // Version guard: bỏ qua kết quả của lần tải cũ nếu người dùng đã tìm/chuyển trang mới
        var version = ++_customerLoadVersion;

        try
        {
            var page = CustomerPage;

            if (!_customerNhomOptionsLoaded)
            {
                await LoadCustomerNhomOptionsAsync();
                _customerNhomOptionsLoaded = true;

                if (version != _customerLoadVersion)
                    return;
            }

            var trangThaiKhachHang = CustomerTrangThaiFilter switch
            {
                TrangThaiNgungHoatDong => 0,
                TrangThaiTatCaFilter => -1,
                _ => 1
            };

            var (items, tongSoBanGhi) = await _db.GetKhachHangPagedAsync(
                EffectiveCustomerSearchKeyword,
                page,
                CustomerPageSize,
                false,
                SelectedCustomerNhom?.Id ?? 0,
                CustomerCongNoFilter,
                trangThaiKhachHang);

            if (version != _customerLoadVersion)
                return;

            var totalPages = CustomerPageSize <= 0
                ? 0
                : (int)Math.Ceiling(tongSoBanGhi / (double)CustomerPageSize);

            // Trang vượt quá số trang thực tế (ví dụ sau khi tìm kiếm) -> quay về trang cuối
            if (items.Count == 0 && totalPages > 0 && page > totalPages)
            {
                CustomerPage = totalPages;

                await LoadCustomersCoreAsync();

                return;
            }

            // Danh sách được dựng lại từ đầu nên đóng vùng chi tiết cũ,
            // tránh trạng thái "đang mở" trỏ vào dòng không còn tồn tại.
            if (SelectedCustomer is not null)
                DongChiTietKhachHang();

            CustomerRows.Clear();

            foreach (var item in items)
            {
                var row = new KhachHangRowViewModel(item, this);

                row.PropertyChanged += OnCustomerRowPropertyChanged;

                CustomerRows.Add(row);
            }

            // Sang trang mới thì bỏ các tick cũ để không chọn nhầm sang khách hàng khác.
            IsAllCustomerRowsSelected = false;
            CapNhatTrangThaiChonCustomer();

            CustomerTotalCount = tongSoBanGhi;

            var thongKeTask = _db.GetThongKeDanhSachKhachHangAsync();

            var thongKe = await thongKeTask;

            CustomerAllCount = thongKe.TongSoKhachHang;
            CustomerNewCount = thongKe.SoKhachMoi;
            CustomerTotalDebt = thongKe.TongNoHienTai;
            CustomerTotalSales = thongKe.TongBan;

            OnPropertyChanged(nameof(CustomerTotalDebtText));
            OnPropertyChanged(nameof(CustomerTotalSalesText));
            OnPropertyChanged(nameof(HasCustomerRows));
            OnPropertyChanged(nameof(IsCustomerListEmpty));
            OnPropertyChanged(nameof(CustomerRangeText));
            OnPropertyChanged(nameof(CanCustomerTrangTruoc));
            OnPropertyChanged(nameof(CanCustomerTrangSau));

            _customersLoaded = true;

            StatusMessage = CustomerRows.Count == 0
                ? (string.IsNullOrWhiteSpace(EffectiveCustomerSearchKeyword)
                    ? "Chưa có khách hàng nào trong hệ thống"
                    : "Không tìm thấy khách hàng phù hợp")
                : $"{CustomerRangeText} - trang {CustomerPage}/{Math.Max(1, totalPages)}";
        }
        catch (Exception ex)
        {
            if (version == _customerLoadVersion)
                StatusMessage = "Không thể tải danh sách khách hàng: " + ex.Message;
        }
        finally
        {
            if (version == _customerLoadVersion)
                IsLoadingCustomers = false;
        }
    }

    /// <summary>
    /// Khi người dùng tick một dòng thì checkbox "chọn tất cả" và số khách hàng
    /// đang chọn phải cập nhật theo.
    /// </summary>
    private void OnCustomerRowPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(KhachHangRowViewModel.IsSelected))
            return;

        if (_dangApDungChonTatCa)
            return;

        var chonTatCa = CustomerRows.Count > 0
                        && CustomerRows.All(row => row.IsSelected);

        if (chonTatCa != IsAllCustomerRowsSelected)
            IsAllCustomerRowsSelected = chonTatCa;

        CapNhatTrangThaiChonCustomer();
    }

    private async Task LoadInvoicesAsync()
    {
        await SearchInvoicesAsync(giuTrang: true);
    }

    private async Task LoadSuppliersAsync()
        => await LoadSupplierPageAsync();

    /// <summary>
    /// Tìm kiếm hàng hóa theo từ khóa (nút "Tìm kiếm").
    /// Ô tìm kiếm đã tự tìm realtime nên lệnh này chỉ phục vụ khi cần tìm lại ngay.
    /// </summary>
    [RelayCommand]
    private async Task SearchProductsAsync(string? searchText)
    {
        if (searchText is not null)
            ProductSearch = searchText;

        // Gán SearchText ở trên đã lên lịch một lần tìm kiếm tự động,
        // huỷ đi ở đây để không chạy truy vấn hai lần.
        HuyDongTimKiemSanPham();

        await RefreshProductsAsync();
    }

    /// <summary>
    /// Tìm kiếm realtime: chờ người dùng ngừng gõ 300ms mới gọi database,
    /// tránh mỗi ký tự lại chạy một câu truy vấn làm giao diện bị giật.
    /// </summary>
    public void TimKiemSanPhamTuDong()
    {
        var cts = ThayTheVaHuyCts(ref _productSearchCts);
        _ = TimKiemSanPhamSauDebounceAsync(cts);
    }

    private async Task TimKiemSanPhamSauDebounceAsync(CancellationTokenSource cts)
    {
        var token = cts.Token;
        try
        {
            await Task.Delay(300, token);

            if (token.IsCancellationRequested)
                return;

            await RefreshProductsAsync();
        }
        catch (OperationCanceledException)
        {
            // Người dùng gõ tiếp: huỷ lần tìm kiếm trước, không cần báo lỗi.
        }
        finally
        {
            ThuHoiVaDisposeCts(ref _productSearchCts, cts);
        }
    }

    private void HuyDongTimKiemSanPham()
    {
        HuyTruongCts(ref _productSearchCts);
    }
    // 1. Khai báo các thuộc tính
    [ObservableProperty]
    private long? _selectedNhomId;

    [ObservableProperty]
    private IReadOnlyList<ProductOption>? _nhomSanPhamOptions;

    [ObservableProperty]
    private ProductOption? _selectedNhomSanPham;

    partial void OnSelectedNhomSanPhamChanged(ProductOption? value)
    {
        // Mỗi khi người dùng chọn một mục trong ComboBox, tự động gọi hàm làm mới danh sách
        _ = RefreshProductsAsync();
        if (!string.IsNullOrWhiteSpace(EffectiveSaleSearchKeyword))
        {
            _ = TimKiemHoaBanNgayAsync(EffectiveSaleSearchKeyword);
        }
    }

    [ObservableProperty]
    private string _currentSortOption = "Tên sản phẩm";

    // 2. Hàm Load nhóm (dùng uint cho Id để khớp với ProductOption của bạn)
    [RelayCommand]
    private async Task LoadNhomSanPhamAsync()
    {
        try
        {
            var list = await _db.GetNhomSanPhamAsync();

            // Vì Id là uint nên dùng 0 hoặc các giá trị dương an toàn
            var fullList = new List<ProductOption>
            {
                new ProductOption { Id = 0, Name = "Tất cả sản phẩm" },
                new ProductOption { Id = 999999, Name = "-- Chưa phân nhóm --" }
            };

            if (list != null)
            {
                fullList.AddRange(list);
            }

            NhomSanPhamOptions = fullList;

            // Dùng tên thuộc tính viết hoa (SelectedNhomSanPham) thay vì _selectedNhomSanPham
            SelectedNhomSanPham = fullList.FirstOrDefault();
        }
        catch (Exception ex)
        {
            StatusMessage = "Không thể tải danh sách nhóm sản phẩm: " + ex.Message;
        }
    }

    [RelayCommand]
    private async Task ThemNhomHangNhanhAsync()
    {
        if (OwnerWindow is null)
            return;

        if (!await KiemTraQuyenAsync(PermissionKeys.ProductsCreate, "Bạn không có quyền thêm nhóm hàng."))
            return;

        try
        {
            var tenNhom = await QuickOptionEditorWindow.ShowAsync(
                OwnerWindow,
                "Thêm nhóm hàng mới",
                "Tên nhóm hàng *",
                "Ví dụ: Hoa cúc, Hoa hồng, Phụ kiện...");

            if (string.IsNullOrWhiteSpace(tenNhom))
                return;

            var newOption = await _db.ThemNhomSanPhamAsync(tenNhom);
            await LoadNhomSanPhamAsync();

            SelectedNhomSanPham = NhomSanPhamOptions?.FirstOrDefault(x => x.Id == newOption.Id);

            await NotificationWindow.ShowSuccessAsync(
                $"Đã thêm nhóm hàng \"{newOption.Name}\" thành công.",
                owner: OwnerWindow);
        }
        catch (Exception ex)
        {
            StatusMessage = "Không thể thêm nhóm hàng: " + ex.Message;
            await NotificationWindow.ShowErrorAsync(
                "Không thể thêm nhóm hàng: " + ex.Message,
                owner: OwnerWindow);
        }
    }

    // 3. Lệnh Lọc theo nhóm
    [RelayCommand]
    private async Task LocTheoNhomAsync(ProductOption? nhom)
    {
        SelectedNhomSanPham = nhom;
        SelectedNhomId = nhom?.Id;

        await RefreshProductsAsync();

        StatusMessage = nhom == null || nhom.Id == 0
            ? $"Hiển thị tất cả {SanPhams.Count} sản phẩm"
            : $"Lọc theo nhóm '{nhom.Name}': {SanPhams.Count} sản phẩm";
    }

    // 4. Sắp xếp đa tiêu chuẩn
    [RelayCommand]
    private void SapXepTheoTieuChi(string criteria)
    {
        CurrentSortOption = criteria;
        List<SanPham> sorted = criteria switch
        {
            "Mã hàng" => SanPhams.OrderBy(p => p.MaSanPham).ToList(),
            "Giá tăng dần" => SanPhams.OrderBy(p => p.GiaBan).ToList(),
            "Giá giảm dần" => SanPhams.OrderByDescending(p => p.GiaBan).ToList(),
            _ => SanPhams.OrderBy(p => p.TenSanPham).ToList(),
        };

        SanPhams.Clear();
        foreach (var product in sorted)
        {
            SanPhams.Add(product);
        }

        StatusMessage = $"Đã sắp xếp theo: {criteria}";
    }


    [RelayCommand]
    private async Task LocSanPhamAsync(string? filter)
    {
        ProductFilter = filter ?? "";
        await RefreshProductsAsync();
        StatusMessage = string.IsNullOrWhiteSpace(ProductFilter)
            ? $"Hiển thị {SanPhams.Count} sản phẩm"
            : $"Lọc được {SanPhams.Count} sản phẩm";
    }

    [RelayCommand]
    private void SapXepSanPham()
    {
        _sortByPrice = !_sortByPrice;
        var sorted = _sortByPrice
            ? SanPhams.OrderBy(product => product.GiaBan).ToList()
            : SanPhams.OrderBy(product => product.TenSanPham).ToList();

        SanPhams.Clear();
        foreach (var product in sorted)
            SanPhams.Add(product);

        StatusMessage = _sortByPrice ? "Đã sắp xếp theo giá tăng dần" : "Đã sắp xếp theo tên";
    }

    // =========================================================
    // HÀNG HÓA: CHỈNH GIÁ BÁN
    // =========================================================

    /// <summary>
    /// Người dùng hiện tại có quyền chỉnh giá bán không (dựa trên quyền chi tiết,
    /// không gắn cứng theo tên vai trò).
    /// </summary>
    public bool DuocSuaGiaBan => Quyen.HasPermission(Session.CurrentUser, PermissionKeys.ProductsUpdatePrice);

    /// <summary>
    /// Mở ô nhập giá ngay tại dòng sản phẩm (chỉnh nhanh).
    /// Chỉ một dòng được mở tại một thời điểm để không lẫn giá của sản phẩm khác.
    /// </summary>
    [RelayCommand(CanExecute = nameof(DuocSuaGiaBan))]
    private void BatDauChinhGiaBan(SanPham? product)
    {
        if (!DuocSuaGiaBan)
        {
            StatusMessage = "Bạn không có quyền chỉnh giá bán hàng hóa.";
            return;
        }

        if (product is null || product.Id == 0)
        {
            StatusMessage = "Sản phẩm này chưa có mã dữ liệu để chỉnh giá bán.";
            return;
        }

        // Đóng các dòng đang mở khác, tránh sửa nhầm sang sản phẩm khác
        foreach (var item in SanPhams)
        {
            if (!ReferenceEquals(item, product))
                item.DongGiaBanNhanh();
        }

        // Nạp đúng giá của sản phẩm đang chọn, bỏ dấu phân cách cho dễ gõ
        product.DangChinhGia = true;
        product.GiaBanDangNhap = MoneyInput.ToRawText(product.GiaBan);
        product.LoiGiaBanNhanh = null;
        product.DangLuGiaBan = false;
    }

    /// <summary>Nhấn ✓: validate, UPDATE đúng một dòng, rồi đóng ô nhập.</summary>
    [RelayCommand(CanExecute = nameof(DuocSuaGiaBan))]
    private async Task LuuGiaBanNhanhAsync(SanPham? product)
    {
        if (!await KiemTraQuyenAsync(PermissionKeys.ProductsUpdatePrice, "Bạn không có quyền cập nhật giá bán hàng hóa."))
        {
            return;
        }
        if (product is null)
            return;

        if (!DuocSuaGiaBan)
        {
            product.LoiGiaBanNhanh = "Bạn không có quyền chỉnh giá bán hàng hóa.";
            return;
        }

        var giaBan = product.GiaBanDangNhapValue;
        if (giaBan < 0 || giaBan > MoneyInput.GiaTienToiDa)
        {
            product.LoiGiaBanNhanh = "Giá bán không hợp lệ.";
            return;
        }

        if (giaBan == product.GiaBan)
        {
            product.DongGiaBanNhanh();
            StatusMessage = "Giá bán không thay đổi.";
            return;
        }

        product.DangLuGiaBan = true;
        product.LoiGiaBanNhanh = null;

        try
        {
            var updated =
                await _db.CapNhatGiaBanSanPhamAsync(product.Id, giaBan);

            // Sản phẩm đã bị người khác xóa: đóng ô nhập, bỏ dòng, tải lại danh sách
            if (!updated)
            {
                product.DongGiaBanNhanh();
                SanPhams.Remove(product);

                await RefreshProductsAsync();

                // Nói sau khi tải lại danh sách để không bị thông điệp
                // "đã tải N sản phẩm" của lần tải này ghi đè mất.
                StatusMessage = "Sản phẩm không còn tồn tại trong hệ thống.";
                return;
            }

            DongBoGiaBan(product.Id, giaBan, product);

            product.DongGiaBanNhanh();
            StatusMessage = "Cập nhật giá bán thành công";
        }
        catch (Exception ex)
        {
            SafeLog.WriteError("Cập nhật giá bán sản phẩm", ex);

            var message = SafeLog.Redact(ex.Message);

            product.LoiGiaBanNhanh = message;
            StatusMessage = "Không thể cập nhật giá bán: " + message;
        }
        finally
        {
            product.DangLuGiaBan = false;
        }
    }

    /// <summary>
    /// Nhấn ✕: đóng ô nhập và giữ nguyên giá cũ trong database
    /// (không gọi UPDATE, không đụng vào SanPham.GiaBan).
    /// </summary>
    [RelayCommand]
    private void HuyChinhGiaBan(SanPham? product)
    {
        if (product is null)
            return;

        product.DongGiaBanNhanh();

        StatusMessage = "Đã hủy chỉnh giá bán.";
    }

    /// <summary>
    /// Đồng bộ giá bán mới cho mọi bản sao của sản phẩm đang nạp trong bộ nhớ
    /// (danh sách hàng hóa, tìm kiếm bán hàng, giỏ hàng) để không màn hình nào
    /// còn giữ giá cũ. Chỉ cập nhật vài đối tượng, không SELECT lại toàn bảng.
    /// </summary>
    private void DongBoGiaBan(uint productId, decimal giaBan, SanPham? product = null)
        => CapNhatGiaBanTrongBoNho(productId, giaBan, product, SanPhams, ProductSearchResults, SaleCart, SaleCartTabs);

    internal static void CapNhatGiaBanTrongBoNho(
        uint productId,
        decimal giaBan,
        SanPham? product,
        IEnumerable<SanPham> sanPhams,
        IEnumerable<SanPham> ketQuaTimKiem,
        IEnumerable<SaleCartItem> gioHang,
        IEnumerable<SaleCartTab> cacTab)
    {
        if (product is not null && product.Id == productId)
            product.GiaBan = giaBan;

        foreach (var item in sanPhams)
        {
            if (item.Id == productId)
                item.GiaBan = giaBan;
        }

        foreach (var item in ketQuaTimKiem)
        {
            if (item.Id == productId)
                item.GiaBan = giaBan;
        }

        foreach (var item in gioHang)
        {
            if (item.SanPham.Id == productId)
            {
                item.SanPham.GiaBan = giaBan;
                if (item.DonGia <= 0m)
                    item.DonGia = giaBan;
                item.CapNhatThanhTien();
            }
        }

        foreach (var tab in cacTab)
        {
            foreach (var line in tab.State.Lines)
            {
                if (line.SanPhamId == productId)
                {
                    line.GiaBan = giaBan;
                    if (line.DonGia <= 0m)
                        line.DonGia = giaBan;
                }
            }
        }
    }

    /// <summary>
    /// Đồng bộ số lượng tồn kho mới cho mọi bản sao của sản phẩm đang nạp trong bộ nhớ
    /// (danh sách hàng hóa, tìm kiếm bán hàng, giỏ hàng hiện tại và tất cả các tab giỏ hàng)
    /// để không màn hình nào còn giữ số tồn cũ.
    /// </summary>
    private void DongBoTonKho(uint productId, decimal tonKho)
    {
        foreach (var item in SanPhams)
        {
            if (item.Id == productId)
            {
                item.TonKho = tonKho;
                item.TonKhoExcel = tonKho;
            }
        }

        foreach (var item in ProductSearchResults)
        {
            if (item.Id == productId)
            {
                item.TonKho = tonKho;
                item.TonKhoExcel = tonKho;
            }
        }

        foreach (var item in SaleCart)
        {
            if (item.SanPham.Id == productId)
            {
                item.SanPham.TonKho = tonKho;
                item.SanPham.TonKhoExcel = tonKho;
                item.CapNhatThanhTien();
            }
        }

        foreach (var tab in SaleCartTabs)
        {
            foreach (var line in tab.State.Lines)
            {
                if (line.SanPhamId == productId)
                {
                    line.TonKho = tonKho;
                }
            }
        }
    }



    [RelayCommand]
    private async Task XoaSanPhamAsync(SanPham? product)
    {
        if (!await KiemTraQuyenAsync(PermissionKeys.ProductsDelete, "Bạn không có quyền xóa hàng hóa."))
        {
            return;
        }
        if (product is null || product.Id == 0)
        {
            StatusMessage = "Sản phẩm này chưa có mã dữ liệu để xóa.";
            return;
        }

        try
        {
            var confirmed = await ShowConfirmationAsync(
                "Xóa sản phẩm",
                $"Bạn có chắc muốn xóa hàng hóa \"{product.TenSanPham}\" khỏi danh sách không?\n" +
                "Sản phẩm đã phát sinh giao dịch sẽ được ẩn đi để giữ nguyên lịch sử hóa đơn, phiếu nhập và báo cáo.");

            if (!confirmed)
                return;

            var ketQua = await _db.XoaSanPhamAsync(product.Id);

            SanPhams.Remove(product);
            if (ProductTotalCount > 0)
                ProductTotalCount--;
            OnPropertyChanged(nameof(IsSanPhamListEmpty));

            StatusMessage = ketQua == KetQuaXoaSanPham.DaXoa
                ? $"Đã xóa hàng hóa {product.MaSanPham}"
                : $"Đã ẩn hàng hóa {product.MaSanPham} khỏi danh sách (đã phát sinh giao dịch)";
        }
        catch (Exception ex)
        {
            SafeLog.WriteError("Xóa sản phẩm", ex);
            StatusMessage = "Không thể xóa sản phẩm: " + SafeLog.Redact(ex.Message);
        }
    }

    [RelayCommand]
    private async Task SuaSanPhamAsync(SanPham? product)
    {
        // Mở trang chi tiết chỉ cần quyền "xem chi tiết hàng hóa" (hanghoa.xem_chi_tiet).
        // Quyền "sửa hàng hóa" (hanghoa.sua) chỉ dùng để cho phép lưu thay đổi.
        var coQuyenSua = CoQuyen(PermissionKeys.ProductsEdit);
        var coQuyenXem = CoQuyen(PermissionKeys.ProductsDetail);

        if (!coQuyenSua && !coQuyenXem)
        {
            await KiemTraQuyenAsync(PermissionKeys.ProductsDetail, "Bạn không có quyền xem chi tiết hàng hóa.");
            return;
        }

        if (product is null)
        {
            StatusMessage = "Vui lòng chọn sản phẩm.";
            return;
        }

        if (product.Id == 0)
        {
            StatusMessage = "Sản phẩm này chưa có mã dữ liệu để xem.";
            return;
        }

        var (groups, units) = await LoadProductOptionsAsync();

        // Không có quyền sửa thì mở ở chế độ chỉ xem. Ô giá bán / giá vốn / tồn kho
        // mở theo đúng quyền chi tiết tương ứng (sua_gia_ban / sua_gia_von / dieu_chinh_ton_kho).
        var editor = new ProductEditorWindow(
            product,
            groups,
            units,
            duocSuaGiaBan: DuocSuaGiaBan,
            duocSuaGiaVon: CoQuyen(PermissionKeys.ProductsUpdateCost),
            duocDieuChinhTonKho: CoQuyen(PermissionKeys.ProductsAdjustStock),
            cheDoXem: !coQuyenSua);

        var saved = OwnerWindow is not null && await editor.ShowDialog<bool>(OwnerWindow);

        // Hủy hoặc chỉ xem thì không gọi UPDATE: dữ liệu cũ giữ nguyên trong database
        if (!saved || !coQuyenSua)
            return;

        try
        {
            await _db.CapNhatSanPhamAsync(product);

            // Đồng bộ giá bán mới sang bán hàng / tìm kiếm / giỏ hàng
            DongBoGiaBan(product.Id, product.GiaBan, product);

            product.DongGiaBanNhanh();

            // Chỉ cập nhật đúng dòng vừa sửa (kèm tên ĐVT / nhóm hàng lấy qua
            // JOIN) thay vì nạp lại cả danh sách: giữ nguyên vị trí cuộn và lựa
            // chọn nên bảng hàng hóa không bị "nhảy" làm người dùng nhầm lẫn.
            var index = SanPhams.IndexOf(product);
            var refreshed = await _db.GetSanPhamByIdAsync(product.Id);

            if (index >= 0)
            {
                if (refreshed is null)
                {
                    // Không còn đọc được sản phẩm (bị xóa ở nơi khác) mới nạp lại cả danh sách.
                    await RefreshProductsAsync();
                }
                else
                {
                    if (!string.IsNullOrWhiteSpace(refreshed.HinhAnh) && File.Exists(refreshed.HinhAnh))
                        refreshed.HinhAnhBitmap = new Bitmap(refreshed.HinhAnh);

                    SanPhams[index] = refreshed;
                    OnPropertyChanged(nameof(IsSanPhamListEmpty));
                }
            }

            var maHienThi = refreshed?.MaSanPham ?? product.MaSanPham;

            StatusMessage = $"Đã cập nhật hàng hóa {maHienThi}";

            _ = LoadNhomSanPhamAsync();

            await NotificationWindow.ShowSuccessAsync(
                $"Đã cập nhật hàng hóa {maHienThi}.",
                owner: OwnerWindow);
        }
        catch (Exception ex)
        {
            SafeLog.WriteError("Cập nhật sản phẩm", ex);
            StatusMessage = "Không thể cập nhật sản phẩm: " + SafeLog.Redact(ex.Message);
        }
    }

    [RelayCommand]
    private async Task CapNhatHinhAnhAsync(SanPham? product)
    {
        if (!await KiemTraQuyenAsync(PermissionKeys.ProductsEdit, "Bạn không có quyền cập nhật hàng hóa."))
        {
            return;
        }
        if (product is null || product.Id == 0 || OwnerWindow is null)
        {
            StatusMessage = "Không thể mở chọn ảnh cho sản phẩm này.";
            return;
        }

        var files = await OwnerWindow.StorageProvider.OpenFilePickerAsync(
            new FilePickerOpenOptions
            {
                Title = "Chọn ảnh sản phẩm",
                AllowMultiple = false,
                FileTypeFilter =
                [
                    new FilePickerFileType("Ảnh")
                    {
                        Patterns = ["*.jpg", "*.jpeg", "*.png", "*.webp", "*.bmp"]
                    }
                ]
            });

        var file = files.FirstOrDefault();
        if (file is null)
            return;

        var imagePath = file.Path.LocalPath;

        try
        {
            await _db.CapNhatHinhAnhSanPhamAsync(product.Id, imagePath);
            product.HinhAnh = imagePath;
            product.HinhAnhBitmap = new Bitmap(imagePath);
            StatusMessage = $"Đã cập nhật ảnh cho {product.MaSanPham}";
        }
        catch (Exception ex)
        {
            StatusMessage = "Không thể cập nhật ảnh: " + ex.Message;
        }
    }

    [RelayCommand]
    private async Task ThemSanPhamAsync()
    {
        if (!await KiemTraQuyenAsync(PermissionKeys.ProductsCreate, "Bạn không có quyền thêm hàng hóa."))
        {
            return;
        }
        if (OwnerWindow is null)
            return;

        var (groups, units) = await LoadProductOptionsAsync();
        var editor = new ProductEditorWindow(null, groups, units);
        if (!await editor.ShowDialog<bool>(OwnerWindow))
            return;

        try
        {
            editor.Product.Id = await _db.ThemSanPhamAsync(editor.Product);
            var refreshed = await _db.GetSanPhamByIdAsync(editor.Product.Id);
            SanPhams.Add(refreshed ?? editor.Product);
            ProductTotalCount = SanPhams.Count;
            OnPropertyChanged(nameof(IsSanPhamListEmpty));
            StatusMessage = $"Đã thêm sản phẩm {editor.Product.MaSanPham}";
            _ = LoadNhomSanPhamAsync();

            await NotificationWindow.ShowSuccessAsync(
                $"Đã thêm hàng hóa {editor.Product.MaSanPham}.",
                owner: OwnerWindow);
        }
        catch (Exception ex)
        {
            StatusMessage = "Không thể thêm sản phẩm: " + ex.Message;
        }
    }
    [RelayCommand]
    private async Task ThemSanPhamTuFileAsync()
    {
        if (!await KiemTraQuyenAsync(PermissionKeys.ProductsImport, "Bạn không có quyền import hàng hóa."))
        {
            return;
        }
        if (OwnerWindow is null)
            return;

        var files = await OwnerWindow.StorageProvider.OpenFilePickerAsync(
            new FilePickerOpenOptions
            {
                Title = "Chọn file danh sách hàng hóa",
                AllowMultiple = false,
                FileTypeFilter =
                [
                    new FilePickerFileType("Excel / CSV")
                    {
                        Patterns = ["*.xlsx", "*.xls", "*.csv"]
                    }
                ]
            });

        var file = files.FirstOrDefault();

        if (file is null)
        {
            StatusMessage = "Bạn chưa chọn file để nhập hàng loạt.";
            return;
        }

        KetQuaImportSanPham? ketQua = null;

        try
        {
            IsImporting = true;
            ImportStatus = $"Đang đọc dữ liệu từ file \"{file.Name}\"...";
            StatusMessage = ImportStatus;

            await Task.Delay(100);

            // 1. ĐỌC FILE — đọc hết mọi dòng, không giới hạn 20/30/50/100 dòng.
            // Dòng đọc lỗi không bị loại âm thầm mà được giữ lại để báo trong kết quả.
            var productsFromFile = _db.ParseProductsFromFile(file.Path.LocalPath, out var loiDocFile);
            var tongSoDongTrongFile = productsFromFile.Count + loiDocFile.Count;

            if (productsFromFile.Count == 0)
            {
                IsImporting = false;

                // Vẫn phải báo cáo nếu mọi dòng đều lỗi, không phải chỉ nói "không có dữ liệu".
                var ketQuaLoi = new KetQuaImportSanPham
                {
                    TenFile = file.Name,
                    TongSoDongExcel = tongSoDongTrongFile,
                    SoLoi = loiDocFile.Count
                };

                ketQuaLoi.LoiDong.AddRange(loiDocFile);

                if (OwnerWindow is not null && loiDocFile.Count > 0)
                    await KetQuaImportWindow.ShowAsync(OwnerWindow, ketQuaLoi);
                else
                    await ShowConfirmationAsync(
                        "File không có dữ liệu",
                        $"File \"{file.Name}\" không có sản phẩm hợp lệ nào để nhập.",
                        "Đã hiểu",
                        "Đóng");

                return;
            }

            ImportStatus = $"Đã đọc {tongSoDongTrongFile:N0} dòng"
                + (loiDocFile.Count > 0 ? $", trong đó {loiDocFile.Count:N0} dòng lỗi" : "")
                + ". Đang kiểm tra trùng...";
            StatusMessage = ImportStatus;

            await Task.Delay(100);

            // 2. PHÁT HIỆN TRÙNG — khóa chính là MÃ HÀNG, kiểm tra thêm MÃ VẠCH.
            var sanPhamTrung = await _db.TimSanPhamTrungAsync(productsFromFile);

            var quyetDinh = await HoiQuyetDinhSanPhamTrungAsync(
                productsFromFile,
                sanPhamTrung);

            if (quyetDinh == XuLySanPhamTrung.Huy)
            {
                IsImporting = false;
                StatusMessage = "Đã hủy nhập file. Không có dữ liệu nào được thay đổi.";
                return;
            }

            // 3. LẬP DANH SÁCH THAO TÁC cho từng dòng
            var danhSachHang = new List<HangNhapSanPham>(productsFromFile.Count);
            var thongTinTrung = TaoDanhSachHangNhap(
                productsFromFile,
                sanPhamTrung,
                quyetDinh,
                danhSachHang);

            var soGhi = danhSachHang.Count(h => h.hanDong is HanDong.ThemMoi or HanDong.ThayThe);

            if (soGhi == 0)
            {
                IsImporting = false;

                var soGiu = danhSachHang.Count(h => h.hanDong == HanDong.GiuCu);
                StatusMessage =
                    $"Đã giữ nguyên {soGiu:N0} sản phẩm trùng, không ghi thêm dữ liệu nào.";

                // Vẫn phải báo các dòng lỗi khi đọc file, nếu không người dùng
                // không biết vì sao tổng số dòng không khớp với số sản phẩm nhập.
                var ketQuaGiu = new KetQuaImportSanPham
                {
                    TenFile = file.Name,
                    TongSoDongExcel = tongSoDongTrongFile,
                    SoGiuCu = soGiu,
                    SoLoi = loiDocFile.Count
                };

                ketQuaGiu.LoiDong.AddRange(loiDocFile);

                if (OwnerWindow is not null && loiDocFile.Count > 0)
                    await KetQuaImportWindow.ShowAsync(OwnerWindow, ketQuaGiu);

                return;
            }

            // 4. GHI XUỐNG DATABASE trong một transaction
            ImportStatus = $"Đang nhập {soGhi:N0} sản phẩm vào database...";
            StatusMessage = ImportStatus;

            await Task.Delay(100);

            ketQua = await _db.ImportSanPhamAsync(
                            file.Name,
                            danhSachHang,
                            tongSoDongTrongFile,
                            loiDocFile);

            // Số giữ cũ do người dùng quyết định, không phải do database ghi.
            ketQua.SoGiuCu = thongTinTrung.SoGiuCu;

            // 5. RELOAD LẠI TỪ DATABASE, không chỉ thêm vào collection tạm.
            ImportStatus = "Đang tải lại danh sách hàng hóa từ database...";
            StatusMessage = ImportStatus;

            await Task.Delay(100);

            await RefreshProductsAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = "Không thể nhập hàng loạt từ file: " + ex.Message;
        }
        finally
        {
            IsImporting = false;
        }

        // 6. BÁO CÁO KẾT QUẢ cho người dùng
        if (ketQua is not null && OwnerWindow is not null)
        {
            StatusMessage = ketQua.DaRollback
                ? "Nhập file thất bại, đã rollback toàn bộ."
                : $"Nhập xong: thêm mới {ketQua.SoThemMoi:N0}, "
                  + $"thay thế {ketQua.SoThayThe:N0}, giữ cũ {ketQua.SoGiuCu:N0}, "
                  + $"lỗi {ketQua.SoLoi:N0}.";

            await KetQuaImportWindow.ShowAsync(OwnerWindow, ketQua);
        }
    }

    /// <summary>
    /// Hỏi người dùng xử lý sản phẩm trùng: giữ cũ / thay thế / hủy.
    /// Trả về lựa chọn, hoặc null nếu không có gì trùng.
    /// </summary>
    private async Task<XuLySanPhamTrung?> HoiQuyetDinhSanPhamTrungAsync(
        IReadOnlyList<SanPham> productsFromFile,
        IReadOnlyList<SanPham> sanPhamDaCo)
    {
        if (OwnerWindow is null || sanPhamDaCo.Count == 0)
            return null;

        var danhSachTrung = TaoDanhSachSanPhamTrung(productsFromFile, sanPhamDaCo);

        if (danhSachTrung.Count == 0)
            return null;

        // Tắt loading để hộp thoại hiện được trên UI thread.
        IsImporting = false;
        await Task.Delay(50);

        return await SanPhamTrungWindow.ShowAsync(OwnerWindow, danhSachTrung);
    }

    /// <summary>
    /// Ghép từng sản phẩm trong file với bản ghi đang có trong database.
    /// Mã hàng là khóa chính; mã vạch chỉ dùng khi không trùng mã hàng.
    /// Cố tình không so tên hàng vì hai món khác tên dễ bị trùng tên.
    /// </summary>
    private static List<SanPhamTrung> TaoDanhSachSanPhamTrung(
        IReadOnlyList<SanPham> productsFromFile,
        IReadOnlyList<SanPham> sanPhamDaCo)
    {
        var theoMaSanPham = new Dictionary<string, SanPham>(StringComparer.OrdinalIgnoreCase);
        var theoMaVach = new Dictionary<string, SanPham>(StringComparer.OrdinalIgnoreCase);

        foreach (var sanPham in sanPhamDaCo)
        {
            var maSanPham = sanPham.MaSanPham?.Trim();

            if (!string.IsNullOrWhiteSpace(maSanPham) && !theoMaSanPham.ContainsKey(maSanPham))
                theoMaSanPham[maSanPham] = sanPham;

            var maVach = sanPham.MaVach?.Trim();

            if (!string.IsNullOrWhiteSpace(maVach) && !theoMaVach.ContainsKey(maVach))
                theoMaVach[maVach] = sanPham;
        }

        var result = new List<SanPhamTrung>();
        var daThem = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var product in productsFromFile)
        {
            var maSanPham = product.MaSanPham?.Trim();
            var maVach = product.MaVach?.Trim();

            SanPham? cu = null;
            var lyDo = string.Empty;

            if (!string.IsNullOrWhiteSpace(maSanPham)
                && theoMaSanPham.TryGetValue(maSanPham, out var theoMa))
            {
                cu = theoMa;
                lyDo = "Mã hàng";
            }
            else if (!string.IsNullOrWhiteSpace(maVach)
                     && theoMaVach.TryGetValue(maVach, out var theoVach))
            {
                cu = theoVach;
                lyDo = "Mã vạch";
            }

            if (cu is null)
                continue;

            // Sản phẩm trùng cả mã hàng lẫn mã vạch chỉ báo một lần.
            if (!daThem.Add(cu.Id.ToString()))
                continue;

            result.Add(new SanPhamTrung
            {
                SanPhamCu = cu,
                SanPhamMoi = product,
                SoDongExcel = product.SoDongExcel,
                LyDoTrung = lyDo
            });
        }

        return result;
    }

    /// <summary>
    /// Biến danh sách sản phẩm đọc từ file thành danh sách quyết định cho từng dòng:
    /// thêm mới / thay thế / giữ cũ.
    /// </summary>
    private static (int SoGiuCu, List<SanPhamTrung> DanhSachTrung) TaoDanhSachHangNhap(
        IReadOnlyList<SanPham> productsFromFile,
        IReadOnlyList<SanPham> sanPhamDaCo,
        XuLySanPhamTrung? quyetDinh,
        List<HangNhapSanPham> danhSachHang)
    {
        var theoMaSanPham = new Dictionary<string, SanPham>(StringComparer.OrdinalIgnoreCase);
        var theoMaVach = new Dictionary<string, SanPham>(StringComparer.OrdinalIgnoreCase);

        foreach (var sanPham in sanPhamDaCo)
        {
            var maSanPham = sanPham.MaSanPham?.Trim();

            if (!string.IsNullOrWhiteSpace(maSanPham) && !theoMaSanPham.ContainsKey(maSanPham))
                theoMaSanPham[maSanPham] = sanPham;

            var maVach = sanPham.MaVach?.Trim();

            if (!string.IsNullOrWhiteSpace(maVach) && !theoMaVach.ContainsKey(maVach))
                theoMaVach[maVach] = sanPham;
        }

        var thayThe = quyetDinh == XuLySanPhamTrung.ThayTheBangExcel;
        var danhSachTrung = new List<SanPhamTrung>();
        var soGiuCu = 0;

        foreach (var product in productsFromFile)
        {
            var maSanPham = product.MaSanPham?.Trim();
            var maVach = product.MaVach?.Trim();

            SanPham? cu = null;

            if (!string.IsNullOrWhiteSpace(maSanPham)
                && theoMaSanPham.TryGetValue(maSanPham, out var theoMa))
            {
                cu = theoMa;
            }
            else if (!string.IsNullOrWhiteSpace(maVach)
                     && theoMaVach.TryGetValue(maVach, out var theoVach))
            {
                cu = theoVach;
            }

            if (cu is null)
            {
                danhSachHang.Add(new HangNhapSanPham(product, product.SoDongExcel));
                continue;
            }

            if (thayThe)
            {
                danhSachHang.Add(new HangNhapSanPham(
                    product,
                    product.SoDongExcel,
                    cu.Id,
                    cu,
                    HanDong.ThayThe));
            }
            else
            {
                soGiuCu++;
                danhSachTrung.Add(new SanPhamTrung
                {
                    SanPhamCu = cu,
                    SanPhamMoi = product,
                    SoDongExcel = product.SoDongExcel,
                    LyDoTrung = string.Equals(cu.MaSanPham?.Trim(), maSanPham,
                        StringComparison.OrdinalIgnoreCase)
                        ? "Mã hàng"
                        : "Mã vạch"
                });

                // Giữ cũ: KHÔNG UPDATE, giữ nguyên toàn bộ dữ liệu database.
                danhSachHang.Add(new HangNhapSanPham(
                    product,
                    product.SoDongExcel,
                    cu.Id,
                    cu,
                    HanDong.GiuCu));
            }
        }

        return (soGiuCu, danhSachTrung);
    }
    /// <summary>
    /// Tải lại danh sách hàng hóa theo từ khóa đang gõ.
    /// Từ khóa được MySQL lọc trên TOÀN BỘ bảng san_pham rồi mới cắt bằng LIMIT,
    /// nên sản phẩm nằm ở trang khác / ngoài phần đang hiển thị vẫn tìm ra được.
    /// </summary>
    private async Task RefreshProductsAsync()
    {
        // Version guard: người dùng gõ tiếp trong lúc chờ database thì bỏ kết quả cũ,
        // tránh danh sách bị nhảy ngược về từ khóa cũ.
        var version = ++_productLoadVersion;

        try
        {
            var searchKeyword = EffectiveProductSearchKeyword;
            var (products, tongSoKhop) = await _db.GetSanPhamPagedAsync(
                searchKeyword,
                1,
                DatabaseService.SoDongSanPhamToiDa);

            if (version != _productLoadVersion)
                return;

            // --- BỔ SUNG LOGIC LỌC THEO NHÓM SẢN PHẨM ---
            if (SelectedNhomSanPham != null && SelectedNhomSanPham.Id > 0)
            {
                if (SelectedNhomSanPham.Id == 999999)
                {
                    // Lọc các sản phẩm chưa phân nhóm (Id nhóm bằng 0 hoặc null)
                    products = products.Where(p => p.NhomSanPhamId == null || p.NhomSanPhamId == 0).ToList();
                }
                else
                {
                    // Lọc theo nhóm cụ thể
                    products = products.Where(p => p.NhomSanPhamId == SelectedNhomSanPham.Id).ToList();
                }
            }
            // Nếu Id == 0 (Tất cả sản phẩm) thì bỏ qua, giữ nguyên danh sách.
            // -------------------------------------------

            if (!string.IsNullOrWhiteSpace(searchKeyword))
            {
                var kw = searchKeyword.Trim();
                products = products
                    .OrderBy(p => ProductSearchHelper.TinhDiemUuTien(kw, p.MaSanPham, p.MaVach, p.TenSanPham))
                    .ThenBy(p => p.TenSanPham)
                    .ToList();
            }
            if (!string.IsNullOrWhiteSpace(ProductFilter))
            {
                products = products
                    .Where(product => MatchesFilter(product, ProductFilter))
                    .ToList();
            }

            SanPhams.Clear();
            foreach (var product in products)
            {
                if (!string.IsNullOrWhiteSpace(product.HinhAnh) && File.Exists(product.HinhAnh))
                    product.HinhAnhBitmap = new Bitmap(product.HinhAnh);

                SanPhams.Add(product);
            }

            ProductTotalCount = products.Count; // Cập nhật lại số lượng theo kết quả thực tế sau khi lọc

            OnPropertyChanged(nameof(IsSanPhamListEmpty));

            var dangTimKiem = !string.IsNullOrWhiteSpace(searchKeyword);
            var tenNhomDangChon = SelectedNhomSanPham?.Id > 0 && SelectedNhomSanPham.Id != 999999 ? SelectedNhomSanPham.Name : null;

            StatusMessage = SanPhams.Count == 0
                ? SanPhamEmptyText
                : (dangTimKiem
                    ? $"Tìm thấy {SanPhams.Count:N0} sản phẩm theo \"{searchKeyword.Trim()}\""
                    : (tenNhomDangChon != null
                        ? $"Lọc theo nhóm \"{tenNhomDangChon}\": {SanPhams.Count:N0} sản phẩm"
                        : $"Đã tải {SanPhams.Count:N0} sản phẩm"));
        }
        catch (Exception ex)
        {
            if (version != _productLoadVersion)
                return;

            SanPhams.Clear();
            ProductTotalCount = 0;

            OnPropertyChanged(nameof(IsSanPhamListEmpty));

            SafeLog.WriteError("Tải danh sách hàng hóa", ex);

            StatusMessage =
                "Không thể tải danh sách hàng hóa: " + SafeLog.Redact(ex.Message);
        }
    }

    private static bool MatchesFilter(SanPham product, string filter)
    {
        var normalizedFilter = NormalizeText(filter);

        if (string.IsNullOrWhiteSpace(normalizedFilter))
            return true;

        var haystacks = new[]
        {
            product.LoaiHang,
            product.NhomHangBaCap,
            product.TenSanPham,
            product.NhomSanPham,
            product.DonViTinh
        };

        return haystacks
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Any(value => NormalizeText(value).Contains(normalizedFilter, StringComparison.OrdinalIgnoreCase));
    }

    private static string NormalizeText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        return value
            .Trim()
            .Replace("/", " ")
            .Replace("-", " ")
            .Replace("_", " ")
            .Replace("  ", " ");
    }
    private async Task ShowMessageAsync(string title, string message, Window? owner = null)
    {
        var targetOwner = owner ?? OwnerWindow;
        if (targetOwner is null)
            return;

        var isSuccess = title.Contains("thành công", StringComparison.OrdinalIgnoreCase)
                        || title.Contains("hoàn tất", StringComparison.OrdinalIgnoreCase);
        var isError = title.Contains("lỗi", StringComparison.OrdinalIgnoreCase)
                      || title.Contains("thất bại", StringComparison.OrdinalIgnoreCase)
                      || title.StartsWith("Không ", StringComparison.OrdinalIgnoreCase);

        var badgeBg = isSuccess ? "#DCFCE7" : (isError ? "#FEE2E2" : "#E6F4F1");
        var badgeFg = isSuccess ? "#15803D" : (isError ? "#DC2626" : "#087F6E");
        var badgeIcon = isSuccess ? "✓" : (isError ? "!" : "i");

        var dialog = new Window
        {
            Title = title,
            Width = 460,
            FontFamily = new Avalonia.Media.FontFamily("Inter, Segoe UI, Arial"),
            SizeToContent = Avalonia.Controls.SizeToContent.Height,
            MinHeight = 190,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = Avalonia.Media.Brushes.White
        };

        var iconBorder = new Border
        {
            Width = 34,
            Height = 34,
            CornerRadius = new Avalonia.CornerRadius(17),
            Background = Avalonia.Media.Brush.Parse(badgeBg),
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = badgeIcon,
                FontSize = 16,
                FontWeight = Avalonia.Media.FontWeight.Bold,
                Foreground = Avalonia.Media.Brush.Parse(badgeFg),
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
            }
        };

        var titleText = new TextBlock
        {
            Text = title,
            FontSize = 17,
            FontWeight = Avalonia.Media.FontWeight.Bold,
            Foreground = Avalonia.Media.Brush.Parse("#111827"),
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            TextWrapping = Avalonia.Media.TextWrapping.Wrap
        };

        var headerRow = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            Spacing = 10,
            Margin = new Avalonia.Thickness(0, 0, 0, 14)
        };
        headerRow.Children.Add(iconBorder);
        headerRow.Children.Add(titleText);

        var messageText = new TextBlock
        {
            Text = message,
            FontSize = 13.5,
            LineHeight = 22,
            Foreground = Avalonia.Media.Brush.Parse("#334155"),
            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
            TextAlignment = Avalonia.Media.TextAlignment.Left
        };

        var messageCard = new Border
        {
            Background = Avalonia.Media.Brush.Parse("#F8FAFC"),
            BorderBrush = Avalonia.Media.Brush.Parse("#E2E8F0"),
            BorderThickness = new Avalonia.Thickness(1),
            CornerRadius = new Avalonia.CornerRadius(10),
            Padding = new Avalonia.Thickness(14, 12),
            Child = messageText
        };

        var okButton = new Button
        {
            Content = "Đã hiểu",
            MinWidth = 112,
            Height = 36,
            CornerRadius = new Avalonia.CornerRadius(8),
            Background = Avalonia.Media.Brush.Parse("#087F6E"),
            Foreground = Avalonia.Media.Brushes.White,
            FontSize = 13.5,
            FontWeight = Avalonia.Media.FontWeight.SemiBold,
            Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
            HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Center,
            VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Center,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
            Margin = new Avalonia.Thickness(0, 16, 0, 0),
            Padding = new Avalonia.Thickness(18, 0)
        };

        var panel = new StackPanel
        {
            Spacing = 0,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
        };

        panel.Children.Add(headerRow);
        panel.Children.Add(messageCard);
        panel.Children.Add(okButton);

        var border = new Border
        {
            Background = Avalonia.Media.Brushes.White,
            Padding = new Avalonia.Thickness(22, 20),
            Child = panel
        };

        dialog.Content = border;

        okButton.Click += (_, _) => dialog.Close();
        dialog.KeyDown += (_, e) =>
        {
            if (e.Key is Avalonia.Input.Key.Enter or Avalonia.Input.Key.Escape)
            {
                dialog.Close();
                e.Handled = true;
            }
        };

        await dialog.ShowDialog(targetOwner);
    }
    private async Task<bool> ShowConfirmationAsync(string title, string message)
            => await ShowConfirmationAsync(title, message, "Xóa", "Hủy");

    private async Task<bool> ShowConfirmationAsync(string title, string message, string confirmButtonText, string cancelButtonText)
    {
        if (OwnerWindow is null)
            return false;

        var dialog = new ConfirmationWindow(title, message, confirmButtonText, cancelButtonText);
        return await dialog.ShowDialog<bool>(OwnerWindow);
    }

    /// <summary>
    /// View đăng ký để đưa con trỏ tới ô Giá nhập của dòng được chỉ định
    /// (khi nhấn nút › hoặc khi chọn Hủy, quay lại chỉnh sửa từ hộp thoại cảnh báo giá nhập = 0).
    /// </summary>
    public event Action<ChiTietPhieuNhapHang>? FocusGiaNhapRequested;

    /// <summary>
    /// Nút điều hướng "›" cạnh ô Số lượng: commit số lượng đang gõ và chuyển thẳng tới ô Giá nhập của cùng dòng.
    /// </summary>
    [RelayCommand]
    private void ChuyenDenGiaNhap(ChiTietPhieuNhapHang? item)
    {
        if (OwnerWindow is MainWindow mainWindow)
            mainWindow.CommitActiveSaleInputs();

        if (item is not null)
            FocusGiaNhapRequested?.Invoke(item);
    }

    /// <summary>
    /// Chỉ lấy các dòng THỰC CÓ trong phiếu (đã gắn sản phẩm, số lượng &gt; 0)
    /// và có giá nhập thực tế (decimal) bằng 0. Không lấy sản phẩm chưa thêm vào phiếu, không sửa giá.
    /// </summary>
    internal static IReadOnlyList<SanPhamChuaCoGia> LayDanhSachSanPhamChuaCoGia(
        IEnumerable<ChiTietPhieuNhapHang>? dongHopLe)
        => (dongHopLe ?? [])
            .Where(item => item.SanPham.Id != 0 && item.SoLuong > 0 && item.DonGiaNhap == 0m)
            .Select((item, index) => new SanPhamChuaCoGia
            {
                STT = index + 1,
                SanPhamId = item.SanPham.Id,
                TenSanPham = item.SanPham.TenSanPham ?? "",
                MaSanPham = item.SanPham.MaSanPham ?? "",
                DonViTinh = LayDonViTinhHienThi(item),
                SoLuong = item.SoLuong,
                GiaNhap = item.DonGiaNhap
            })
            .ToList();

    private static string LayDonViTinhHienThi(ChiTietPhieuNhapHang item)
    {
        if (!string.IsNullOrWhiteSpace(item.SelectedDonViTinh?.Name))
            return item.SelectedDonViTinh.Name;
        if (!string.IsNullOrWhiteSpace(item.DonViTinh))
            return item.DonViTinh;
        return item.SanPham.DonViTinh ?? "";
    }

    /// <summary>
    /// Trả về false nếu người dùng chọn hủy để quay lại chỉnh sửa giá; true nếu không có
    /// sản phẩm nào có giá bằng 0 hoặc người dùng chủ động chọn bỏ qua và tạo phiếu.
    /// </summary>
    private async Task<bool> XacNhanGiaNhapBangKhongAsync(IReadOnlyList<ChiTietPhieuNhapHang> dongHopLe)
    {
        var danhSach = LayDanhSachSanPhamChuaCoGia(dongHopLe);
        if (danhSach.Count == 0)
            return true;

        var cuaSo = OwnerWindow ?? ReportExportService.LayCuaSoChinh();
        if (cuaSo is null)
            return true;

        var boQua = await CanhBaoGiaNhapWindow.ShowAsync(cuaSo, danhSach);
        if (!boQua)
        {
            // Giữ nguyên phiếu, đưa con trỏ vào ô Giá nhập của sản phẩm đầu tiên có giá 0
            // và tự động bôi đen giá trị cũ để nhập ngay.
            var dongDauTien = dongHopLe.FirstOrDefault(item => item.SanPham.Id != 0 && item.SoLuong > 0 && item.DonGiaNhap == 0m);
            if (dongDauTien is not null)
                FocusGiaNhapRequested?.Invoke(dongDauTien);
        }

        return boQua;
    }

    /// <summary>
    /// Báo lỗi khi lưu phiếu nhập: hiện hộp thoại "Thất bại" kèm nguyên nhân và
    /// giữ nguyên toàn bộ form để người dùng sửa rồi bấm lại.
    /// </summary>
    private async Task BaoLoiLuuPhieuNhapAsync(string lyDo)
    {
        var noiDung = string.IsNullOrWhiteSpace(lyDo)
            ? "Lỗi không xác định. Vui lòng thử lại."
            : lyDo.Trim();

        StatusMessage = "❌ Thất bại – Không thể lưu phiếu nhập: " + noiDung;

        await ShowMessageAsync(
            "Thất bại – Không thể lưu phiếu nhập.",
            $"{noiDung}\n\nDữ liệu đang nhập vẫn được giữ nguyên, hãy sửa và bấm Hoàn thành lại.");
    }

    private async Task<(IReadOnlyList<ProductOption> Groups, IReadOnlyList<ProductOption> Units)> LoadProductOptionsAsync()
    {
        try
        {
            var groupsTask = _db.GetNhomSanPhamAsync();
            var unitsTask = _db.GetDonViTinhAsync();
            await Task.WhenAll(groupsTask, unitsTask);
            return (await groupsTask, await unitsTask);
        }
        catch (Exception ex)
        {
            StatusMessage = "Không thể tải nhóm hàng/đơn vị tính: " + ex.Message;
            return (Array.Empty<ProductOption>(), Array.Empty<ProductOption>());
        }
    }

    private static bool IsDuplicateProduct(SanPham product, IReadOnlyList<SanPham> existingProducts)
    {
        // Còn dùng cho luồng nhập KHÁCH HÀNG, giữ nguyên logic cũ ở đây.
        var trimmedMaSanPham = product.MaSanPham.Trim();
        var trimmedMaVach = product.MaVach?.Trim();
        var trimmedTenSanPham = product.TenSanPham.Trim();

        return existingProducts.Any(existing =>
            (!string.IsNullOrWhiteSpace(trimmedMaSanPham) &&
                existing.MaSanPham.Equals(trimmedMaSanPham, StringComparison.OrdinalIgnoreCase)) ||
            (!string.IsNullOrWhiteSpace(trimmedMaVach) &&
                !string.IsNullOrWhiteSpace(existing.MaVach) &&
                existing.MaVach.Equals(trimmedMaVach, StringComparison.OrdinalIgnoreCase)) ||
            (!string.IsNullOrWhiteSpace(trimmedTenSanPham) &&
                existing.TenSanPham.Equals(trimmedTenSanPham, StringComparison.OrdinalIgnoreCase)));
    }
    /// <summary>Khách hàng đang được highlight trong danh sách gợi ý (nếu có).</summary>
    public KhachHang? SaleCustomerHighlighted =>
        SaleCustomerSuggestionIndex >= 0 && SaleCustomerSuggestionIndex < SaleCustomerSuggestions.Count
            ? SaleCustomerSuggestions[SaleCustomerSuggestionIndex]
            : null;

    public bool HienThiGoiYKhachHangBan =>
        !_goiYKhachHangDong && SaleCustomerSuggestions.Count > 0;

    public bool HienThiKhongTimThayKhachHangBan =>
        !_goiYKhachHangDong
        && !IsDangTimKhachHangBan
        && SaleCustomerSuggestions.Count == 0
        && _saleCustomerKeywordHienTai.Length > 0;

    private void ThongBaoGoiYKhachHangThayDoi()
    {
        OnPropertyChanged(nameof(HienThiGoiYKhachHangBan));
        OnPropertyChanged(nameof(HienThiKhongTimThayKhachHangBan));
        OnPropertyChanged(nameof(SaleCustomerHighlighted));
    }

    private void XoaGoiYKhachHangBan()
    {
        SaleCustomerSuggestions.Clear();
        SaleCustomerSuggestionIndex = -1;
        ThongBaoGoiYKhachHangThayDoi();
    }

    /// <summary>Đóng gợi ý, hủy truy vấn đang chờ và xóa mọi trạng thái highlight cũ.</summary>
    private void DatLaiTrangThaiGoiYKhachHangBan()
    {
        _saleCustomerKeywordHienTai = string.Empty;
        _goiYKhachHangDong = true;
        HuyTruongCts(ref _saleCustomerSearchCts);
        Interlocked.Increment(ref _saleCustomerSearchSeq);
        IsDangTimKhachHangBan = false;
        XoaGoiYKhachHangBan();
    }

    /// <summary>
    /// Xử lý từng ký tự người dùng gõ vào ô khách hàng: cập nhật từ khóa, hủy tìm kiếm
    /// trước đó và lên lịch tìm kiếm sau một khoảng debounce ngắn.
    /// </summary>
    public void XuLyThayDoiTuKhoaKhachHangBan(string? text)
    {
        var keyword = (text ?? "").Trim();
        if (keyword.Equals("Khách lẻ", StringComparison.OrdinalIgnoreCase))
            keyword = string.Empty;

        // Sau khi chọn khách, binding ghi tên khách lại vào ô tìm kiếm -> TextChanged
        // sẽ kích hoạt lại. Đây chỉ là tiếng vang của lần chọn, không được tìm lại và làm
        // danh sách gợi ý mở ra trở lại (Issue #149).
        if (SelectedSaleCustomer is not null &&
            string.Equals(SelectedSaleCustomer.TenKhachHang, text ?? string.Empty, StringComparison.OrdinalIgnoreCase))
        {
            DatLaiTrangThaiGoiYKhachHangBan();
            return;
        }

        _saleCustomerKeywordHienTai = keyword;
        _goiYKhachHangDong = false;

        var cts = ThayTheVaHuyCts(ref _saleCustomerSearchCts);
        var seq = Interlocked.Increment(ref _saleCustomerSearchSeq);
        XoaGoiYKhachHangBan();

        if (SelectedSaleCustomer is not null &&
            !string.Equals(
                SelectedSaleCustomer.TenKhachHang,
                text ?? string.Empty,
                StringComparison.OrdinalIgnoreCase))
        {
            SelectedSaleCustomer = null;
        }

        if (keyword.Length == 0)
        {
            HuyTruongCts(ref _saleCustomerSearchCts);
            IsDangTimKhachHangBan = false;
            ThongBaoGoiYKhachHangThayDoi();
            return;
        }

        IsDangTimKhachHangBan = true;
        ThongBaoGoiYKhachHangThayDoi();
        _ = DebounceSaleCustomerSearchAsync(keyword, seq, cts);
    }

    private async Task DebounceSaleCustomerSearchAsync(
        string keyword,
        long seq,
        CancellationTokenSource cts)
    {
        try
        {
            await Task.Delay(180, cts.Token);

            if (cts.IsCancellationRequested || seq != _saleCustomerSearchSeq)
                return;

            await TimKhachHangBanAsync(keyword, seq);
        }
        catch (OperationCanceledException)
        {
            // Người dùng gõ tiếp / đóng gợi ý -> hủy lần tìm kiếm cũ.
        }
        finally
        {
            ThuHoiVaDisposeCts(ref _saleCustomerSearchCts, cts);
        }
    }

    /// <summary>Tìm ngay (không debounce) theo từ khóa hiện tại, dùng bởi lệnh và kiểm thử.</summary>
    [RelayCommand]
    public async Task SearchSaleCustomersAsync(string? search)
    {
        var cts = ThayTheVaHuyCts(ref _saleCustomerSearchCts);
        var seq = Interlocked.Increment(ref _saleCustomerSearchSeq);
        _saleCustomerKeywordHienTai = (search ?? "").Trim();
        _goiYKhachHangDong = false;

        try
        {
            await TimKhachHangBanAsync(search, seq);
        }
        finally
        {
            ThuHoiVaDisposeCts(ref _saleCustomerSearchCts, cts);
        }
    }

    private async Task TimKhachHangBanAsync(string? search, long seq)
    {
        var keyword = (search ?? "").Trim();
        try
        {
            if (keyword.Length == 0 ||
                keyword.Equals("Khách lẻ", StringComparison.OrdinalIgnoreCase) ||
                _goiYKhachHangDong ||
                seq != _saleCustomerSearchSeq)
            {
                if (seq == _saleCustomerSearchSeq)
                {
                    IsDangTimKhachHangBan = false;
                    ThongBaoGoiYKhachHangThayDoi();
                }
                return;
            }

            var customers = await _db.GetKhachHangAsync(keyword);

            // Truy vấn cũ trả về muộn không được ghi đè kết quả của từ khóa mới.
            if (seq != _saleCustomerSearchSeq || _goiYKhachHangDong)
                return;

            var ketQua = CustomerSearchHelper.LocVaSapXep(keyword, customers, 20);

            XoaGoiYKhachHangBan();
            foreach (var customer in ketQua)
                SaleCustomerSuggestions.Add(customer);

            // Mặc định highlight kết quả tốt nhất ngay khi có dữ liệu.
            if (SaleCustomerSuggestions.Count > 0)
                SaleCustomerSuggestionIndex = 0;
        }
        catch (Exception ex)
        {
            StatusMessage = "Không thể tìm khách hàng: " + ex.Message;
        }
        finally
        {
            if (seq == _saleCustomerSearchSeq)
            {
                IsDangTimKhachHangBan = false;
                ThongBaoGoiYKhachHangThayDoi();
            }
        }
    }

    public void DiChuyenChonKhachHangBan(int delta)
    {
        if (!HienThiGoiYKhachHangBan || SaleCustomerSuggestions.Count == 0)
            return;

        var current = SaleCustomerSuggestionIndex;
        if (current < 0)
            current = delta > 0 ? -1 : SaleCustomerSuggestions.Count;

        SaleCustomerSuggestionIndex = Math.Clamp(
            current + delta,
            0,
            SaleCustomerSuggestions.Count - 1);
    }

    public void DongGoiYKhachHangBan()
    {
        _goiYKhachHangDong = true;
        HuyTruongCts(ref _saleCustomerSearchCts);
        Interlocked.Increment(ref _saleCustomerSearchSeq);
        IsDangTimKhachHangBan = false;
        SaleCustomerSuggestionIndex = -1;
        ThongBaoGoiYKhachHangThayDoi();
    }

    public void MoLaiGoiYKhachHangBan()
    {
        _goiYKhachHangDong = false;
        if (SaleCustomerSuggestionIndex < 0 && SaleCustomerSuggestions.Count > 0)
            SaleCustomerSuggestionIndex = 0;
        ThongBaoGoiYKhachHangThayDoi();
    }

    /// <summary>
    /// Chọn khách hàng đang được highlight. Trả về false nếu danh sách đang đóng,
    /// rỗng hoặc index không hợp lệ để Enter không bao giờ chọn nhầm khách hàng.
    /// </summary>
    public bool ChonKhachHangBanDuocHighlight()
    {
        if (!HienThiGoiYKhachHangBan)
            return false;

        var khachHang = SaleCustomerHighlighted;
        if (khachHang is null || !ChonKhachHangBanCommand.CanExecute(khachHang))
            return false;

        ChonKhachHangBanCommand.Execute(khachHang);
        return true;
    }

    [RelayCommand]
    private async Task ThemNhaCungCapAsync()
    {
        if (!await KiemTraQuyenAsync(PermissionKeys.SuppliersCreate, "Bạn không có quyền thêm nhà cung cấp."))
        {
            return;
        }
        var supplier = await HienThiFormThemNhaCungCapAsync();

        if (supplier is null)
            return;

        StatusMessage =
            $"Đã thêm nhà cung cấp {supplier.TenNhaCungCap}";
    }

    /// <summary>
    /// Mở form thêm nhà cung cấp dùng chung cho cả module quản lý
    /// và màn lập phiếu nhập. Trả về nhà cung cấp vừa lưu, null nếu người dùng hủy.
    /// </summary>
    private async Task<NhaCungCap?> HienThiFormThemNhaCungCapAsync()
    {
        if (OwnerWindow is null)
            return null;

        // Tự phát sinh mã NCC từ database
        var generatedCode = await _db.TaoMaNhaCungCapMoiAsync();

        var newSupplier = new NhaCungCap
        {
            MaNhaCungCap = generatedCode,
            TenNhaCungCap = string.Empty,
            TrangThai = true
        };

        // Mở giao diện nhập thông tin nhà cung cấp
        var editor = new NhaCungCapEditorWindow(newSupplier);

        var saved = await editor.ShowDialog<bool>(OwnerWindow);

        if (!saved)
            return null;

        // Lưu database
        editor.Supplier.Id =
            await _db.ThemNhaCungCapAsync(editor.Supplier);

        // Danh sách đang phân trang theo database nên tải lại trang hiện tại
        // thay vì thêm thủ công một dòng có thể không thuộc trang đang xem.
        await LoadSupplierPageAsync();

        return editor.Supplier;
    }
    [RelayCommand]
    private async Task SuaNhaCungCapAsync(NhaCungCap? supplier)
    {
        if (!await KiemTraQuyenAsync(PermissionKeys.SuppliersEdit, "Bạn không có quyền sửa nhà cung cấp."))
        {
            return;
        }
        if (supplier is null || OwnerWindow is null)
            return;

        var editor = new NhaCungCapEditorWindow(supplier);
        var saved = await editor.ShowDialog<bool>(OwnerWindow);

        SelectedNhaCungCap = null;

        if (!saved)
            return;

        try
        {
            await _db.CapNhatNhaCungCapAsync(editor.Supplier);

            StatusMessage =
                $"Đã cập nhật nhà cung cấp {editor.Supplier.TenNhaCungCap}";

            // Thứ tự hiển thị có thể đổi theo tên nên tải lại đúng trang đang xem.
            await LoadSupplierPageAsync();
        }
        catch (Exception ex)
        {
            StatusMessage =
                "Không thể cập nhật nhà cung cấp: " + ex.Message;
        }
    }

    [RelayCommand]
    private async Task ThemNhaCungCapTuFileAsync()
    {
        if (!await KiemTraQuyenAsync(PermissionKeys.SuppliersImport, "Bạn không có quyền import nhà cung cấp."))
        {
            return;
        }
        if (OwnerWindow is null || IsImporting)
            return;

        var files = await OwnerWindow.StorageProvider.OpenFilePickerAsync(
            new FilePickerOpenOptions
            {
                Title = "Chọn file danh sách nhà cung cấp",
                AllowMultiple = false,
                FileTypeFilter =
                [
                    new FilePickerFileType("Excel / CSV")
                {
                    Patterns = ["*.xlsx", "*.xls", "*.csv"]
                }
                ]
            });

        var file = files.FirstOrDefault();

        if (file is null)
        {
            StatusMessage = "Bạn chưa chọn file nhà cung cấp.";
            return;
        }

        try
        {
            IsImporting = true;

            ImportStatus = $"Đang đọc file \"{file.Name}\"...";
            StatusMessage = ImportStatus;

            await Task.Yield();

            // Đọc file Excel/CSV
            var suppliersFromFile = await Task.Run(() =>
                _db.ParseNhaCungCapFromFile(file.Path.LocalPath));

            if (suppliersFromFile.Count == 0)
            {
                StatusMessage =
                    $"❌ File \"{file.Name}\" không có dữ liệu nhà cung cấp hợp lệ.";
                return;
            }

            ImportStatus =
                $"Đã đọc {suppliersFromFile.Count:N0} nhà cung cấp. Đang kiểm tra...";

            StatusMessage = ImportStatus;

            await Task.Yield();

            // Chỉ hỏi database về các mã có thật trong file, không tải toàn bộ NCC.
            var existingCodes = await _db.LayMaNhaCungCapDaTonTaiAsync(
                suppliersFromFile.Select(x => x.MaNhaCungCap));

            var duplicateCount = suppliersFromFile.Count(x =>
                !string.IsNullOrWhiteSpace(x.MaNhaCungCap) &&
                existingCodes.Contains(x.MaNhaCungCap.Trim()));

            if (duplicateCount > 0)
            {
                // Tắt loading trước khi hiện hộp thoại
                IsImporting = false;

                var shouldUpdate = await ShowConfirmationAsync(
                    "Nhà cung cấp bị trùng",
                    $"Phát hiện {duplicateCount:N0} nhà cung cấp trong file " +
                    $"đã tồn tại trong database.\n\n" +
                    "\"Cập nhật dữ liệu\" sẽ ghi đè thông tin (kèm số tiền đã mua, " +
                    "công nợ) theo đúng file. Ngược lại các mã bị trùng sẽ được bỏ qua " +
                    "và chỉ những nhà cung cấp mới được nhập.",
                    "Cập nhật dữ liệu",
                    "Bỏ qua nhà cung cấp trùng");

                IsImporting = true;

                if (shouldUpdate)
                {
                    ImportStatus = "Đang cập nhật dữ liệu nhà cung cấp bị trùng...";
                    StatusMessage = ImportStatus;

                    await Task.Yield();
                }
                else
                {
                    ImportStatus = "Đang loại bỏ dữ liệu nhà cung cấp bị trùng...";
                    StatusMessage = ImportStatus;

                    await Task.Yield();

                    suppliersFromFile = suppliersFromFile
                        .Where(x =>
                            string.IsNullOrWhiteSpace(x.MaNhaCungCap) ||
                            !existingCodes.Contains(x.MaNhaCungCap.Trim()))
                        .ToList();
                }
            }

            if (suppliersFromFile.Count == 0)
            {
                StatusMessage =
                    "❌ Tất cả nhà cung cấp trong file đều đã tồn tại.";
                return;
            }

            ImportStatus =
                $"Đang nhập {suppliersFromFile.Count:N0} nhà cung cấp vào database...";

            StatusMessage = ImportStatus;

            await Task.Yield();

            // Báo tiến độ theo số dòng đã xử lý để người dùng không tưởng ứng cứng.
            var progress = new Progress<int>(daXuLy =>
            {
                ImportStatus =
                    $"Đang nhập dòng {daXuLy:N0}/{suppliersFromFile.Count:N0}...";
            });

            var ketQua = await Task.Run(() =>
                _db.ImportNhaCungCapTuFileAsync(
                    file.Path.LocalPath,
                    suppliersFromFile,
                    progress,
                    capNhatNhaCungCapDaTonTai: true));

            ImportStatus = "Đang cập nhật danh sách nhà cung cấp...";
            StatusMessage = ImportStatus;

            await LoadSuppliersAsync();

            StatusMessage = (ketQua.SoThemMoi > 0 || ketQua.SoCapNhat > 0)
                ? $"✅ Đã nhập thành công {ketQua.SoThemMoi:N0}, cập nhật {ketQua.SoCapNhat:N0} nhà cung cấp từ file \"{file.Name}\". {ketQua.ThongBaoTatCa}"
                : $"⚠️ Không có nhà cung cấp mới nào được nhập. {ketQua.ThongBaoTatCa}";

            if (ketQua.SoTrungTenVaDienThoai > 0)
            {
                StatusMessage +=
                    $" Cảnh báo: {ketQua.SoTrungTenVaDienThoai:N0} nhà cung cấp " +
                    "trùng tên và số điện thoại với nhà cung cấp đã có.";
            }

            if (ketQua.DanhSachLoi.Count > 0)
            {
                StatusMessage += " " + string.Join(" | ", ketQua.DanhSachLoi.Take(3));
            }
        }
        catch (Exception ex)
        {
            StatusMessage =
                "❌ Không thể nhập nhà cung cấp từ file: " + ex.Message;
        }
        finally
        {
            IsImporting = false;
        }
    }

    /// <summary>
    /// ISSUE #95: Xóa hoặc chuyển nhà cung cấp sang ngừng hoạt động theo hướng an toàn dữ liệu.
    /// Chỉ tài khoản Admin mới có quyền thực hiện.
    /// </summary>
    [RelayCommand]
    private async Task XoaNhaCungCapAsync(NhaCungCap? supplier)
    {
        if (!Quyen.IsAdmin(Session.CurrentUser))
        {
            await ShowMessageAsync("Quyền truy cập", "Chỉ tài khoản Quản trị (Admin) mới có quyền thực hiện thao tác xóa hoặc ngừng hoạt động nhà cung cấp.");
            return;
        }

        if (supplier is null || supplier.Id == 0)
        {
            StatusMessage = "Nhà cung cấp không hợp lệ.";
            return;
        }

        var supplierId = supplier.Id;
        var tenNcc = supplier.TenNhaCungCap;

        try
        {
            var kiemTra = await _db.KiemTraXoaNhaCungCapAsync(supplierId);

            if (kiemTra.CongNoHienTai > 0 || kiemTra.SoDuTraTruoc > 0)
            {
                var thongBaoCongNo = kiemTra.CongNoHienTai > 0
                    ? $"hiện đang còn công nợ phải trả {kiemTra.CongNoHienTai:N0} đ"
                    : $"hiện đang còn số dư trả trước/tạm ứng {kiemTra.SoDuTraTruoc:N0} đ";

                var confirmed = await ShowConfirmationAsync(
                    "Không thể xóa vĩnh viễn (Còn công nợ)",
                    $"Nhà cung cấp \"{tenNcc}\" {thongBaoCongNo}.\n\n" +
                    "Hệ thống KHÔNG CHO PHÉP XÓA VĨNH VIỄN để bảo toàn dữ liệu công nợ và thanh toán.\n\n" +
                    "Bạn có muốn chuyển nhà cung cấp này sang trạng thái \"NGỪNG HOẠT ĐỘNG\" không?\n" +
                    "(Nhà cung cấp sẽ không hiển thị khi tạo phiếu nhập mới nhưng vẫn giữ nguyên toàn bộ lịch sử để tiếp tục theo dõi và thanh toán nợ).");

                if (!confirmed)
                    return;

                await _db.XoaNhaCungCapSafeAsync(supplierId, xacNhanNgungHoatDong: true);
                StatusMessage = $"Đã chuyển nhà cung cấp \"{tenNcc}\" sang trạng thái ngừng hoạt động.";
            }
            else if (kiemTra.CoDuLieuGiaoDich)
            {
                var confirmed = await ShowConfirmationAsync(
                    "Không thể xóa vĩnh viễn (Đã có giao dịch)",
                    $"Nhà cung cấp \"{tenNcc}\" đã phát sinh {kiemTra.SoHoaDonHoacPhieuNhap} phiếu nhập và {kiemTra.SoGiaoDichLienQuan} giao dịch liên quan.\n\n" +
                    "Để bảo toàn tính toàn vẹn của sổ sách và chứng từ lịch sử, hệ thống KHÔNG XÓA VĨNH VIỄN bản ghi này.\n\n" +
                    "Bạn có muốn chuyển nhà cung cấp sang trạng thái \"NGỪNG HOẠT ĐỘNG\" không?\n" +
                    "(Nhà cung cấp sẽ ẩn khỏi danh sách nhập hàng nhưng vẫn xem được trong báo cáo và lịch sử cũ).");

                if (!confirmed)
                    return;

                await _db.XoaNhaCungCapSafeAsync(supplierId, xacNhanNgungHoatDong: true);
                StatusMessage = $"Đã chuyển nhà cung cấp \"{tenNcc}\" sang trạng thái ngừng hoạt động.";
            }
            else
            {
                var confirmed = await ShowConfirmationAsync(
                    "Xác nhận xóa vĩnh viễn nhà cung cấp",
                    $"Nhà cung cấp \"{tenNcc}\" chưa phát sinh bất kỳ giao dịch nào trong hệ thống.\n\n" +
                    "Bạn có chắc chắn muốn XÓA VĨNH VIỄN nhà cung cấp này khỏi cơ sở dữ liệu không?\n" +
                    "(Thao tác này sẽ xóa hoàn toàn và không thể hoàn tác).");

                if (!confirmed)
                    return;

                var ketQua = await _db.XoaNhaCungCapSafeAsync(supplierId, xacNhanNgungHoatDong: false);
                if (ketQua == KetQuaXoaDoiTac.DaXoaVinhVien)
                {
                    StatusMessage = $"Đã xóa vĩnh viễn nhà cung cấp \"{tenNcc}\" khỏi hệ thống.";
                }
                else
                {
                    StatusMessage = $"Đã chuyển nhà cung cấp \"{tenNcc}\" sang trạng thái ngừng hoạt động.";
                }
            }

            SelectedNhaCungCap = null;
            await LoadSupplierPageAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = "Không thể xóa hoặc ngừng hoạt động nhà cung cấp: " + ex.Message;
            await ShowMessageAsync("Lỗi", StatusMessage);
        }
    }

    /// <summary>
    /// ISSUE #95: Kích hoạt lại nhà cung cấp đã bị ngừng hoạt động. Chỉ Admin mới được thực hiện.
    /// </summary>
    [RelayCommand]
    private async Task KichHoatLaiNhaCungCapAsync(NhaCungCap? supplier)
    {
        if (!Quyen.IsAdmin(Session.CurrentUser))
        {
            await ShowMessageAsync("Quyền truy cập", "Chỉ tài khoản Quản trị (Admin) mới có quyền kích hoạt lại nhà cung cấp.");
            return;
        }

        if (supplier is null || supplier.Id == 0)
            return;

        var confirmed = await ShowConfirmationAsync(
            "Kích hoạt lại nhà cung cấp",
            $"Bạn có muốn kích hoạt lại nhà cung cấp \"{supplier.TenNhaCungCap}\" để tiếp tục hoạt động và nhập hàng không?");

        if (!confirmed)
            return;

        try
        {
            await _db.KichHoatLaiNhaCungCapAsync(supplier.Id);
            StatusMessage = $"Đã kích hoạt lại nhà cung cấp \"{supplier.TenNhaCungCap}\".";
            await LoadSupplierPageAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = "Không thể kích hoạt lại nhà cung cấp: " + ex.Message;
            await ShowMessageAsync("Lỗi", StatusMessage);
        }
    }

    private long _saleSearchSeq;

    [RelayCommand]
    public async Task TimKiemHoaBanAsync(string? keyword = null)
    {
        await ThucHienTimKiemHoaBanAsync(keyword, debounceMs: 250);
    }

    /// <summary>Tìm ngay, bỏ qua debounce, dùng khi nhấn Enter hoặc bấm nút Tìm.</summary>
    public async Task TimKiemHoaBanNgayAsync(string? keyword = null)
    {
        await ThucHienTimKiemHoaBanAsync(keyword, debounceMs: 0);
    }

    [RelayCommand]
    private async Task MoLaiVaTimKiemHoaBanAsync(string? keyword = null)
    {
        MoLaiKetQuaTimKiemBanHang();
        var search = !string.IsNullOrWhiteSpace(keyword) ? keyword : EffectiveSaleSearchKeyword;
        await TimKiemHoaBanNgayAsync(search);
    }


    private void HuyTimKiemHoaBan() => HuyTruongCts(ref _saleSearchCts);

    private async Task ThucHienTimKiemHoaBanAsync(string? keyword, int debounceMs)
    {
        var seq = Interlocked.Increment(ref _saleSearchSeq);

        // Mọi từ khóa mới (kể cả xóa ô tìm kiếm) đều hủy lượt tìm trước đó.
        HuyTimKiemHoaBan();

        var search = (keyword ?? EffectiveSaleSearchKeyword ?? "").Trim();
        if (string.IsNullOrWhiteSpace(search))
        {
            IsSearchingSaleProducts = false;
            ProductSearchResults.Clear();
            _saleSearchKeywordDaTim = string.Empty;
            SaleSearchSelectedIndex = -1;
            OnPropertyChanged(nameof(IsSaleSearchEmpty));
            OnPropertyChanged(nameof(HienThiKetQuaTimKiemBanHang));
            OnPropertyChanged(nameof(HienThiThongBaoKhongTimThayBanHang));
            OnPropertyChanged(nameof(SaleSearchSelectedProduct));
            return;
        }

        var cts = ThayTheVaHuyCts(ref _saleSearchCts);
        var token = cts.Token;

        try
        {
            if (debounceMs > 0)
            {
                await Task.Delay(debounceMs, token);
                if (token.IsCancellationRequested || seq != Volatile.Read(ref _saleSearchSeq))
                    return;
            }

            IsSearchingSaleProducts = true;
            OnPropertyChanged(nameof(HienThiThongBaoKhongTimThayBanHang));

            var products = await LaySanPhamChoBanHangAsync(search, token);

            if (token.IsCancellationRequested || seq != Volatile.Read(ref _saleSearchSeq))
                return;

            ApDungKetQuaTimKiemBanHang(products, search);
        }
        catch (OperationCanceledException)
        {
            // Lượt tìm cũ bị hủy do người dùng gõ tiếp từ khóa mới.
        }
        catch (Exception ex)
        {
            if (seq == Volatile.Read(ref _saleSearchSeq))
                SafeLog.WriteError("Loi tim kiem san pham ban hang", ex);
        }
        finally
        {
            if (seq == Volatile.Read(ref _saleSearchSeq))
            {
                IsSearchingSaleProducts = false;
                OnPropertyChanged(nameof(HienThiThongBaoKhongTimThayBanHang));
            }

            ThuHoiVaDisposeCts(ref _saleSearchCts, cts);
        }
    }

    private async Task<IReadOnlyList<SanPham>> LaySanPhamChoBanHangAsync(string search, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(search))
            return [];

        uint? nhomId = SelectedNhomSanPham?.Id > 0 ? SelectedNhomSanPham.Id : null;

        var products = await _db.TimKiemSanPhamBanHangAsync(search, nhomId, limit: 50, cancellationToken: cancellationToken);

        // Lọc theo nhóm sản phẩm nếu có (hỗ trợ trường hợp Id đặc biệt hoặc fallback)
        if (nhomId.HasValue)
        {
            if (nhomId.Value == 999999)
            {
                products = products.Where(p => p.NhomSanPhamId == null || p.NhomSanPhamId == 0).ToList();
            }
            else
            {
                products = products.Where(p => p.NhomSanPhamId == nhomId.Value).ToList();
            }
        }

        // Đảm bảo chỉ trả về các sản phẩm thực sự khớp từ khóa và sắp xếp theo độ ưu tiên
        if (!string.IsNullOrWhiteSpace(search))
        {
            products = products
                .Where(p => ProductSearchHelper.KhopTimKiem(search, p.MaSanPham, p.MaVach, p.TenSanPham))
                .OrderBy(p => ProductSearchHelper.TinhDiemUuTien(search, p.MaSanPham, p.MaVach, p.TenSanPham))
                .ThenBy(p => p.TenSanPham)
                .ToList();
        }

        return products;
    }

    private void ApDungKetQuaTimKiemBanHang(IReadOnlyList<SanPham> products, string search)
    {
        ProductSearchResults.Clear();
        foreach (var product in products)
            ProductSearchResults.Add(product);

        _saleSearchKeywordDaTim = search;
        SaleSearchSelectedIndex = ProductSearchResults.Count > 0 ? 0 : -1;
        IsSaleSearchResultsClosed = false;
        OnPropertyChanged(nameof(IsSaleSearchEmpty));
        OnPropertyChanged(nameof(HienThiKetQuaTimKiemBanHang));
        OnPropertyChanged(nameof(HienThiThongBaoKhongTimThayBanHang));
    }

    public bool IsSaleSearchEmpty => ProductSearchResults.Count == 0 && !string.IsNullOrWhiteSpace(EffectiveSaleSearchKeyword);

    public SanPham? SaleSearchSelectedProduct =>
        SaleSearchSelectedIndex >= 0 && SaleSearchSelectedIndex < ProductSearchResults.Count
            ? ProductSearchResults[SaleSearchSelectedIndex]
            : null;

    public bool HienThiKetQuaTimKiemBanHang =>
        !IsSaleSearchResultsClosed
        && !string.IsNullOrWhiteSpace(EffectiveSaleSearchKeyword)
        && ProductSearchResults.Count > 0;

    public bool HienThiThongBaoKhongTimThayBanHang =>
        !IsSearchingSaleProducts
        && !IsSaleSearchResultsClosed
        && ProductSearchResults.Count == 0
        && !string.IsNullOrWhiteSpace(EffectiveSaleSearchKeyword);

    public bool KetQuaBanHangKhopTuKhoa(string? keyword) =>
        string.Equals(_saleSearchKeywordDaTim, (keyword ?? "").Trim(), StringComparison.OrdinalIgnoreCase);

    public void DiChuyenChonBanHang(int delta)
    {
        if (ProductSearchResults.Count == 0)
            return;

        var current = SaleSearchSelectedIndex;
        if (current < 0)
            current = delta > 0 ? -1 : ProductSearchResults.Count;

        SaleSearchSelectedIndex = Math.Clamp(current + delta, 0, ProductSearchResults.Count - 1);
        IsSaleSearchResultsClosed = false;
    }

    public void DongKetQuaTimKiemBanHang()
    {
        IsSaleSearchResultsClosed = true;
        SaleSearchSelectedIndex = -1;
    }

    public void MoLaiKetQuaTimKiemBanHang()
    {
        IsSaleSearchResultsClosed = false;
        if (SaleSearchSelectedIndex < 0 && ProductSearchResults.Count > 0)
            SaleSearchSelectedIndex = 0;
    }

    public void HuyTimKiemBanHang()
    {
        HuyTimKiemHoaBan();
    }


    /// <summary>
    /// Trả về sản phẩm khớp chính xác mã hàng hoặc mã vạch (duy nhất).
    /// Dùng cho máy quét barcode và cho Enter khi chưa kịp tải danh sách gợi ý.
    /// </summary>
    public async Task<SanPham?> TimSanPhamKhopChinhXacAsync(string? keyword)
    {
        var kw = (keyword ?? "").Trim();
        if (kw.Length == 0)
            return null;

        var products = await _db.GetSanPhamAsync(kw);
        var norm = ProductSearchHelper.ChuanHoa(kw);

        var khopMaHang = products
            .Where(p => ProductSearchHelper.ChuanHoa(p.MaSanPham) == norm)
            .ToList();

        if (khopMaHang.Count == 1)
            return khopMaHang[0];

        var khopMaVach = products
            .Where(p => ProductSearchHelper.ChuanHoa(p.MaVach) == norm)
            .ToList();

        return khopMaVach.Count == 1 ? khopMaVach[0] : null;
    }

    /// <summary>
    /// Đặt lại TOÀN BỘ trạng thái của đơn hàng đang bán.
    /// <para>
    /// Bản cũ chỉ xoá SaleCart và vài ô tổng tiền, giữ lại TienKhachDua,
    /// TienThoi, TienCongNo, TrangThaiThanhToan, SelectedSaleCustomer và
    /// SaleCustomerName — nên đơn thứ hai kế thừa tiền của đơn thứ nhất và
    /// khách hàng của đơn trước. Hàm này gom tất cả vào một chỗ để mọi đường
    /// vào (mở màn bán hàng, đóng màn, thanh toán xong, bấm "Đơn mới") đều
    /// xoá trạng thái cũ giống nhau.
    /// </para>
    /// </summary>
    private void ResetDonHangVeMacDinh()
    {
        foreach (var item in SaleCart)
            item.QuantityChanged -= RecalculateSaleTotal;

        SaleCart.Clear();
        XoaGoiYKhachHangBan();
        ProductSearchResults.Clear();

        HuyTimKiemBanHang();
        _saleSearchKeywordDaTim = string.Empty;
        _lastScheduledSaleSearchKeyword = string.Empty;
        SaleSearchSelectedIndex = -1;
        IsSaleSearchResultsClosed = false;

        SelectedSaleCustomer = null;
        SaleCustomerName = "Khách lẻ";
        SaleCustomerPhone = "";
        SaleCustomerAddress = "";
        SaleCanGiaoHang = false;
        SaleInKemSdtDiaChi = false;
        SaleSearchText = "";
        _saleSearchCompositionText = string.Empty;
        SaleGhiChu = "";

        SaleTotal = 0;
        SaleSubtotal = 0;
        SaleDiscountInput = 0;
        SaleDiscountAmount = 0;
        SaleDiscountMode = "Số tiền";

        _isUpdatingTienKhachDuaInternally = true;
        _isUserManualTienKhachDua = false;
        TienKhachDua = 0;
        TienThoi = 0;
        TienCongNo = 0;
        TrangThaiThanhToan = "";
        SelectedSalePaymentMethod = SalePaymentMethods[0];
        _isUpdatingTienKhachDuaInternally = false;

        SaleMaHoaDonHienThi = "";
        IsThanhToanDangXuLy = false;
        XoaLienKetHoaDonGocBiHuy();
    }

    private bool CoDuLieuDonBanHangDangSoan =>
        SaleCart.Count > 0
        || SelectedSaleCustomer is not null
        || !string.IsNullOrWhiteSpace(SaleCustomerPhone)
        || !string.IsNullOrWhiteSpace(SaleCustomerAddress)
        || !string.IsNullOrWhiteSpace(SaleGhiChu)
        || SaleDiscountInput > 0
        || TienKhachDua > 0
        || DangTaoLaiTuHoaDonDaHuy;

    /// <summary>
    /// Mở giao diện bán hàng: nạp phiên bán hàng (khôi phục các giỏ hàng nháp nếu có),
    /// giữ nguyên 100% dữ liệu giỏ hàng và các đơn đang thao tác khi chuyển qua lại giữa các màn hình.
    /// </summary>
    [RelayCommand]
    private async Task MoGiaoDienBanHangAsync()
    {
        // Nút "Bán hàng" hiển thị theo CanViewSales (SalesView || SalesPayment
        // || admin) nên handler phải đồng bộ: người chỉ có quyền thanh toán vẫn
        // mở được màn để làm thao tác thanh toán.
        if (!CanViewSales)
        {
            await ShowMessageAsync("Thông báo", "Bạn không có quyền mở màn hình bán hàng.");
            return;
        }

        await EnsureSaleCartSessionAsync();

        IsSalesPanelVisible = true;

        StatusMessage = ActiveSaleCartTab is not null
            ? $"Đang tiếp tục {ActiveSaleCartTab.TieuDe}."
            : "Sẵn sàng bán hàng.";

        // Không tự động tải danh sách sản phẩm khi mở bán hàng, để trống theo Issue #123
        try
        {
            if (!string.IsNullOrWhiteSpace(EffectiveSaleSearchKeyword))
            {
                await TimKiemHoaBanNgayAsync(EffectiveSaleSearchKeyword);
            }
            else
            {
                ProductSearchResults.Clear();
                SaleSearchSelectedIndex = -1;
                OnPropertyChanged(nameof(IsSaleSearchEmpty));
                OnPropertyChanged(nameof(HienThiKetQuaTimKiemBanHang));
                OnPropertyChanged(nameof(HienThiThongBaoKhongTimThayBanHang));
            }
        }
        catch (Exception ex)
        {
            StatusMessage = "Không thể tải danh sách sản phẩm: " + ex.Message;
        }

        RecalculateSaleTotal();
    }

    /// <summary>Nút "Đơn mới" trên màn bán hàng: tạo thêm giỏ hàng mới (hỗ trợ nhiều giỏ hàng).</summary>
    [RelayCommand]
    private async Task TaoDonMoiAsync()
    {
        await TaoDonBanMoiAsync();
    }

    [RelayCommand]
    private void DongGiaoDienBanHang()
    {
        _ = FlushSaleCartDraftAsync();
        IsSalesPanelVisible = false;
    }

    /// <summary>
    /// Mở hộp thoại chỉnh sửa nhanh số lượng tồn kho cho sản phẩm đã hết hàng trong màn hình bán hàng.
    /// Cho phép người dùng bổ sung số lượng tồn kho để bán ngay lập tức.
    /// </summary>
    [RelayCommand]
    private async Task ChinhSoLuongNhanhAsync(SanPham? product)
    {
        if (product is null)
            return;

        if (OwnerWindow is null)
        {
            StatusMessage = "Không xác định được cửa sổ bán hàng.";
            return;
        }

        try
        {
            var dialog = new ChinhSoLuongNhanhWindow(product);
            var result = await dialog.ShowDialog<KetQuaChinhSoLuong?>(OwnerWindow);

            if (result is null || result.SoLuongTonMoi <= 0)
            {
                StatusMessage = "Đã hủy chỉnh sửa số lượng.";
                return;
            }

            var updated = await _db.CapNhatTonKhoSanPhamAsync(product.Id, result.SoLuongTonMoi);

            if (!updated)
            {
                StatusMessage = "Không thể cập nhật số lượng tồn kho cho sản phẩm.";
                return;
            }

            // Đồng bộ số lượng tồn kho mới vào bộ nhớ
            DongBoTonKho(product.Id, result.SoLuongTonMoi);

            StatusMessage = $"Đã cập nhật tồn kho cho '{product.TenSanPham}': {result.SoLuongTonMoi:N0}.";

            // Nếu người dùng chọn thêm vào giỏ hàng ngay để bán
            if (result.ThemVaoGioHang)
            {
                await ThemVaoGioHangAsync(product);
            }
        }
        catch (Exception ex)
        {
            SafeLog.WriteError("Chỉnh sửa số lượng nhanh", ex);
            StatusMessage = "Lỗi khi cập nhật số lượng tồn kho: " + SafeLog.Redact(ex.Message);
        }
    }

    public event Action<SaleCartItem>? SaleCartItemAddedOrUpdated;

    [RelayCommand]
    private async Task ThemVaoGioHangAsync(SanPham? product)
    {
        await ThemSanPhamVaoGioHangVoiKetQuaAsync(product);
    }

    /// <summary>
    /// Thêm sản phẩm vào giỏ và cho biết có thực sự thêm thành công hay không.
    /// Dùng cho luồng Enter để chỉ xóa ô tìm kiếm khi hàng đã vào giỏ.
    /// </summary>
    public async Task<bool> ThemSanPhamVaoGioHangVoiKetQuaAsync(SanPham? product)
    {
        if (product is null)
            return false;

        (OwnerWindow as MainWindow)?.CommitActiveSaleInputs();

        StatusMessage = string.Empty;

        // 1. Hết hàng → không cho thêm
        if (product.HetHang || product.TonKho <= 0)
        {
            StatusMessage = $"⚠️ Sản phẩm '{product.TenSanPham}' đã hết hàng, không thể thêm vào giỏ.";
            return false;
        }

        // 2. Kiểm tra số lượng hiện có trong giỏ
        var existing = SaleCart.FirstOrDefault(item => item.SanPham.Id == product.Id);
        var donViTinhMacDinh = TimSaleDonViTinhOption(product);
        var currentQuantityInCart = existing?.SoLuongQuyDoi ?? 0m;
        var heSoThem = existing?.HeSoQuyDoi ?? TinhHeSoQuyDoi(product, donViTinhMacDinh);

        if (currentQuantityInCart + heSoThem > product.TonKho)
        {
            StatusMessage = $"⚠️ Sản phẩm '{product.TenSanPham}' chỉ còn tồn kho {product.TonKho:N0}!";
            return false;
        }

        // 3. Chưa có giá bán
        if (product.GiaBan <= 0)
        {
            if (OwnerWindow is null)
            {
                StatusMessage = "Không xác định được cửa sổ bán hàng.";
                return false;
            }

            try
            {
                var window = new NhapGiaBanWindow();
                var giaBan = await window.ShowDialog<decimal?>(OwnerWindow);

                if (!giaBan.HasValue || giaBan.Value <= 0)
                {
                    StatusMessage = "Chưa nhập giá bán. Sản phẩm chưa được thêm vào giỏ.";
                    return false;
                }

                var updated = await _db.CapNhatGiaBanSanPhamAsync(product.Id, giaBan.Value);
                if (!updated)
                {
                    StatusMessage = "Sản phẩm không còn tồn tại trong hệ thống.";
                    return false;
                }

                DongBoGiaBan(product.Id, giaBan.Value, product);
            }
            catch (Exception ex)
            {
                StatusMessage = "Không thể cập nhật giá bán: " + ex.Message;
                return false;
            }
        }

        SaleCartItem targetItem;

        // 4. Thêm vào giỏ
        if (existing is not null)
        {
            if (existing.SelectedDonViTinh is null && donViTinhMacDinh is not null)
                existing.SelectedDonViTinh = donViTinhMacDinh;

            existing.SoLuong += 1;   // setter đã tự clamp theo hệ số quy đổi
            targetItem = existing;
        }
        else
        {
            var item = new SaleCartItem
            {
                SanPham = product
            };

            if (donViTinhMacDinh is not null)
                item.SelectedDonViTinh = donViTinhMacDinh;

            item.SoLuong = 1;
            item.QuantityChanged += RecalculateSaleTotal;
            item.QuantityExceeded += OnQuantityExceeded;   // đăng ký sự kiện vượt tồn
            SaleCart.Add(item);
            targetItem = item;
        }

        RecalculateSaleTotal();
        StatusMessage = $"Đã thêm '{product.TenSanPham}' vào giỏ hàng.";
        SaleCartItemAddedOrUpdated?.Invoke(targetItem);
        return true;
    }

    [RelayCommand]
    private void CapNhatTongTienBanHang()
    {
        RecalculateSaleTotal();
    }

    private void OnQuantityExceeded(SaleCartItem item)
    {
        StatusMessage = $"⚠️ Sản phẩm '{item.SanPham.TenSanPham}' chỉ còn tồn kho {item.SanPham.TonKho:N0}. Đã điều chỉnh về mức tối đa.";
    }

    [RelayCommand]
    private void TangSoLuong(SaleCartItem? item)
    {
        if (item?.SanPham is null) return;

        (OwnerWindow as MainWindow)?.CommitActiveSaleInputs();

        if (item.SoLuongQuyDoi + item.HeSoQuyDoi > item.SanPham.TonKho)
        {
            StatusMessage = $"⚠️ Sản phẩm '{item.SanPham.TenSanPham}' chỉ còn tồn kho {item.SanPham.TonKho:N0}!";
            return;
        }

        StatusMessage = string.Empty;
        item.SoLuong += 1;          // setter tự clamp
        RecalculateSaleTotal();
    }

    [RelayCommand]
    private void GiamSoLuong(SaleCartItem? item)
    {
        if (item is null) return;

        (OwnerWindow as MainWindow)?.CommitActiveSaleInputs();

        item.SoLuong = Math.Max(1, item.SoLuong - 1);
        RecalculateSaleTotal();
    }

    [RelayCommand]
    private void XoaKhoiGioHang(SaleCartItem? item)
    {
        if (item is null) return;

        item.QuantityChanged -= RecalculateSaleTotal;
        item.QuantityExceeded -= OnQuantityExceeded;
        SaleCart.Remove(item);
        RecalculateSaleTotal();
    }

    private bool _saleDonViTinhOptionsLoaded;
    private readonly SemaphoreSlim _khoaSaleDonViTinhOptions = new(1, 1);

    private async Task EnsureSaleDonViTinhOptionsAsync(bool force = false)
    {
        if (_saleDonViTinhOptionsLoaded && !force)
            return;

        await _khoaSaleDonViTinhOptions.WaitAsync();
        try
        {
            if (_saleDonViTinhOptionsLoaded && !force)
                return;

            var options = await _db.GetDonViTinhAsync();
            SaleDonViTinhOptions.Clear();
            foreach (var option in options)
                SaleDonViTinhOptions.Add(option);

            _saleDonViTinhOptionsLoaded = true;
        }
        finally
        {
            _khoaSaleDonViTinhOptions.Release();
        }
    }

    private ProductOption? TimSaleDonViTinhOption(SanPham product, string? tenDonVi = null, uint? donViTinhId = null)
    {
        ProductOption? option = null;

        if (donViTinhId is > 0)
            option = SaleDonViTinhOptions.FirstOrDefault(x => x.Id == donViTinhId.Value);

        var ten = !string.IsNullOrWhiteSpace(tenDonVi)
            ? tenDonVi
            : !string.IsNullOrWhiteSpace(product.DonViTinh)
                ? product.DonViTinh
                : product.TenDonViTinh;

        if (option is null && !string.IsNullOrWhiteSpace(ten))
            option = SaleDonViTinhOptions.FirstOrDefault(x =>
                string.Equals(x.Name, ten, StringComparison.OrdinalIgnoreCase));

        if (option is null && !string.IsNullOrWhiteSpace(product.MaDvtCoBan))
            option = SaleDonViTinhOptions.FirstOrDefault(x =>
                string.Equals(x.Ma, product.MaDvtCoBan, StringComparison.OrdinalIgnoreCase)
                || string.Equals(x.Name, product.MaDvtCoBan, StringComparison.OrdinalIgnoreCase));

        if (option is null && !string.IsNullOrWhiteSpace(ten))
        {
            option = new ProductOption
            {
                Id = donViTinhId ?? product.DonViTinhId ?? 0,
                Ma = product.MaDvtCoBan ?? "",
                Name = ten.Trim()
            };
            SaleDonViTinhOptions.Add(option);
        }

        return option;
    }

    private static decimal TinhHeSoQuyDoi(SanPham product, ProductOption? option)
    {
        if (string.IsNullOrWhiteSpace(product.MaDvtCoBan) || product.QuyDoi <= 0)
            return 1m;

        var maDangChon = option?.Ma ?? option?.Name ?? product.DonViTinh ?? "";
        return string.Equals(maDangChon, product.MaDvtCoBan, StringComparison.OrdinalIgnoreCase)
            ? 1m
            : product.QuyDoi;
    }

    public async Task CapNhatDonViTinhBanHangAsync(SaleCartItem? item)
    {
        if (item is null || !SaleCart.Contains(item))
            return;

        var option = item.SelectedDonViTinh;
        if (option is null)
        {
            item.CapNhatThanhTien();
            RecalculateSaleTotal();
            return;
        }

        try
        {
            if (option.Id > 0 && item.SanPham.Id > 0)
            {
                var updated = await _db.CapNhatDonViTinhSanPhamAsync(item.SanPham.Id, option.Id);
                if (!updated)
                    StatusMessage = "Không lưu được đơn vị tính cho hàng hóa. Vui lòng thử lại.";
            }

            item.DatDonViTinh(option, item.SanPham.MaDvtCoBan, item.SanPham.QuyDoi);
            RecalculateSaleTotal();
        }
        catch (Exception ex)
        {
            SafeLog.WriteError("Cập nhật đơn vị tính trong giỏ hàng", ex);
            StatusMessage = "Không lưu được đơn vị tính cho hàng hóa: " + SafeLog.Redact(ex.Message);
        }
    }

    [RelayCommand]
    private async Task ThemDonViTinhBanAsync(SaleCartItem? item)
    {
        if (item is null || OwnerWindow is null)
            return;

        if (!CoQuyen(PermissionKeys.ProductsEdit))
        {
            StatusMessage = "Bạn không có quyền cập nhật đơn vị tính của hàng hóa.";
            return;
        }

        try
        {
            await EnsureSaleDonViTinhOptionsAsync();
            var (groups, _) = await LoadProductOptionsAsync();

            var editor = new ProductEditorWindow(
                item.SanPham,
                groups,
                SaleDonViTinhOptions.ToList(),
                duocSuaGiaBan: DuocSuaGiaBan,
                duocSuaGiaVon: CoQuyen(PermissionKeys.ProductsUpdateCost),
                duocDieuChinhTonKho: CoQuyen(PermissionKeys.ProductsAdjustStock),
                cheDoXem: false);

            var saved = await editor.ShowDialog<bool>(OwnerWindow);
            if (!saved)
                return;

            await _db.CapNhatSanPhamAsync(item.SanPham);
            await EnsureSaleDonViTinhOptionsAsync(force: true);

            var option = TimSaleDonViTinhOption(item.SanPham);
            item.DatDonViTinh(option, item.SanPham.MaDvtCoBan, item.SanPham.QuyDoi);
            RecalculateSaleTotal();

            StatusMessage = $"Đã cập nhật đơn vị tính cho '{item.SanPham.TenSanPham}'.";
        }
        catch (Exception ex)
        {
            SafeLog.WriteError("Thêm đơn vị tính từ bán hàng", ex);
            StatusMessage = "Không thể cập nhật đơn vị tính: " + SafeLog.Redact(ex.Message);
        }
    }

    private void RecalculateSaleTotal()
    {
        SaleSubtotal = SaleCart.Sum(item => item.ThanhTien);

        SaleDiscountAmount = SaleDiscountMode == "Phần trăm"
            ? SaleSubtotal * Math.Clamp(SaleDiscountInput, 0, 100) / 100
            : Math.Clamp(SaleDiscountInput, 0, SaleSubtotal);

        SaleTotal = Math.Max(
            0,
            SaleSubtotal - SaleDiscountAmount);

        if (!_isUserManualTienKhachDua)
        {
            // Khách lẻ giữ mặc định thanh toán đủ; khách hàng đã lưu mặc định 0 để
            // phần chưa trả được ghi nhận vào công nợ (Issue #102).
            _isUpdatingTienKhachDuaInternally = true;
            TienKhachDua = TienKhachDuaMacDinh();
            _isUpdatingTienKhachDuaInternally = false;
        }

        RecalculatePayment();
        ScheduleSaleCartAutoSave();
    }

    // ============================================================
    // BÁO CÁO
    // ============================================================

    /// <summary>
    /// Danh sách các báo cáo trong nhóm menu "Báo cáo".
    /// Muốn thêm báo cáo mới (bán hàng, tồn kho, doanh thu...) chỉ cần
    /// thêm một phần tử nữa vào đây, giao diện tự hiển thị theo.
    /// </summary>
    public ObservableCollection<BaoCaoMenuItem> BaoCaoMenuItems { get; } = new()
    {
        new BaoCaoMenuItem
        {
            Key = "cuoi-ngay",
            TieuDe = "Báo cáo cuối ngày",
            BieuTuong = "🗓",
            PermissionKey = PermissionKeys.ReportsEndOfDay
        },
        new BaoCaoMenuItem
        {
            Key = "ban-hang",
            TieuDe = "Báo cáo bán hàng",
            BieuTuong = "📊",
            PermissionKey = PermissionKeys.ReportsSales
        },
        new BaoCaoMenuItem
        {
            Key = "hang-hoa",
            TieuDe = "Báo cáo hàng hóa",
            BieuTuong = "📦",
            PermissionKey = PermissionKeys.ReportsProducts
        },
        new BaoCaoMenuItem
        {
            Key = "khach-hang",
            TieuDe = "Báo cáo khách hàng",
            BieuTuong = "👥",
            PermissionKey = PermissionKeys.ReportsSales
        },
        new BaoCaoMenuItem
        {
            Key = "nha-cung-cap",
            TieuDe = "Báo cáo nhà cung cấp",
            BieuTuong = "🏢",
            PermissionKey = PermissionKeys.ReportsPurchases
        }
    };

    /// <summary>
    /// Chỉ hiện những mục báo cáo mà người dùng có quyền xem.
    /// Gọi mỗi khi phiên đăng nhập thay đổi để menu không hiện mục thừa.
    /// </summary>
    public void CapNhatBaoCaoMenuVisibility()
    {
        foreach (var item in BaoCaoMenuItems)
        {
            item.IsVisible = string.IsNullOrWhiteSpace(item.PermissionKey)
                || CoQuyen(item.PermissionKey);
        }
    }

    public ObservableCollection<PhieuNhapHang> BaoCaoPhieuNhaps { get; } = new();

    [ObservableProperty] private string baoCaoPhieuNhapSearch = "";
    [ObservableProperty] private int baoCaoPhieuNhapPage = 1;
    [ObservableProperty] private int baoCaoPhieuNhapPageSize = 10;
    [ObservableProperty] private int baoCaoPhieuNhapTotalCount;
    [ObservableProperty] private bool isLoadingBaoCaoPhieuNhap;
    [ObservableProperty] private string baoCaoPhieuNhapLocThanhToan = "TAT_CA";
    [ObservableProperty] private string baoCaoPhieuNhapLocNcc = "TAT_CA";

    public IReadOnlyList<int> BaoCaoPhieuNhapPageSizeOptions { get; } = [10, 20, 50, 100];

    private DateTimeOffset? _baoCaoPhieuNhapTuNgay;
    private DateTimeOffset? _baoCaoPhieuNhapDenNgay;
    private string _baoCaoPhieuNhapKieuNgay = "ALL";

    public bool IsBaoCaoPhieuNhapLocTatCa => BaoCaoPhieuNhapLocThanhToan == "TAT_CA";
    public bool IsBaoCaoPhieuNhapLocDaThanhToan => BaoCaoPhieuNhapLocThanhToan == "DA_THANH_TOAN";
    public bool IsBaoCaoPhieuNhapLocChuaThanhToan => BaoCaoPhieuNhapLocThanhToan == "CHUA_THANH_TOAN";
    public bool IsBaoCaoPhieuNhapLocThanhToanMotPhan => BaoCaoPhieuNhapLocThanhToan == "MOT_PHAN";
    public bool IsBaoCaoPhieuNhapNccTatCa => BaoCaoPhieuNhapLocNcc == "TAT_CA";
    public bool IsBaoCaoPhieuNhapNccDaCo => BaoCaoPhieuNhapLocNcc == "DA_CO_NCC";
    public bool IsBaoCaoPhieuNhapNccChuaCo => BaoCaoPhieuNhapLocNcc == "CHUA_CO_NCC";
    public bool IsBaoCaoPhieuNhapDateToday => _baoCaoPhieuNhapKieuNgay == "TODAY";
    public bool IsBaoCaoPhieuNhapDateYesterday => _baoCaoPhieuNhapKieuNgay == "YESTERDAY";
    public bool IsBaoCaoPhieuNhapDateLast7Days => _baoCaoPhieuNhapKieuNgay == "LAST_7_DAYS";
    public bool IsBaoCaoPhieuNhapDateThisMonth => _baoCaoPhieuNhapKieuNgay == "THIS_MONTH";
    public bool IsBaoCaoPhieuNhapDateCustom => _baoCaoPhieuNhapKieuNgay == "CUSTOM";
    public bool IsBaoCaoPhieuNhapDateAll => _baoCaoPhieuNhapKieuNgay == "ALL";

    /// <summary>Chuỗi hiển thị ngày hoặc khoảng thời gian đang lọc.</summary>
    public string BaoCaoPhieuNhapDateDisplayText
    {
        get
        {
            if (_baoCaoPhieuNhapKieuNgay == "ALL" || (!BaoCaoPhieuNhapTuNgay.HasValue && !BaoCaoPhieuNhapDenNgay.HasValue))
                return "Mọi ngày";

            var tu = BaoCaoPhieuNhapTuNgay?.Date;
            var den = BaoCaoPhieuNhapDenNgay?.Date;

            if (tu.HasValue && den.HasValue)
            {
                if (tu.Value == den.Value)
                    return tu.Value.ToString("dd/MM/yyyy");

                return $"{tu.Value:dd/MM/yyyy} - {den.Value:dd/MM/yyyy}";
            }

            if (tu.HasValue)
                return $"Từ {tu.Value:dd/MM/yyyy}";

            return $"Đến {den!.Value:dd/MM/yyyy}";
        }
    }

    /// <summary>Tooltip giải thích cho nút lùi ngày/khoảng thời gian.</summary>
    public string BaoCaoPhieuNhapDatePrevTooltip
    {
        get
        {
            return _baoCaoPhieuNhapKieuNgay switch
            {
                "ALL" => "Không sử dụng điều hướng khi xem mọi ngày",
                "TODAY" or "YESTERDAY" => "Lùi về 1 ngày trước",
                "LAST_7_DAYS" => "Lùi về 7 ngày trước",
                "THIS_MONTH" => "Lùi về tháng trước",
                "CUSTOM" => "Lùi về khoảng thời gian trước",
                _ => "Lùi về ngày/khoảng trước"
            };
        }
    }

    /// <summary>Tooltip giải thích cho nút tiến ngày/khoảng thời gian.</summary>
    public string BaoCaoPhieuNhapDateNextTooltip
    {
        get
        {
            if (!CanBaoCaoPhieuNhapDateNext)
            {
                if (_baoCaoPhieuNhapKieuNgay == "ALL")
                    return "Không sử dụng điều hướng khi xem mọi ngày";
                return "Đã ở ngày hiện tại, không thể chuyển sang ngày tương lai";
            }

            return _baoCaoPhieuNhapKieuNgay switch
            {
                "TODAY" or "YESTERDAY" => "Tiến sang 1 ngày tiếp theo",
                "LAST_7_DAYS" => "Tiến sang 7 ngày tiếp theo",
                "THIS_MONTH" => "Tiến sang tháng tiếp theo",
                "CUSTOM" => "Tiến sang khoảng thời gian tiếp theo",
                _ => "Tiến sang ngày/khoảng sau"
            };
        }
    }

    /// <summary>Kiểm tra xem có thể tiến sang ngày/khoảng thời gian tiếp theo hay không (chặn tương lai).</summary>
    public bool CanBaoCaoPhieuNhapDateNext
    {
        get
        {
            if (_baoCaoPhieuNhapKieuNgay == "ALL")
                return false;

            var den = BaoCaoPhieuNhapDenNgay?.Date ?? DateTime.Today;
            return den < DateTime.Today;
        }
    }

    /// <summary>Kiểm tra có thể lùi ngày hay không (chặn khi chọn ALL).</summary>
    public bool CanBaoCaoPhieuNhapDatePrev => _baoCaoPhieuNhapKieuNgay != "ALL";

    // Cấu hình ẩn/hiện cột bảng danh sách phiếu nhập
    [ObservableProperty] private bool hienThiCotPhieuNhapMaPhieu = true;
    [ObservableProperty] private bool hienThiCotPhieuNhapThoiGian = true;
    [ObservableProperty] private bool hienThiCotPhieuNhapMaNcc = true;
    [ObservableProperty] private bool hienThiCotPhieuNhapTenNcc = true;
    [ObservableProperty] private bool hienThiCotPhieuNhapPhuongThuc = true;
    [ObservableProperty] private bool hienThiCotPhieuNhapConNo = true;
    [ObservableProperty] private bool hienThiCotPhieuNhapTrangThai = true;
    [ObservableProperty] private bool hienThiCotPhieuNhapThanhToan = true;
    [ObservableProperty] private bool hienThiCotPhieuNhapThaoTac = true;

    [RelayCommand]
    private void DatLaiCotPhieuNhap()
    {
        HienThiCotPhieuNhapMaPhieu = true;
        HienThiCotPhieuNhapThoiGian = true;
        HienThiCotPhieuNhapMaNcc = true;
        HienThiCotPhieuNhapTenNcc = true;
        HienThiCotPhieuNhapPhuongThuc = true;
        HienThiCotPhieuNhapConNo = true;
        HienThiCotPhieuNhapTrangThai = true;
        HienThiCotPhieuNhapThanhToan = true;
        HienThiCotPhieuNhapThaoTac = true;
    }

    // Biến tạm để chọn ngày trong popover Tùy chọn (cho phép Áp dụng hoặc Hủy)
    private DateTimeOffset? _baoCaoPhieuNhapTuNgayChon;
    private DateTimeOffset? _baoCaoPhieuNhapDenNgayChon;
    private string _baoCaoPhieuNhapDateErrorMessage = "";

    public DateTimeOffset? BaoCaoPhieuNhapTuNgayChon
    {
        get => _baoCaoPhieuNhapTuNgayChon ?? BaoCaoPhieuNhapTuNgay ?? DateTimeOffset.Now;
        set
        {
            if (SetProperty(ref _baoCaoPhieuNhapTuNgayChon, value?.Date))
            {
                CapNhatKiemTraKhoangNgayChon();
            }
        }
    }

    public DateTimeOffset? BaoCaoPhieuNhapDenNgayChon
    {
        get => _baoCaoPhieuNhapDenNgayChon ?? BaoCaoPhieuNhapDenNgay ?? DateTimeOffset.Now;
        set
        {
            if (SetProperty(ref _baoCaoPhieuNhapDenNgayChon, value?.Date))
            {
                CapNhatKiemTraKhoangNgayChon();
            }
        }
    }

    public string BaoCaoPhieuNhapDateErrorMessage
    {
        get => _baoCaoPhieuNhapDateErrorMessage;
        private set => SetProperty(ref _baoCaoPhieuNhapDateErrorMessage, value);
    }

    public bool CoKhoangNgayChonHopLe =>
        BaoCaoPhieuNhapTuNgayChon.HasValue
        && BaoCaoPhieuNhapDenNgayChon.HasValue
        && BaoCaoPhieuNhapTuNgayChon.Value.Date <= BaoCaoPhieuNhapDenNgayChon.Value.Date;

    private void CapNhatKiemTraKhoangNgayChon()
    {
        if (BaoCaoPhieuNhapTuNgayChon.HasValue && BaoCaoPhieuNhapDenNgayChon.HasValue
            && BaoCaoPhieuNhapTuNgayChon.Value.Date > BaoCaoPhieuNhapDenNgayChon.Value.Date)
        {
            BaoCaoPhieuNhapDateErrorMessage = "Ngày bắt đầu không được lớn hơn ngày kết thúc";
        }
        else
        {
            BaoCaoPhieuNhapDateErrorMessage = "";
        }
        OnPropertyChanged(nameof(CoKhoangNgayChonHopLe));
    }

    public DateTimeOffset? BaoCaoPhieuNhapTuNgay
    {
        get => _baoCaoPhieuNhapTuNgay;
        set
        {
            if (SetProperty(ref _baoCaoPhieuNhapTuNgay, value?.Date))
            {
                OnPropertyChanged(nameof(CoKhoangNgayBaoCaoPhieuNhap));
                OnPropertyChanged(nameof(BaoCaoPhieuNhapDateDisplayText));
                OnPropertyChanged(nameof(CanBaoCaoPhieuNhapDateNext));
                OnPropertyChanged(nameof(CanBaoCaoPhieuNhapDatePrev));
                OnPropertyChanged(nameof(BaoCaoPhieuNhapDatePrevTooltip));
                OnPropertyChanged(nameof(BaoCaoPhieuNhapDateNextTooltip));
            }
        }
    }

    public DateTimeOffset? BaoCaoPhieuNhapDenNgay
    {
        get => _baoCaoPhieuNhapDenNgay;
        set
        {
            if (SetProperty(ref _baoCaoPhieuNhapDenNgay, value?.Date))
            {
                OnPropertyChanged(nameof(CoKhoangNgayBaoCaoPhieuNhap));
                OnPropertyChanged(nameof(BaoCaoPhieuNhapDateDisplayText));
                OnPropertyChanged(nameof(CanBaoCaoPhieuNhapDateNext));
                OnPropertyChanged(nameof(CanBaoCaoPhieuNhapDatePrev));
                OnPropertyChanged(nameof(BaoCaoPhieuNhapDatePrevTooltip));
                OnPropertyChanged(nameof(BaoCaoPhieuNhapDateNextTooltip));
            }
        }
    }

    public bool CoKhoangNgayBaoCaoPhieuNhap =>
        BaoCaoPhieuNhapTuNgay.HasValue
        && BaoCaoPhieuNhapDenNgay.HasValue
        && BaoCaoPhieuNhapTuNgay.Value.Date <= BaoCaoPhieuNhapDenNgay.Value.Date;

    public bool CanBaoCaoPhieuNhapTrangDau =>
        BaoCaoPhieuNhapTotalPages > 0 && BaoCaoPhieuNhapPage > 1;
    public bool CanBaoCaoPhieuNhapTrangCuoi =>
        BaoCaoPhieuNhapTotalPages > 0 && BaoCaoPhieuNhapPage < BaoCaoPhieuNhapTotalPages;

    [RelayCommand]
    private async Task LocBaoCaoPhieuNhapThanhToanAsync(string? loai)
    {
        var filter = string.IsNullOrWhiteSpace(loai) ? "TAT_CA" : loai;
        if (BaoCaoPhieuNhapLocThanhToan == filter)
            return;

        BaoCaoPhieuNhapLocThanhToan = filter;
        OnPropertyChanged(nameof(IsBaoCaoPhieuNhapLocTatCa));
        OnPropertyChanged(nameof(IsBaoCaoPhieuNhapLocDaThanhToan));
        OnPropertyChanged(nameof(IsBaoCaoPhieuNhapLocChuaThanhToan));
        OnPropertyChanged(nameof(IsBaoCaoPhieuNhapLocThanhToanMotPhan));

        BaoCaoPhieuNhapPage = 1;
        await LoadBaoCaoPhieuNhapAsync();
    }

    [RelayCommand]
    private async Task LocBaoCaoPhieuNhapNccAsync(string? loai)
    {
        var filter = string.IsNullOrWhiteSpace(loai) ? "TAT_CA" : loai;
        if (BaoCaoPhieuNhapLocNcc == filter)
            return;

        BaoCaoPhieuNhapLocNcc = filter;
        OnPropertyChanged(nameof(IsBaoCaoPhieuNhapNccTatCa));
        OnPropertyChanged(nameof(IsBaoCaoPhieuNhapNccDaCo));
        OnPropertyChanged(nameof(IsBaoCaoPhieuNhapNccChuaCo));

        BaoCaoPhieuNhapPage = 1;
        await LoadBaoCaoPhieuNhapAsync();
    }

    [RelayCommand]
    private async Task BoSungNhaCungCapAsync(PhieuNhapHang? phieu)
    {
        if (phieu is null || phieu.Id == 0 || OwnerWindow is null)
            return;

        var dlg = new BoSungNhaCungCapWindow(
            phieu.Id,
            phieu.MaPhieuNhap,
            phieu.ThoiGianNhap,
            phieu.TongTienNhap,
            phieu.DaThanhToan,
            phieu.ConNo,
            _db);

        var result = await dlg.ShowDialog<bool>(OwnerWindow);
        if (result)
        {
            await LoadBaoCaoPhieuNhapAsync();
            await NotificationWindow.ShowSuccessAsync(
                $"Đã bổ sung nhà cung cấp cho phiếu {phieu.MaPhieuNhap}.",
                owner: OwnerWindow);
        }
    }

    public int BaoCaoPhieuNhapTotalPages =>
        BaoCaoPhieuNhapPageSize <= 0
            ? 0
            : (int)Math.Ceiling(BaoCaoPhieuNhapTotalCount / (double)BaoCaoPhieuNhapPageSize);

    /// <summary>Khoảng bản ghi đang hiển thị và tổng số phiếu.</summary>
    public string BaoCaoPhieuNhapRangeText
    {
        get
        {
            if (BaoCaoPhieuNhapTotalCount == 0)
                return "0 giao dịch";

            var from = (BaoCaoPhieuNhapPage - 1) * BaoCaoPhieuNhapPageSize + 1;
            var to = Math.Min(from + BaoCaoPhieuNhapPageSize - 1, BaoCaoPhieuNhapTotalCount);

            return $"Hiển thị {from}–{to} trên tổng {BaoCaoPhieuNhapTotalCount} phiếu";
        }
    }

    public bool HasBaoCaoPhieuNhapData => BaoCaoPhieuNhaps.Count > 0;

    public bool IsBaoCaoPhieuNhapEmpty => BaoCaoPhieuNhaps.Count == 0;

    public bool CanBaoCaoPhieuNhapTrangTruoc =>
        BaoCaoPhieuNhapTotalPages > 0 && BaoCaoPhieuNhapPage > 1;

    public bool CanBaoCaoPhieuNhapTrangSau => BaoCaoPhieuNhapPage < BaoCaoPhieuNhapTotalPages;

    public bool IsBaoCaoSectionSelected => SelectedMenu == "Báo cáo";

    public bool IsPhieuNhapHangSelected => SelectedMenu == "Phiếu nhập hàng";

    public bool IsNhapHangSelected => !IsSalesPanelVisible && SelectedMenu == "Nhập hàng";

    public bool IsBaoCaoPhieuNhapSelected => IsPhieuNhapHangSelected;

    public bool IsBaoCaoBanHangSelected =>
        IsBaoCaoSectionSelected && SelectedReportKey == "ban-hang";

    public bool IsBaoCaoHangHoaSelected =>
        IsBaoCaoSectionSelected && SelectedReportKey == "hang-hoa";

    public bool IsBaoCaoKhachHangSelected =>
        IsBaoCaoSectionSelected && SelectedReportKey == "khach-hang";

    public bool IsBaoCaoNhaCungCapSelected =>
        IsBaoCaoSectionSelected && SelectedReportKey == "nha-cung-cap";

    public bool IsBaoCaoCuoiNgaySelected =>
        SelectedMenu == "Báo cáo" && SelectedReportKey == "cuoi-ngay";

    public string EffectiveBaoCaoPhieuNhapSearchKeyword =>
        !string.IsNullOrEmpty(_baoCaoPhieuNhapSearchCompositionText)
            ? _baoCaoPhieuNhapSearchCompositionText
            : BaoCaoPhieuNhapSearch;

    partial void OnBaoCaoPhieuNhapSearchChanged(string value)
    {
        _baoCaoPhieuNhapSearchCompositionText = string.Empty;
        OnPropertyChanged(nameof(EffectiveBaoCaoPhieuNhapSearchKeyword));
        // Mỗi lần tìm kiếm luôn quay về trang đầu
        if (BaoCaoPhieuNhapPage != 1)
            BaoCaoPhieuNhapPage = 1;
    }

    public void XuLyThayDoiTuKhoaTimKiemBaoCaoPhieuNhap(string text)
    {
        var current = text ?? string.Empty;
        if (string.Equals(EffectiveBaoCaoPhieuNhapSearchKeyword, current, StringComparison.Ordinal))
            return;

        _baoCaoPhieuNhapSearchCompositionText = current;
        OnPropertyChanged(nameof(EffectiveBaoCaoPhieuNhapSearchKeyword));
        if (BaoCaoPhieuNhapPage != 1)
            BaoCaoPhieuNhapPage = 1;

        TimKiemBaoCaoPhieuNhapTuDong();
    }

    partial void OnBaoCaoPhieuNhapPageChanged(int value)
    {
        OnPropertyChanged(nameof(BaoCaoPhieuNhapTotalPages));
        OnPropertyChanged(nameof(BaoCaoPhieuNhapRangeText));
        OnPropertyChanged(nameof(CanBaoCaoPhieuNhapTrangDau));
        OnPropertyChanged(nameof(CanBaoCaoPhieuNhapTrangCuoi));
        OnPropertyChanged(nameof(CanBaoCaoPhieuNhapTrangTruoc));
        OnPropertyChanged(nameof(CanBaoCaoPhieuNhapTrangSau));
    }

    partial void OnBaoCaoPhieuNhapPageSizeChanged(int value)
    {
        // Chặn giá trị không hợp lệ (0/âm) để không bao giờ chia cho 0
        // hoặc hiển thị khoảng bản ghi sai.
        if (value <= 0)
        {
            BaoCaoPhieuNhapPageSize = 10;
            return;
        }

        if (BaoCaoPhieuNhapPage != 1)
            BaoCaoPhieuNhapPage = 1;

        // Đổi số dòng mỗi trang thì tải lại ngay danh sách và tính lại tổng số trang.
        _ = LoadBaoCaoPhieuNhapAsync();
    }

    partial void OnBaoCaoPhieuNhapTotalCountChanged(int value)
    {
        OnPropertyChanged(nameof(BaoCaoPhieuNhapTotalPages));
        OnPropertyChanged(nameof(BaoCaoPhieuNhapRangeText));
        OnPropertyChanged(nameof(CanBaoCaoPhieuNhapTrangDau));
        OnPropertyChanged(nameof(CanBaoCaoPhieuNhapTrangCuoi));
        OnPropertyChanged(nameof(CanBaoCaoPhieuNhapTrangTruoc));
        OnPropertyChanged(nameof(CanBaoCaoPhieuNhapTrangSau));
    }

    partial void OnSelectedReportKeyChanged(string value)
    {
        CapNhatTrangThaiChonBaoCao();
        OnPropertyChanged(nameof(IsBaoCaoPhieuNhapSelected));
        OnPropertyChanged(nameof(IsBaoCaoBanHangSelected));
        OnPropertyChanged(nameof(IsBaoCaoHangHoaSelected));
        OnPropertyChanged(nameof(IsBaoCaoKhachHangSelected));
        OnPropertyChanged(nameof(IsBaoCaoNhaCungCapSelected));
        OnPropertyChanged(nameof(IsBaoCaoCuoiNgaySelected));
    }

    [RelayCommand]
    private void ChonBaoCao(BaoCaoMenuItem? item)
    {
        if (item is null)
            return;

        var quyenBaoCao = item.Key switch
        {
            "cuoi-ngay" => PermissionKeys.ReportsEndOfDay,
            "ban-hang" => PermissionKeys.ReportsSales,
            "hang-hoa" => PermissionKeys.ReportsProducts,
            "khach-hang" => PermissionKeys.ReportsSales,
            "nha-cung-cap" => PermissionKeys.ReportsPurchases,
            _ => PermissionKeys.ReportsView
        };

        if (!CoQuyen(quyenBaoCao))
        {
            StatusMessage = "Bạn không có quyền xem báo cáo này.";
            return;
        }

        // Vì được gọi từ menu sidebar khi màn bán hàng (ZIndex=10, nền đục) đang
        // mở, phải đóng màn bán hàng trước như ChonMenu, không thì nó vẫn phủ
        // lên và che khuất báo cáo vừa chọn.
        IsSalesPanelVisible = false;
        IsBaoCaoExpanded = true;

        SelectedMenu = "Báo cáo";
        SelectedReportKey = item.Key;
        CapNhatTrangThaiChonBaoCao();

        // Báo cáo bán hàng cũng chỉ tải một lần đầu, các lần sau giữ nguyên
        // bộ lọc ngày người dùng đang xem.
        if (item.Key == "ban-hang" && !_baoCaoBanHangLoaded)
        {
            _baoCaoBanHangLoaded = true;
            _ = BaoCaoBanHang.TaiLaiAsync();
        }

        // Báo cáo hàng hóa cũng chỉ tải một lần đầu, các lần sau giữ nguyên
        // bộ lọc người dùng đang xem.
        if (item.Key == "hang-hoa" && !_baoCaoHangHoaLoaded)
        {
            _baoCaoHangHoaLoaded = true;
            _ = BaoCaoHangHoa.TaiLaiAsync();
        }

        // Báo cáo khách hàng cũng chỉ tải một lần đầu, các lần sau giữ nguyên
        // bộ lọc người dùng đang xem.
        if (item.Key == "khach-hang" && !_baoCaoKhachHangLoaded)
        {
            _baoCaoKhachHangLoaded = true;
            _ = BaoCaoKhachHang.TaiLaiAsync();
        }

        // Báo cáo nhà cung cấp cũng chỉ tải một lần đầu, các lần sau giữ nguyên
        // bộ lọc người dùng đang xem.
        if (item.Key == "nha-cung-cap" && !_baoCaoNhaCungCapLoaded)
        {
            _baoCaoNhaCungCapLoaded = true;
            _ = BaoCaoNhaCungCap.TaiLaiAsync();
        }

        // Báo cáo cuối ngày chỉ tải khi mở lần đầu, sau đó giữ nguyên ngày đang
        // xem trong suốt phiên (người dùng tự bấm "Làm mới" khi cần).
        if (item.Key == "cuoi-ngay" && !_baoCaoCuoiNgayLoaded)
        {
            _baoCaoCuoiNgayLoaded = true;
            _ = BaoCaoCuoiNgay.TaiDuLieuAsync();
        }

        StatusMessage = item.TieuDe;
    }

    [RelayCommand]
    private async Task LoadBaoCaoPhieuNhapAsync()
    {
        IsLoadingBaoCaoPhieuNhap = true;

        // Version guard: bỏ qua kết quả của lần tải cũ nếu người dùng đã tìm/chuyển trang mới
        var version = ++_baoCaoPhieuNhapLoadVersion;

        try
        {
            var page = BaoCaoPhieuNhapPage;
            var (items, tongSoBanGhi) = await _db.GetPhieuNhapHangPagedAsync(
                EffectiveBaoCaoPhieuNhapSearchKeyword,
                page,
                BaoCaoPhieuNhapPageSize,
                BaoCaoPhieuNhapLocThanhToan,
                ngayBatDau: BaoCaoPhieuNhapTuNgay?.Date,
                ngayKetThuc: BaoCaoPhieuNhapDenNgay?.Date,
                trangThaiNcc: BaoCaoPhieuNhapLocNcc);

            if (version != _baoCaoPhieuNhapLoadVersion)
                return;

            // Trang vượt quá số trang thực tế (ví dụ sau khi tìm kiếm) -> quay về trang cuối
            var totalPages = BaoCaoPhieuNhapPageSize <= 0
                ? 0
                : (int)Math.Ceiling(tongSoBanGhi / (double)BaoCaoPhieuNhapPageSize);

            if (items.Count == 0 && totalPages > 0 && page > totalPages)
            {
                BaoCaoPhieuNhapPage = totalPages;
                IsLoadingBaoCaoPhieuNhap = false;
                await LoadBaoCaoPhieuNhapAsync();
                return;
            }

            BaoCaoPhieuNhaps.Clear();

            foreach (var item in items)
                BaoCaoPhieuNhaps.Add(item);

            BaoCaoPhieuNhapTotalCount = tongSoBanGhi;

            OnPropertyChanged(nameof(HasBaoCaoPhieuNhapData));
            OnPropertyChanged(nameof(IsBaoCaoPhieuNhapEmpty));
            OnPropertyChanged(nameof(BaoCaoPhieuNhapRangeText));
            OnPropertyChanged(nameof(CanBaoCaoPhieuNhapTrangTruoc));
            OnPropertyChanged(nameof(CanBaoCaoPhieuNhapTrangSau));
            OnPropertyChanged(nameof(CanBaoCaoPhieuNhapTrangDau));
            OnPropertyChanged(nameof(CanBaoCaoPhieuNhapTrangCuoi));

            StatusMessage = BaoCaoPhieuNhaps.Count == 0
                ? "Không có dữ liệu phiếu nhập phù hợp"
                : $"Đã tải {BaoCaoPhieuNhaps.Count} phiếu nhập (trang {BaoCaoPhieuNhapPage}/{Math.Max(1, totalPages)})";
        }
        catch (Exception ex)
        {
            if (version == _baoCaoPhieuNhapLoadVersion)
                StatusMessage = "Không thể tải báo cáo phiếu nhập: " + ex.Message;
        }
        finally
        {
            if (version == _baoCaoPhieuNhapLoadVersion)
                IsLoadingBaoCaoPhieuNhap = false;
        }
    }

    [RelayCommand]
    private async Task TimKiemBaoCaoPhieuNhapAsync()
    {
        BaoCaoPhieuNhapPage = 1;
        await LoadBaoCaoPhieuNhapAsync();
    }

    /// <summary>
    /// Xuất Excel toàn bộ phiếu nhập khớp từ khóa tìm kiếm hiện tại (không phụ
    /// thuộc trang đang xem): truy vấn lại với cỡ trang bằng tổng số bản ghi.
    /// </summary>
    [RelayCommand]
    private async Task XuatExcelBaoCaoPhieuNhapAsync()
    {
        if (!await KiemTraQuyenAsync(
                PermissionKeys.PurchasesExport,
                "Bạn không có quyền xuất file phiếu nhập hàng."))
            return;

        try
        {
            var cuaSo = Avalonia.Application.Current?.ApplicationLifetime
                is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime lt
                ? lt.MainWindow
                : null;

            if (cuaSo is null)
                return;

            // Tổng hợp mô tả bộ lọc hiện tại trên giao diện phiếu nhập
            var moTaLoc = new List<string>();
            if (!string.IsNullOrWhiteSpace(BaoCaoPhieuNhapSearch))
                moTaLoc.Add($"Từ khóa: \"{BaoCaoPhieuNhapSearch.Trim()}\"");
            if (!string.IsNullOrWhiteSpace(BaoCaoPhieuNhapLocThanhToan) && BaoCaoPhieuNhapLocThanhToan != "Tất cả")
                moTaLoc.Add($"Thanh toán: {BaoCaoPhieuNhapLocThanhToan}");

            var moTaBoLocHienTai = moTaLoc.Count > 0 ? string.Join(", ", moTaLoc) : "Không áp dụng lọc";

            // Mở cửa sổ lựa chọn xuất Excel
            var yeuCau = await XuatExcelDialogWindow.ShowDialogAsync(
                cuaSo,
                "Tùy chọn xuất Excel - Phiếu nhập",
                "Phiếu nhập hàng",
                BaoCaoPhieuNhapTuNgay?.Date,
                BaoCaoPhieuNhapDenNgay?.Date,
                moTaBoLocHienTai);

            if (yeuCau is null)
            {
                StatusMessage = "Bạn đã hủy xuất file phiếu nhập.";
                return;
            }

            StatusMessage = "Đang tải dữ liệu phiếu nhập để xuất Excel...";

            var (tongQuans, chiTiets, tongHops) = await _db.GetPhieuNhapXuatExcelDataAsync(
                yeuCau,
                searchKeyword: BaoCaoPhieuNhapSearch,
                nhaCungCapId: null,
                trangThaiThanhToan: BaoCaoPhieuNhapLocThanhToan,
                trangThaiPhieu: null);

            var tongSoBanGhi = yeuCau.LoaiBaoCao switch
            {
                LoaiBaoCaoXuat.TongQuan => tongQuans.Count,
                LoaiBaoCaoXuat.ChiTiet => chiTiets.Count,
                _ => tongQuans.Count
            };

            if (tongSoBanGhi == 0)
            {
                await ShowMessageAsync(
                    "Xuất file",
                    "Không tìm thấy dữ liệu phiếu nhập nào khớp với khoảng thời gian và phạm vi đã chọn.");
                StatusMessage = "Không có dữ liệu phiếu nhập để xuất.";
                return;
            }

            var tenLoai = yeuCau.LoaiBaoCao switch
            {
                LoaiBaoCaoXuat.TongQuan => "TongQuan",
                LoaiBaoCaoXuat.ChiTiet => "ChiTiet",
                _ => "DayDu"
            };

            var tenTieuDe = yeuCau.LoaiBaoCao switch
            {
                LoaiBaoCaoXuat.TongQuan => "Báo cáo tổng quan phiếu nhập hàng",
                LoaiBaoCaoXuat.ChiTiet => "Báo cáo chi tiết mặt hàng nhập",
                _ => "Báo cáo đầy đủ phiếu nhập hàng"
            };

            var tenFileGoiY = $"PhieuNhap_{tenLoai}_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";
            var ghiChuLoc = $"{yeuCau.MoTaKhoangThoiGian} | {yeuCau.MoTaBoLoc}";

            await ReportExportService.ExportReportAsync(
                cuaSo,
                tenTieuDe,
                tenFileGoiY,
                () => BaoCaoPhieuNhapExcel.TaoWorkbookMoi(
                    tongQuans,
                    chiTiets,
                    tongHops,
                    yeuCau.LoaiBaoCao,
                    DateTime.Now,
                    ghiChuLoc,
                    "VỰA HOA NHÀ HUY",
                    Session.CurrentUser?.HoTen ?? Session.CurrentUser?.TenDangNhap ?? "Hệ thống"),
                recordCount: tongSoBanGhi,
                statusCallback: msg => StatusMessage = msg,
                reportPeriod: yeuCau.MoTaKhoangThoiGian);
        }
        catch (Exception ex)
        {
            StatusMessage = "Không xuất được file Excel: " + ex.Message;
            await ShowMessageAsync(
                "Xuất file thất bại",
                $"Không thể xuất danh sách phiếu nhập hàng.\n\nChi tiết lỗi:\n{ex.Message}");
        }
    }

    [RelayCommand]
    private async Task ImportBaoCaoPhieuNhapAsync()
    {
        if (IsImporting)
            return;

        if (!await KiemTraQuyenAsync(
                PermissionKeys.PurchasesImport,
                "Bạn không có quyền import phiếu nhập hàng."))
            return;

        if (OwnerWindow is null)
            return;

        try
        {
            var files = await OwnerWindow.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Chọn file chi tiết phiếu nhập hàng KiotViet",
                AllowMultiple = false,
                FileTypeFilter =
                [
                    new FilePickerFileType("Excel (.xlsx)") { Patterns = ["*.xlsx"] }
                ]
            });
            if (files.Count == 0)
                return;

            IsImporting = true;
            ImportTitle = "Đang đọc file phiếu nhập hàng";
            ImportFileName = files[0].Name;
            ImportHasProgress = false;
            ImportHasCounts = false;
            ImportStatus = "Đang đọc file Excel...";
            var preview = await new PhieuNhapImportService().DocFileAsync(files[0].Path.LocalPath);
            ImportTitle = "Đang kiểm tra dữ liệu phiếu nhập";
            ImportStatus = $"Đã đọc {preview.PhieuNhap.Count:N0} phiếu hợp lệ; đang chờ xác nhận import.";
            if (preview.PhieuNhap.Count == 0)
            {
                var details = string.Join(
                    "\n",
                    preview.Loi.Take(8).Select(issue => $"{issue.MaPhieuNhap}: {issue.LyDo}"));
                await ShowMessageAsync(
                    "Không có phiếu hợp lệ để import",
                    $"Đã đọc {preview.Loi.Select(issue => issue.MaPhieuNhap).Distinct().Count()} mã phiếu, " +
                    $"không có phiếu nào đủ điều kiện.\n" +
                    $"Dòng chi tiết đọc được: {preview.TongSoDongChiTiet:N0}; " +
                    $"dòng thuộc phiếu lỗi: {preview.SoDongChiTietCuaPhieuLoi:N0}.\n\n{details}");
                return;
            }

            var sanPhamChuaCo = await _db.GetSanPhamChuaCoAsync(
                preview.PhieuNhap
                    .SelectMany(receipt => receipt.Items.Select(line => new SanPhamImportMoi
                    {
                        MaSanPham = line.MaSanPham,
                        TenSanPham = line.TenSanPham,
                        DonViTinh = line.DonViTinh,
                        SoDongExcel = line.SoDongExcel,
                        MaChungTu = receipt.MaPhieuNhap
                    })));

            preview.SanPhamChuaCo = sanPhamChuaCo.ToList();

            var taoSanPhamMoi = false;
            if (preview.CoTheTaoSanPhamMoi)
            {
                var luaChon = await HoiTaoSanPhamMoiAsync(preview);
                if (!luaChon.HasValue)
                    return;

                taoSanPhamMoi = luaChon.Value;
            }

            var warning = preview.Loi.Count == 0
                ? ""
                : $"\n\n{preview.Loi.Select(issue => issue.MaPhieuNhap).Distinct().Count()} phiếu có lỗi sẽ không được import. " +
                  string.Join("\n", preview.Loi.Take(5).Select(issue => $"{issue.MaPhieuNhap}: {issue.LyDo}"));

            if (preview.CoTheTaoSanPhamMoi && !taoSanPhamMoi)
            {
                warning += $"\n\n{preview.SanPhamChuaCo.Count:N0} mã hàng hóa chưa có trong danh mục. "
                    + "Bạn chọn không tạo mới nên các phiếu chứa các mã này sẽ bị lỗi và không được import.";
            }

            var updateSupplierDebt = await HoiCapNhatCongNoNhaCungCapAsync(preview, warning);
            if (!updateSupplierDebt.HasValue)
                return;

            var includeInSupplierPurchaseTotal =
                await HoiGhiNhanTongMuaNhaCungCapAsync(preview);
            if (!includeInSupplierPurchaseTotal.HasValue)
                return;

            ImportTitle = "Đang import phiếu nhập hàng";
            ImportFileName = preview.TenFile;
            ImportHasProgress = true;
            ImportProgress = 0;
            ImportStatus = "Đang lưu phiếu nhập...";

            var imported = 0;
            var duplicated = 0;
            var importedDetailRows = 0;
            var duplicatedDetailRows = 0;
            var invalidReceiptCount = preview.Loi
                .Select(issue => issue.MaPhieuNhap)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count();
            var failedReceiptCount = invalidReceiptCount;
            var failedDetailRows = preview.SoDongChiTietCuaPhieuLoi;
            var failures = new List<string>();
            var totalReceiptCount = preview.PhieuNhap.Count + invalidReceiptCount;
            var processedReceiptCount = invalidReceiptCount;
            CapNhatTienDoImportPhieuNhap(
                processedReceiptCount,
                totalReceiptCount,
                imported,
                duplicated,
                failedReceiptCount);
            var stageProgress = new Progress<string>(stage =>
            {
                var status = $"{stage} Đã xử lý {processedReceiptCount:N0}/{totalReceiptCount:N0} phiếu nhập.";
                ImportStatus = status;
                StatusMessage = status;
            });

            for (var index = 0; index < preview.PhieuNhap.Count; index++)
            {
                var receipt = preview.PhieuNhap[index];
                CapNhatTienDoImportPhieuNhap(
                    processedReceiptCount,
                    totalReceiptCount,
                    imported,
                    duplicated,
                    failedReceiptCount,
                    receipt.MaPhieuNhap,
                    dangXuLy: true);
                try
                {
                    if (await _db.ImportPhieuNhapHangAsync(
                            receipt,
                            updateSupplierDebt.Value,
                            stageProgress,
                            includeInSupplierPurchaseTotal.Value,
                            taoSanPhamMoi))
                    {
                        imported++;
                        importedDetailRows += receipt.Items.Count;
                    }
                    else
                    {
                        duplicated++;
                        duplicatedDetailRows += receipt.Items.Count;
                    }
                }
                catch (Exception ex)
                {
                    failures.Add($"{receipt.MaPhieuNhap}: {ex.Message}");
                    failedDetailRows += receipt.Items.Count;
                    failedReceiptCount++;
                }

                processedReceiptCount++;
                CapNhatTienDoImportPhieuNhap(
                    processedReceiptCount,
                    totalReceiptCount,
                    imported,
                    duplicated,
                    failedReceiptCount,
                    receipt.MaPhieuNhap,
                    failures.LastOrDefault()?.StartsWith(
                        receipt.MaPhieuNhap + ":",
                        StringComparison.OrdinalIgnoreCase) == true
                        ? failures[^1]
                        : null);
                await Task.Yield();
            }

            ImportStatus = "Đang hoàn tất và tải lại danh sách phiếu nhập...";
            StatusMessage = ImportStatus;
            HuyTruongCts(ref _baoCaoPhieuNhapSearchCts);
            BaoCaoPhieuNhapPage = 1;
            BaoCaoPhieuNhapSearch = "";
            BaoCaoPhieuNhapLocThanhToan = "TAT_CA";
            OnPropertyChanged(nameof(IsBaoCaoPhieuNhapLocTatCa));
            OnPropertyChanged(nameof(IsBaoCaoPhieuNhapLocDaThanhToan));
            OnPropertyChanged(nameof(IsBaoCaoPhieuNhapLocChuaThanhToan));
            OnPropertyChanged(nameof(IsBaoCaoPhieuNhapLocThanhToanMotPhan));
            BaoCaoPhieuNhapTuNgay = null;
            BaoCaoPhieuNhapDenNgay = null;
            DoiKieuNgayBaoCaoPhieuNhap("ALL");

            _baoCaoPhieuNhapLoaded = true;
            await LoadBaoCaoPhieuNhapAsync();

            var totalDetailRowsHandled =
                importedDetailRows + duplicatedDetailRows + failedDetailRows;
            var summary = imported > 0
                ? "Import hoàn tất."
                : failedReceiptCount == 0 && duplicated > 0
                    ? "Không có phiếu mới được thêm; các mã phiếu hợp lệ đều đã tồn tại."
                    : "Không import được phiếu nào.";
            var result =
                $"{summary}\nFile: {preview.TenFile}\n" +
                $"Công nợ nhà cung cấp: {(updateSupplierDebt.Value ? "đã cập nhật" : "không thay đổi")}.\n" +
                $"Tổng mua nhà cung cấp: {(includeInSupplierPurchaseTotal.Value ? "đã ghi nhận" : "không thay đổi")}.\n" +
                (preview.SanPhamChuaCo.Count > 0
                    ? $"Sản phẩm chưa có trong danh mục: {preview.SanPhamChuaCo.Count:N0} mã; "
                        + (taoSanPhamMoi ? "đã tạo mới khi import." : "không tạo mới.") + "\n"
                    : "") +
                $"Thêm mới: {imported}; cập nhật: 0 (phiếu trùng mã được bỏ qua).\n" +
                $"Bỏ qua do trùng mã: {duplicated} phiếu, {duplicatedDetailRows:N0} dòng chi tiết.\n" +
                $"Lỗi: {failedReceiptCount} phiếu, {failedDetailRows:N0} dòng chi tiết.\n" +
                $"Dòng chi tiết trong file: {preview.TongSoDongChiTiet:N0}; " +
                $"đã ghi: {importedDetailRows:N0}; đã xử lý: {totalDetailRowsHandled:N0}.";
            var failedDetails = preview.Loi.Take(5)
                .Select(issue => $"{issue.MaPhieuNhap}: {issue.LyDo}")
                .Concat(failures.Take(5));
            if (failedDetails.Any())
                result += "\n\nLỗi mẫu:\n" + string.Join("\n", failedDetails);
            await ShowMessageAsync("Kết quả import phiếu nhập", result);
        }
        catch (Exception ex)
        {
            await ShowMessageAsync(
                "Không import được phiếu nhập",
                "Không thể đọc hoặc nhập file. " + ex.Message);
        }
        finally
        {
            IsImporting = false;
            ImportTitle = "Đang nhập dữ liệu";
            ImportFileName = "";
            ImportCountsText = "";
            ImportHasCounts = false;
            ImportHasProgress = false;
            ImportProgress = 0;
        }
    }

    private void CapNhatTienDoImportPhieuNhap(
        int daXuLy,
        int tongSo,
        int thanhCong,
        int boQua,
        int loi,
        string? maPhieuNhap = null,
        string? loiChiTiet = null,
        bool dangXuLy = false)
    {
        ImportProgress = tongSo <= 0
            ? 0
            : Math.Clamp(daXuLy * 100d / tongSo, 0d, 100d);
        ImportCountsText = $"Thành công: {thanhCong:N0}  |  Bỏ qua: {boQua:N0}  |  Lỗi: {loi:N0}";
        ImportHasCounts = true;
        ImportStatus = !string.IsNullOrWhiteSpace(loiChiTiet)
            ? loiChiTiet
            : string.IsNullOrWhiteSpace(maPhieuNhap)
                ? $"Đã xử lý {daXuLy:N0}/{tongSo:N0} phiếu nhập"
                : $"{(dangXuLy ? "Đang lưu" : "Đã xử lý")} {maPhieuNhap} — " +
                  $"{(dangXuLy ? "đã xử lý" : "tổng số đã xử lý")} {daXuLy:N0}/{tongSo:N0} phiếu nhập";
        StatusMessage = ImportStatus;
    }

    private async Task<bool?> HoiCapNhatCongNoNhaCungCapAsync(
        PhieuNhapImportPreview preview,
        string warning)
    {
        if (OwnerWindow is null)
            return null;

        var dialog = new Window
        {
            Title = "Xác nhận cập nhật công nợ nhà cung cấp",
            Width = 620,
            SizeToContent = SizeToContent.Height,
            MinHeight = 330,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = Brushes.White
        };

        var content = new StackPanel
        {
            Margin = new Avalonia.Thickness(24),
            Spacing = 14
        };

        content.Children.Add(new TextBlock
        {
            Text = "Xác nhận cập nhật công nợ nhà cung cấp",
            FontSize = 20,
            FontWeight = FontWeight.Bold,
            Foreground = Brush.Parse("#173F38"),
            TextWrapping = Avalonia.Media.TextWrapping.Wrap
        });

        content.Children.Add(new TextBlock
        {
            Text = "Bạn có muốn cập nhật công nợ nhà cung cấp từ các phiếu nhập được import không?",
            FontSize = 15,
            Foreground = Brush.Parse("#263B35"),
            TextWrapping = Avalonia.Media.TextWrapping.Wrap
        });

        content.Children.Add(new TextBlock
        {
            Text = "Nếu công nợ nhà cung cấp đã được cập nhật trước đó, hãy chọn "
                   + "“Không cập nhật công nợ” để tránh ghi nhận trùng.",
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            Foreground = Brush.Parse("#8A5510"),
            TextWrapping = Avalonia.Media.TextWrapping.Wrap
        });

        content.Children.Add(new TextBlock
        {
            Text = $"File: {preview.TenFile}\n"
                   + $"Phiếu đủ điều kiện: {preview.PhieuNhap.Count:N0}\n"
                   + $"Phiếu có lỗi: {preview.Loi.Select(issue => issue.MaPhieuNhap).Distinct().Count():N0}\n\n"
                   + "Cả hai lựa chọn đều lưu phiếu, chi tiết và cập nhật tồn kho. "
                   + "Mã phiếu đã tồn tại sẽ được bỏ qua; import không tạo phiếu chi hoặc giao dịch quỹ."
                   + warning,
            FontSize = 12,
            Foreground = Brush.Parse("#52645F"),
            TextWrapping = Avalonia.Media.TextWrapping.Wrap
        });

        var buttons = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
            Spacing = 10,
            Margin = new Avalonia.Thickness(0, 8, 0, 0)
        };

        var updateButton = new Button
        {
            Content = "Cập nhật công nợ nhà cung cấp",
            Padding = new Avalonia.Thickness(16, 10),
            Background = Brush.Parse("#087F6E"),
            Foreground = Brushes.White,
            FontWeight = FontWeight.SemiBold
        };
        updateButton.Click += (_, _) => dialog.Close(true);

        var keepButton = new Button
        {
            Content = "Không cập nhật công nợ nhà cung cấp",
            Padding = new Avalonia.Thickness(16, 10),
            Background = Brushes.White,
            Foreground = Brush.Parse("#263B35"),
            BorderBrush = Brush.Parse("#C9DCD6"),
            BorderThickness = new Avalonia.Thickness(1)
        };
        keepButton.Click += (_, _) => dialog.Close(false);

        buttons.Children.Add(updateButton);
        buttons.Children.Add(keepButton);
        content.Children.Add(buttons);
        dialog.Content = content;

        return await dialog.ShowDialog<bool?>(OwnerWindow);
    }
    private async Task<bool?> HoiTaoSanPhamMoiAsync(
        PhieuNhapImportPreview preview)
    {
        if (OwnerWindow is null)
            return null;

        var dialog = new Window
        {
            Title = "Xác nhận tạo sản phẩm mới",
            Width = 620,
            SizeToContent = SizeToContent.Height,
            MinHeight = 300,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = Brushes.White
        };

        var content = new StackPanel
        {
            Margin = new Avalonia.Thickness(24),
            Spacing = 14
        };

        content.Children.Add(new TextBlock
        {
            Text = "Tạo sản phẩm mới cho hàng hóa chưa có?",
            FontSize = 20,
            FontWeight = FontWeight.Bold,
            Foreground = Brush.Parse("#173F38"),
            TextWrapping = Avalonia.Media.TextWrapping.Wrap
        });

        content.Children.Add(new TextBlock
        {
            Text = $"Phát hiện {preview.SanPhamChuaCo.Count:N0} mã hàng hóa chưa có trong danh mục sản phẩm.\n"
                 + "Bạn có muốn hệ thống tự động tạo mới các sản phẩm này khi nhập phiếu không?",
            FontSize = 14,
            Foreground = Brush.Parse("#263B35"),
            TextWrapping = Avalonia.Media.TextWrapping.Wrap
        });

        var sampleList = string.Join("\n", preview.SanPhamChuaCo.Take(5).Select(s => $"- {s.MaSanPham}: {s.TenSanPham} ({s.DonViTinh})"));
        if (preview.SanPhamChuaCo.Count > 5)
            sampleList += $"\n... và {preview.SanPhamChuaCo.Count - 5:N0} sản phẩm khác";

        content.Children.Add(new TextBlock
        {
            Text = sampleList,
            FontSize = 12,
            Foreground = Brush.Parse("#52645F"),
            TextWrapping = Avalonia.Media.TextWrapping.Wrap
        });

        var buttons = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
            Spacing = 10,
            Margin = new Avalonia.Thickness(0, 8, 0, 0)
        };

        var createButton = new Button
        {
            Content = "Tạo sản phẩm mới",
            Padding = new Avalonia.Thickness(16, 10),
            Background = Brush.Parse("#087F6E"),
            Foreground = Brushes.White,
            FontWeight = FontWeight.SemiBold
        };
        createButton.Click += (_, _) => dialog.Close(true);

        var skipButton = new Button
        {
            Content = "Không tạo mới",
            Padding = new Avalonia.Thickness(16, 10),
            Background = Brushes.White,
            Foreground = Brush.Parse("#263B35"),
            BorderBrush = Brush.Parse("#C9DCD6"),
            BorderThickness = new Avalonia.Thickness(1)
        };
        skipButton.Click += (_, _) => dialog.Close(false);

        buttons.Children.Add(createButton);
        buttons.Children.Add(skipButton);
        content.Children.Add(buttons);
        dialog.Content = content;

        return await dialog.ShowDialog<bool?>(OwnerWindow);
    }

    private async Task<bool?> HoiGhiNhanTongMuaNhaCungCapAsync(
        PhieuNhapImportPreview preview)
    {
        if (OwnerWindow is null)
            return null;

        var dialog = new Window
        {
            Title = "Xác nhận ghi nhận Tổng mua nhà cung cấp",
            Width = 620,
            SizeToContent = SizeToContent.Height,
            MinHeight = 330,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = Brushes.White
        };

        var content = new StackPanel
        {
            Margin = new Avalonia.Thickness(24),
            Spacing = 14
        };

        content.Children.Add(new TextBlock
        {
            Text = "Ghi nhận giá trị vào Tổng mua nhà cung cấp?",
            FontSize = 20,
            FontWeight = FontWeight.Bold,
            Foreground = Brush.Parse("#173F38"),
            TextWrapping = Avalonia.Media.TextWrapping.Wrap
        });

        content.Children.Add(new TextBlock
        {
            Text = "Lựa chọn này độc lập với việc cập nhật công nợ. Nếu các phiếu trong file là lịch sử "
                   + "và giá trị mua đã được tính trong Tổng mua trước đây, hãy chọn không ghi nhận để tránh cộng trùng. "
                   + "Nếu đây là giá trị mua mới chưa từng được tính, hãy chọn ghi nhận.",
            FontSize = 14,
            Foreground = Brush.Parse("#263B35"),
            TextWrapping = Avalonia.Media.TextWrapping.Wrap
        });

        content.Children.Add(new TextBlock
        {
            Text = $"File: {preview.TenFile}\nPhiếu đủ điều kiện: {preview.PhieuNhap.Count:N0}\n\n"
                   + "Dù chọn cách nào, phiếu và chi tiết vẫn được lưu để tra cứu. "
                   + "Các phiếu vẫn xuất hiện trong danh sách và báo cáo chi tiết; lựa chọn này chỉ điều khiển "
                   + "việc cộng giá trị vào các chỉ số Tổng mua.",
            FontSize = 12,
            Foreground = Brush.Parse("#52645F"),
            TextWrapping = Avalonia.Media.TextWrapping.Wrap
        });

        var buttons = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
            Spacing = 10,
            Margin = new Avalonia.Thickness(0, 8, 0, 0)
        };

        var includeButton = new Button
        {
            Content = "Ghi nhận vào Tổng mua",
            Padding = new Avalonia.Thickness(16, 10),
            Background = Brush.Parse("#087F6E"),
            Foreground = Brushes.White,
            FontWeight = FontWeight.SemiBold
        };
        includeButton.Click += (_, _) => dialog.Close(true);

        var excludeButton = new Button
        {
            Content = "Không ghi nhận Tổng mua",
            Padding = new Avalonia.Thickness(16, 10),
            Background = Brushes.White,
            Foreground = Brush.Parse("#263B35"),
            BorderBrush = Brush.Parse("#C9DCD6"),
            BorderThickness = new Avalonia.Thickness(1)
        };
        excludeButton.Click += (_, _) => dialog.Close(false);

        buttons.Children.Add(includeButton);
        buttons.Children.Add(excludeButton);
        content.Children.Add(buttons);
        dialog.Content = content;

        return await dialog.ShowDialog<bool?>(OwnerWindow);
    }

    /// <summary>
    /// Tìm kiếm khi người dùng gõ: chống debounce để không gọi database liên tục.
    /// </summary>
    public void TimKiemBaoCaoPhieuNhapTuDong()
    {
        var cts = ThayTheVaHuyCts(ref _baoCaoPhieuNhapSearchCts);
        _ = DebounceBaoCaoPhieuNhapAsync(cts);
    }

    private async Task DebounceBaoCaoPhieuNhapAsync(CancellationTokenSource cts)
    {
        var token = cts.Token;
        try
        {
            await Task.Delay(350, token);

            if (token.IsCancellationRequested)
                return;

            await TimKiemBaoCaoPhieuNhapAsync();
        }
        catch (OperationCanceledException)
        {
            // Người dùng gõ tiếp -> huỷ lần tìm kiếm cũ
        }
        finally
        {
            ThuHoiVaDisposeCts(ref _baoCaoPhieuNhapSearchCts, cts);
        }
    }

    [RelayCommand]
    private async Task BaoCaoPhieuNhapTrangDauAsync()
    {
        BaoCaoPhieuNhapPage = 1;
        await LoadBaoCaoPhieuNhapAsync();
    }

    [RelayCommand]
    private async Task BaoCaoPhieuNhapTrangCuoiAsync()
    {
        BaoCaoPhieuNhapPage = Math.Max(1, BaoCaoPhieuNhapTotalPages);
        await LoadBaoCaoPhieuNhapAsync();
    }

    [RelayCommand]
    private async Task BaoCaoPhieuNhapTrangTruocAsync()
    {
        if (BaoCaoPhieuNhapPage > 1)
            BaoCaoPhieuNhapPage--;

        await LoadBaoCaoPhieuNhapAsync();
    }

    [RelayCommand]
    private async Task BaoCaoPhieuNhapTrangSauAsync()
    {
        if (BaoCaoPhieuNhapPage < BaoCaoPhieuNhapTotalPages)
            BaoCaoPhieuNhapPage++;

        await LoadBaoCaoPhieuNhapAsync();
    }

    /// <summary>
    /// Mở cửa sổ xem chi tiết một phiếu nhập trong báo cáo (chỉ đọc).
    /// Truy vấn lại đầy đủ header + dòng hàng theo khoá chính phieu_nhap_hang.id,
    /// không sửa/xóa. Nếu phiếu không còn trong database thì báo rõ cho người dùng.
    /// </summary>
    /// <summary>
    /// Hiển thị cửa sổ chi tiết của một phiếu nhập hàng theo id phiếu trong database.
    /// Dữ liệu được nạp trực tiếp từ cơ sở dữ liệu, đảm bảo chính xác tuyệt đối (Issue #112).
    /// </summary>
    public async Task HienThiChiTietPhieuNhapAsync(uint phieuNhapId, string? maPhieu = null)
    {
        if (phieuNhapId == 0 || OwnerWindow is null)
            return;

        if (!CanViewPurchaseDetail && !CanViewPurchases)
        {
            await KiemTraQuyenAsync(PermissionKeys.PurchasesDetail, "Bạn không có quyền xem chi tiết phiếu nhập hàng.");
            return;
        }

        try
        {
            var detail = await _db.GetPhieuNhapHangDetailAsync(phieuNhapId);

            if (detail is null)
            {
                StatusMessage = string.IsNullOrWhiteSpace(maPhieu)
                    ? "Không tìm thấy phiếu nhập trong database."
                    : $"Không tìm thấy phiếu nhập {maPhieu} trong database.";
                return;
            }

            var window = new PhieuNhapDetailWindow(
                detail,
                ThanhToanTuChiTietPhieuNhapAsync,
                ChinhSuaTuChiTietPhieuNhapAsync,
                HuyTuChiTietPhieuNhapAsync,
                KhoiPhucTuChiTietPhieuNhapAsync,
                MuaLaiTuChiTietPhieuNhapAsync,
                LayThongTinTiemChoHoaDonAsync);
            await window.ShowDialog(OwnerWindow);
        }
        catch (Exception ex)
        {
            StatusMessage = string.IsNullOrWhiteSpace(maPhieu)
                ? $"Không mở được chi tiết phiếu nhập: {ex.Message}"
                : $"Không mở được chi tiết phiếu nhập {maPhieu}: {ex.Message}";

            SafeLog.WriteError("Loi xem chi tiet phieu nhap", ex);
        }
    }

    [RelayCommand]
    private async Task XemChiTietPhieuNhapAsync(PhieuNhapHang? item)
    {
        if (item is null || item.Id == 0)
            return;

        await HienThiChiTietPhieuNhapAsync(item.Id, item.MaPhieuNhap);
    }

    /// <summary>
    /// In lại một phiếu nhập đã lưu: đọc đầy đủ chi tiết + thông tin tiệm, dựng
    /// file HTML tạm rồi mở bằng trình duyệt mặc định để người dùng Ctrl+P.
    /// Chỉ đọc dữ liệu, không sửa/xóa phiếu.
    /// </summary>
    [RelayCommand]
    private async Task InPhieuNhapAsync(PhieuNhapHang? item)
    {
        if (item is null || item.Id == 0)
            return;

        if (!await KiemTraQuyenAsync(PermissionKeys.PurchasesPrint, "Bạn không có quyền in phiếu nhập hàng."))
            return;

        var maPhieu = item.MaPhieuNhap;

        try
        {
            var detail = await _db.GetPhieuNhapHangDetailAsync(item.Id);

            if (detail is null)
            {
                StatusMessage = string.IsNullOrWhiteSpace(maPhieu)
                    ? "Không tìm thấy phiếu nhập trong database."
                    : $"Không tìm thấy phiếu nhập {maPhieu} trong database.";
                return;
            }

            var tiem = await LayThongTinTiemChoHoaDonAsync();
            var duongDan = PhieuNhapPrintService.LuuFileTam(detail, tiem);

            Process.Start(new ProcessStartInfo
            {
                FileName = duongDan,
                UseShellExecute = true
            });

            StatusMessage = string.IsNullOrWhiteSpace(maPhieu)
                ? "Đã mở bản in phiếu nhập."
                : $"Đã mở bản in phiếu nhập {maPhieu}.";
        }
        catch (Exception ex)
        {
            StatusMessage = string.IsNullOrWhiteSpace(maPhieu)
                ? $"Không in được phiếu nhập: {ex.Message}"
                : $"Không in được phiếu nhập {maPhieu}: {ex.Message}";

            SafeLog.WriteError("Loi in phieu nhap", ex);
        }
    }

    [RelayCommand]
    private async Task MoGiaoDienNhapHangTuBaoCaoAsync()
    {
        if (!await KiemTraQuyenAsync(PermissionKeys.PurchasesCreate, "Bạn không có quyền lập phiếu nhập hàng."))
        {
            return;
        }
        // Nút "+ Nhập hàng" trong danh sách Phiếu nhập hàng: chuyển sang màn lập phiếu nhập hàng
        await MoGiaoDienNhapHangAsync();
    }

    // ============================================================
    // PHIẾU NHẬP HÀNG
    // ============================================================

    public ObservableCollection<ChiTietPhieuNhapHang> PhieuNhapItems { get; } = new();
    public ObservableCollection<SanPham> PhieuNhapProductSuggestions { get; } = new();
    public ObservableCollection<NhaCungCap> PhieuNhapSupplierSuggestions { get; } = new();
    public ObservableCollection<ProductOption> PhieuNhapDonViTinhOptions { get; } = new();

    [ObservableProperty] private bool isNhapHangFormVisible;
    [ObservableProperty] private string importProductSearch = "";
    [ObservableProperty] private int phieuNhapSearchSelectedIndex = -1;
    [ObservableProperty] private bool isPhieuNhapSuggestionsClosed;
    [ObservableProperty] private string importSupplierSearch = "";
    [ObservableProperty] private int phieuNhapSupplierSelectedIndex = -1;
    [ObservableProperty] private bool isPhieuNhapSupplierSuggestionsClosed;
    [ObservableProperty] private bool isSearchingPhieuNhapSuppliers;
    [ObservableProperty] private ProductOption? selectedPhieuNhapNhom;
    [ObservableProperty] private bool isSearchingPhieuNhapProducts;

    /// <summary>
    /// Từ khóa tìm kiếm sản phẩm nhập hàng thực tế đang hiển thị, bao gồm cả chuỗi composition/preedit
    /// tiếng Việt khi đang gõ bằng IME chưa nhấn Space.
    /// </summary>
    public string EffectiveImportProductSearchKeyword =>
        !string.IsNullOrEmpty(_importProductSearchCompositionText)
            ? _importProductSearchCompositionText
            : ImportProductSearch;

    public string EffectiveImportSupplierSearchKeyword =>
        !string.IsNullOrEmpty(_importSupplierSearchCompositionText)
            ? _importSupplierSearchCompositionText
            : ImportSupplierSearch;

    partial void OnImportProductSearchChanged(string value)
    {
        var current = value ?? string.Empty;
        _importProductSearchCompositionText = string.Empty;
        if (string.IsNullOrWhiteSpace(current))
        {
            HuyTimKiemSanPhamNhap();
            IsSearchingPhieuNhapProducts = false;
            PhieuNhapProductSuggestions.Clear();
            _phieuNhapKeywordDaTim = string.Empty;
            _lastScheduledImportProductSearchKeyword = string.Empty;
            PhieuNhapSearchSelectedIndex = -1;
        }

        OnPropertyChanged(nameof(EffectiveImportProductSearchKeyword));
        OnPropertyChanged(nameof(HasPhieuNhapSuggestions));
        OnPropertyChanged(nameof(HienThiGoiYPhieuNhap));
        OnPropertyChanged(nameof(HienThiThongBaoKhongTimThayNhapHang));
        OnPropertyChanged(nameof(PhieuNhapSelectedProduct));

        if (!string.IsNullOrWhiteSpace(current)
            && string.Equals(_lastScheduledImportProductSearchKeyword, current, StringComparison.Ordinal))
        {
            return;
        }

        _lastScheduledImportProductSearchKeyword = current;
        _ = TimKiemSanPhamNhapAsync(current);
    }

    public void XuLyThayDoiTuKhoaTimKiemNhapHang(string text)
    {
        var current = text ?? string.Empty;
        _importProductSearchCompositionText = current;

        if (string.IsNullOrWhiteSpace(current))
        {
            HuyTimKiemSanPhamNhap();
            IsSearchingPhieuNhapProducts = false;
            PhieuNhapProductSuggestions.Clear();
            _phieuNhapKeywordDaTim = string.Empty;
            _lastScheduledImportProductSearchKeyword = string.Empty;
            PhieuNhapSearchSelectedIndex = -1;
        }

        OnPropertyChanged(nameof(EffectiveImportProductSearchKeyword));
        OnPropertyChanged(nameof(HasPhieuNhapSuggestions));
        OnPropertyChanged(nameof(HienThiGoiYPhieuNhap));
        OnPropertyChanged(nameof(HienThiThongBaoKhongTimThayNhapHang));
        OnPropertyChanged(nameof(PhieuNhapSelectedProduct));

        if (!string.IsNullOrWhiteSpace(current)
            && string.Equals(_lastScheduledImportProductSearchKeyword, current, StringComparison.Ordinal))
        {
            return;
        }

        _lastScheduledImportProductSearchKeyword = current;
        _ = TimKiemSanPhamNhapAsync(current);
    }

    partial void OnSelectedPhieuNhapNhomChanged(ProductOption? value)
    {
        if (!string.IsNullOrWhiteSpace(EffectiveImportProductSearchKeyword))
        {
            _ = TimKiemSanPhamNhapNgayAsync(EffectiveImportProductSearchKeyword);
        }
    }

    partial void OnPhieuNhapSearchSelectedIndexChanged(int value) =>
        OnPropertyChanged(nameof(PhieuNhapSelectedProduct));

    partial void OnIsPhieuNhapSuggestionsClosedChanged(bool value)
    {
        OnPropertyChanged(nameof(HienThiGoiYPhieuNhap));
        OnPropertyChanged(nameof(HienThiThongBaoKhongTimThayNhapHang));
    }

    partial void OnIsSearchingPhieuNhapProductsChanged(bool value)
    {
        OnPropertyChanged(nameof(HienThiThongBaoKhongTimThayNhapHang));
    }

    partial void OnPhieuNhapSupplierSelectedIndexChanged(int value) =>
        OnPropertyChanged(nameof(PhieuNhapSelectedSupplier));

    partial void OnIsPhieuNhapSupplierSuggestionsClosedChanged(bool value)
    {
        OnPropertyChanged(nameof(HasPhieuNhapSupplierSuggestions));
        OnPropertyChanged(nameof(HienThiThongBaoKhongTimThayNhaCungCap));
    }

    partial void OnImportSupplierSearchChanged(string value)
    {
        _importSupplierSearchCompositionText = string.Empty;
        OnPropertyChanged(nameof(EffectiveImportSupplierSearchKeyword));
        OnPropertyChanged(nameof(HienThiThongBaoKhongTimThayNhaCungCap));
    }

    public void XuLyThayDoiTuKhoaTimKiemNhaCungCapNhap(string text)
    {
        var current = text ?? string.Empty;
        if (string.Equals(EffectiveImportSupplierSearchKeyword, current, StringComparison.Ordinal))
            return;

        _importSupplierSearchCompositionText = current;
        OnPropertyChanged(nameof(EffectiveImportSupplierSearchKeyword));
        OnPropertyChanged(nameof(HienThiThongBaoKhongTimThayNhaCungCap));

        _ = TimKiemNhaCungCapNhapCoreAsync(null, coDoTre: true);
    }

    partial void OnIsSearchingPhieuNhapSuppliersChanged(bool value) =>
        OnPropertyChanged(nameof(HienThiThongBaoKhongTimThayNhaCungCap));
    [ObservableProperty] private string phieuNhapMa = "";
    [ObservableProperty] private string phieuNhapSoHoaDonDauVao = "";
    [ObservableProperty] private DateTimeOffset? phieuNhapNgayHoaDonDauVao;
    [ObservableProperty] private string phieuNhapTenNguoiGiaoHang = "";
    [ObservableProperty] private string phieuNhapSdtNguoiGiaoHang = "";
    public ObservableCollection<ChungTuItemModel> PhieuNhapChungTus { get; } = new();
    public bool CoPhieuNhapChungTu => PhieuNhapChungTus.Count > 0;
    [ObservableProperty] private string phieuNhapGhiChu = "";
    [ObservableProperty] private string phieuNhapNhanVien = "";
    [ObservableProperty] private NhaCungCap? selectedPhieuNhapNcc;
    [ObservableProperty] private DateTime? phieuNhapNgayNhap = DateTime.Now;
    [ObservableProperty] private decimal phieuNhapTongTienHang;
    [ObservableProperty] private decimal phieuNhapChiPhiKhac;
    [ObservableProperty] private decimal phieuNhapTongTienNhap;
    [ObservableProperty] private decimal phieuNhapDaThanhToan;
    [ObservableProperty] private string phieuNhapPhuongThuc = "Tiền mặt";
    public IReadOnlyList<string> PhieuNhapPhuongThucOptions { get; } = ["Tiền mặt", "Chuyển khoản"];

    [ObservableProperty] private bool isSavingPhieuNhap;

    /// <summary>Ngày nhập luôn dùng kiểu DateTime vì cột thoi_gian_nhap trong database là DATETIME.</summary>
    [ObservableProperty] private bool isPhieuNhapCalendarOpen;

    private uint _phieuNhapId;

    public string PhieuNhapTongTienHangText => PhieuNhapTongTienHang.ToString("N0", CultureInfo.GetCultureInfo("vi-VN"));

    public string PhieuNhapTongTienNhapText => PhieuNhapTongTienNhap.ToString("N0", CultureInfo.GetCultureInfo("vi-VN"));

    /// <summary>
    /// Nội dung người dùng nhập trực tiếp trong ô Ngày nhập.
    /// Chỉ được chuyển thành <see cref="PhieuNhapNgayNhap"/> khi rời ô / nhấn Enter / lưu phiếu,
    /// nhờ vậy không bị tự đổi giá trị khi người dùng đang gõ dở.
    /// </summary>
    private string _phieuNhapNgayNhapText =
        DateTime.Now.ToString(NgayNhapInput.DinhDangHienThi, CultureInfo.InvariantCulture);

    public string PhieuNhapNgayNhapText
    {
        get => _phieuNhapNgayNhapText;
        set => SetProperty(ref _phieuNhapNgayNhapText, value);
    }

    /// <summary>
    /// Đồng bộ với Calendar popup: chỉ thay đổi phần ngày/tháng/năm,
    /// bảo toàn nguyên vẹn giờ và phút hiện có của phiếu nhập.
    /// </summary>
    public DateTime? PhieuNhapNgayNhapDateOnly
    {
        get => PhieuNhapNgayNhap?.Date;
        set
        {
            if (value.HasValue)
            {
                var currentTime = PhieuNhapNgayNhap?.TimeOfDay ?? DateTime.Now.TimeOfDay;
                PhieuNhapNgayNhap = value.Value.Date + currentTime;
            }
            IsPhieuNhapCalendarOpen = false;
        }
    }

    /// <summary>
    /// Đọc chuỗi người dùng gõ trong ô Ngày nhập và cập nhật giá trị thật.
    /// Trả về false nếu chuỗi sai định dạng; khi đó giữ nguyên ngày cũ và
    /// giữ nguyên nội dung ô để người dùng sửa lại (không tự ghi đè).
    /// </summary>
    public bool KiemTraVaCapNhatPhieuNhapNgayNhapTuText()
    {
        if (PhieuNhapNgayNhap is null)
        {
            StatusMessage = "Ngày nhập không hợp lệ. Vui lòng nhập theo định dạng dd/MM/yyyy HH:mm.";
            return false;
        }

        var text = (PhieuNhapNgayNhapText ?? string.Empty).Trim();
        if (text.Length > 0)
        {
            if (!NgayNhapInput.TryParse(text, PhieuNhapNgayNhap, out var ngayGio))
            {
                StatusMessage = "Ngày nhập không hợp lệ. Vui lòng nhập theo định dạng dd/MM/yyyy HH:mm.";
                return false;
            }

            if (PhieuNhapNgayNhap != ngayGio)
            {
                PhieuNhapNgayNhap = ngayGio;
            }
        }

        return true;
    }

    private void CapNhatTextPhieuNhapNgayNhap()
    {
        var text = NgayNhapInput.Format(PhieuNhapNgayNhap);

        if (_phieuNhapNgayNhapText != text)
        {
            _phieuNhapNgayNhapText = text;
            OnPropertyChanged(nameof(PhieuNhapNgayNhapText));
        }
        OnPropertyChanged(nameof(PhieuNhapNgayNhapDateOnly));
    }

    /// <summary>Công nợ còn phải trả cho nhà cung cấp, khớp với cột con_no trong database.</summary>
    public decimal PhieuNhapConNo => Math.Max(0, PhieuNhapTongTienNhap - PhieuNhapDaThanhToan);

    public string PhieuNhapConNoText => PhieuNhapConNo.ToString("N0", CultureInfo.GetCultureInfo("vi-VN"));

    /// <summary>Hiển thị giải thích nguồn quỹ chi trả tương ứng với số tiền và phương thức chọn.</summary>
    public string PhieuNhapNguonQuyText
    {
        get
        {
            if (PhieuNhapDaThanhToan <= 0)
                return "Chưa thanh toán (toàn bộ tính vào công nợ nhà cung cấp)";

            return PhieuNhapPhuongThuc == "Chuyển khoản"
                ? "💡 Chi từ Tài khoản ngân hàng (tự động ghi sổ quỹ)"
                : "💡 Chi từ Quỹ tiền mặt (tự động ghi sổ quỹ)";
        }
    }

    public bool HasPhieuNhapItems => PhieuNhapItems.Count > 0;

    public bool IsPhieuNhapEmpty => PhieuNhapItems.Count == 0;

    public bool HasPhieuNhapSuggestions => PhieuNhapProductSuggestions.Count > 0;

    public SanPham? PhieuNhapSelectedProduct =>
        PhieuNhapSearchSelectedIndex >= 0 && PhieuNhapSearchSelectedIndex < PhieuNhapProductSuggestions.Count
            ? PhieuNhapProductSuggestions[PhieuNhapSearchSelectedIndex]
            : null;

    public bool HienThiGoiYPhieuNhap =>
        !IsPhieuNhapSuggestionsClosed
        && !string.IsNullOrWhiteSpace(EffectiveImportProductSearchKeyword)
        && PhieuNhapProductSuggestions.Count > 0;

    public bool HienThiThongBaoKhongTimThayNhapHang =>
        !IsSearchingPhieuNhapProducts
        && !IsPhieuNhapSuggestionsClosed
        && PhieuNhapProductSuggestions.Count == 0
        && !string.IsNullOrWhiteSpace(EffectiveImportProductSearchKeyword);

    public bool KetQuaGoiYNhapKhopTuKhoa(string? keyword) =>
        string.Equals(_phieuNhapKeywordDaTim, (keyword ?? "").Trim(), StringComparison.OrdinalIgnoreCase);

    public void DiChuyenChonPhieuNhap(int delta)
    {
        if (PhieuNhapProductSuggestions.Count == 0)
            return;

        var current = PhieuNhapSearchSelectedIndex;
        if (current < 0)
            current = delta > 0 ? -1 : PhieuNhapProductSuggestions.Count;

        PhieuNhapSearchSelectedIndex = Math.Clamp(current + delta, 0, PhieuNhapProductSuggestions.Count - 1);
        IsPhieuNhapSuggestionsClosed = false;
    }

    public void DongGoiYPhieuNhap()
    {
        IsPhieuNhapSuggestionsClosed = true;
        PhieuNhapSearchSelectedIndex = -1;
    }

    public void MoLaiGoiYPhieuNhap()
    {
        IsPhieuNhapSuggestionsClosed = false;
        if (PhieuNhapSearchSelectedIndex < 0 && PhieuNhapProductSuggestions.Count > 0)
            PhieuNhapSearchSelectedIndex = 0;
    }

    public void HuyTimKiemSanPhamNhap() => HuyTruongCts(ref _phieuNhapProductSearchCts);

    public bool HasPhieuNhapSupplierSuggestions =>
        !IsPhieuNhapSupplierSuggestionsClosed && PhieuNhapSupplierSuggestions.Count > 0;

    public bool HienThiGoiYNhaCungCap => HasPhieuNhapSupplierSuggestions;

    public bool HienThiThongBaoKhongTimThayNhaCungCap =>
        !IsSearchingPhieuNhapSuppliers
        && !IsPhieuNhapSupplierSuggestionsClosed
        && !string.IsNullOrWhiteSpace(EffectiveImportSupplierSearchKeyword)
        && PhieuNhapSupplierSuggestions.Count == 0
        && !DaChonNhaCungCapNhap;

    public NhaCungCap? PhieuNhapSelectedSupplier =>
        PhieuNhapSupplierSelectedIndex >= 0
        && PhieuNhapSupplierSelectedIndex < PhieuNhapSupplierSuggestions.Count
            ? PhieuNhapSupplierSuggestions[PhieuNhapSupplierSelectedIndex]
            : null;

    private NhaCungCap? _lastConfirmedPhieuNhapNcc;

    public void DiChuyenChonNhaCungCap(int delta)
    {
        if (PhieuNhapSupplierSuggestions.Count == 0)
            return;

        var current = PhieuNhapSupplierSelectedIndex;
        if (current < 0)
            current = delta > 0 ? -1 : PhieuNhapSupplierSuggestions.Count;

        PhieuNhapSupplierSelectedIndex =
            Math.Clamp(current + delta, 0, PhieuNhapSupplierSuggestions.Count - 1);
        IsPhieuNhapSupplierSuggestionsClosed = false;
        OnPropertyChanged(nameof(PhieuNhapSelectedSupplier));
    }

    public void DongGoiYNhaCungCap()
    {
        HuyTruongCts(ref _phieuNhapSupplierSearchCts);
        IsPhieuNhapSupplierSuggestionsClosed = true;
        PhieuNhapSupplierSelectedIndex = -1;
        if (_lastConfirmedPhieuNhapNcc is not null)
        {
            SelectedPhieuNhapNcc = _lastConfirmedPhieuNhapNcc;
            ImportSupplierSearch = _lastConfirmedPhieuNhapNcc.TenNhaCungCap;
        }
        else
        {
            SelectedPhieuNhapNcc = null;
            ImportSupplierSearch = string.Empty;
        }
        PhieuNhapSupplierSuggestions.Clear();
        OnPropertyChanged(nameof(HasPhieuNhapSupplierSuggestions));
        OnPropertyChanged(nameof(HienThiThongBaoKhongTimThayNhaCungCap));
        OnPropertyChanged(nameof(HasSelectedPhieuNhapNcc));
        OnPropertyChanged(nameof(SelectedPhieuNhapNccDiaChiHienThi));
        OnPropertyChanged(nameof(SelectedPhieuNhapNccSdtHienThi));
        OnPropertyChanged(nameof(SelectedPhieuNhapNccMstHienThi));
    }

    [RelayCommand]
    public void BoChonPhieuNhapNcc()
    {
        _lastConfirmedPhieuNhapNcc = null;
        SelectedPhieuNhapNcc = null;
        ImportSupplierSearch = string.Empty;
        PhieuNhapSupplierSuggestions.Clear();
        IsPhieuNhapSupplierSuggestionsClosed = true;
        PhieuNhapSupplierSelectedIndex = -1;
        OnPropertyChanged(nameof(HasPhieuNhapSupplierSuggestions));
        OnPropertyChanged(nameof(HienThiThongBaoKhongTimThayNhaCungCap));
        OnPropertyChanged(nameof(HasSelectedPhieuNhapNcc));
        OnPropertyChanged(nameof(DaChonNhaCungCapNhap));
        OnPropertyChanged(nameof(SelectedPhieuNhapNccDiaChiHienThi));
        OnPropertyChanged(nameof(SelectedPhieuNhapNccSdtHienThi));
        OnPropertyChanged(nameof(SelectedPhieuNhapNccMstHienThi));
    }

    public bool IsNhapHangListVisible => !IsNhapHangFormVisible;

    public bool CanSavePhieuNhap => !IsSavingPhieuNhap;

    partial void OnIsNhapHangFormVisibleChanged(bool value) =>
        OnPropertyChanged(nameof(IsNhapHangListVisible));

    partial void OnPhieuNhapTongTienHangChanged(decimal value)
    {
        RecalculatePhieuNhapTotal();

        OnPropertyChanged(nameof(PhieuNhapTongTienHangText));
        OnPropertyChanged(nameof(PhieuNhapTongTienNhapText));
    }

    partial void OnPhieuNhapTongTienNhapChanged(decimal value)
    {
        OnPropertyChanged(nameof(PhieuNhapTongTienNhapText));
        OnPropertyChanged(nameof(PhieuNhapConNoText));
    }

    partial void OnPhieuNhapChiPhiKhacChanged(decimal value) => RecalculatePhieuNhapTotal();

    partial void OnPhieuNhapDaThanhToanChanged(decimal value)
    {
        OnPropertyChanged(nameof(PhieuNhapConNoText));
        OnPropertyChanged(nameof(PhieuNhapNguonQuyText));
    }

    partial void OnPhieuNhapPhuongThucChanged(string value) =>
        OnPropertyChanged(nameof(PhieuNhapNguonQuyText));

    partial void OnIsSavingPhieuNhapChanged(bool value) => OnPropertyChanged(nameof(CanSavePhieuNhap));

    partial void OnPhieuNhapNgayNhapChanged(DateTime? value)
    {
        CapNhatTextPhieuNhapNgayNhap();
        IsPhieuNhapCalendarOpen = false;
    }

    [RelayCommand]
    private void MoLichPhieuNhap() => IsPhieuNhapCalendarOpen = !IsPhieuNhapCalendarOpen;

    private void RecalculatePhieuNhapTotal()
    {
        PhieuNhapTongTienNhap = PhieuNhapTongTienHang + PhieuNhapChiPhiKhac;
    }

    private async Task LoadPhieuNhapDonViTinhOptionsAsync()
    {
        try
        {
            var units = await _db.GetDonViTinhAsync();
            PhieuNhapDonViTinhOptions.Clear();
            foreach (var unit in units)
                PhieuNhapDonViTinhOptions.Add(unit);
        }
        catch (Exception ex)
        {
            SafeLog.WriteError("Loi tai danh sach don vi tinh cho phieu nhap", ex);
        }
    }

    [RelayCommand]
    private async Task ThemDonViTinhPhieuNhapAsync(ChiTietPhieuNhapHang? item)
    {
        if (OwnerWindow is null)
            return;

        try
        {
            var tenDvt = await QuickOptionEditorWindow.ShowAsync(
                OwnerWindow,
                "Thêm đơn vị tính mới",
                "Tên đơn vị tính *",
                "Ví dụ: Bó, Cành, Chậu, Cây, Giỏ, Lẵng, Bình...");

            if (string.IsNullOrWhiteSpace(tenDvt))
                return;

            var newOption = await _db.ThemDonViTinhAsync(tenDvt);

            var existing = PhieuNhapDonViTinhOptions.FirstOrDefault(x => x.Id == newOption.Id);
            if (existing is null)
            {
                var insertIndex = 0;
                while (insertIndex < PhieuNhapDonViTinhOptions.Count &&
                       string.Compare(
                           PhieuNhapDonViTinhOptions[insertIndex].Name,
                           newOption.Name,
                           StringComparison.CurrentCultureIgnoreCase) < 0)
                {
                    insertIndex++;
                }

                PhieuNhapDonViTinhOptions.Insert(insertIndex, newOption);
                existing = newOption;
            }

            if (item is not null)
                item.SelectedDonViTinh = existing;

            StatusMessage = $"Đã thêm và chọn đơn vị tính \"{existing.Name}\"";
        }
        catch (Exception ex)
        {
            StatusMessage = "Không thể thêm đơn vị tính: " + ex.Message;
            await NotificationWindow.ShowErrorAsync(
                "Không thể thêm đơn vị tính: " + ex.Message,
                owner: OwnerWindow);
        }
    }

    private bool _phieuNhapDaKhoiTao;

    public bool CoDuLieuPhieuNhapDangSoan =>
        PhieuNhapItems.Count > 0
        || SelectedPhieuNhapNcc is not null
        || !string.IsNullOrWhiteSpace(PhieuNhapSoHoaDonDauVao)
        || !string.IsNullOrWhiteSpace(PhieuNhapGhiChu)
        || PhieuNhapChiPhiKhac > 0
        || PhieuNhapDaThanhToan > 0;

    [RelayCommand]
    private async Task MoPhieuNhapHangAsync()
    {
        if (!await KiemTraQuyenAsync(PermissionKeys.PurchasesCreate, "Bạn không có quyền tạo phiếu nhập hàng."))
        {
            return;
        }

        IsSalesPanelVisible = false;
        IsNhapHangFormVisible = true;

        await EnsurePhieuNhapSessionAsync();
        if (!string.IsNullOrWhiteSpace(EffectiveImportProductSearchKeyword))
        {
            await TimKiemSanPhamNhapNgayAsync(EffectiveImportProductSearchKeyword);
        }
        else
        {
            PhieuNhapProductSuggestions.Clear();
            PhieuNhapSearchSelectedIndex = -1;
            OnPropertyChanged(nameof(HasPhieuNhapSuggestions));
            OnPropertyChanged(nameof(HienThiGoiYPhieuNhap));
            OnPropertyChanged(nameof(HienThiThongBaoKhongTimThayNhapHang));
        }
    }

    /// <summary>
    /// Khởi tạo một phiếu nhập mới hoàn toàn: xóa dữ liệu cũ, đặt lại ngày nhập và sinh mã phiếu mới.
    /// Chỉ gọi lần đầu mở màn hoặc sau khi hoàn thành/reset phiếu nhập.
    /// </summary>
    private async Task KhoiTaoPhieuNhapMoiAsync()
    {
        IsNhapHangFormVisible = true;
        _phieuNhapDaKhoiTao = true;

        _phieuNhapId = 0;

        BoDangKyPhieuNhapItems();

        PhieuNhapItems.Clear();
        PhieuNhapProductSuggestions.Clear();
        PhieuNhapSupplierSuggestions.Clear();
        HuyTruongCts(ref _phieuNhapSupplierSearchCts);
        IsPhieuNhapSupplierSuggestionsClosed = true;
        PhieuNhapSupplierSelectedIndex = -1;
        HuyTimKiemSanPhamNhap();
        _phieuNhapKeywordDaTim = string.Empty;
        _lastScheduledImportProductSearchKeyword = string.Empty;
        PhieuNhapSearchSelectedIndex = -1;
        IsPhieuNhapSuggestionsClosed = false;
        OnPropertyChanged(nameof(HasPhieuNhapSupplierSuggestions));
        PhieuNhapSoHoaDonDauVao = "";
        PhieuNhapNgayHoaDonDauVao = null;
        PhieuNhapTenNguoiGiaoHang = "";
        PhieuNhapSdtNguoiGiaoHang = "";
        PhieuNhapChungTus.Clear();
        OnPropertyChanged(nameof(CoPhieuNhapChungTu));
        PhieuNhapGhiChu = "";
        PhieuNhapChiPhiKhac = 0;
        PhieuNhapDaThanhToan = 0;
        PhieuNhapPhuongThuc = "Tiền mặt";
        ImportProductSearch = "";
        _importProductSearchCompositionText = string.Empty;
        ImportSupplierSearch = "";
        _importSupplierSearchCompositionText = string.Empty;
        SelectedPhieuNhapNcc = null;
        _lastConfirmedPhieuNhapNcc = null;

        PhieuNhapNhanVien = Session.CurrentUser?.HoTen ?? "Chưa đăng nhập";
        PhieuNhapNgayNhap = DateTime.Now;

        try
        {
            PhieuNhapMa = await _db.TaoMaPhieuNhapMoiAsync();
        }
        catch (Exception ex)
        {
            // Không nuốt lỗi: in ra console/debug để thấy đúng lỗi SQL/connection.
            // Tuyệt đối không gán chuỗi tạm vào PhieuNhapMa vì màn hình sẽ lưu
            // thẳng giá trị này xuống phieu_nhap_hang (làm hỏng dữ liệu mã phiếu).
            Console.WriteLine("========== LỖI TẠO MÃ PHIẾU NHẬP ==========");
            Console.WriteLine(ex.ToString());
            Console.WriteLine("==========================================");

            PhieuNhapMa = "";
            StatusMessage =
                "Không thể tạo mã phiếu nhập tự động: " + ex.Message
                + " (xem console để biết chi tiết lỗi SQL/kết nối)";
        }

        RecalculatePhieuNhapTongTienHang();

        await LoadPhieuNhapDonViTinhOptionsAsync();
        if (!string.IsNullOrWhiteSpace(EffectiveImportProductSearchKeyword))
        {
            await TimKiemSanPhamNhapNgayAsync(EffectiveImportProductSearchKeyword);
        }
        else
        {
            PhieuNhapProductSuggestions.Clear();
            PhieuNhapSearchSelectedIndex = -1;
            OnPropertyChanged(nameof(HasPhieuNhapSuggestions));
            OnPropertyChanged(nameof(HienThiGoiYPhieuNhap));
            OnPropertyChanged(nameof(HienThiThongBaoKhongTimThayNhapHang));
        }
    }

    [RelayCommand]
    private async Task MoGiaoDienNhapHangAsync()
    {
        // Nút "Nhập hàng" truy cập nhanh và nút "＋ Nhập hàng" đều chuyển thẳng đến
        // màn hình Lập phiếu nhập hàng nên bắt buộc kiểm tra quyền tạo phiếu nhập (PurchasesCreate).
        if (!await KiemTraQuyenAsync(PermissionKeys.PurchasesCreate, "Bạn không có quyền lập phiếu nhập hàng."))
        {
            return;
        }

        IsSalesPanelVisible = false;

        // Nếu đang đứng ở màn Nhập hàng thì SelectedMenu không đổi,
        // LoadSelectedSectionAsync sẽ không chạy nên gọi MoPhieuNhapHangAsync() trực tiếp
        // (hàm này vẫn giữ nguyên dữ liệu phiếu nháp đang thao tác).
        if (SelectedMenu == "Nhập hàng")
        {
            await MoPhieuNhapHangAsync();
            return;
        }

        // SelectedMenu đổi => case "Nhập hàng" trong LoadSelectedSectionAsync gọi
        // MoPhieuNhapHangAsync() giúp, không gọi ở đây để tránh chạy 2 lần.
        SelectedMenu = "Nhập hàng";
    }

    [RelayCommand]
    private void QuayLaiDanhSachPhieuNhap()
    {
        if (!CanViewPurchases)
        {
            StatusMessage = "Bạn không có quyền xem danh sách phiếu nhập hàng.";
            return;
        }

        ChonMenu("Phiếu nhập hàng");
    }

    private void BoDangKyPhieuNhapItems()
    {
        foreach (var item in PhieuNhapItems)
            item.PropertyChanged -= ChiTietPhieuNhapHang_OnPropertyChanged;
    }

    [RelayCommand]
    public async Task TimKiemSanPhamNhapAsync(string? keyword = null)
    {
        await ThucHienTimKiemSanPhamNhapAsync(keyword, debounceMs: 250);
    }

    /// <summary>Tìm ngay, bỏ qua debounce, dùng khi nhấn Enter hoặc bấm nút Tìm trong ô tìm hàng nhập.</summary>
    [RelayCommand]
    public async Task TimKiemSanPhamNhapNgayAsync(string? keyword = null)
    {
        await ThucHienTimKiemSanPhamNhapAsync(keyword, debounceMs: 0);
    }

    private async Task ThucHienTimKiemSanPhamNhapAsync(string? keyword, int debounceMs)
    {
        var seq = Interlocked.Increment(ref _phieuNhapProductSearchSeq);

        // Mỗi từ khóa mới (kể cả xóa ô tìm kiếm) hủy an toàn lượt tìm trước đó.
        HuyTimKiemSanPhamNhap();

        var search = (keyword ?? EffectiveImportProductSearchKeyword ?? "").Trim();
        if (string.IsNullOrWhiteSpace(search))
        {
            IsSearchingPhieuNhapProducts = false;
            PhieuNhapProductSuggestions.Clear();
            _phieuNhapKeywordDaTim = string.Empty;
            PhieuNhapSearchSelectedIndex = -1;
            OnPropertyChanged(nameof(HasPhieuNhapSuggestions));
            OnPropertyChanged(nameof(HienThiGoiYPhieuNhap));
            OnPropertyChanged(nameof(HienThiThongBaoKhongTimThayNhapHang));
            OnPropertyChanged(nameof(PhieuNhapSelectedProduct));
            return;
        }

        var cts = ThayTheVaHuyCts(ref _phieuNhapProductSearchCts);
        var token = cts.Token;

        try
        {
            if (debounceMs > 0)
            {
                await Task.Delay(debounceMs, token);
                if (token.IsCancellationRequested
                    || seq != Volatile.Read(ref _phieuNhapProductSearchSeq)
                    || IsPhieuNhapSuggestionsClosed)
                    return;
            }

            IsPhieuNhapSuggestionsClosed = false;
            IsSearchingPhieuNhapProducts = true;
            OnPropertyChanged(nameof(HienThiThongBaoKhongTimThayNhapHang));

            var nhomId = SelectedPhieuNhapNhom?.Id > 0 ? (uint?)SelectedPhieuNhapNhom.Id : null;
            var products = await _db.TimKiemSanPhamBanHangAsync(search, nhomId, limit: 100, cancellationToken: token);

            if (token.IsCancellationRequested || seq != Volatile.Read(ref _phieuNhapProductSearchSeq))
                return;

            if (nhomId.HasValue)
            {
                if (nhomId.Value == 999999)
                {
                    products = products.Where(p => p.NhomSanPhamId == null || p.NhomSanPhamId == 0).ToList();
                }
                else
                {
                    products = products.Where(p => p.NhomSanPhamId == nhomId.Value).ToList();
                }
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                products = products
                    .Where(p => ProductSearchHelper.KhopTimKiem(search, p.MaSanPham, p.MaVach, p.TenSanPham))
                    .OrderBy(p => ProductSearchHelper.TinhDiemUuTien(search, p.MaSanPham, p.MaVach, p.TenSanPham))
                    .ThenBy(p => p.TenSanPham)
                    .ToList();
            }

            PhieuNhapProductSuggestions.Clear();
            foreach (var product in products.Take(100))
            {
                PhieuNhapProductSuggestions.Add(product);
            }

            _phieuNhapKeywordDaTim = search;
            PhieuNhapSearchSelectedIndex = PhieuNhapProductSuggestions.Count > 0 ? 0 : -1;
            IsPhieuNhapSuggestionsClosed = false;
            OnPropertyChanged(nameof(HasPhieuNhapSuggestions));
            OnPropertyChanged(nameof(HienThiGoiYPhieuNhap));
            OnPropertyChanged(nameof(HienThiThongBaoKhongTimThayNhapHang));
        }
        catch (OperationCanceledException)
        {
            // Lượt tìm cũ bị hủy do người dùng gõ tiếp từ khóa mới.
        }
        catch (Exception ex)
        {
            if (seq == Volatile.Read(ref _phieuNhapProductSearchSeq))
                SafeLog.WriteError("Loi tim kiem san pham nhap hang", ex);
        }
        finally
        {
            if (seq == Volatile.Read(ref _phieuNhapProductSearchSeq))
            {
                IsSearchingPhieuNhapProducts = false;
                OnPropertyChanged(nameof(HienThiThongBaoKhongTimThayNhapHang));
            }

            ThuHoiVaDisposeCts(ref _phieuNhapProductSearchCts, cts);
        }
    }

    [RelayCommand]
    private void ThemSanPhamVaoPhieuNhap(SanPham? product)
    {
        if (product is null)
            return;

        var existing = PhieuNhapItems
            .FirstOrDefault(item => item.SanPham.Id == product.Id);

        if (existing is not null)
        {
            existing.SoLuong += 1;
            RecalculatePhieuNhapTongTienHang();
            StatusMessage = $"Đã tăng số lượng {product.TenSanPham} lên {existing.SoLuong:N0}";
            return;
        }

        var dongMoi = new ChiTietPhieuNhapHang(product, PhieuNhapDonViTinhOptions);

        // Nghe thay đổi số lượng / giá nhập / giảm giá để tính lại tổng realtime
        dongMoi.PropertyChanged += ChiTietPhieuNhapHang_OnPropertyChanged;

        PhieuNhapItems.Add(dongMoi);

        OnPropertyChanged(nameof(HasPhieuNhapSuggestions));

        RecalculatePhieuNhapTongTienHang();

        StatusMessage = $"Đã thêm {product.TenSanPham} vào phiếu nhập";
    }

    private void ChiTietPhieuNhapHang_OnPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ChiTietPhieuNhapHang.SoLuong)
            or nameof(ChiTietPhieuNhapHang.DonGiaNhap)
            or nameof(ChiTietPhieuNhapHang.GiamGia)
            or nameof(ChiTietPhieuNhapHang.ThanhTien))
        {
            RecalculatePhieuNhapTongTienHang();
        }
    }

    [RelayCommand]
    private void XoaDongPhieuNhap(ChiTietPhieuNhapHang? item)
    {
        if (item is null)
            return;

        item.PropertyChanged -= ChiTietPhieuNhapHang_OnPropertyChanged;

        PhieuNhapItems.Remove(item);

        RecalculatePhieuNhapTongTienHang();
    }

    [RelayCommand]
    private async Task XoaTatPhieuNhapAsync()
    {
        if (PhieuNhapItems.Count == 0)
        {
            StatusMessage = "Phiếu nhập không có dòng hàng nào để xóa.";
            return;
        }

        var soDong = PhieuNhapItems.Count;

        var confirmed = await ShowConfirmationAsync(
            "Xóa tất cả dòng hàng",
            $"Bạn có chắc muốn xóa tất cả hàng hóa trong phiếu nhập? ({soDong} dòng sẽ bị xóa khỏi phiếu, sản phẩm trong database không bị ảnh hưởng)",
            "Xóa tất cả",
            "Hủy");

        if (!confirmed)
        {
            StatusMessage = "Đã hủy xóa tất cả dòng hàng.";
            return;
        }

        BoDangKyPhieuNhapItems();
        PhieuNhapItems.Clear();

        // Tổng tiền hàng = 0, Tổng tiền nhập = Chi phí khác, Còn phải trả = Tổng tiền nhập - Đã thanh toán
        RecalculatePhieuNhapTongTienHang();
        RecalculatePhieuNhapTotal();

        StatusMessage = $"Đã xóa toàn bộ {soDong} dòng hàng khỏi phiếu nhập";
    }

    [RelayCommand]
    private void TangSoLuongNhap(ChiTietPhieuNhapHang? item)
    {
        if (item is null)
            return;

        item.SoLuong += 1;
        RecalculatePhieuNhapTongTienHang();
    }

    [RelayCommand]
    private void GiamSoLuongNhap(ChiTietPhieuNhapHang? item)
    {
        if (item is null)
            return;

        item.SoLuong = Math.Max(0, item.SoLuong - 1);
        RecalculatePhieuNhapTongTienHang();
    }

    public void RecalculatePhieuNhapTongTienHang()
    {
        PhieuNhapTongTienHang = PhieuNhapItems.Sum(item => item.ThanhTien);

        for (var i = 0; i < PhieuNhapItems.Count; i++)
            PhieuNhapItems[i].Index = i + 1;

        OnPropertyChanged(nameof(HasPhieuNhapItems));
        OnPropertyChanged(nameof(IsPhieuNhapEmpty));
    }

    /// <summary>
    /// Ô tìm nhà cung cấp đang chứa đúng tên NCC vừa chọn
    /// thì không cần tìm lại lần nữa.
    /// </summary>
    private bool DaChonNhaCungCapNhap =>
        SelectedPhieuNhapNcc is not null &&
        EffectiveImportSupplierSearchKeyword.Trim()
            .Equals(SelectedPhieuNhapNcc.TenNhaCungCap, StringComparison.OrdinalIgnoreCase);

    [RelayCommand]
    private Task TimKiemNhaCungCapNhapAsync(string? keyword) =>
        TimKiemNhaCungCapNhapCoreAsync(keyword, coDoTre: true);

    /// <summary>Tìm ngay, bỏ qua độ trễ, dùng khi nhấn Enter trong ô nhà cung cấp.</summary>
    public Task TimKiemNhaCungCapNhapNgayAsync(string? keyword = null) =>
        TimKiemNhaCungCapNhapCoreAsync(keyword, coDoTre: false);

    private async Task TimKiemNhaCungCapNhapCoreAsync(string? keyword, bool coDoTre)
    {
        // Không gán đè khi lệnh được gọi không có tham số,
        // nếu không TextBox sẽ bị xoá ngay khi vừa gõ ký tự đầu tiên.
        if (keyword is not null && keyword != ImportSupplierSearch && string.IsNullOrEmpty(_importSupplierSearchCompositionText))
            ImportSupplierSearch = keyword;

        // Người dùng sửa từ khóa khác tên NCC đã chọn thì bỏ lựa chọn cũ,
        // tránh lưu nhầm nhà cung cấp trong khi ô tìm kiếm đã đổi nội dung.
        if (SelectedPhieuNhapNcc is not null && !DaChonNhaCungCapNhap)
            SelectedPhieuNhapNcc = null;

        // Đã chọn xong NCC thì không tìm lại, tránh mở lại danh sách gợi ý.
        if (DaChonNhaCungCapNhap)
        {
            HuyTruongCts(ref _phieuNhapSupplierSearchCts);
            IsPhieuNhapSupplierSuggestionsClosed = true;
            PhieuNhapSupplierSelectedIndex = -1;
            PhieuNhapSupplierSuggestions.Clear();
            OnPropertyChanged(nameof(HasPhieuNhapSupplierSuggestions));
            OnPropertyChanged(nameof(HienThiThongBaoKhongTimThayNhaCungCap));
            return;
        }

        var cts = ThayTheVaHuyCts(ref _phieuNhapSupplierSearchCts);
        var version = ++_phieuNhapSupplierSearchVersion;

        var tuKhoa = keyword ?? EffectiveImportSupplierSearchKeyword;
        IsPhieuNhapSupplierSuggestionsClosed = false;
        PhieuNhapSupplierSelectedIndex = -1;
        IsSearchingPhieuNhapSuppliers = true;

        try
        {
            PhieuNhapSupplierSuggestions.Clear();
            OnPropertyChanged(nameof(HasPhieuNhapSupplierSuggestions));
            OnPropertyChanged(nameof(HienThiThongBaoKhongTimThayNhaCungCap));

            if (string.IsNullOrWhiteSpace(tuKhoa))
                return;

            // Gõ nhanh thì chỉ chờ một nhịp ngắn rồi mới gọi database;
            // mỗi lần gõ mới sẽ huỷ lần tìm trước đó.
            if (coDoTre)
            {
                await Task.Delay(250, cts.Token);
                cts.Token.ThrowIfCancellationRequested();
            }

            var suppliers = await _db.GetNhaCungCapAsync(tuKhoa);

            cts.Token.ThrowIfCancellationRequested();
            if (version != _phieuNhapSupplierSearchVersion
                || IsPhieuNhapSupplierSuggestionsClosed)
                return;

            foreach (var supplier in suppliers.Take(20))
                PhieuNhapSupplierSuggestions.Add(supplier);

            PhieuNhapSupplierSelectedIndex = PhieuNhapSupplierSuggestions.Count > 0 ? 0 : -1;
            OnPropertyChanged(nameof(PhieuNhapSelectedSupplier));
        }
        catch (OperationCanceledException)
        {
            // Lần tìm cũ bị thay thế bởi từ khóa mới.
        }
        catch (Exception ex)
        {
            if (version == _phieuNhapSupplierSearchVersion)
                StatusMessage = "Không thể tìm nhà cung cấp: " + ex.Message;
        }
        finally
        {
            if (version == _phieuNhapSupplierSearchVersion)
            {
                IsSearchingPhieuNhapSuppliers = false;
                OnPropertyChanged(nameof(HasPhieuNhapSupplierSuggestions));
                OnPropertyChanged(nameof(HienThiThongBaoKhongTimThayNhaCungCap));
            }
            ThuHoiVaDisposeCts(ref _phieuNhapSupplierSearchCts, cts);
        }
    }

    [RelayCommand]
    private async Task ChonNhaCungCapNhapAsync(NhaCungCap? supplier)
    {
        if (supplier is null) return;
        try
        {
            var fullNcc = await _db.GetNhaCungCapByIdAsync(supplier.Id);
            SelectedPhieuNhapNcc = fullNcc ?? supplier;
        }
        catch
        {
            SelectedPhieuNhapNcc = supplier;
        }
        _lastConfirmedPhieuNhapNcc = SelectedPhieuNhapNcc;
        _importSupplierSearchCompositionText = string.Empty;
        ImportSupplierSearch = supplier.TenNhaCungCap;
        HuyTruongCts(ref _phieuNhapSupplierSearchCts);
        IsPhieuNhapSupplierSuggestionsClosed = true;
        PhieuNhapSupplierSelectedIndex = -1;
        PhieuNhapSupplierSuggestions.Clear();
        OnPropertyChanged(nameof(HasPhieuNhapSupplierSuggestions));
        OnPropertyChanged(nameof(HienThiThongBaoKhongTimThayNhaCungCap));
        OnPropertyChanged(nameof(HasSelectedPhieuNhapNcc));
        OnPropertyChanged(nameof(SelectedPhieuNhapNccDiaChiHienThi));
        OnPropertyChanged(nameof(SelectedPhieuNhapNccSdtHienThi));
        OnPropertyChanged(nameof(SelectedPhieuNhapNccMstHienThi));
        StatusMessage = $"Đã chọn nhà cung cấp {supplier.TenNhaCungCap}";
    }


    // ============================================================
    // ISSUE #61: ĐÍNH KÈM CHỨNG TỪ PHIẾU NHẬP HÀNG
    // ============================================================

    [RelayCommand]
    private async Task ThemChungTuPhieuNhapAsync()
    {
        if (OwnerWindow is null)
            return;

        try
        {
            var files = await OwnerWindow.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Chọn chứng từ đính kèm (Hóa đơn giấy, biên bản giao nhận, ảnh kho...)",
                AllowMultiple = true,
                FileTypeFilter =
                [
                    new FilePickerFileType("Tài liệu & Hình ảnh (JPG, PNG, PDF)")
                    {
                        Patterns = ["*.jpg", "*.jpeg", "*.png", "*.pdf"]
                    }
                ]
            });

            if (files.Count == 0)
                return;

            var userName = Session.CurrentUser?.HoTen ?? Session.CurrentUser?.TenDangNhap ?? "Hệ thống";
            int addedCount = 0;

            foreach (var file in files)
            {
                var localPath = file.TryGetLocalPath();
                if (string.IsNullOrWhiteSpace(localPath) || !File.Exists(localPath))
                    continue;

                if (!ChungTuStorageService.KiemTraDinhDangVaDungLuong(localPath, out var format, out var error))
                {
                    await NotificationWindow.ShowWarningAsync(error ?? "File không hợp lệ.", "Cảnh báo tệp đính kèm", OwnerWindow);
                    continue;
                }

                var item = await ChungTuStorageService.LuuFileVaoThuMucTamAsync(
                    localPath,
                    "HOA_DON_GIAY",
                    userName);

                PhieuNhapChungTus.Add(item);
                addedCount++;
            }

            if (addedCount > 0)
            {
                OnPropertyChanged(nameof(CoPhieuNhapChungTu));
                SchedulePhieuNhapAutoSave();
                StatusMessage = $"Đã đính kèm {addedCount} chứng từ.";
            }
        }
        catch (Exception ex)
        {
            await NotificationWindow.ShowErrorAsync("Lỗi khi thêm chứng từ: " + ex.Message, "Lỗi đính kèm", OwnerWindow);
        }
    }

    [RelayCommand]
    private void XoaChungTuPhieuNhap(ChungTuItemModel? item)
    {
        if (item is null)
            return;

        PhieuNhapChungTus.Remove(item);
        OnPropertyChanged(nameof(CoPhieuNhapChungTu));
        SchedulePhieuNhapAutoSave();

        // Xóa file tạm
        try
        {
            if (!string.IsNullOrWhiteSpace(item.DuongDanTam) && File.Exists(item.DuongDanTam))
                File.Delete(item.DuongDanTam);
        }
        catch { }
    }

    [RelayCommand]
    private async Task XemChungTuPhieuNhapAsync(ChungTuItemModel? item)
    {
        if (item is null)
            return;

        var path = !string.IsNullOrWhiteSpace(item.DuongDanTam) && File.Exists(item.DuongDanTam)
            ? item.DuongDanTam
            : item.DuongDanNguon;

        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            await NotificationWindow.ShowWarningAsync("Tập tin không tồn tại hoặc đã bị xóa.", "Không tìm thấy file", OwnerWindow);
            return;
        }

        try
        {
            XuatFileHelper.MoFile(path);
        }
        catch (Exception ex)
        {
            await NotificationWindow.ShowErrorAsync("Không thể mở tài liệu: " + ex.Message, "Lỗi mở file", OwnerWindow);
        }
    }
    public bool HasSelectedPhieuNhapNcc => SelectedPhieuNhapNcc is not null && SelectedPhieuNhapNcc.Id > 0;
    public string SelectedPhieuNhapNccDiaChiHienThi =>
        string.IsNullOrWhiteSpace(SelectedPhieuNhapNcc?.DiaChi) ? "Chưa cập nhật" : SelectedPhieuNhapNcc!.DiaChi!;
    public string SelectedPhieuNhapNccSdtHienThi =>
        string.IsNullOrWhiteSpace(SelectedPhieuNhapNcc?.SoDienThoai) ? "Chưa cập nhật" : SelectedPhieuNhapNcc!.SoDienThoai!;
    public string SelectedPhieuNhapNccMstHienThi =>
        string.IsNullOrWhiteSpace(SelectedPhieuNhapNcc?.MaSoThue) ? "Chưa cập nhật" : SelectedPhieuNhapNcc!.MaSoThue!;

    partial void OnSelectedPhieuNhapNccChanged(NhaCungCap? value)
    {
        OnPropertyChanged(nameof(HasSelectedPhieuNhapNcc));
        OnPropertyChanged(nameof(SelectedPhieuNhapNccDiaChiHienThi));
        OnPropertyChanged(nameof(SelectedPhieuNhapNccSdtHienThi));
        OnPropertyChanged(nameof(SelectedPhieuNhapNccMstHienThi));
        OnPropertyChanged(nameof(HienThiThongBaoKhongTimThayNhaCungCap));
    }

    [RelayCommand]
    private async Task ThemNhaCungCapNhapNhanhAsync()
    {
        if (!await KiemTraQuyenAsync(PermissionKeys.SuppliersCreate, "Bạn không có quyền thêm nhà cung cấp."))
        {
            return;
        }
        try
        {
            // Tái sử dụng đúng form thêm nhà cung cấp sẵn có
            var supplier = await HienThiFormThemNhaCungCapAsync();

            if (supplier is null)
                return;

            // Tự động chọn nhà cung cấp vừa thêm cho phiếu nhập
            SelectedPhieuNhapNcc = supplier;
            ImportSupplierSearch = supplier.TenNhaCungCap;
            IsPhieuNhapSupplierSuggestionsClosed = true;
            PhieuNhapSupplierSelectedIndex = -1;
            PhieuNhapSupplierSuggestions.Clear();
            OnPropertyChanged(nameof(HasPhieuNhapSupplierSuggestions));
            OnPropertyChanged(nameof(HienThiThongBaoKhongTimThayNhaCungCap));

            try
            {
                var fullNcc = await _db.GetNhaCungCapByIdAsync(supplier.Id);
                SelectedPhieuNhapNcc = fullNcc ?? supplier;
            }
            catch
            {
                SelectedPhieuNhapNcc = supplier;
            }
            _lastConfirmedPhieuNhapNcc = SelectedPhieuNhapNcc;
            OnPropertyChanged(nameof(HasSelectedPhieuNhapNcc));
            OnPropertyChanged(nameof(SelectedPhieuNhapNccDiaChiHienThi));
            OnPropertyChanged(nameof(SelectedPhieuNhapNccSdtHienThi));
            OnPropertyChanged(nameof(SelectedPhieuNhapNccMstHienThi));
            StatusMessage = $"Đã thêm và chọn nhà cung cấp {supplier.TenNhaCungCap}";
        }
        catch (Exception ex)
        {
            StatusMessage = "Không thể thêm nhà cung cấp: " + ex.Message;
        }
    }

    [RelayCommand]
    private async Task HoanThanhPhieuNhapAsync()
    {
        // Chặn trường hợp bấm Hoàn thành nhiều lần (kể cả khi dialog đang mở).
        if (_dangHoanThanhPhieuNhap || IsSavingPhieuNhap)
            return;

        _dangHoanThanhPhieuNhap = true;
        try
        {
            await HoanThanhPhieuNhapCoreAsync();
        }
        finally
        {
            _dangHoanThanhPhieuNhap = false;
        }
    }

    private async Task HoanThanhPhieuNhapCoreAsync()
    {
        if (!await KiemTraQuyenAsync(PermissionKeys.PurchasesCreate, "Bạn không có quyền lưu phiếu nhập hàng."))
        {
            return;
        }
        if (IsSavingPhieuNhap)
            return;

        // Chốt ô số lượng / giá nhập đang focus trước khi kiểm tra giá nhập bằng 0 và lưu phiếu.
        if (OwnerWindow is MainWindow mainWindow)
            mainWindow.CommitActiveSaleInputs();

        // Cập nhật ngày giờ người dùng vừa gõ trực tiếp (nếu có) trước khi lưu.
        if (!KiemTraVaCapNhatPhieuNhapNgayNhapTuText())
        {
            await BaoLoiLuuPhieuNhapAsync(
                "Ngày nhập không hợp lệ. Vui lòng nhập theo định dạng dd/MM/yyyy HH:mm.");
            return;
        }
        // ------------------------------------------
        // VALIDATE
        // Mọi lỗi nghiệp vụ đều báo qua hộp thoại và GIỮ NGUYÊN form,
        // không bao giờ xóa dữ liệu đang nhập.
        // Mọi lỗi nghiệp vụ đều báo qua hộp thoại và GIỮ NGUYÊN form,
        // không bao giờ xóa dữ liệu đang nhập.
        // ------------------------------------------

        // 1. Phiếu phải có ít nhất 1 hàng hóa
        if (PhieuNhapItems.Count == 0)
        {
            await BaoLoiLuuPhieuNhapAsync("Phiếu nhập chưa có hàng hóa.");
            return;
        }

        // 2. Số lượng mỗi hàng phải > 0
        var dongSoLuongSai = PhieuNhapItems
            .Where(item => item.SanPham.Id != 0 && item.SoLuong <= 0)
            .ToList();

        if (dongSoLuongSai.Count > 0)
        {
            await BaoLoiLuuPhieuNhapAsync(dongSoLuongSai.Count == 1
                ? $"Vui lòng kiểm tra số lượng của hàng \"{dongSoLuongSai[0].SanPham.TenSanPham}\" (phải lớn hơn 0)."
                : $"Vui lòng kiểm tra số lượng hàng hóa: còn {dongSoLuongSai.Count} dòng chưa nhập số lượng.");
            return;
        }

        // 3. Giá nhập phải hợp lệ (không âm)
        var dongGiaSai = PhieuNhapItems
            .Where(item => item.SanPham.Id != 0 && item.DonGiaNhap < 0)
            .ToList();

        if (dongGiaSai.Count > 0)
        {
            await BaoLoiLuuPhieuNhapAsync(dongGiaSai.Count == 1
                ? $"Vui lòng kiểm tra giá nhập của hàng \"{dongGiaSai[0].SanPham.TenSanPham}\"."
                : $"Vui lòng kiểm tra giá nhập: còn {dongGiaSai.Count} dòng có giá nhập không hợp lệ.");
            return;
        }

        // Chỉ lấy những dòng thực sự gắn với một sản phẩm trong database
        var dongHopLe = PhieuNhapItems
            .Where(item => item.SanPham.Id != 0 && item.SoLuong > 0)
            .ToList();

        if (dongHopLe.Count == 0)
        {
            await BaoLoiLuuPhieuNhapAsync("Phiếu nhập chưa có hàng hóa hợp lệ nào để hoàn thành.");
            return;
        }

        // 4. Ngày nhập hợp lệ
        if (PhieuNhapNgayNhap is null)
        {
            await BaoLoiLuuPhieuNhapAsync("Vui lòng chọn ngày nhập.");
            return;
        }

        // 5.1 Kiểm tra định dạng số điện thoại người giao hàng (nếu có nhập)
        if (!string.IsNullOrWhiteSpace(PhieuNhapSdtNguoiGiaoHang))
        {
            var sdtClean = PhieuNhapSdtNguoiGiaoHang.Trim();
            if (sdtClean.Length < 9 || sdtClean.Length > 15 || !System.Text.RegularExpressions.Regex.IsMatch(sdtClean, @"^[0-9\+\-\. ]+$"))
            {
                await BaoLoiLuuPhieuNhapAsync("Số điện thoại người giao hàng không hợp lệ (chỉ chấp nhận chữ số từ 9 - 15 ký tự).");
                return;
            }
        }

        // 6. Mã phiếu: nếu rỗng sẽ được sinh duy nhất tự động khi lưu (nguyên tử trong transaction)

        // 6.1 Cảnh báo giá nhập bằng 0. Người dùng chọn quay lại sửa giá thì DỪNG ở đây
        // (không lưu, giữ nguyên phiếu); chọn bỏ qua thì tiếp tục đúng luồng lưu cũ.
        if (!await XacNhanGiaNhapBangKhongAsync(dongHopLe))
            return;

        var soHangCapNhatDvt = dongHopLe.Count(item => item.DonViTinhIdMoi is > 0);
        var thongBaoDvtConfirm = soHangCapNhatDvt > 0
            ? $"\nĐồng thời cập nhật đơn vị tính cho {soHangCapNhatDvt} mặt hàng vào danh sách hàng hóa."
            : string.Empty;

        var confirmed = await ShowConfirmationAsync(
            "Hoàn thành phiếu nhập",
            $"Tồn kho sẽ được cộng thêm số lượng vừa nhập và giá vốn được cập nhật.{thongBaoDvtConfirm}\nBạn có chắc muốn tiếp tục?",
            "Hoàn thành",
            "Hủy");

        if (!confirmed)
            return;

        IsSavingPhieuNhap = true;

        var tongTienVuaLuu = PhieuNhapTongTienNhapText;
        string maPhieuVuaLuu = PhieuNhapMa;
        uint phieuVuaLuuId = 0;

        try
        {
            var phieu = new PhieuNhapHang
            {
                Id = _phieuNhapId,
                MaPhieuNhap = PhieuNhapMa?.Trim() ?? string.Empty,
                NhaCungCapId = SelectedPhieuNhapNcc?.Id is > 0 ? SelectedPhieuNhapNcc.Id : null,
                TenNhaCungCap = SelectedPhieuNhapNcc?.TenNhaCungCap,
                ThoiGianNhap = PhieuNhapNgayNhap.Value,
                ChiPhiKhac = PhieuNhapChiPhiKhac,
                DaThanhToan = PhieuNhapDaThanhToan,
                PhuongThucThanhToan = PhieuNhapPhuongThuc == "Chuyển khoản" ? "CHUYEN_KHOAN" : "TIEN_MAT",
                GhiChu = PhieuNhapGhiChu,
                SoHoaDonDauVao = PhieuNhapSoHoaDonDauVao,
                NgayHoaDonDauVao = PhieuNhapNgayHoaDonDauVao?.Date,
                TenNguoiGiaoHang = PhieuNhapTenNguoiGiaoHang,
                SdtNguoiGiaoHang = PhieuNhapSdtNguoiGiaoHang
            };

            // Lưu header + chi tiết + tồn kho + giá vốn + ĐVT + công nợ + chứng từ + audit trong MỘT transaction.
            // Service tự rollback toàn bộ nếu bất kỳ bước nào lỗi.
            phieuVuaLuuId = await _db.LuuPhieuNhapHangAsync(phieu, dongHopLe, ActivePhieuNhapTab?.DraftId, PhieuNhapChungTus);
            _phieuNhapId = phieuVuaLuuId;

            maPhieuVuaLuu = phieu.MaPhieuNhap;
            PhieuNhapMa = phieu.MaPhieuNhap;
        }
        catch (Exception ex)
        {
            // Lưu thất bại: KHÔNG reset, KHÔNG chuyển màn hình, giữ nguyên
            // toàn bộ dữ liệu đang nhập để người dùng sửa rồi bấm lại.
            SafeLog.WriteError("Loi luu phieu nhap hang", ex);

            await BaoLoiLuuPhieuNhapAsync(ex.Message);
            return;
        }
        finally
        {
            IsSavingPhieuNhap = false;
        }

        // ---- Đã lưu thành công ----

        // Phiếu vừa lưu phải xuất hiện trong "Báo cáo → Báo cáo phiếu nhập hàng"
        // và "Báo cáo → Báo cáo nhà cung cấp" nên đánh dấu cần tải lại thay vì giữ cache cũ.
        _baoCaoPhieuNhapLoaded = false;
        _baoCaoNhaCungCapLoaded = false;

        // Dashboard thống kê phiếu nhập trong hoạt động gần đây và thống kê kho.
        _ = LamMoiTongQuanNeuDangMoAsync();

        // Tồn kho, giá vốn và đơn vị tính đã đổi -> nạp lại danh sách sản phẩm.
        // Bọc try/catch riêng: nạp lại thất bại không được làm hỏng kết quả
        // đã commit (phiếu vẫn lưu thành công).
        try
        {
            await RefreshProductsAsync();
        }
        catch (Exception ex)
        {
            SafeLog.WriteError("Loi tai lai danh sach san pham sau khi nhap hang", ex);
        }

        // Tải lại dữ liệu nhà cung cấp (công nợ, tổng mua, thanh toán)
        try
        {
            await LoadSupplierPageAsync();
        }
        catch (Exception ex)
        {
            SafeLog.WriteError("Loi tai lai danh sach nha cung cap sau khi nhap hang", ex);
        }

        // Tải lại sổ quỹ nếu màn sổ quỹ đang mở
        try
        {
            if (IsSoQuySelected)
            {
                await TaiLaiSoQuyAsync();
            }
        }
        catch (Exception ex)
        {
            SafeLog.WriteError("Loi lam moi so quy sau khi nhap hang", ex);
        }

        var ghiChuDvt = soHangCapNhatDvt > 0
            ? $"\nĐã cập nhật ĐVT cho {soHangCapNhatDvt} mặt hàng vào danh sách hàng hóa."
            : string.Empty;

        // Báo thành công và CHỜ người dùng đóng hộp thoại.
        StatusMessage = soHangCapNhatDvt > 0
            ? $"✅ Phiếu nhập {maPhieuVuaLuu} đã được lưu ({tongTienVuaLuu} đ) • Đã cập nhật ĐVT cho {soHangCapNhatDvt} mặt hàng."
            : $"✅ Phiếu nhập {maPhieuVuaLuu} đã được lưu - tổng {tongTienVuaLuu} đ.";

        await ShowMessageAsync(
            "Thành công – Phiếu nhập đã được lưu.",
            $"Mã phiếu: {maPhieuVuaLuu}\nTổng tiền nhập: {tongTienVuaLuu} đ{ghiChuDvt}");

        // Chỉ reset SAU khi hộp thoại thành công đã đóng, và vẫn giữ nguyên
        // màn hình "Lập phiếu nhập hàng" (IsNhapHangFormVisible vẫn = true).
        // KhoiTaoPhieuNhapMoiAsync() xóa hàng hóa, nhà cung cấp, số hóa đơn đầu vào,
        // ghi chú, chi phí khác, đã thanh toán, ngày nhập về hôm nay,
        // tính lại tổng tiền và SINH MÃ PHIẾU MỚI từ database.
        if (ActivePhieuNhapTab is { } daHoanThanhTab)
        {
            DongTabSauKhiHoanThanh(daHoanThanhTab);
        }
        else
        {
            await KhoiTaoPhieuNhapMoiAsync();
        }

        // KhoiTaoPhieuNhapMoiAsync() để PhieuNhapMa = "" nếu sinh mã thất bại
        // (lỗi SQL/kết nối). Không được báo "sẵn sàng" khi mã còn rỗng.
        StatusMessage = $"✅ Đã lưu thành công phiếu nhập {maPhieuVuaLuu}.";

        // Tự động mở cửa sổ chi tiết phiếu nhập vừa tạo (Issue #112)
        if (phieuVuaLuuId > 0)
        {
            await HienThiChiTietPhieuNhapAsync(phieuVuaLuuId, maPhieuVuaLuu);
        }
    }

    partial void OnTienKhachDuaChanged(decimal value)
    {
        if (!_isUpdatingTienKhachDuaInternally)
        {
            // Giá trị bằng đúng tổng hóa đơn vẫn có thể là do người dùng
            // bấm "Trả đủ" hoặc tự nhập. Không được coi đó là giá trị mặc định
            // rồi reset về 0 khi lưu đơn của khách hàng có hồ sơ.
            _isUserManualTienKhachDua = true;
        }
        RecalculatePayment();
    }

    /// <summary>
    /// Tổng tiền thay đổi thì tiền thối / công nợ / trạng thái phải tính lại.
    /// Bản cũ chỉ gắn hook cho TienKhachDua nên khi tổng tiền đổi (thêm hàng,
    /// đổi số lượng, giảm giá) các ô này giữ số cũ — và sau khi thanh toán
    /// xong chúng cũng không tự về 0.
    /// </summary>
    partial void OnSaleTotalChanged(decimal value)
    {
        RecalculatePayment();
    }

    private decimal TienKhachDuaMacDinh()
    {
        if (LaKhachLe)
            return Math.Max(0m, SaleTotal);

        // Số dư âm là tiền khách đã trả trước, nên trừ ngay vào số tiền cần thu.
        return Math.Max(0m, SaleTotal - SoDuTraTruocSaleKhachHang);
    }

    [RelayCommand]
    private void DatTienKhachDua(string? param)
    {
        if (string.Equals(param, "FULL", StringComparison.OrdinalIgnoreCase))
            TienKhachDua = SaleTotal;
        else if (decimal.TryParse(param, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount))
            TienKhachDua = Math.Max(0m, amount);
    }

    private void RecalculatePayment()
    {
        var canTra = Math.Max(0, SaleTotal);
        var khachDua = Math.Max(0, TienKhachDua);
        var coHoSoKhach = SelectedSaleCustomer is { Id: > 0 };
        var noCu = coHoSoKhach
            ? SelectedSaleCustomer!.NoHienTai
            : 0m;
        if (canTra <= 0)
        {
            TienThoi = 0;
            TienCanTruCongNo = 0;
            TienCongNo = 0;
            TrangThaiThanhToan = "";
            return;
        }

        var ketQua = ThanhToanBanHangCalculator.Tinh(noCu, canTra, khachDua);
        TienCanTruCongNo = ketQua.TienCanTruCongNoCu;
        var congNoSau = ketQua.CongNoSau;
        TienThoi = coHoSoKhach
            ? ketQua.TienThoi
            : Math.Max(0m, khachDua - canTra);
        TienCongNo = coHoSoKhach ? congNoSau : 0m;

        if (TienCongNo < 0m)
        {
            TrangThaiThanhToan = "Cửa hàng đang dư tiền khách";
        }
        else if (TienCongNo == 0m)
        {
            TrangThaiThanhToan = TienCanTruCongNo > 0
                ? (TienThoi > 0 ? "Đã thanh toán đủ công nợ - Còn tiền thối" : "Đã thanh toán đủ công nợ")
                : (noCu < 0m ? "Đã cấn trừ số dư trả trước - Đã thanh toán đủ" : (TienThoi > 0 ? "Đã thanh toán đủ - Tiền thối" : "Đã thanh toán đủ"));
        }
        else if (khachDua < canTra)
        {
            if (LaKhachLe)
                TrangThaiThanhToan = "Khách lẻ không được ghi nợ - cần thanh toán đủ";
            else if (khachDua == 0)
                TrangThaiThanhToan = "Chưa thanh toán - Công nợ";
            else
                TrangThaiThanhToan = "Thanh toán thiếu - Công nợ";
        }
        else
        {
            TrangThaiThanhToan = "Thanh toán đơn hàng, còn công nợ cũ";
        }

        if (TienCongNo > 0)
        {
            SaleInKemSdtDiaChi = true;
        }
    }




    partial void OnSaleDiscountInputChanged(decimal value)
    {
        if (SaleDiscountMode == "Số tiền")
        {
            var maxDiscount = Math.Max(0, SaleSubtotal);

            if (value > maxDiscount)
            {
                SaleDiscountInput = maxDiscount;
                return;
            }
        }

        RecalculateSaleTotal();
    }

    partial void OnSaleDiscountModeChanged(string value) => RecalculateSaleTotal();

    /// <summary>
    /// Thanh toán đơn hàng đang bán.
    /// <para>
    /// Thứ tự bắt buộc: khoá chống bấm hai lần → kiểm tra dữ liệu → LƯU VÀO
    /// DATABASE (hóa đơn + chi tiết + tồn kho + công nợ trong một transaction)
    /// → chỉ khi lưu thành công mới mở hóa đơn và báo "thanh toán thành công"
    /// → cuối cùng xoá sạch đơn cũ để bán đơn tiếp theo. Nếu database lỗi thì
    /// rollback toàn bộ, giữ nguyên đơn hàng và báo lỗi thật.
    /// </para>
    /// </summary>
    [RelayCommand]
    private async Task ThanhToanAsync()
    {
        if (!await KiemTraQuyenAsync(PermissionKeys.SalesPayment, "Bạn không có quyền bán hàng."))
            return;

        if (IsThanhToanDangXuLy)
            return;

        IsThanhToanDangXuLy = true;

        try
        {
            await ThanhToanDuocKhoaAsync();
        }
        finally
        {
            IsThanhToanDangXuLy = false;
        }
    }

    private async Task ThanhToanDuocKhoaAsync()
    {
        (OwnerWindow as MainWindow)?.CommitActiveSaleInputs();

        // 2. Kiểm tra dữ liệu
        if (SaleCart.Count == 0)
        {
            StatusMessage = "Vui lòng chọn ít nhất một sản phẩm trước khi thanh toán.";
            return;
        }

        var sanPhamChuaCoGia = SaleCart.FirstOrDefault(x => x.SanPham.GiaBan <= 0);

        if (sanPhamChuaCoGia is not null)
        {
            StatusMessage =
                $"Sản phẩm \"{sanPhamChuaCoGia.SanPham.TenSanPham}\" chưa có giá bán, không thể thanh toán.";
            return;
        }

        var soLuongSai = SaleCart.FirstOrDefault(x => x.SoLuong <= 0);

        if (soLuongSai is not null)
        {
            StatusMessage =
                $"Số lượng của \"{soLuongSai.SanPham.TenSanPham}\" phải lớn hơn 0.";
            return;
        }

        // Kiểm tra tồn kho thực tế từ Database tại thời điểm thanh toán để tránh bán vượt tồn
        // (đặc biệt khi nhiều tab đơn hàng cùng chứa sản phẩm hoặc sản phẩm vừa bán ở máy/đơn khác)
        foreach (var item in SaleCart)
        {
            var tonThucTe = await _db.LayTonKhoThucTeAsync(item.SanPham.Id);
            item.SanPham.TonKho = tonThucTe;
            item.SanPham.TonKhoExcel = tonThucTe;

            if (item.SoLuongQuyDoi > tonThucTe)
            {
                item.SoLuong = Math.Max(1, Math.Floor(tonThucTe / (item.HeSoQuyDoi > 0 ? item.HeSoQuyDoi : 1m)));
                RecalculateSaleTotal();

                StatusMessage =
                    $"⚠️ Sản phẩm '{item.SanPham.TenSanPham}' hiện chỉ còn tồn {tonThucTe:N0} trong kho. " +
                    "Đã điều chỉnh số lượng. Kiểm tra lại rồi bấm Thanh toán.";
                return;
            }
        }

        var vuotTon = SaleCart.FirstOrDefault(x => x.SoLuongQuyDoi > x.SanPham.TonKho);
        if (vuotTon is not null)
        {
            // Ép về tồn kho tối đa
            vuotTon.SoLuong = vuotTon.SanPham.TonKho / (vuotTon.HeSoQuyDoi > 0 ? vuotTon.HeSoQuyDoi : 1m);
            RecalculateSaleTotal();

            StatusMessage =
                $"⚠️ Sản phẩm '{vuotTon.SanPham.TenSanPham}' chỉ còn tồn {vuotTon.SanPham.TonKho:N0}. " +
                "Đã điều chỉnh số lượng. Kiểm tra lại rồi bấm Thanh toán.";
            return;
        }

        if (SaleTotal < 0)
        {
            StatusMessage = "Tổng tiền không hợp lệ. Vui lòng kiểm tra lại giỏ hàng.";
            return;
        }

        if (OwnerWindow is null)
        {
            StatusMessage = "Không xác định được cửa sổ bán hàng.";
            return;
        }

        var owner = OwnerWindow;

        // Chụp lại dữ liệu đơn hàng TRƯỚC khi mở hộp thoại, tránh việc người
        // dùng sửa giỏ hàng lúc đang xác nhận làm lệch số liệu.
        var cartSnapshot = SaleCart.ToList();
        var customer = SelectedSaleCustomer;
        var discountSnapshot = SaleDiscountAmount;
        var hoaDonGocIdSnapshot = _hoaDonGocBiHuyId;
        var maHoaDonGocSnapshot = _maHoaDonGocBiHuy;

        var isKhachLe = customer is null || customer.Id == 0;

        // Xử lý tiền khách đưa theo 3 trường hợp của Issue #91:
        // Trường hợp 1: Khách lẻ
        // - Tự động lấy tổng tiền làm số tiền khách thanh toán
        // - Không yêu cầu nhập số tiền khách đưa
        // - Tự động ghi nhận thanh toán đủ 100%, tiền thối = 0, công nợ = 0
        if (isKhachLe)
        {
            if (!_isUserManualTienKhachDua || TienKhachDua < SaleTotal)
            {
                _isUpdatingTienKhachDuaInternally = true;
                TienKhachDua = Math.Max(0m, SaleTotal);
                TienThoi = 0;
                TienCongNo = 0;
                _isUpdatingTienKhachDuaInternally = false;
            }
        }
        else
        {
            // Trường hợp 2: Khách hàng đã lưu - mặc định tiền khách đưa = 0.
            // Nếu nhân viên không nhập gì, toàn bộ tiền hàng được ghi vào công nợ.
            if (!_isUserManualTienKhachDua)
            {
                _isUpdatingTienKhachDuaInternally = true;
                TienKhachDua = 0m;
                _isUpdatingTienKhachDuaInternally = false;
                RecalculatePayment();
            }
        }

        var cashSnapshot = TienKhachDua;

        // 2b. Khách lẻ không được phép mua chịu: bắt buộc thanh toán đủ trước khi
        // hoàn tất. Kiểm tra bằng số tiền thực tế (decimal) chứ không chỉ dựa vào
        // nội dung hiển thị, và chặn TRƯỚC khi gọi database nên không tạo hóa đơn,
        // không trừ tồn kho, không ghi sổ quỹ và không ghi công nợ.
        if (isKhachLe)
        {
            var canTra = Math.Max(0m, SaleTotal);
            var khachDua = Math.Max(0m, cashSnapshot);
            var conNoConLai = canTra - khachDua;

            if (conNoConLai > 0m)
            {
                StatusMessage =
                    "Khách lẻ không được phép ghi nợ. Vui lòng nhập đủ số tiền khách thanh toán " +
                    "hoặc chọn khách hàng có thông tin để ghi nhận công nợ.";
                return;
            }
        }

        // 2c. Đơn nợ lại hoặc giao hàng phải bật in kèm thông tin liên hệ.
        // Số điện thoại và địa chỉ vẫn được phép để trống.
        var laDonNoLai = TienCongNo > 0;
        var laDonGiaoHang = SaleCanGiaoHang;
        if (laDonNoLai || laDonGiaoHang)
        {
            var lyDo = laDonNoLai && laDonGiaoHang
                ? "đơn còn công nợ và giao hàng tận nơi"
                : laDonNoLai ? "đơn còn công nợ (nợ lại)" : "đơn cần giao đến địa chỉ của khách";

            if (!SaleInKemSdtDiaChi)
            {
                StatusMessage = $"⚠️ {lyDo}: Bắt buộc phải tích chọn in kèm SĐT và địa chỉ.";
                await ShowMessageAsync("Bắt buộc in kèm thông tin liên hệ", $"Đối với {lyDo}, bạn bắt buộc phải tích chọn 'In kèm SĐT và địa chỉ' lên hóa đơn.");
                return;
            }
        }

        // 3. Lưu vào database
        // Issue #143: bỏ hộp thoại xác nhận trung gian. Khách có hồ sơ thanh toán
        // ngay; khách lẻ vẫn giữ nguyên cơ chế tự thu đủ, không ghi nợ như cũ.
        HoaDonBanHangReceipt? receipt = null;

        StatusMessage = "Đang lưu hóa đơn...";



        try
        {
            // Ghép địa chỉ đầy đủ (chi tiết + xã/phường + quận/huyện + tỉnh/thành)
            // Ưu tiên địa chỉ người dùng đang nhập trên form, nếu trống thì lấy từ khách hàng đã chọn.
            var diaChiDayDu = !string.IsNullOrWhiteSpace(SaleCustomerAddress)
                ? SaleCustomerAddress.Trim()
                : (customer is not null ? TaoDiaChiDayDu(customer) : string.Empty);

            // Cập nhật lại ô địa chỉ trên UI cho đồng bộ
            SaleCustomerAddress = diaChiDayDu;

            receipt = await _db.TaoHoaDonBanHangAsync(
                cartSnapshot,
                customer,
                discountSnapshot,
                cashSnapshot,
                phuongThucThanhToan: SelectedSalePaymentMethod?.Ma ?? "TIEN_MAT",
                ghiChu: SaleGhiChu,
                soDienThoai: SaleCustomerPhone,
                diaChi: diaChiDayDu,                 // ← dùng bản đã ghép
                inKemThongTin: SaleInKemSdtDiaChi,
                hoaDonGocId: hoaDonGocIdSnapshot,
                maHoaDonGoc: maHoaDonGocSnapshot);
        }
        catch (Exception ex)
        {
            // Giao dịch đã được rollback trong DatabaseService: giữ nguyên đơn
            // hàng để người dùng sửa rồi thử lại, tuyệt đối không báo thành công.
            StatusMessage =
                $"KHÔNG thanh toán được - dữ liệu chưa được lưu vào database: {ex.Message}";

            SafeLog.WriteError("Loi thanh toan ban hang", ex);

            return;
        }

        // 5. Lưu thành công: đóng đúng giỏ hàng vừa thanh toán, các giỏ hàng khác giữ nguyên 100%
        var maHoaDon = receipt.MaHoaDon;

        foreach (var cartItem in cartSnapshot)
        {
            var tonMoi = Math.Max(0, cartItem.SanPham.TonKho - cartItem.SoLuongQuyDoi);
            DongBoTonKho(cartItem.SanPham.Id, tonMoi);
        }

        var tabVuaThanhToan = ActiveSaleCartTab;
        if (tabVuaThanhToan is not null)
        {
            await DongTabSauKhiThanhToanAsync(tabVuaThanhToan, receipt.HoaDonId);
        }
        else
        {
            ResetDonHangVeMacDinh();
        }

        _invoicesLoaded = false;

        // Hóa đơn đã commit thành công nên danh sách trên màn hình phải phản ánh
        // ngay chứng từ mới, không chờ đến lần chuyển sang menu Hóa đơn tiếp theo.
        try
        {
            await LoadInvoicesAsync();
        }
        catch (Exception ex)
        {
            // Không đảo ngược giao dịch đã lưu chỉ vì lỗi làm mới giao diện.
            SafeLog.WriteError("Loi lam moi danh sach hoa don sau khi thanh toan", ex);
        }

        // Dashboard phải thấy ngay hóa đơn vừa tạo (doanh thu, số hóa đơn,
        // hoạt động gần đây, top hàng bán chạy, top khách hàng).
        _ = LamMoiTongQuanNeuDangMoAsync();

        // Sổ quỹ tự đọc lại database mỗi lần mở menu nên phiếu thu mới sẽ
        // hiện ra ngay khi người dùng chuyển sang tab "Sổ quỹ".
        var thongTinPhieuThu = string.IsNullOrWhiteSpace(receipt.MaPhieuThu)
            ? ""
            : $" Đã ghi phiếu thu {receipt.MaPhieuThu} vào sổ quỹ.";

        if (customer is { Id: > 0 })
        {
            try
            {
                await LamMoiKhachHangSauGiaoDichAsync(customer.Id, moLaiTabCongNo: false);
            }
            catch (Exception ex)
            {
                SafeLog.WriteError("Loi lam moi khach hang sau khi thanh toan", ex);
            }
        }

        var thongBaoThanhToan = receipt.CanhBao.Count > 0
            ? $"Đã tạo hóa đơn {maHoaDon}. {string.Join(" ", receipt.CanhBao)}"
            : $"Đã tạo hóa đơn {maHoaDon} thành công.";

        StatusMessage = thongBaoThanhToan + thongTinPhieuThu;

        // 6. Hiển thị hóa đơn vừa bán (đọc lại từ database nên khớp dữ liệu đã lưu)
        try
        {
            // Gắn thông tin tiệm lúc mở hóa đơn (không phải lúc thanh toán) để người
            // dùng vừa sửa ở màn "Thông tin tiệm" cũng thấy ngay ở hóa đơn này.
            receipt.ThongTinTiem = await LayThongTinTiemChoHoaDonAsync();

            var invoiceWindow = new InvoiceWindow(receipt, ThuCongNoTuChiTietHoaDonAsync, XuLySauKhiHuyHoaDonAsync, TaoLaiHoaDonTuMaHoaDonAsync);
            await invoiceWindow.ShowDialog(owner);
        }
        catch (Exception ex)
        {
            StatusMessage =
                $"Đã tạo hóa đơn {maHoaDon} nhưng không mở được cửa sổ hóa đơn: {ex.Message}";

            SafeLog.WriteError("Loi mo cua so hoa don", ex);
        }
    }

    private static string TaoDiaChiDayDu(KhachHang? kh)
    {
        if (kh is null)
            return string.Empty;

        var parts = new List<string>();

        if (!string.IsNullOrWhiteSpace(kh.DiaChi))
            parts.Add(kh.DiaChi.Trim());

        if (!string.IsNullOrWhiteSpace(kh.PhuongXa))
            parts.Add(kh.PhuongXa.Trim());

        // Chỉ thêm quận/huyện khi có (địa chỉ cũ)
        if (!string.IsNullOrWhiteSpace(kh.QuanHuyen))
            parts.Add(kh.QuanHuyen.Trim());

        if (!string.IsNullOrWhiteSpace(kh.TinhThanh))
            parts.Add(kh.TinhThanh.Trim());

        return string.Join(", ", parts);
    }

    /// <summary>Mở lại một hóa đơn đã có để xem / in (đọc dữ liệu từ database).</summary>
    [RelayCommand]
    private async Task XemHoaDonAsync(HoaDon? hoaDon)
    {
        if (hoaDon is null || OwnerWindow is null)
            return;

        var maHoaDon = hoaDon.MaHoaDon;

        if (string.IsNullOrWhiteSpace(maHoaDon))
            return;

        try
        {
            var receipt = await _db.GetHoaDonBanHangTheoMaAsync(maHoaDon, hoaDon.Id);

            if (receipt is null)
            {
                StatusMessage = $"Không tìm thấy hóa đơn {maHoaDon} trong database.";
                return;
            }

            receipt.ThongTinTiem = await LayThongTinTiemChoHoaDonAsync();

            var invoiceWindow = new InvoiceWindow(receipt, ThuCongNoTuChiTietHoaDonAsync, XuLySauKhiHuyHoaDonAsync, TaoLaiHoaDonTuMaHoaDonAsync);
            await invoiceWindow.ShowDialog(OwnerWindow);
        }
        catch (Exception ex)
        {
            StatusMessage = $"Không mở được hóa đơn {maHoaDon}: {ex.Message}";

            SafeLog.WriteError("Loi xem hoa don", ex);
        }
    }

    /// <summary>
    /// Nhận yêu cầu thu công nợ từ cửa sổ chi tiết hóa đơn: hỏi số tiền + phương
    /// thức rồi trừ đúng vào hóa đơn đang xem. Trả về hóa đơn đã đọc lại để cửa
    /// sổ chi tiết cập nhật số nợ, hoặc null khi người dùng hủy / gặp lỗi.
    /// </summary>
    private async Task<HoaDonBanHangReceipt?> ThuCongNoTuChiTietHoaDonAsync(
        HoaDonBanHangReceipt hoaDonDangXem,
        Window parentWindow)
    {
        var owner = parentWindow ?? OwnerWindow;
        if (owner is null || hoaDonDangXem.ConNo <= 0)
            return null;

        if (!await KiemTraQuyenAsync(
                PermissionKeys.CustomersDebtPay,
                "Bạn không có quyền thu công nợ khách hàng."))
        {
            return null;
        }

        var hoaDon = new HoaDon
        {
            MaHoaDon = hoaDonDangXem.MaHoaDon,
            TenKhachHang = hoaDonDangXem.TenKhachHang,
            KhachCanTra = hoaDonDangXem.KhachCanTra,
            KhachDaThanhToan = hoaDonDangXem.KhachDaThanhToan,
            ConNo = hoaDonDangXem.ConNo
        };

        var dialog = new ThuNoHoaDonWindow(hoaDon);
        var ketQua = await dialog.ShowDialog<ThuNoHoaDonKetQua?>(owner);

        if (ketQua is null)
        {
            StatusMessage = "Đã hủy thu công nợ.";
            return null;
        }

        try
        {
            var receipt = await _db.ThuNoHoaDonAsync(
                hoaDon.MaHoaDon,
                ketQua.SoTien,
                ketQua.PhuongThuc,
                ketQua.GhiChu);

            // Cập nhật lại danh sách hóa đơn
            _invoicesLoaded = false;
            await LoadInvoicesAsync();

            // Cập nhật lại công nợ và danh sách khách hàng
            _customersLoaded = false;
            await LoadCustomersAsync();

            // Cập nhật lại sổ quỹ nếu đang mở tab Sổ quỹ
            if (IsSoQuySelected)
            {
                try
                {
                    await TaiLaiSoQuyAsync();
                }
                catch (Exception sqEx)
                {
                    SafeLog.WriteError("Loi lam moi so quy sau khi thu no", sqEx);
                }
            }

            _ = LamMoiTongQuanNeuDangMoAsync();

            var thongBaoPhieu = string.IsNullOrWhiteSpace(receipt.MaPhieuThu)
                ? ""
                : $" Đã ghi phiếu thu {receipt.MaPhieuThu} vào sổ quỹ.";

            StatusMessage =
                $"Đã thu {ketQua.SoTien:N0} đ cho hóa đơn {hoaDon.MaHoaDon}. "
                + $"Còn nợ {receipt.ConNo:N0} đ.{thongBaoPhieu}";

            // Giữ nguyên thông tin tiệm đang hiển thị trên cửa sổ chi tiết.
            receipt.ThongTinTiem = hoaDonDangXem.ThongTinTiem;

            await ShowMessageAsync(
                "Thu nợ thành công",
                $"Đã thu {ketQua.SoTien:N0} đ cho hóa đơn {hoaDon.MaHoaDon}.\n"
                + $"Còn nợ: {receipt.ConNo:N0} đ.\n"
                + (string.IsNullOrWhiteSpace(receipt.MaPhieuThu) ? "" : $"Mã phiếu thu: {receipt.MaPhieuThu} (đã ghi vào Sổ quỹ)."),
                owner);

            return receipt;
        }
        catch (Exception ex)
        {
            await ShowMessageAsync("Không thu được công nợ", ex.Message, owner);
            SafeLog.WriteError("Loi thu no hoa don", ex);
            return null;
        }
    }

    /// <summary>
    /// Thu công nợ từ nút "Thu" trên từng dòng của bảng danh sách hóa đơn.
    /// </summary>
    [RelayCommand]
    private async Task ThuNoHoaDonAsync(HoaDon? hoaDon)
    {
        if (hoaDon is null || OwnerWindow is null || hoaDon.ConNo <= 0)
            return;

        if (!await KiemTraQuyenAsync(
                PermissionKeys.CustomersDebtPay,
                "Bạn không có quyền thu công nợ khách hàng."))
        {
            return;
        }

        var dialog = new ThuNoHoaDonWindow(hoaDon);
        var ketQua = await dialog.ShowDialog<ThuNoHoaDonKetQua?>(OwnerWindow);

        if (ketQua is null)
        {
            StatusMessage = "Đã hủy thu công nợ.";
            return;
        }

        try
        {
            var receipt = await _db.ThuNoHoaDonAsync(
                hoaDon.MaHoaDon,
                ketQua.SoTien,
                ketQua.PhuongThuc,
                ketQua.GhiChu);

            // Cập nhật lại danh sách hóa đơn
            _invoicesLoaded = false;
            await LoadInvoicesAsync();

            // Cập nhật lại công nợ và danh sách khách hàng
            _customersLoaded = false;
            await LoadCustomersAsync();

            // Cập nhật lại sổ quỹ nếu đang mở tab Sổ quỹ
            if (IsSoQuySelected)
            {
                try
                {
                    await TaiLaiSoQuyAsync();
                }
                catch (Exception sqEx)
                {
                    SafeLog.WriteError("Loi lam moi so quy sau khi thu no", sqEx);
                }
            }

            _ = LamMoiTongQuanNeuDangMoAsync();

            var thongBaoPhieu = string.IsNullOrWhiteSpace(receipt.MaPhieuThu)
                ? ""
                : $" Đã ghi phiếu thu {receipt.MaPhieuThu} vào sổ quỹ.";

            StatusMessage =
                $"Đã thu {ketQua.SoTien:N0} đ cho hóa đơn {hoaDon.MaHoaDon}. "
                + $"Còn nợ {receipt.ConNo:N0} đ.{thongBaoPhieu}";

            await ShowMessageAsync(
                "Thu nợ thành công",
                $"Đã thu {ketQua.SoTien:N0} đ cho hóa đơn {hoaDon.MaHoaDon}.\n"
                + $"Còn nợ: {receipt.ConNo:N0} đ.\n"
                + (string.IsNullOrWhiteSpace(receipt.MaPhieuThu) ? "" : $"Mã phiếu thu: {receipt.MaPhieuThu} (đã ghi vào Sổ quỹ)."));
        }
        catch (Exception ex)
        {
            await ShowMessageAsync("Không thu được công nợ", ex.Message);
            SafeLog.WriteError("Loi thu no hoa don", ex);
        }
    }

    #region Thanh toán công nợ phiếu nhập

    /// <summary>
    /// Thanh toán công nợ cho một phiếu nhập từ nút trên bảng báo cáo phiếu nhập.
    /// Mở hộp thoại nhập số tiền/phương thức, ghi nhận vào database rồi làm mới
    /// báo cáo, danh sách nhà cung cấp, sổ quỹ và tổng quan (nếu đang mở).
    /// </summary>
    [RelayCommand]
    private async Task ThanhToanPhieuNhapAsync(PhieuNhapHang? phieu)
    {
        if (phieu is null || OwnerWindow is null || phieu.Id == 0)
            return;

        if (!phieu.CoTheThanhToan)
        {
            StatusMessage = phieu.ConNo <= 0
                ? $"Phiếu nhập {phieu.MaPhieuNhap} đã thanh toán đủ."
                : $"Phiếu nhập {phieu.MaPhieuNhap} không thể thanh toán ở trạng thái hiện tại.";
            return;
        }

        if (!await KiemTraQuyenAsync(
                PermissionKeys.SuppliersDebtPay,
                "Bạn không có quyền thanh toán công nợ nhà cung cấp."))
        {
            return;
        }

        var dialog = new ThanhToanPhieuNhapWindow(phieu);
        var ketQua = await dialog.ShowDialog<ThanhToanPhieuNhapYeuCau?>(OwnerWindow);

        if (ketQua is null)
        {
            StatusMessage = "Đã hủy thanh toán công nợ.";
            return;
        }

        try
        {
            var kq = await _db.ThanhToanPhieuNhapAsync(
                phieu.MaPhieuNhap,
                ketQua.SoTien,
                ketQua.PhuongThuc,
                ketQua.ThoiGian,
                ketQua.GhiChu);

            await LamMoiSauThanhToanPhieuNhapAsync();

            StatusMessage = $"Đã thanh toán {kq.SoTienThanhToan:N0} đ cho phiếu {kq.MaPhieuNhap}. "
                + $"Còn nợ {kq.ConNo:N0} đ.";

            await ShowMessageAsync(
                "Thanh toán thành công",
                $"Đã thanh toán {kq.SoTienThanhToan:N0} đ cho phiếu {kq.MaPhieuNhap}.\n"
                + $"Còn nợ: {kq.ConNo:N0} đ.\n"
                + $"Mã lịch sử: {kq.MaThanhToan}"
                + (string.IsNullOrWhiteSpace(kq.MaPhieuChi) ? "" : $" • Phiếu chi: {kq.MaPhieuChi} (đã ghi Sổ quỹ)."));
        }
        catch (Exception ex)
        {
            await ShowMessageAsync("Không thanh toán được công nợ", ex.Message);
            SafeLog.WriteError("Loi thanh toan phieu nhap", ex);
        }
    }

    /// <summary>
    /// Nhận yêu cầu thanh toán từ cửa sổ chi tiết phiếu nhập: mở hộp thoại, ghi
    /// nhận thanh toán rồi đọc lại chi tiết để cửa sổ cập nhật số nợ. Trả về null
    /// khi người dùng hủy hoặc gặp lỗi.
    /// </summary>
    private async Task<PhieuNhapHangDetail?> ThanhToanTuChiTietPhieuNhapAsync(
        PhieuNhapHangDetail detail,
        Window parentWindow)
    {
        var owner = parentWindow ?? OwnerWindow;
        if (owner is null || detail.ConNo <= 0m)
            return null;

        if (!await KiemTraQuyenAsync(
                PermissionKeys.SuppliersDebtPay,
                "Bạn không có quyền thanh toán công nợ nhà cung cấp."))
        {
            return null;
        }

        var dialog = new ThanhToanPhieuNhapWindow(detail);
        var ketQua = await dialog.ShowDialog<ThanhToanPhieuNhapYeuCau?>(owner);

        if (ketQua is null)
        {
            StatusMessage = "Đã hủy thanh toán công nợ.";
            return null;
        }

        try
        {
            var kq = await _db.ThanhToanPhieuNhapAsync(
                detail.MaPhieuNhap,
                ketQua.SoTien,
                ketQua.PhuongThuc,
                ketQua.ThoiGian,
                ketQua.GhiChu);

            await LamMoiSauThanhToanPhieuNhapAsync();

            StatusMessage = $"Đã thanh toán {kq.SoTienThanhToan:N0} đ cho phiếu {kq.MaPhieuNhap}. "
                + $"Còn nợ {kq.ConNo:N0} đ.";

            await ShowMessageAsync(
                "Thanh toán thành công",
                $"Đã thanh toán {kq.SoTienThanhToan:N0} đ cho phiếu {kq.MaPhieuNhap}.\n"
                + $"Còn nợ: {kq.ConNo:N0} đ.\n"
                + $"Mã lịch sử: {kq.MaThanhToan}"
                + (string.IsNullOrWhiteSpace(kq.MaPhieuChi) ? "" : $" • Phiếu chi: {kq.MaPhieuChi} (đã ghi Sổ quỹ)."),
                owner);

            return await _db.GetPhieuNhapHangDetailAsync(detail.PhieuNhapId);
        }
        catch (Exception ex)
        {
            await ShowMessageAsync("Không thanh toán được công nợ", ex.Message, owner);
            SafeLog.WriteError("Loi thanh toan phieu nhap", ex);
            return null;
        }
    }

    private async Task<PhieuNhapHangDetail?> HuyTuChiTietPhieuNhapAsync(
        PhieuNhapHangDetail detail,
        Window parentWindow)
    {
        var owner = parentWindow ?? OwnerWindow;
        if (owner is null || detail.PhieuNhapId == 0)
            return null;

        if (!await KiemTraQuyenAsync(
                PermissionKeys.PurchasesDelete,
                "Bạn không có quyền hủy phiếu nhập hàng."))
        {
            return null;
        }

        try
        {
            var huyWindow = new HuyPhieuNhapWindow(
                detail,
                _db,
                Session.CurrentUser?.Id,
                Session.CurrentUser?.HoTen ?? Session.CurrentUser?.TenDangNhap);

            var result = await huyWindow.ShowDialog<bool>(owner);
            if (result || huyWindow.DaHuyThanhCong)
            {
                _baoCaoPhieuNhapLoaded = false;
                _ = RefreshProductsAsync();
                _ = LoadSupplierPageAsync();
                _ = LoadBaoCaoPhieuNhapAsync();
                _ = LamMoiTongQuanNeuDangMoAsync();

                StatusMessage = $"✅ Đã hủy thành công phiếu nhập {detail.MaPhieuNhap}.";

                await ShowMessageAsync(
                    "Thành công",
                    $"Đã hủy thành công phiếu nhập {detail.MaPhieuNhap}.\nTồn kho và công nợ đã được hoàn tác an toàn.",
                    owner);

                return await _db.GetPhieuNhapHangDetailAsync(detail.PhieuNhapId);
            }

            return null;
        }
        catch (Exception ex)
        {
            SafeLog.WriteError("Loi huy phieu nhap", ex);
            await ShowMessageAsync("Lỗi", $"Không thể hủy phiếu nhập: {ex.Message}", owner);
            return null;
        }
    }

    private async Task<PhieuNhapHangDetail?> KhoiPhucTuChiTietPhieuNhapAsync(
        PhieuNhapHangDetail detail,
        Window parentWindow)
    {
        var owner = parentWindow ?? OwnerWindow;
        if (owner is null || detail.PhieuNhapId == 0)
            return null;

        if (!await KiemTraQuyenAsync(
                PermissionKeys.PurchasesCreate,
                "Bạn không có quyền khôi phục phiếu nhập hàng."))
        {
            return null;
        }

        var xacNhan = await ShowConfirmationAsync(
            "Xác nhận khôi phục phiếu nhập",
            $"Bạn có chắc chắn muốn khôi phục lại phiếu nhập {detail.MaPhieuNhap}?\n\nThao tác này sẽ:\n• Cộng lại tồn kho cho các mặt hàng trong phiếu.\n• Ghi nhận lại công nợ mua hàng đối với nhà cung cấp {detail.TenNhaCungCapHienThi}.\n• Cập nhật trạng thái phiếu về Đã nhập hàng.",
            "Khôi phục phiếu",
            "Quay lại");

        if (!xacNhan)
            return null;

        try
        {
            var req = new KhoiPhucPhieuNhapYeuCau
            {
                PhieuNhapId = detail.PhieuNhapId,
                LyDoKhoiPhuc = "Khôi phục từ màn hình chi tiết phiếu nhập",
                NguoiKhoiPhucId = Session.CurrentUser?.Id,
                TenNguoiKhoiPhuc = Session.CurrentUser?.HoTen ?? Session.CurrentUser?.TenDangNhap
            };

            await _db.KhoiPhucPhieuNhapHangAsync(req);

            _baoCaoPhieuNhapLoaded = false;
            _ = RefreshProductsAsync();
            _ = LoadSupplierPageAsync();
            _ = LoadBaoCaoPhieuNhapAsync();
            _ = LamMoiTongQuanNeuDangMoAsync();

            StatusMessage = $"✅ Đã khôi phục thành công phiếu nhập {detail.MaPhieuNhap}.";

            await ShowMessageAsync(
                "Thành công",
                $"Đã khôi phục thành công phiếu nhập {detail.MaPhieuNhap}.\nTồn kho và công nợ đã được ghi nhận lại chính xác.",
                owner);

            return await _db.GetPhieuNhapHangDetailAsync(detail.PhieuNhapId);
        }
        catch (Exception ex)
        {
            SafeLog.WriteError("Loi khoi phuc phieu nhap", ex);
            await ShowMessageAsync("Lỗi", $"Không thể khôi phục phiếu nhập: {ex.Message}", owner);
            return null;
        }
    }

    private async Task MuaLaiTuChiTietPhieuNhapAsync(
        PhieuNhapHangDetail detail,
        Window parentWindow)
    {
        var owner = parentWindow ?? OwnerWindow;
        if (owner is null || detail.PhieuNhapId == 0)
            return;

        if (!await KiemTraQuyenAsync(
                PermissionKeys.PurchasesCreate,
                "Bạn không có quyền lập phiếu nhập hàng."))
        {
            return;
        }

        try
        {
            // Mở giao diện Nhập hàng và khởi tạo phiếu mới
            await MoGiaoDienNhapHangAsync();
            await KhoiTaoPhieuNhapMoiAsync();

            // Gán lại nhà cung cấp nếu có
            if (detail.NhaCungCapId.HasValue && detail.NhaCungCapId.Value > 0)
            {
                var ncc = await _db.GetNhaCungCapByIdAsync(detail.NhaCungCapId.Value);
                if (ncc is not null)
                {
                    SelectedPhieuNhapNcc = ncc;
                }
            }

            // Gán các dòng hàng hóa từ phiếu cũ
            BoDangKyPhieuNhapItems();
            PhieuNhapItems.Clear();

            foreach (var item in detail.Items)
            {
                SanPham? sp = null;
                if (item.SanPhamId > 0)
                {
                    sp = await _db.GetSanPhamByIdAsync(item.SanPhamId);
                }

                if (sp is null)
                {
                    sp = new SanPham
                    {
                        Id = item.SanPhamId,
                        MaSanPham = item.MaSanPham,
                        TenSanPham = item.TenSanPham,
                        DonViTinh = item.DonViTinh,
                        GiaVon = item.DonGiaNhap
                    };
                }

                var dongMoi = new ChiTietPhieuNhapHang(sp, PhieuNhapDonViTinhOptions)
                {
                    SoLuong = item.SoLuong,
                    DonGiaNhap = item.DonGiaNhap,
                    GiamGia = item.GiamGia
                };
                dongMoi.PropertyChanged += ChiTietPhieuNhapHang_OnPropertyChanged;
                PhieuNhapItems.Add(dongMoi);
            }

            // Gán chi phí khác và ghi chú
            PhieuNhapChiPhiKhac = detail.ChiPhiKhac;
            PhieuNhapGhiChu = $"Tạo lại từ phiếu {detail.MaPhieuNhap}. " + (detail.GhiChu ?? "");

            RecalculatePhieuNhapTongTienHang();

            StatusMessage = $"Đã tạo phiếu nhập mới từ phiếu {detail.MaPhieuNhap}. Bạn có thể chỉnh sửa số lượng, đơn giá trước khi lưu.";
        }
        catch (Exception ex)
        {
            SafeLog.WriteError("Loi mua lai phieu nhap", ex);
            await ShowMessageAsync("Lỗi", $"Không thể tạo phiếu mới từ phiếu cũ: {ex.Message}", owner);
        }
    }
    private async Task<PhieuNhapHangDetail?> ChinhSuaTuChiTietPhieuNhapAsync(
        PhieuNhapHangDetail detail,
        Window parentWindow)
    {
        var owner = parentWindow ?? OwnerWindow;
        if (owner is null || detail.PhieuNhapId == 0)
            return null;

        if (!await KiemTraQuyenAsync(
                PermissionKeys.PurchasesEdit,
                "Bạn không có quyền chỉnh sửa phiếu nhập hàng."))
        {
            return null;
        }

        try
        {
            var request = await _db.GetPhieuNhapDeChinhSuaAsync(detail.PhieuNhapId);
            if (request is null)
            {
                await ShowMessageAsync("Lỗi", "Không tìm thấy dữ liệu phiếu nhập để chỉnh sửa.", owner);
                return null;
            }

            var products = await _db.GetSanPhamAsync();
            var suppliers = await _db.GetSupplierOptionsAsync();

            var editor = new PhieuNhapEditorWindow(request, _db, products, suppliers);
            var result = await editor.ShowDialog<bool>(owner);

            if (result)
            {
                _baoCaoPhieuNhapLoaded = false;
                _ = RefreshProductsAsync();
                _ = LoadSupplierPageAsync();
                _ = LoadBaoCaoPhieuNhapAsync();
                _ = LamMoiTongQuanNeuDangMoAsync();

                StatusMessage = $"✅ Đã cập nhật thành công phiếu nhập {detail.MaPhieuNhap}.";

                await ShowMessageAsync(
                    "Thành công",
                    $"Đã cập nhật phiếu nhập {detail.MaPhieuNhap}.\nTồn kho, công nợ và lịch sử thay đổi đã được ghi nhận.",
                    owner);

                return await _db.GetPhieuNhapHangDetailAsync(detail.PhieuNhapId);
            }

            return null;
        }
        catch (Exception ex)
        {
            SafeLog.WriteError("Loi chinh sua phieu nhap", ex);
            await ShowMessageAsync("Lỗi", $"Không thể chỉnh sửa phiếu nhập: {ex.Message}", owner);
            return null;
        }
    }

    [RelayCommand]
    private async Task ChinhSuaPhieuNhapAsync(PhieuNhapHang? item)
    {
        if (item is null || item.Id == 0 || OwnerWindow is null)
            return;

        if (!await KiemTraQuyenAsync(
                PermissionKeys.PurchasesEdit,
                "Bạn không có quyền chỉnh sửa phiếu nhập hàng."))
        {
            return;
        }

        try
        {
            var request = await _db.GetPhieuNhapDeChinhSuaAsync(item.Id);
            if (request is null)
            {
                await ShowMessageAsync("Lỗi", "Không tìm thấy dữ liệu phiếu nhập để chỉnh sửa.");
                return;
            }

            var products = await _db.GetSanPhamAsync();
            var suppliers = await _db.GetSupplierOptionsAsync();

            var editor = new PhieuNhapEditorWindow(request, _db, products, suppliers);
            var result = await editor.ShowDialog<bool>(OwnerWindow);

            if (result)
            {
                _baoCaoPhieuNhapLoaded = false;
                _ = RefreshProductsAsync();
                _ = LoadSupplierPageAsync();
                await LoadBaoCaoPhieuNhapAsync();
                _ = LamMoiTongQuanNeuDangMoAsync();

                StatusMessage = $"✅ Đã cập nhật thành công phiếu nhập {item.MaPhieuNhap}.";

                await ShowMessageAsync(
                    "Thành công",
                    $"Đã cập nhật phiếu nhập {item.MaPhieuNhap}.\nTồn kho, công nợ và lịch sử thay đổi đã được ghi nhận.");
            }
        }
        catch (Exception ex)
        {
            SafeLog.WriteError("Loi chinh sua phieu nhap", ex);
            await ShowMessageAsync("Lỗi", $"Không thể chỉnh sửa phiếu nhập: {ex.Message}");
        }
    }

    /// <summary>Làm mới các màn hình bị ảnh hưởng sau khi thanh toán công nợ phiếu nhập.</summary>
    private async Task LamMoiSauThanhToanPhieuNhapAsync()
    {
        // Báo cáo phiếu nhập: cập nhật số còn nợ + trạng thái thanh toán của dòng.
        if (IsBaoCaoPhieuNhapSelected)
        {
            await LoadBaoCaoPhieuNhapAsync();
        }

        // Danh sách nhà cung cấp: cập nhật lại tổng công nợ.
        if (IsNhaCungCapSelected)
        {
            await LoadSupplierPageAsync();
        }

        // Sổ quỹ: phiếu chi vừa ghi.
        if (IsSoQuySelected)
        {
            try
            {
                await TaiLaiSoQuyAsync();
            }
            catch (Exception ex)
            {
                SafeLog.WriteError("Loi lam moi so quy sau khi thanh toan phieu nhap", ex);
            }
        }

        _ = LamMoiTongQuanNeuDangMoAsync();
    }

    #endregion

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BaoCaoArrowText))]
    private bool isBaoCaoExpanded;

    public string BaoCaoArrowText => IsBaoCaoExpanded ? "▾" : "▸";

    private bool CoQuyenTruyCapMenu(string menu) => menu switch
    {
        "Tổng quan" => CanViewDashboard,
        "Hàng hóa" => CanViewProducts,
        "Khách hàng" => CanViewCustomers,
        "Hóa đơn" => CanViewInvoices,
        "Nhà cung cấp" => CanViewSuppliers,
        "Phiếu nhập hàng" => CanViewPurchases,
        "Nhập hàng" => CanCreatePurchase,
        "Sổ quỹ" => CanViewCashBook,
        "Báo cáo" => CanViewReports,
        "Thông tin tiệm" => CanViewStoreInfo,
        _ => false
    };

    [RelayCommand]
    private void ChonMenu(string menu)
    {
        if (!CoQuyenTruyCapMenu(menu))
        {
            StatusMessage = "Bạn không có quyền truy cập chức năng này.";
            _ = ShowMessageAsync("Thông báo", "Bạn không có quyền truy cập chức năng này.");
            return;
        }

        IsSalesPanelVisible = false;
        if (menu == "Báo cáo")
        {
            if (SelectedMenu == "Báo cáo")
            {
                IsBaoCaoExpanded = !IsBaoCaoExpanded;
            }
            else
            {
                IsBaoCaoExpanded = true;
            }
        }
        SelectedMenu = menu;
    }

    [RelayCommand]
    private void ToggleBaoCaoMenu()
    {
        if (!CanViewReports)
            return;

        IsBaoCaoExpanded = !IsBaoCaoExpanded;
    }

    private void CapNhatTrangThaiChonBaoCao()
    {
        foreach (var item in BaoCaoMenuItems)
        {
            item.IsSelected = (SelectedMenu == "Báo cáo" && item.Key == SelectedReportKey);
        }
    }

    partial void OnSelectedMenuChanged(string value)
    {
        SelectedDataTabIndex = value switch
        {
            "Khách hàng" => 1,
            "Hóa đơn" => 2,
            "Nhà cung cấp" => 3,
            "Nhập hàng" => 4,
            "Sổ quỹ" => 5,
            _ => 0
        };

        // Rời khỏi màn lập phiếu nhập thì đóng lại lịch đang mở
        if (value != "Nhập hàng")
            IsPhieuNhapCalendarOpen = false;

        OnPropertyChanged(nameof(IsTongQuanSelected));
        OnPropertyChanged(nameof(IsHangHoaSelected));
        OnPropertyChanged(nameof(IsHoaDonSelected));
        OnPropertyChanged(nameof(IsKhachHangSelected));
        OnPropertyChanged(nameof(IsNhaCungCapSelected));
        OnPropertyChanged(nameof(IsPhieuNhapHangSelected));
        OnPropertyChanged(nameof(IsNhapHangSelected));
        OnPropertyChanged(nameof(IsSoQuySelected));
        OnPropertyChanged(nameof(IsDataSectionSelected));
        OnPropertyChanged(nameof(IsBaoCaoSectionSelected));
        OnPropertyChanged(nameof(IsBaoCaoPhieuNhapSelected));
        OnPropertyChanged(nameof(IsBaoCaoBanHangSelected));
        OnPropertyChanged(nameof(IsBaoCaoHangHoaSelected));
        OnPropertyChanged(nameof(IsBaoCaoKhachHangSelected));
        OnPropertyChanged(nameof(IsBaoCaoNhaCungCapSelected));
        OnPropertyChanged(nameof(IsBaoCaoCuoiNgaySelected));
        OnPropertyChanged(nameof(IsThongTinTiemSelected));

        CapNhatTrangThaiChonBaoCao();

        // Mỗi lần quay lại trang khách hàng phải lấy dữ liệu mới nhất từ database,
        // không dùng cờ/cache của lần mở trước.
        if (value == "Khách hàng")
            _customersLoaded = false;

        _ = LoadSelectedSectionAsync(value);
    }

    /// <summary>Thông báo lại toàn bộ cờ quyền chi tiết sau khi phiên đăng nhập thay đổi.</summary>
    public void RaiseAllCanProperties()
    {
        string[] names =
        [
            nameof(CanViewDashboard), nameof(CanViewProducts), nameof(CanViewPurchases),
            nameof(CanViewInvoices), nameof(CanViewSales), nameof(CanViewCustomers),
            nameof(CanViewSuppliers), nameof(CanViewCashBook), nameof(CanViewReports),
            nameof(CanViewUsers), nameof(CanViewSettings), nameof(CanViewStoreInfo),
            nameof(CanManageUsers),
            // Hàng hóa
            nameof(CanCreateProduct), nameof(CanEditProduct), nameof(CanDeleteProduct),
            nameof(CanImportProduct), nameof(CanExportProduct), nameof(CanUpdateProductPrice),
            nameof(CanUpdateProductCost), nameof(CanAdjustStock), nameof(CanViewProductDetail),
            // Bán hàng
            nameof(CanSearchProduct), nameof(CanAddProductToSale), nameof(CanEditSaleQuantity),
            nameof(CanRemoveProductFromSale), nameof(CanApplySaleDiscount), nameof(CanPaySale),
            nameof(CanPrintSaleInvoice), nameof(CanCancelSaleInvoice), nameof(CanViewSaleHistory),
            // Hóa đơn
            nameof(CanViewInvoiceDetail), nameof(CanCreateInvoice), nameof(CanEditInvoice),
            nameof(CanCancelInvoice), nameof(CanRecreateInvoice), nameof(CanDeleteInvoice), nameof(CanPrintInvoice),
            nameof(CanImportInvoice), nameof(CanExportInvoice),
            // Khách hàng
            nameof(CanCreateCustomer), nameof(CanEditCustomer), nameof(CanDeleteCustomer),
            nameof(CanImportCustomer), nameof(CanExportCustomer), nameof(CanViewCustomerDetail),
            nameof(CanViewCustomerDebt), nameof(CanCollectCustomerDebt),
            // Nhà cung cấp
            nameof(CanCreateSupplier), nameof(CanEditSupplier), nameof(CanDeleteSupplier),
            nameof(CanImportSupplier), nameof(CanExportSupplier), nameof(CanViewSupplierDetail),
            nameof(CanViewSupplierDebt), nameof(CanPaySupplierDebt),
            // Phiếu nhập
            nameof(CanCreatePurchase), nameof(CanEditPurchase), nameof(CanDeletePurchase),
            nameof(CanImportPurchase), nameof(CanExportPurchase), nameof(CanPrintPurchase),
            nameof(CanViewPurchaseDetail),
            // Sổ quỹ
            nameof(CanCreateReceipt), nameof(CanCreatePayment), nameof(CanEditCashBook),
            nameof(CanDeleteCashBook), nameof(CanCancelCashBook), nameof(CanImportCashBook),
            nameof(CanExportCashBook), nameof(CanViewCashBookBalance), nameof(CanInitCashBook),
            nameof(CanSetOpeningBalance), nameof(CanViewCashBookDetail),
            // Báo cáo
            nameof(CanViewReportEndOfDay), nameof(CanViewReportSales), nameof(CanViewReportProducts),
            nameof(CanViewReportPurchases), nameof(CanViewRevenue), nameof(CanViewProfit),
            nameof(CanViewCost), nameof(CanPrintReport), nameof(CanExportReport),
            // Tài khoản
            nameof(CanCreateUser), nameof(CanEditUser), nameof(CanDeleteUser),
            nameof(CanAssignPermission), nameof(CanLockUser), nameof(CanUnlockUser),
            nameof(CanResetPassword),
            // Cài đặt / Thông tin tiệm
            nameof(CanEditSettings), nameof(CanEditStoreInfo)
    ];

        foreach (var name in names)
        {
            OnPropertyChanged(name);
        }

        CapNhatBaoCaoMenuVisibility();
    }

    public bool IsTongQuanSelected => SelectedMenu == "Tổng quan";
    public bool IsHangHoaSelected => SelectedMenu == "Hàng hóa";
    public bool IsHoaDonSelected => SelectedMenu == "Hóa đơn";
    public bool IsKhachHangSelected => SelectedMenu == "Khách hàng";
    public bool IsNhaCungCapSelected => SelectedMenu == "Nhà cung cấp";
    public bool IsSoQuySelected => SelectedMenu == "Sổ quỹ";

    // Báo cáo và Phiếu nhập hàng có vùng nội dung riêng nên không dùng chung TabControl dữ liệu.
    // Màn nào có vùng nội dung riêng thì không được bật TabControl dữ liệu,
    // nếu không TabControl sẽ hiện chồng lên màn đó.
    public bool IsDataSectionSelected =>
        !IsTongQuanSelected
        && !IsBaoCaoSectionSelected
        && !IsThongTinTiemSelected
        && !IsPhieuNhapHangSelected;

    /// <summary>Màn "Thông tin tiệm" có vùng nội dung riêng, không nằm trong TabControl dữ liệu.</summary>
    public bool IsThongTinTiemSelected => SelectedMenu == "Thông tin tiệm";

    /// <summary>Được phép xem màn thông tin tiệm.</summary>
    public bool CanViewStoreInfo => Quyen.HasPermission(Session.CurrentUser, PermissionKeys.StoreInfoView)
        || Quyen.HasPermission(Session.CurrentUser, PermissionKeys.SettingsView)
        || Quyen.IsAdmin(Session.CurrentUser);

    public bool CanViewDashboard => Quyen.HasPermission(Session.CurrentUser, PermissionKeys.DashboardView) || Quyen.IsAdmin(Session.CurrentUser);
    public bool CanViewProducts => Quyen.HasPermission(Session.CurrentUser, PermissionKeys.ProductsView) || Quyen.IsAdmin(Session.CurrentUser);
    public bool CanViewPurchases => Quyen.HasPermission(Session.CurrentUser, PermissionKeys.PurchasesView) || Quyen.IsAdmin(Session.CurrentUser);
    public bool CanViewInvoices => Quyen.HasPermission(Session.CurrentUser, PermissionKeys.InvoicesView) || Quyen.IsAdmin(Session.CurrentUser);
    public bool CanViewSales => Quyen.HasPermission(Session.CurrentUser, PermissionKeys.SalesView) || Quyen.HasPermission(Session.CurrentUser, PermissionKeys.SalesPayment) || Quyen.IsAdmin(Session.CurrentUser);
    public bool CanViewCustomers => Quyen.HasPermission(Session.CurrentUser, PermissionKeys.CustomersView) || Quyen.IsAdmin(Session.CurrentUser);
    public bool CanViewSuppliers => Quyen.HasPermission(Session.CurrentUser, PermissionKeys.SuppliersView) || Quyen.IsAdmin(Session.CurrentUser);
    public bool CanViewCashBook => Quyen.HasPermission(Session.CurrentUser, PermissionKeys.CashBookView) || Quyen.IsAdmin(Session.CurrentUser);
    public bool CanViewReports => Quyen.HasPermission(Session.CurrentUser, PermissionKeys.ReportsView)
        || Quyen.HasAnyPermission(
            Session.CurrentUser,
            PermissionKeys.ReportsEndOfDay, PermissionKeys.ReportsSales,
            PermissionKeys.ReportsProducts, PermissionKeys.ReportsPurchases)
        || Quyen.IsAdmin(Session.CurrentUser);
    public bool CanViewUsers => Quyen.HasPermission(Session.CurrentUser, PermissionKeys.UsersView) || Quyen.HasPermission(Session.CurrentUser, PermissionKeys.UsersCreate) || Quyen.HasPermission(Session.CurrentUser, PermissionKeys.UsersAssignPermission) || Quyen.IsAdmin(Session.CurrentUser);
    public bool CanViewSettings => Quyen.HasPermission(Session.CurrentUser, PermissionKeys.SettingsView) || Quyen.IsAdmin(Session.CurrentUser);

    public bool CanManageUsers
    {
        get
        {
            var u = Session.CurrentUser;
            if (u == null) return false;
            if (Quyen.IsAdmin(u)) return true;
            return Session.HasPermission(PermissionKeys.UsersView) || Session.HasPermission(PermissionKeys.UsersAssignPermission) || Session.HasPermission(PermissionKeys.UsersCreate);
        }
    }

    // ===== Quyền theo từng chức năng chi tiết (dùng cho IsVisible/IsEnabled của nút) =====

    private static bool CoQuyen(string key) => Quyen.HasPermission(Session.CurrentUser, key);

    // Hàng hóa
    public bool CanCreateProduct => CoQuyen(PermissionKeys.ProductsCreate);
    public bool CanEditProduct => CoQuyen(PermissionKeys.ProductsEdit);
    public bool CanDeleteProduct => CoQuyen(PermissionKeys.ProductsDelete);
    public bool CanImportProduct => CoQuyen(PermissionKeys.ProductsImport);
    public bool CanExportProduct => CoQuyen(PermissionKeys.ProductsExport);
    public bool CanUpdateProductPrice => CoQuyen(PermissionKeys.ProductsUpdatePrice);
    public bool CanUpdateProductCost => CoQuyen(PermissionKeys.ProductsUpdateCost);
    public bool CanAdjustStock => CoQuyen(PermissionKeys.ProductsAdjustStock);
    public bool CanViewProductDetail => CoQuyen(PermissionKeys.ProductsDetail);

    // Bán hàng
    public bool CanSearchProduct => CoQuyen(PermissionKeys.SalesSearchProduct);
    public bool CanAddProductToSale => CoQuyen(PermissionKeys.SalesAddProduct);
    public bool CanEditSaleQuantity => CoQuyen(PermissionKeys.SalesEditQuantity);
    public bool CanRemoveProductFromSale => CoQuyen(PermissionKeys.SalesRemoveProduct);
    public bool CanApplySaleDiscount => CoQuyen(PermissionKeys.SalesDiscount);
    public bool CanPaySale => CoQuyen(PermissionKeys.SalesPayment);
    public bool CanPrintSaleInvoice => CoQuyen(PermissionKeys.SalesPrint);
    public bool CanCancelSaleInvoice => CoQuyen(PermissionKeys.SalesCancel);
    public bool CanViewSaleHistory => CoQuyen(PermissionKeys.SalesHistory);

    // Hóa đơn
    public bool CanViewInvoiceDetail => CoQuyen(PermissionKeys.InvoicesDetail);
    public bool CanCreateInvoice => CoQuyen(PermissionKeys.InvoicesCreate);
    public bool CanEditInvoice => CoQuyen(PermissionKeys.InvoicesEdit) || CoQuyen(PermissionKeys.InvoicesDetail);
    public bool CanCancelInvoice => CoQuyen(PermissionKeys.InvoicesCancel) || CoQuyen(PermissionKeys.SalesCancel);
    public bool CanRecreateInvoice => CoQuyen(PermissionKeys.InvoicesCreate) || CoQuyen(PermissionKeys.SalesPayment);
    public bool CanDeleteInvoice => CoQuyen(PermissionKeys.InvoicesDelete);
    public bool CanPrintInvoice => CoQuyen(PermissionKeys.InvoicesPrint);
    public bool CanImportInvoice => CoQuyen(PermissionKeys.InvoicesImport);
    public bool CanExportInvoice => CoQuyen(PermissionKeys.InvoicesExport);

    // Khách hàng
    public bool CanCreateCustomer => CoQuyen(PermissionKeys.CustomersCreate);
    public bool CanEditCustomer => CoQuyen(PermissionKeys.CustomersEdit);
    public bool CanDeleteCustomer => CoQuyen(PermissionKeys.CustomersDelete) && Quyen.IsAdmin(Session.CurrentUser);
    public bool CanImportCustomer => CoQuyen(PermissionKeys.CustomersImport);
    public bool CanExportCustomer => CoQuyen(PermissionKeys.CustomersExport);
    public bool CanViewCustomerDetail => CoQuyen(PermissionKeys.CustomersDetail);
    public bool CanViewCustomerDebt => CoQuyen(PermissionKeys.CustomersDebtView);
    public bool CanCollectCustomerDebt => CoQuyen(PermissionKeys.CustomersDebtPay);

    // Nhà cung cấp
    public bool CanCreateSupplier => CoQuyen(PermissionKeys.SuppliersCreate);
    public bool CanEditSupplier => CoQuyen(PermissionKeys.SuppliersEdit);
    public bool CanDeleteSupplier => CoQuyen(PermissionKeys.SuppliersDelete) && Quyen.IsAdmin(Session.CurrentUser);
    public bool CanImportSupplier => CoQuyen(PermissionKeys.SuppliersImport);
    public bool CanExportSupplier => CoQuyen(PermissionKeys.SuppliersExport);
    public bool CanViewSupplierDetail => CoQuyen(PermissionKeys.SuppliersDetail);
    public bool CanViewSupplierDebt => CoQuyen(PermissionKeys.SuppliersDebtView);
    public bool CanPaySupplierDebt => CoQuyen(PermissionKeys.SuppliersDebtPay);

    // Phiếu nhập
    public bool CanCreatePurchase => CoQuyen(PermissionKeys.PurchasesCreate);
    public bool CanEditPurchase => CoQuyen(PermissionKeys.PurchasesEdit);
    public bool CanDeletePurchase => CoQuyen(PermissionKeys.PurchasesDelete);
    public bool CanImportPurchase => CoQuyen(PermissionKeys.PurchasesImport);
    public bool CanExportPurchase => CoQuyen(PermissionKeys.PurchasesExport);
    public bool CanPrintPurchase => CoQuyen(PermissionKeys.PurchasesPrint);
    public bool CanViewPurchaseDetail => CoQuyen(PermissionKeys.PurchasesDetail);

    // Sổ quỹ
    public bool CanCreateReceipt => CoQuyen(PermissionKeys.CashBookCreateReceipt);
    public bool CanCreatePayment => CoQuyen(PermissionKeys.CashBookCreatePayment);
    public bool CanEditCashBook => CoQuyen(PermissionKeys.CashBookEdit);
    public bool CanDeleteCashBook => CoQuyen(PermissionKeys.CashBookDelete);
    public bool CanCancelCashBook => CoQuyen(PermissionKeys.CashBookCancel);
    public bool CanImportCashBook => CoQuyen(PermissionKeys.CashBookImport);
    public bool CanExportCashBook => CoQuyen(PermissionKeys.CashBookExport);
    public bool CanViewCashBookBalance => CoQuyen(PermissionKeys.CashBookBalance);
    public bool CanInitCashBook => CoQuyen(PermissionKeys.CashBookInit);
    public bool CanSetOpeningBalance => CoQuyen(PermissionKeys.CashBookOpeningBalance);
    public bool CanViewCashBookDetail => CoQuyen(PermissionKeys.CashBookDetail);

    // Báo cáo
    public bool CanViewReportEndOfDay => CoQuyen(PermissionKeys.ReportsEndOfDay);
    public bool CanViewReportSales => CoQuyen(PermissionKeys.ReportsSales);
    public bool CanViewReportProducts => CoQuyen(PermissionKeys.ReportsProducts);
    public bool CanViewReportPurchases => CoQuyen(PermissionKeys.ReportsPurchases);
    public bool CanViewReportSuppliers => CoQuyen(PermissionKeys.ReportsPurchases);
    public bool CanViewRevenue => CoQuyen(PermissionKeys.ReportsRevenue);
    public bool CanViewProfit => CoQuyen(PermissionKeys.ReportsProfit);
    public bool CanViewCost => CoQuyen(PermissionKeys.ReportsCost);
    public bool CanPrintReport => CoQuyen(PermissionKeys.ReportsPrint);
    public bool CanExportReport => CoQuyen(PermissionKeys.ReportsExport);

    // Tài khoản
    public bool CanCreateUser => CoQuyen(PermissionKeys.UsersCreate);
    public bool CanEditUser => CoQuyen(PermissionKeys.UsersEdit);
    public bool CanDeleteUser => CoQuyen(PermissionKeys.UsersDelete);
    public bool CanAssignPermission => CoQuyen(PermissionKeys.UsersAssignPermission);
    public bool CanLockUser => CoQuyen(PermissionKeys.UsersLock);
    public bool CanUnlockUser => CoQuyen(PermissionKeys.UsersUnlock);
    public bool CanResetPassword => CoQuyen(PermissionKeys.UsersResetPassword);

    // Cài đặt / Thông tin tiệm
    public bool CanEditSettings => CoQuyen(PermissionKeys.SettingsEdit);
    public bool CanEditStoreInfo => CoQuyen(PermissionKeys.StoreInfoEdit);

    /// <summary>Kiểm tra quyền ngay tại thời điểm gọi lệnh (bắt được cả trường hợp gọi trực tiếp).</summary>
    private async Task<bool> KiemTraQuyenAsync(string key, string message)
    {
        if (CoQuyen(key))
        {
            return true;
        }

        await ShowMessageAsync("Thông báo", message);
        return false;
    }

    // =========================================================
    // BỘ LỌC NGÀY — MÀN BÁO CÁO PHIẾU NHẬP HÀNG
    // =========================================================

    [RelayCommand]
    private async Task SetBaoCaoPhieuNhapDateTodayAsync()
    {
        var today = DateTime.Today;
        await ApDungKhoangNgayBaoCaoPhieuNhapAsync("TODAY", today, today);
    }

    [RelayCommand]
    private async Task SetBaoCaoPhieuNhapDateYesterdayAsync()
    {
        var yesterday = DateTime.Today.AddDays(-1);
        await ApDungKhoangNgayBaoCaoPhieuNhapAsync("YESTERDAY", yesterday, yesterday);
    }

    [RelayCommand]
    private async Task SetBaoCaoPhieuNhapDateLast7DaysAsync()
    {
        var today = DateTime.Today;
        await ApDungKhoangNgayBaoCaoPhieuNhapAsync("LAST_7_DAYS", today.AddDays(-6), today);
    }

    [RelayCommand]
    private async Task SetBaoCaoPhieuNhapDateThisMonthAsync()
    {
        var today = DateTime.Today;
        await ApDungKhoangNgayBaoCaoPhieuNhapAsync("THIS_MONTH", new DateTime(today.Year, today.Month, 1), today);
    }

    [RelayCommand]
    private async Task SetBaoCaoPhieuNhapDateAllAsync()
    {
        await ApDungKhoangNgayBaoCaoPhieuNhapAsync("ALL", null, null);
    }

    [RelayCommand]
    private async Task ApDungKhoangNgayBaoCaoPhieuNhapAsync()
    {
        if (!CoKhoangNgayChonHopLe)
            return;

        await ApDungKhoangNgayBaoCaoPhieuNhapAsync(
            "CUSTOM",
            BaoCaoPhieuNhapTuNgayChon!.Value.Date,
            BaoCaoPhieuNhapDenNgayChon!.Value.Date);
    }

    [RelayCommand]
    private void HuyKhoangNgayBaoCaoPhieuNhap()
    {
        // Khôi phục lại ngày chọn theo ngày đang áp dụng
        _baoCaoPhieuNhapTuNgayChon = BaoCaoPhieuNhapTuNgay;
        _baoCaoPhieuNhapDenNgayChon = BaoCaoPhieuNhapDenNgay;
        BaoCaoPhieuNhapDateErrorMessage = "";
        OnPropertyChanged(nameof(BaoCaoPhieuNhapTuNgayChon));
        OnPropertyChanged(nameof(BaoCaoPhieuNhapDenNgayChon));
        OnPropertyChanged(nameof(CoKhoangNgayChonHopLe));
    }

    [RelayCommand]
    private async Task BaoCaoPhieuNhapDatePrevDayAsync()
    {
        if (_baoCaoPhieuNhapKieuNgay == "ALL")
            return;

        var start = BaoCaoPhieuNhapTuNgay?.Date;
        var end = BaoCaoPhieuNhapDenNgay?.Date;

        if (!start.HasValue || !end.HasValue)
        {
            var yesterday = DateTime.Today.AddDays(-1);
            await ApDungKhoangNgayBaoCaoPhieuNhapAsync("YESTERDAY", yesterday, yesterday);
            return;
        }

        DateTime nextStart;
        DateTime nextEnd;

        if (_baoCaoPhieuNhapKieuNgay == "THIS_MONTH")
        {
            // Dịch chuyển sang tháng trước
            var prevMonthStart = new DateTime(start.Value.Year, start.Value.Month, 1).AddMonths(-1);
            var prevMonthEnd = prevMonthStart.AddMonths(1).AddDays(-1);
            nextStart = prevMonthStart;
            nextEnd = prevMonthEnd;
        }
        else if (_baoCaoPhieuNhapKieuNgay == "LAST_7_DAYS")
        {
            // Dịch chuyển 7 ngày trước đó
            var duration = 7;
            nextStart = start.Value.AddDays(-duration);
            nextEnd = end.Value.AddDays(-duration);
        }
        else
        {
            // Nếu 1 ngày hoặc tùy chọn:
            var diff = (end.Value - start.Value).Days;
            if (diff == 0)
            {
                nextStart = start.Value.AddDays(-1);
                nextEnd = end.Value.AddDays(-1);
            }
            else
            {
                // Dịch chuyển cả khoảng thời gian tương ứng
                var shift = diff + 1;
                nextStart = start.Value.AddDays(-shift);
                nextEnd = end.Value.AddDays(-shift);
            }
        }

        var kieuNgayMoi = KieuNgayBaoCaoPhieuNhap(nextStart, nextEnd, _baoCaoPhieuNhapKieuNgay);
        await ApDungKhoangNgayBaoCaoPhieuNhapAsync(kieuNgayMoi, nextStart, nextEnd);
    }

    [RelayCommand]
    private async Task BaoCaoPhieuNhapDateNextDayAsync()
    {
        if (!CanBaoCaoPhieuNhapDateNext)
            return;

        var start = BaoCaoPhieuNhapTuNgay?.Date;
        var end = BaoCaoPhieuNhapDenNgay?.Date;
        var today = DateTime.Today;

        if (!start.HasValue || !end.HasValue)
            return;

        DateTime nextStart;
        DateTime nextEnd;

        if (_baoCaoPhieuNhapKieuNgay == "THIS_MONTH")
        {
            // Dịch chuyển sang tháng kế tiếp, chặn không vượt quá ngày hôm nay
            var nextMonthStart = new DateTime(start.Value.Year, start.Value.Month, 1).AddMonths(1);
            var nextMonthEnd = nextMonthStart.AddMonths(1).AddDays(-1);
            if (nextMonthEnd > today)
                nextMonthEnd = today;
            nextStart = nextMonthStart;
            nextEnd = nextMonthEnd;
        }
        else if (_baoCaoPhieuNhapKieuNgay == "LAST_7_DAYS")
        {
            var duration = 7;
            nextStart = start.Value.AddDays(duration);
            nextEnd = end.Value.AddDays(duration);
            if (nextEnd > today)
            {
                nextEnd = today;
                nextStart = today.AddDays(-6);
            }
        }
        else
        {
            var diff = (end.Value - start.Value).Days;
            if (diff == 0)
            {
                nextStart = start.Value.AddDays(1);
                nextEnd = end.Value.AddDays(1);
            }
            else
            {
                var shift = diff + 1;
                nextStart = start.Value.AddDays(shift);
                nextEnd = end.Value.AddDays(shift);
                if (nextEnd > today)
                {
                    nextEnd = today;
                    nextStart = today.AddDays(-diff);
                }
            }
        }

        if (nextEnd > today)
            nextEnd = today;

        var kieuNgayMoi = KieuNgayBaoCaoPhieuNhap(nextStart, nextEnd, _baoCaoPhieuNhapKieuNgay);
        await ApDungKhoangNgayBaoCaoPhieuNhapAsync(kieuNgayMoi, nextStart, nextEnd);
    }

    private async Task ApDungKhoangNgayBaoCaoPhieuNhapAsync(
        string kieuNgay,
        DateTime? tuNgay,
        DateTime? denNgay)
    {
        if (tuNgay.HasValue && denNgay.HasValue && tuNgay.Value.Date > denNgay.Value.Date)
            return;

        BaoCaoPhieuNhapTuNgay = tuNgay;
        BaoCaoPhieuNhapDenNgay = denNgay;

        // Đồng bộ biến chọn trong popover Tùy chọn
        _baoCaoPhieuNhapTuNgayChon = tuNgay;
        _baoCaoPhieuNhapDenNgayChon = denNgay;
        BaoCaoPhieuNhapDateErrorMessage = "";
        OnPropertyChanged(nameof(BaoCaoPhieuNhapTuNgayChon));
        OnPropertyChanged(nameof(BaoCaoPhieuNhapDenNgayChon));
        OnPropertyChanged(nameof(CoKhoangNgayChonHopLe));

        DoiKieuNgayBaoCaoPhieuNhap(kieuNgay);
        BaoCaoPhieuNhapPage = 1;
        await LoadBaoCaoPhieuNhapAsync();
    }

    private void DoiKieuNgayBaoCaoPhieuNhap(string kieuNgay)
    {
        _baoCaoPhieuNhapKieuNgay = kieuNgay;
        OnPropertyChanged(nameof(IsBaoCaoPhieuNhapDateToday));
        OnPropertyChanged(nameof(IsBaoCaoPhieuNhapDateYesterday));
        OnPropertyChanged(nameof(IsBaoCaoPhieuNhapDateLast7Days));
        OnPropertyChanged(nameof(IsBaoCaoPhieuNhapDateThisMonth));
        OnPropertyChanged(nameof(IsBaoCaoPhieuNhapDateCustom));
        OnPropertyChanged(nameof(IsBaoCaoPhieuNhapDateAll));
        OnPropertyChanged(nameof(BaoCaoPhieuNhapDateDisplayText));
        OnPropertyChanged(nameof(CanBaoCaoPhieuNhapDateNext));
        OnPropertyChanged(nameof(CanBaoCaoPhieuNhapDatePrev));
        OnPropertyChanged(nameof(BaoCaoPhieuNhapDatePrevTooltip));
        OnPropertyChanged(nameof(BaoCaoPhieuNhapDateNextTooltip));
    }

    private static string KieuNgayBaoCaoPhieuNhap(DateTime? tuNgay, DateTime? denNgay, string? currentKieu = null)
    {
        if (!tuNgay.HasValue || !denNgay.HasValue)
            return "ALL";

        var today = DateTime.Today;
        if (tuNgay.Value == today && denNgay.Value == today)
            return "TODAY";
        if (tuNgay.Value == today.AddDays(-1) && denNgay.Value == today.AddDays(-1))
            return "YESTERDAY";
        if (tuNgay.Value == today.AddDays(-6) && denNgay.Value == today)
            return "LAST_7_DAYS";
        if (tuNgay.Value == new DateTime(today.Year, today.Month, 1) && denNgay.Value == today)
            return "THIS_MONTH";

        return "CUSTOM";
    }

    /// <summary>
    /// FEATURE #103 (Phần 3): Mở trực tiếp chứng từ hoặc màn hình quản lý tương ứng khi nhấn mã chứng từ trên Nhật ký hoạt động.
    /// </summary>
    public async Task MoChungTuTuNhatKyAsync(TongQuanHoatDongTaiKhoanCon? item)
    {
        if (item is null)
            return;

        var maClean = item.MaChungTuSach;
        var id = item.DoiTuongId;
        var doiTuong = item.DoiTuong?.Trim().ToUpperInvariant() ?? "";
        var hanhDong = item.HanhDong?.Trim().ToLowerInvariant() ?? "";
        var maUpper = maClean.ToUpperInvariant();

        try
        {
            // 1. Phiếu nhập hàng (bao gồm phiếu đã hủy)
            if (doiTuong == "PHIEU_NHAP" || maUpper.StartsWith("PN"))
            {
                if (CanViewPurchases)
                {
                    IsSalesPanelVisible = false;
                    BaoCaoPhieuNhapSearch = maClean;
                    BaoCaoPhieuNhapPage = 1;
                    SelectedMenu = "Phiếu nhập hàng";
                    _baoCaoPhieuNhapLoaded = true;
                    _ = LoadBaoCaoPhieuNhapAsync();
                }

                PhieuNhapHangDetail? detail = null;
                if (id is > 0 && id.Value <= uint.MaxValue)
                    detail = await _db.GetPhieuNhapHangDetailAsync((uint)id.Value);
                if (detail is null && !string.IsNullOrWhiteSpace(maClean))
                    detail = await _db.GetPhieuNhapHangDetailTheoMaAsync(maClean);

                if (detail is null)
                {
                    var label = string.IsNullOrWhiteSpace(maClean) ? $"ID {id}" : maClean;
                    StatusMessage = $"Phiếu nhập {label} không còn tồn tại trong hệ thống.";
                    if (OwnerWindow is not null)
                        await ShowMessageAsync("Không tìm thấy chứng từ", $"Phiếu nhập {label} không còn tồn tại trong cơ sở dữ liệu (có thể đã bị xóa).");
                    return;
                }

                await HienThiChiTietPhieuNhapAsync(detail.PhieuNhapId, detail.MaPhieuNhap);
                return;
            }

            // 2. Hóa đơn bán hàng (bao gồm hóa đơn đã hủy)
            if (doiTuong == "HOA_DON" || maUpper.StartsWith("HD"))
            {
                var maHoaDon = maClean;
                if (string.IsNullOrWhiteSpace(maHoaDon) && id is > 0)
                    maHoaDon = await _db.GetMaHoaDonTheoIdAsync(id.Value) ?? "";

                if (CanViewInvoices)
                {
                    IsSalesPanelVisible = false;
                    if (!string.IsNullOrWhiteSpace(maHoaDon))
                        InvoiceSearch = maHoaDon;
                    SelectedMenu = "Hóa đơn";
                    await SearchInvoicesAsync(giuTrang: false);
                }

                var receipt = !string.IsNullOrWhiteSpace(maHoaDon)
                    ? await _db.GetHoaDonBanHangTheoMaAsync(maHoaDon)
                    : null;

                if (receipt is null)
                {
                    var label = string.IsNullOrWhiteSpace(maHoaDon) ? $"ID {id}" : maHoaDon;
                    StatusMessage = $"Hóa đơn {label} không còn tồn tại trong hệ thống.";
                    if (OwnerWindow is not null)
                        await ShowMessageAsync("Không tìm thấy chứng từ", $"Hóa đơn {label} không còn tồn tại trong cơ sở dữ liệu (có thể đã bị xóa).");
                    return;
                }

                if (OwnerWindow is not null)
                {
                    receipt.ThongTinTiem = await LayThongTinTiemChoHoaDonAsync();
                    var invoiceWindow = new InvoiceWindow(
                        receipt,
                        ThuCongNoTuChiTietHoaDonAsync,
                        XuLySauKhiHuyHoaDonAsync,
                        TaoLaiHoaDonTuMaHoaDonAsync);
                    await invoiceWindow.ShowDialog(OwnerWindow);
                }
                return;
            }

            // 3. Phiếu thu nợ / hủy thu nợ khách hàng (bao gồm phiếu đã hủy)
            var laThuNoKh = doiTuong == "CONG_NO_KH"
                || (doiTuong == "KHACH_HANG" && (hanhDong.Contains("thu nợ") || maUpper.StartsWith("PT") || maUpper.StartsWith("TTCN")));
            if (laThuNoKh)
            {
                var chiTiet = await _db.GetChiTietThanhToanKhachHangTheoMaAsync(maClean, id);
                if (chiTiet is null)
                {
                    if (!string.IsNullOrWhiteSpace(maClean))
                    {
                        var sq = await _db.GetSoQuyChiTietAsync(maClean);
                        if (sq is not null)
                        {
                            if (CanViewCashBook)
                            {
                                IsSalesPanelVisible = false;
                                SoQuySearchText = maClean;
                                SelectedMenu = "Sổ quỹ";
                            }
                            SoQuyChiTietDangXem = sq;
                            IsSoQuyChiTietVisible = true;
                            return;
                        }
                    }

                    var label = string.IsNullOrWhiteSpace(maClean) ? $"ID {id}" : maClean;
                    StatusMessage = $"Phiếu thu nợ {label} không còn tồn tại trong hệ thống.";
                    if (OwnerWindow is not null)
                        await ShowMessageAsync("Không tìm thấy chứng từ", $"Phiếu thu nợ {label} không còn tồn tại trong cơ sở dữ liệu.");
                    return;
                }

                if (CanViewCustomers && !string.IsNullOrWhiteSpace(chiTiet.MaKhachHang))
                {
                    IsSalesPanelVisible = false;
                    CustomerSearch = chiTiet.MaKhachHang;
                    SelectedMenu = "Khách hàng";
                }

                if (OwnerWindow is not null)
                {
                    var dialog = new ChiTietThanhToanKhachHangWindow(_db, chiTiet);
                    await dialog.ShowDialog(OwnerWindow);
                }
                return;
            }

            // 4. Phiếu thanh toán công nợ NCC / hủy thanh toán NCC (bao gồm phiếu đã hủy)
            var laThanhToanNcc = doiTuong == "CONG_NO_NCC"
                || (doiTuong == "NHA_CUNG_CAP" && (hanhDong.Contains("thanh toán") || maUpper.StartsWith("PC") || maUpper.StartsWith("TTNCC")));
            if (laThanhToanNcc)
            {
                var info = await _db.GetThongTinThanhToanNhaCungCapTheoMaAsync(maClean, id);
                if (info is null)
                {
                    if (!string.IsNullOrWhiteSpace(maClean))
                    {
                        var sq = await _db.GetSoQuyChiTietAsync(maClean);
                        if (sq is not null)
                        {
                            if (CanViewCashBook)
                            {
                                IsSalesPanelVisible = false;
                                SoQuySearchText = maClean;
                                SelectedMenu = "Sổ quỹ";
                            }
                            SoQuyChiTietDangXem = sq;
                            IsSoQuyChiTietVisible = true;
                            return;
                        }
                    }

                    var label = string.IsNullOrWhiteSpace(maClean) ? $"ID {id}" : maClean;
                    StatusMessage = $"Phiếu thanh toán NCC {label} không còn tồn tại trong hệ thống.";
                    if (OwnerWindow is not null)
                        await ShowMessageAsync("Không tìm thấy chứng từ", $"Phiếu thanh toán nhà cung cấp {label} không còn tồn tại trong cơ sở dữ liệu.");
                    return;
                }

                if (CanViewSuppliers)
                {
                    IsSalesPanelVisible = false;
                    SupplierSearch = string.IsNullOrWhiteSpace(info.Value.MaNhaCungCap) ? info.Value.TenNhaCungCap : info.Value.MaNhaCungCap;
                    SelectedMenu = "Nhà cung cấp";
                }

                if (OwnerWindow is not null)
                {
                    var win = new LichSuThanhToanNhaCungCapWindow(
                        _db,
                        info.Value.NhaCungCapId,
                        info.Value.MaNhaCungCap ?? "",
                        info.Value.TenNhaCungCap,
                        info.Value.MaGiaoDich);
                    await win.ShowDialog(OwnerWindow);
                }
                return;
            }

            // 5. Phiếu thu / chi Sổ quỹ (bao gồm phiếu đã hủy)
            if (doiTuong == "SO_QUY" || maUpper.StartsWith("PT") || maUpper.StartsWith("PC") || maUpper.StartsWith("CTM"))
            {
                if (CanViewCashBook)
                {
                    IsSalesPanelVisible = false;
                    if (!string.IsNullOrWhiteSpace(maClean))
                        SoQuySearchText = maClean;
                    SelectedMenu = "Sổ quỹ";
                }

                var chiTiet = !string.IsNullOrWhiteSpace(maClean)
                    ? await _db.GetSoQuyChiTietAsync(maClean)
                    : null;

                if (chiTiet is null)
                {
                    var label = string.IsNullOrWhiteSpace(maClean) ? $"ID {id}" : maClean;
                    StatusMessage = $"Phiếu sổ quỹ {label} không còn tồn tại trong hệ thống.";
                    if (OwnerWindow is not null)
                        await ShowMessageAsync("Không tìm thấy chứng từ", $"Phiếu sổ quỹ {label} không còn tồn tại trong cơ sở dữ liệu.");
                    return;
                }

                SoQuyChiTietDangXem = chiTiet;
                IsSoQuyChiTietVisible = true;
                return;
            }

            // 6. Sản phẩm
            if (doiTuong == "SAN_PHAM" || maUpper.StartsWith("SP"))
            {
                SanPham? sp = null;
                if (id is > 0 && id.Value <= uint.MaxValue)
                    sp = await _db.GetSanPhamByIdAsync((uint)id.Value);
                if (sp is null && !string.IsNullOrWhiteSpace(maClean))
                    sp = await _db.GetSanPhamTheoMaAsync(maClean);

                if (CanViewProducts)
                {
                    IsSalesPanelVisible = false;
                    ProductSearch = !string.IsNullOrWhiteSpace(maClean) ? maClean : (sp?.MaSanPham ?? "");
                    SelectedMenu = "Hàng hóa";
                    _ = RefreshProductsAsync();
                }

                if (sp is null)
                {
                    var label = string.IsNullOrWhiteSpace(maClean) ? $"ID {id}" : maClean;
                    StatusMessage = $"Hàng hóa {label} không còn tồn tại trong hệ thống.";
                    if (OwnerWindow is not null)
                        await ShowMessageAsync("Không tìm thấy dữ liệu", $"Sản phẩm {label} không còn tồn tại trong cơ sở dữ liệu (có thể đã bị xóa).");
                    return;
                }

                if (OwnerWindow is not null)
                    await SuaSanPhamAsync(sp);
                return;
            }

            // 7. Khách hàng
            if (doiTuong == "KHACH_HANG" || maUpper.StartsWith("KH"))
            {
                KhachHang? kh = null;
                if (id is > 0 && id.Value <= uint.MaxValue)
                    kh = await _db.GetKhachHangByIdAsync((uint)id.Value);
                if (kh is null && !string.IsNullOrWhiteSpace(maClean))
                    kh = await _db.GetKhachHangTheoMaAsync(maClean);

                if (kh is null)
                {
                    var label = string.IsNullOrWhiteSpace(maClean) ? $"ID {id}" : maClean;
                    StatusMessage = $"Khách hàng {label} không còn tồn tại trong hệ thống.";
                    if (OwnerWindow is not null)
                        await ShowMessageAsync("Không tìm thấy dữ liệu", $"Khách hàng {label} không còn tồn tại trong cơ sở dữ liệu (có thể đã bị xóa).");
                    return;
                }

                if (CanViewCustomers)
                {
                    IsSalesPanelVisible = false;
                    CustomerSearch = !string.IsNullOrWhiteSpace(kh.MaKhachHang) ? kh.MaKhachHang : kh.TenKhachHang;
                    SelectedMenu = "Khách hàng";
                    await LoadCustomersAsync();
                    var row = CustomerRows.FirstOrDefault(r => r.CustomerId == kh.Id);
                    if (row is not null)
                        await MoChiTietKhachHangAsync(row);
                }
                return;
            }

            // 8. Nhà cung cấp
            if (doiTuong == "NHA_CUNG_CAP" || maUpper.StartsWith("NCC"))
            {
                NhaCungCap? ncc = null;
                if (id is > 0 && id.Value <= uint.MaxValue)
                    ncc = await _db.GetNhaCungCapByIdAsync((uint)id.Value);
                if (ncc is null && !string.IsNullOrWhiteSpace(maClean))
                    ncc = await _db.GetNhaCungCapTheoMaAsync(maClean);

                if (ncc is null)
                {
                    var label = string.IsNullOrWhiteSpace(maClean) ? $"ID {id}" : maClean;
                    StatusMessage = $"Nhà cung cấp {label} không còn tồn tại trong hệ thống.";
                    if (OwnerWindow is not null)
                        await ShowMessageAsync("Không tìm thấy dữ liệu", $"Nhà cung cấp {label} không còn tồn tại trong cơ sở dữ liệu (có thể đã bị xóa).");
                    return;
                }

                if (CanViewSuppliers)
                {
                    IsSalesPanelVisible = false;
                    SupplierSearch = !string.IsNullOrWhiteSpace(ncc.MaNhaCungCap) ? ncc.MaNhaCungCap : ncc.TenNhaCungCap;
                    SelectedMenu = "Nhà cung cấp";
                    await LoadSupplierPageAsync();
                    var row = SupplierRows.FirstOrDefault(r => r.SupplierId == ncc.Id);
                    if (row is not null)
                        await ToggleSupplierDetailAsync(row);
                }
                return;
            }

            // 9. Tài khoản / Phân quyền
            if ((doiTuong == "NGUOI_DUNG" || doiTuong == "VAI_TRO") && OwnerWindow is not null && CanManageUsers)
            {
                var usersWindow = new UsersWindow();
                await usersWindow.ShowDialog(OwnerWindow);
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"Không mở được chứng từ {maClean}: {ex.Message}";
            SafeLog.WriteError($"Loi mo chung tu tu nhat ky ({maClean})", ex);
            if (OwnerWindow is not null)
                await ShowMessageAsync("Không mở được chứng từ", ex.Message);
        }
    }

}
