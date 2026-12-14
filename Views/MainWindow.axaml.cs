using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ShopHoa.Controls;
using ShopHoa.Helpers;
using ShopHoa.Models;
using ShopHoa.Services;
using ShopHoa.ViewModels;
namespace ShopHoa.Views;

public partial class MainWindow : Window
{
    private HelpWindow? _helpWindow;
    private bool _dangThemSanPhamBanHang;
    private bool _dangChonKhachHangBan;
    private bool _dangThemSanPhamNhapHang;
    private bool _suppressQuantityTextChanged;
    private TextBox? _suppressQuantityBox;

    public MainWindow()
    {
        InitializeComponent();

        var viewModel = new MainWindowViewModel
        {
            OwnerWindow = this
        };

        DataContext = viewModel;

        viewModel.SaleCartItemAddedOrUpdated += FocusCartItemQuantity;
        viewModel.FocusGiaNhapRequested += FocusImportItemPrice;

        AddHandler(KeyDownEvent, OnGlobalKeyDown, RoutingStrategies.Tunnel);
        AddHandler(PointerWheelChangedEvent, OnGlobalPointerWheelChanged, RoutingStrategies.Tunnel);

        // Dùng chung cơ chế NumericTextEdit cho mọi ô số lượng (bán hàng & nhập hàng):
        // tự gắn trước lần click/focus đầu tiên để SelectAll và bàn phím số hoạt động đồng nhất.
        AddHandler(InputElement.PointerPressedEvent, (sender, e) =>
        {
            if (TimQuantityTextBox(e.Source as StyledElement) is { } tb)
                EnsureQuantityBoxBehavior(tb);
        }, RoutingStrategies.Tunnel, handledEventsToo: true);

        AddHandler(InputElement.GotFocusEvent, (sender, e) =>
        {
            if (e.Source is TextBox tb && (tb.Classes.Contains("cartQuantityBox") || tb.Classes.Contains("importQuantityBox")))
            {
                var wasAttached = NumericTextEdit.IsSelectAllAttached(tb);
                EnsureQuantityBoxBehavior(tb);
                if (!wasAttached)
                    NumericTextEdit.TriggerSelectAllOnFocus(tb);
            }
        }, RoutingStrategies.Bubble, handledEventsToo: true);

        viewModel.PropertyChanged += (sender, e) =>
        {
            if (e.PropertyName == nameof(MainWindowViewModel.IsSalesPanelVisible))
            {
                if (viewModel.IsSalesPanelVisible)
                {
                    Avalonia.Threading.Dispatcher.UIThread.Post(() => FocusControl("SaleSearchBox"), Avalonia.Threading.DispatcherPriority.Loaded);
                }
            }
            else if (e.PropertyName == nameof(MainWindowViewModel.ActiveSaleCartTab))
            {
                if (viewModel.IsSalesPanelVisible)
                {
                    Avalonia.Threading.Dispatcher.UIThread.Post(() => FocusControl("SaleSearchBox"), Avalonia.Threading.DispatcherPriority.Loaded);
                }
            }
            else if (e.PropertyName == nameof(MainWindowViewModel.IsNhapHangFormVisible))
            {
                if (viewModel.IsNhapHangFormVisible)
                {
                    Avalonia.Threading.Dispatcher.UIThread.Post(() => FocusControl("ImportProductSearchBox"), Avalonia.Threading.DispatcherPriority.Loaded);
                }
            }
            else if (e.PropertyName == nameof(MainWindowViewModel.SelectedMenu))
            {
                if (viewModel.SelectedMenu == "Nhập hàng" && viewModel.IsNhapHangFormVisible)
                {
                    Avalonia.Threading.Dispatcher.UIThread.Post(() => FocusControl("ImportProductSearchBox"), Avalonia.Threading.DispatcherPriority.Loaded);
                }
            }
        };

        this.Opened += async (_, _) =>
        {
            await viewModel.InitializeAsync();

            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(3000);
                    var updateRes = await UpdateService.Instance.CheckForUpdatesAsync();
                    if (updateRes.IsUpdateAvailable)
                    {
                        await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(async () =>
                        {
                            viewModel.CoBanCapNhatMoi = true;
                            viewModel.PhienBanMoiText = updateRes.NewVersion ?? "";

                            var updateWindow = new UpdateWindow();
                            await updateWindow.ShowDialog(this);
                        });
                    }
                }
                catch { }
            });
        };

        WindowsImeTextInputFix.EffectiveTextChanged += OnWindowsImeEffectiveTextChanged;
        WindowsImeTextInputFix.CompositionEnded += OnWindowsImeCompositionEnded;
        Closed += (_, _) =>
        {
            WindowsImeTextInputFix.EffectiveTextChanged -= OnWindowsImeEffectiveTextChanged;
            WindowsImeTextInputFix.CompositionEnded -= OnWindowsImeCompositionEnded;
        };
    }

    private void OnWindowsImeCompositionEnded(TextBox textBox)
    {
        if (!textBox.Classes.Contains("cartQuantityBox") && !textBox.Classes.Contains("importQuantityBox"))
            return;

        Dispatcher.UIThread.Post(() =>
        {
            if (WindowsImeTextInputFix.IsComposing(textBox))
                return;

            NumericTextEdit.RecoverDigitAfterComposition(textBox);
            if (textBox.Classes.Contains("cartQuantityBox"))
                ApplyLiveCartQuantityText(textBox, textBox.Text ?? string.Empty);
            else if (textBox.Classes.Contains("importQuantityBox"))
                ApplyLiveImportQuantityText(textBox, textBox.Text ?? string.Empty);
        }, DispatcherPriority.Input);
    }

    private void OnWindowsImeEffectiveTextChanged(TextBox textBox, string text)
    {
        if (SaleSearchBox is not null && ReferenceEquals(textBox, SaleSearchBox))
        {
            if (DataContext is MainWindowViewModel viewModel)
            {
                viewModel.MoLaiKetQuaTimKiemBanHang();
                viewModel.XuLyThayDoiTuKhoaTimKiemBanHang(text);
            }
        }
        else if (ImportProductSearchBox is not null && ReferenceEquals(textBox, ImportProductSearchBox))
        {
            if (DataContext is MainWindowViewModel viewModel)
            {
                viewModel.MoLaiGoiYPhieuNhap();
                viewModel.XuLyThayDoiTuKhoaTimKiemNhapHang(text);
            }
        }
        else if (textBox.Classes.Contains("cartQuantityBox"))
        {
            if (!WindowsImeTextInputFix.IsComposing(textBox))
                ApplyLiveCartQuantityText(textBox, text);
        }
        else if (textBox.Classes.Contains("importQuantityBox"))
        {
            if (!WindowsImeTextInputFix.IsComposing(textBox))
                ApplyLiveImportQuantityText(textBox, text);
        }
    }

    private static TextBox? TimQuantityTextBox(StyledElement? element)
    {
        while (element is not null)
        {
            if (element is TextBox tb && (tb.Classes.Contains("cartQuantityBox") || tb.Classes.Contains("importQuantityBox")))
                return tb;

            element = element.Parent as StyledElement;
        }

        return null;
    }

    private static void EnsureQuantityBoxBehavior(TextBox tb)
    {
        NumericTextEdit.ConfigureNumericKeyboard(tb, allowDecimal: true, dotIsDecimal: true);
        NumericTextEdit.AttachSelectAllOnFocus(tb);
    }

    public void CommitActiveSaleInputs()
    {
        if (TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is TextBox tb)
        {
            WindowsImeTextInputFix.CommitComposition(tb);
            if (tb.Classes.Contains("cartQuantityBox"))
            {
                CommitCartQuantityTextBox(tb);
            }
            else if (tb.Classes.Contains("importQuantityBox"))
            {
                CommitImportQuantityTextBox(tb);
            }
            else if (FindMoneyTextBoxAncestor(tb) is { } moneyBox)
            {
                moneyBox.CommitInput();
            }
        }
    }
    private async void OpenSettingsButton_OnClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        // Đóng menu tài khoản, không thì flyout đè lên hộp thoại vừa mở.
        (AccountButton.Flyout as Flyout)?.Hide();

        if (DataContext is MainWindowViewModel
            && !Quyen.HasPermission(Session.CurrentUser, PermissionKeys.SettingsView))
        {
            await ShowMessageAsync("Thông báo", "Bạn không có quyền xem cài đặt.");
            return;
        }

        var settingsDialog = new CategorySettingsWindow();
        await settingsDialog.ShowDialog(this);

        if (DataContext is MainWindowViewModel vm)
        {
            await vm.LoadNhomSanPhamCommand.ExecuteAsync(null);
        }
    }

    /// <summary>
    /// Mở màn "Thông tin tiệm" từ menu tài khoản góc trái dưới.
    /// <para>
    /// Chỉ đổi <see cref="MainWindowViewModel.SelectedMenu"/> nên dùng lại đúng màn
    /// hình và logic tải dữ liệu sẵn có — không dựng màn mới, không đụng tới
    /// StoreInfoService. Đóng menu tài khoản trước để flyout không đè lên nội dung.
    /// </para>
    /// </summary>
    private void OpenStoreInfoButton_OnClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        // Đóng menu tài khoản, không thì flyout đè lên màn vừa mở.
        (AccountButton.Flyout as Flyout)?.Hide();

        if (DataContext is not MainWindowViewModel viewModel)
            return;

        // Kiểm tra đúng quyền gắn với nút hiển thị (StoreInfoView / SettingsView / admin).
        if (!viewModel.CanViewStoreInfo)
        {
            _ = ShowMessageAsync("Thông báo", "Bạn không có quyền xem thông tin tiệm.");
            return;
        }

        // Giống hệt cách các mục menu khác đổi màn: SelectedMenu được set thì
        // OnSelectedMenuChanged bật cờ IsThongTinTiemSelected và tải lại dữ liệu.
        // Phải tắt màn bán hàng trước, không thì panel bán hàng (ZIndex=10, nền
        // đục) vẫn phủ lên và che khuất màn này.
        viewModel.IsSalesPanelVisible = false;
        viewModel.SelectedMenu = "Thông tin tiệm";
    }

    private async void LogoutButton_OnClick(
        object? sender,
        RoutedEventArgs e)
    {
        // Đóng menu tài khoản trước, không thì flyout vẫn hiện khi đăng xuất bị hủy.
        (AccountButton.Flyout as Flyout)?.Hide();

        if (DataContext is not MainWindowViewModel viewModel)
            return;

        await viewModel.DangXuatCommand.ExecuteAsync(null);
    }
    private void OnSaleSearchTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
            return;

        var text = (sender as TextBox)?.Text ?? string.Empty;
        viewModel.MoLaiKetQuaTimKiemBanHang();

        // TwoWay binding hoặc gán SaleSearchText sẽ tự kích hoạt OnSaleSearchTextChanged -> TimKiemHoaBanAsync(value).
        // Không gọi TimKiemHoaBanCommand lần 2 để tránh nhân đôi tìm kiếm realtime trên mỗi phím gõ.
        if (!string.Equals(viewModel.SaleSearchText, text, StringComparison.Ordinal))
            viewModel.SaleSearchText = text;
        else
            viewModel.XuLyThayDoiTuKhoaTimKiemBanHang(text);
    }

    private void OnSaleCustomerSearchTextChanged(
    object? sender,
    TextChangedEventArgs e)
    {
        if (sender is not TextBox textBox || DataContext is not MainWindowViewModel viewModel)
            return;

        var text = textBox.Text ?? string.Empty;

        if (!string.Equals(viewModel.SaleCustomerName, text, StringComparison.Ordinal))
            viewModel.SaleCustomerName = text;

        // Mọi logic lọc/debounce nằm trong ViewModel để không xử lý trùng sự kiện.
        viewModel.XuLyThayDoiTuKhoaKhachHangBan(text);
    }
    private void OnImportProductSearchTextChanged(
    object? sender,
    TextChangedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
            return;

        if (sender is not TextBox textBox)
            return;

        var text = textBox.Text ?? string.Empty;

        // Binding TwoWay tự chạy OnImportProductSearchChanged -> debounce tìm kiếm.
        // Chỉ gọi trực tiếp khi TextBox đổi nhưng giá trị binding vẫn giữ nguyên
        // (ví dụ IME vừa chốt dấu vào ô tìm kiếm).
        if (!string.Equals(viewModel.ImportProductSearch, text, StringComparison.Ordinal))
            viewModel.ImportProductSearch = text;
        else
            viewModel.XuLyThayDoiTuKhoaTimKiemNhapHang(text);

        viewModel.MoLaiGoiYPhieuNhap();
    }

    private void OnImportSupplierSearchTextChanged(
    object? sender,
    TextChangedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
            return;

        if (sender is not TextBox textBox)
            return;

        var text = textBox.Text ?? string.Empty;
        if (!string.Equals(viewModel.ImportSupplierSearch, text, StringComparison.Ordinal))
            viewModel.ImportSupplierSearch = text;

        // Luôn gọi lần tìm mới: lần trước sẽ tự bị huỷ,
        // tránh trường hợp gõ nhanh mà danh sách vẫn là kết quả của ký tự cũ.
        _ = viewModel.TimKiemNhaCungCapNhapCommand.ExecuteAsync(text);
    }

    private void OnBaoCaoPhieuNhapSearchTextChanged(
    object? sender,
        TextChangedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
            return;

        if (sender is not TextBox textBox)
            return;

        var text = textBox.Text ?? string.Empty;
        if (!string.Equals(viewModel.BaoCaoPhieuNhapSearch, text, StringComparison.Ordinal))
            viewModel.BaoCaoPhieuNhapSearch = text;

        viewModel.TimKiemBaoCaoPhieuNhapTuDong();
    }

    private void OnBaoCaoPhieuNhapRowDoubleTapped(
    object? sender,
        TappedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
            return;

        if (sender is not ListBox listBox)
            return;

        if (listBox.SelectedItem is not PhieuNhapHang item)
            return;

        if (viewModel.XemChiTietPhieuNhapCommand.CanExecute(item))
            viewModel.XemChiTietPhieuNhapCommand.Execute(item);
    }

    private void OnBaoCaoPhieuNhapRowPointerPressed(
        object? sender,
        PointerPressedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
            return;

        // Chỉ xử lý chuột trái (hoặc cảm ứng)
        var point = e.GetCurrentPoint(this);
        if (point.Properties.IsRightButtonPressed)
            return;

        // Bỏ qua nếu bấm vào Button (mã phiếu đã có command riêng mở chi tiết)
        var element = e.Source as StyledElement;
        while (element is not null && element != sender)
        {
            if (element is Button)
                return;

            element = element.Parent as StyledElement;
        }

        var item = (sender as Control)?.DataContext as PhieuNhapHang
                   ?? (e.Source as StyledElement)?.DataContext as PhieuNhapHang;

        if (item is null)
            return;

        if (viewModel.XemChiTietPhieuNhapCommand.CanExecute(item))
            viewModel.XemChiTietPhieuNhapCommand.Execute(item);
    }

    private void OnCustomerSearchTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
            return;

        var text = (sender as TextBox)?.Text ?? string.Empty;
        if (!string.Equals(viewModel.CustomerSearch, text, StringComparison.Ordinal))
            viewModel.CustomerSearch = text;

        // Tìm kiếm realtime: ViewModel tự debounce 350ms
        // để không gọi database liên tục khi người dùng gõ.
        viewModel.TimKiemKhachHangTuDong();
    }

    /// <summary>
    /// Click vào dòng khách hàng: mở / đóng / chuyển vùng chi tiết ngay dưới dòng đó.
    /// Bấm bên trong vùng chi tiết hoặc lên nút bấm thì không đóng/mở lại dòng.
    /// </summary>
    private void OnCustomerRowPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
            return;

        if (e.GetCurrentPoint(this).Properties.IsRightButtonPressed)
            return;

        var row = TimDongKhachHang(e.Source as StyledElement, out var benTrongChiTiet);

        if (row is null || benTrongChiTiet)
            return;

        viewModel.MoRongDongKhachHangCommand.Execute(row);
    }

    /// <summary>
    /// Click vào bảng thống kê (tổng chi tiêu / công nợ): mở đúng tab tương ứng
    /// của vùng chi tiết đang mở.
    /// </summary>
    private void OnCustomerSummaryPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
            return;

        var tab = (sender as Control)?.Tag?.ToString();

        if (viewModel.ExpandedCustomer is null)
            return;

        // Mở đúng tab của vùng chi tiết đang mở
        viewModel.SelectedCustomer?.Detail?.ChonTabCommand.Execute(
            tab == "congno" ? "congno" : "lichsu");
    }

    private async void OnCustomerDebtPageSizeSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel
            || sender is not ComboBox combo
            || combo.SelectedItem is not int pageSize)
        {
            return;
        }

        var detail = viewModel.SelectedCustomer?.Detail;
        if (detail is null || detail.SnapshotPageSize == pageSize)
            return;

        await viewModel.DoiKichThuocTrangCongNoKhachHangAsync(pageSize);
    }

    /// <summary>
    /// Đi từ phần tử được bấm lên trên để tìm dòng khách hàng chứa nó.
    /// Báo thêm nếu phần tử nằm bên trong vùng chi tiết đã mở.
    /// </summary>
    private static KhachHangRowViewModel? TimDongKhachHang(
        StyledElement? element,
        out bool benTrongChiTiet)
    {
        benTrongChiTiet = false;

        while (element is not null)
        {
            if (element.Name == "DetailPanel")
                benTrongChiTiet = true;

            // Không coi thao tác bấm nút bên trong dòng là mở/đóng dòng
            if (element is Button or ComboBox or TextBox or Avalonia.Controls.Primitives.ToggleButton)
                benTrongChiTiet = true;

            if (element.DataContext is KhachHangRowViewModel row)
                return row;

            element = element.Parent as StyledElement;
        }

        return null;
    }

    // ============================================================
    // NHÀ CUNG CẤP
    // ============================================================

    /// <summary>
    /// Gõ từ khóa tìm nhà cung cấp: ViewModel tự debounce 350ms
    /// để không gọi database liên tục.
    /// </summary>
    private void OnSupplierSearchTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
            return;

        var text = (sender as TextBox)?.Text ?? string.Empty;
        if (!string.Equals(viewModel.SupplierSearch, text, StringComparison.Ordinal))
            viewModel.SupplierSearch = text;

        viewModel.TimKiemNhaCungCapTuDong();
    }

    /// <summary>
    /// Menu bộ lọc do Flyout của Avalonia mở/đóng. Hai hàm này chỉ cập nhật
    /// biến trong ViewModel để mũi tên trên nút đổi đúng chiều.
    /// </summary>
    private void OnSupplierFilterFlyoutOpened(object? sender, EventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel)
            viewModel.IsSupplierFilterPanelOpen = true;
    }

    private void OnSupplierFilterFlyoutClosed(object? sender, EventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel)
            viewModel.IsSupplierFilterPanelOpen = false;
    }

    private void OnCustomerFilterFlyoutOpened(object? sender, EventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel)
            viewModel.IsCustomerFilterPanelOpen = true;
    }

    private void OnCustomerFilterFlyoutClosed(object? sender, EventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel)
            viewModel.IsCustomerFilterPanelOpen = false;
    }

    /// <summary>
    /// Bấm "Áp dụng" thì đóng menu bộ lọc. Áp dụng xong danh sách và thống kê
    /// đã cập nhật, giữ menu mở chỉ che mất bảng dữ liệu.
    /// </summary>
    private void OnSupplierFilterApplyClicked(object? sender, RoutedEventArgs e)
        => DongMenuBoLocSauKhiThucThiCommand();

    /// <summary>Bấm "Xóa" thì đóng menu bộ lọc sau khi đã reset về "Tất cả".</summary>
    private void OnSupplierFilterClearClicked(object? sender, RoutedEventArgs e)
        => DongMenuBoLocSauKhiThucThiCommand();

    private void OnCustomerFilterApplyClicked(object? sender, RoutedEventArgs e)
        => DongMenuBoLocSauKhiThucThiCommand();

    private void OnCustomerFilterClearClicked(object? sender, RoutedEventArgs e)
        => DongMenuBoLocSauKhiThucThiCommand();

    /// <summary>
    /// Hoãn việc đóng menu bộ lọc sang sau khi nút xử lý xong.
    ///
    /// <see cref="Button"/> phát sự kiện <c>Click</c> TRƯỚC rồi mới chạy
    /// <c>Command</c>. Nếu hàm Click đóng Flyout ngay, nút bị gỡ khỏi cây giao
    /// diện, DataContext thành null nên Command (binding) bị mất và lệnh lọc
    /// không bao giờ chạy. Đẩy việc đóng xuống dispatcher để Command chạy trước.
    /// </summary>
    private void DongMenuBoLocSauKhiThucThiCommand()
        => Dispatcher.UIThread.Post(DongMenuBoLoc, DispatcherPriority.Background);

    /// <summary>
    /// Đóng menu bộ lọc (của khách hàng hoặc nhà cung cấp). Nội dung menu nằm
    /// trong Popup nên không sinh field, phải lấy qua chính nút đã gắn Flyout.
    /// </summary>
    private void DongMenuBoLoc()
    {
        // FlyoutBase.IsOpen không có setter công khai, dùng Hide() của FlyoutBase.
        if (CustomerFilterButton.Flyout is FlyoutBase flyoutCustomer)
            flyoutCustomer.Hide();

        if (SupplierFilterButton.Flyout is FlyoutBase flyoutSupplier)
            flyoutSupplier.Hide();
    }

    private void OnSupplierPageSizeChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
            return;

        if (sender is not ComboBox comboBox)
            return;

        if (!int.TryParse(comboBox.SelectedItem?.ToString(), out var pageSize) || pageSize <= 0)
            return;

        // Bỏ qua khi giá trị không đổi (kể cả lúc giao diện vừa khởi tạo)
        if (viewModel.SupplierPageSize == pageSize)
            return;

        viewModel.SupplierPageSize = pageSize;
        viewModel.SupplierPage = 1;

        _ = viewModel.LoadSupplierPageAsync();
    }

    /// <summary>
    /// Click vào dòng nhà cung cấp: mở / đóng / chuyển vùng chi tiết
    /// ngay dưới dòng đó. Bấm bên trong vùng chi tiết hoặc lên nút bấm
    /// thì không đóng/mở lại dòng.
    /// </summary>
    private void OnSupplierRowPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
            return;

        if (e.GetCurrentPoint(this).Properties.IsRightButtonPressed)
            return;

        var row = TimDongNhaCungCap(e.Source as StyledElement, out var benTrongChiTiet);

        if (row is null || benTrongChiTiet)
            return;

        viewModel.ToggleSupplierDetailCommand.Execute(row);
    }

    /// <summary>
    /// Nhấn đúp vào một phiếu nhập trong tab Lịch sử nhập hàng của nhà cung cấp:
    /// mở cửa sổ chi tiết đầy đủ (hàng hóa + lịch sử thanh toán).
    /// </summary>
    private void OnSupplierPhieuNhapRowDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
            return;

        // Bỏ qua nếu bấm vào nút "Xem chi tiết" (nút đã có command riêng).
        var element = e.Source as StyledElement;
        while (element is not null && element != sender)
        {
            if (element is Button)
                return;

            element = element.Parent as StyledElement;
        }

        if ((sender as Control)?.DataContext is not PhieuNhapHang item)
            return;

        if (viewModel.XemChiTietPhieuNhapCommand.CanExecute(item))
            viewModel.XemChiTietPhieuNhapCommand.Execute(item);
    }

    /// <summary>
    /// Click vào ô thống kê nhanh: mở đúng tab tương ứng của vùng chi tiết
    /// đang mở.
    /// </summary>
    private void OnSupplierSummaryPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
            return;

        var tab = (sender as Control)?.Tag?.ToString();

        if (viewModel.ExpandedSupplierRow?.Detail is null)
            return;

        viewModel.ExpandedSupplierRow.Detail.ChonTabCommand.Execute(
            tab == "congno" ? "congno" : "lichsu");
    }

    /// <summary>
    /// Đi từ phần tử được bấm lên trên để tìm dòng nhà cung cấp chứa nó.
    /// Báo thêm nếu phần tử nằm bên trong vùng chi tiết đã mở.
    /// </summary>
    private static NhaCungCapRowViewModel? TimDongNhaCungCap(
        StyledElement? element,
        out bool benTrongChiTiet)
    {
        benTrongChiTiet = false;

        while (element is not null)
        {
            if (element.Name == "DetailPanel")
                benTrongChiTiet = true;

            // Không coi thao tác bấm nút/ô nhập bên trong dòng là mở/đóng dòng
            if (element is Button or ComboBox or TextBox or Avalonia.Controls.Primitives.ToggleButton)
                benTrongChiTiet = true;

            if (element.DataContext is NhaCungCapRowViewModel row)
                return row;

            element = element.Parent as StyledElement;
        }

        return null;
    }

    // ============================================================
    // HÀNG HÓA: MỞ FORM SỬA + CHỈNH GIÁ NHANH
    // ============================================================

    /// <summary>
    /// Click vào một dòng hàng hóa: mở form chi tiết đúng sản phẩm đang chọn.
    /// Bấm vào ô nhập giá hoặc lên nút bấm bên trong dòng thì không mở form,
    /// để không lấy nhầm sản phẩm và không đè lên ô sửa giá nhanh.
    /// </summary>
    private void OnProductRowPointerPressed(
        object? sender,
        PointerPressedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
            return;

        if (e.GetCurrentPoint(this).Properties.IsRightButtonPressed)
            return;

        var product = TimDongSanPham(e.Source as StyledElement, out var benTrongOChinhGia);

        if (product is null || benTrongOChinhGia)
            return;

        viewModel.SuaSanPhamCommand.Execute(product);
    }

    /// <summary>
    /// Enter trong ô giá bán nhanh = nhấn ✓ (lưu), Escape = nhấn ✕ (hủy).
    /// </summary>
    private void OnInlineGiaBanKeyDown(
        object? sender,
        KeyEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
            return;

        if (sender is not MoneyTextBox moneyTextBox)
            return;

        var product = TimDongSanPham(moneyTextBox, out _);

        if (product is null)
            return;

        switch (e.Key)
        {
            case Key.Enter:
                if (viewModel.LuuGiaBanNhanhCommand.CanExecute(product))
                    viewModel.LuuGiaBanNhanhCommand.Execute(product);

                e.Handled = true;
                break;

            case Key.Escape:
                viewModel.HuyChinhGiaBanCommand.Execute(product);
                e.Handled = true;
                break;
        }
    }

    /// <summary>
    /// Đi từ phần tử được bấm lên trên để tìm đúng dòng sản phẩm chứa nó.
    /// Báo thêm nếu phần tử nằm bên trong vùng sửa giá nhanh.
    /// </summary>
    private static SanPham? TimDongSanPham(
        StyledElement? element,
        out bool benTrongOChinhGia)
    {
        benTrongOChinhGia = false;

        while (element is not null)
        {
            if (element.Name == "PriceEditPanel")
                benTrongOChinhGia = true;

            // Bấm nút hoặc gõ trong ô nhập bên trong dòng thì không mở form sửa
            if (element is Button or ComboBox
                or Avalonia.Controls.Primitives.ToggleButton
                or TextBox
                or MoneyTextBox)
            {
                benTrongOChinhGia = true;
            }

            if (element.DataContext is SanPham product)
                return product;

            element = element.Parent as StyledElement;
        }

        return null;
    }

    // ============================================================
    // XUẤT DANH SÁCH HÀNG HÓA
    // ============================================================

    private async void OnExportProductsClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            if (DataContext is not MainWindowViewModel viewModel)
            {
                await ShowMessageAsync(
                    "Thông báo",
                    "Không tìm thấy dữ liệu sản phẩm.");
                return;
            }

            if (viewModel.SanPhams == null || viewModel.SanPhams.Count == 0)
            {
                await ShowMessageAsync(
                    "Thông báo",
                    "Không có sản phẩm để xuất file.");
                return;
            }

            if (!Quyen.HasPermission(Session.CurrentUser, PermissionKeys.ProductsExport))
            {
                await ShowMessageAsync("Thông báo", "Bạn không có quyền export hàng hóa.");
                return;
            }

            // ====================================================
            // CHỌN NƠI LƯU FILE
            // ====================================================

            var file = await StorageProvider.SaveFilePickerAsync(
                new FilePickerSaveOptions
                {
                    Title = "Xuất danh sách hàng hóa",

                    SuggestedFileName =
                        $"DanhSachSanPham_{DateTime.Now:yyyyMMdd_HHmmss}.csv",

                    DefaultExtension = "csv",

                    FileTypeChoices =
                    [
                        new FilePickerFileType("Excel CSV")
                        {
                            Patterns = ["*.csv"]
                        }
                    ]
                });

            if (file == null)
                return;


            // ====================================================
            // TẠO FILE CSV
            // ====================================================

            var csv = new StringBuilder();

            // UTF-8 BOM để Excel hiển thị tiếng Việt đúng
            csv.Append('\uFEFF');


            // ====================================================
            // HEADER
            // ====================================================

            csv.AppendLine(
                "Mã hàng," +
                "Tên hàng," +
                "Loại hàng," +
                "Nhóm hàng," +
                "Giá bán," +
                "Giá vốn," +
                "Tồn kho," +
                "Khách đặt," +
                "ĐVT," +
                "Thời gian tạo," +
                "Dự kiến hết hàng");


            // ====================================================
            // DỮ LIỆU SẢN PHẨM
            // ====================================================

            foreach (var sanPham in viewModel.SanPhams)
            {
                var maSanPham =
                    EscapeCsv(sanPham.MaSanPham);

                var tenSanPham =
                    EscapeCsv(sanPham.TenSanPham);

                var loaiHang = EscapeCsv(
                    !string.IsNullOrWhiteSpace(sanPham.LoaiHang)
                        ? sanPham.LoaiHang
                        : "Hàng hóa");

                var nhomHang = EscapeCsv(
                    !string.IsNullOrWhiteSpace(sanPham.NhomHangBaCap)
                        ? sanPham.NhomHangBaCap
                        : (!string.IsNullOrWhiteSpace(sanPham.NhomSanPham)
                            ? sanPham.NhomSanPham
                            : ""));

                var giaBan =
                    sanPham.GiaBan.ToString(
                        "N0",
                        CultureInfo.GetCultureInfo("vi-VN"));

                // Dùng Reflection để nếu model có GiaVon thì lấy,
                // nếu chưa có thì để trống, tránh lỗi build.
                var giaVonValue =
                    GetPropertyValue(sanPham, "GiaVon");

                var giaVon = FormatNumber(giaVonValue);

                var tonKho =
                    sanPham.TonKhoExcel.ToString(
                        "N0",
                        CultureInfo.GetCultureInfo("vi-VN"));

                var khachDat =
                    sanPham.KhachDat.ToString(
                        "N0",
                        CultureInfo.GetCultureInfo("vi-VN"));

                var donViTinh = EscapeCsv(
                    !string.IsNullOrWhiteSpace(sanPham.DonViTinh)
                        ? sanPham.DonViTinh
                        : (!string.IsNullOrWhiteSpace(sanPham.TenDonViTinh)
                            ? sanPham.TenDonViTinh
                            : ""));

                var ngayTao =
    EscapeCsv(sanPham.NgayTao);

                var duKienHetHang =
                    EscapeCsv(sanPham.DuKienHetHang);


                csv.AppendLine(
                    $"{maSanPham}," +
                    $"{tenSanPham}," +
                    $"{loaiHang}," +
                    $"{nhomHang}," +
                    $"{giaBan}," +
                    $"{giaVon}," +
                    $"{tonKho}," +
                    $"{khachDat}," +
                    $"{donViTinh}," +
                    $"{ngayTao}," +
                    $"{duKienHetHang}");
            }


            // ====================================================
            // GHI FILE
            // ====================================================

            await using var stream =
                await file.OpenWriteAsync();

            using var writer =
                new StreamWriter(
                    stream,
                    new UTF8Encoding(true));

            await writer.WriteAsync(csv.ToString());

            await writer.FlushAsync();


            // ====================================================
            // THÔNG BÁO THÀNH CÔNG
            // ====================================================

            await ShowMessageAsync(
                "Xuất file thành công",
                $"Đã xuất {viewModel.SanPhams.Count:N0} sản phẩm.\n\n" +
                $"File đã được lưu tại:\n{file.Name}");
        }
        catch (Exception ex)
        {
            await ShowMessageAsync(
                "Lỗi xuất file",
                $"Không thể xuất danh sách sản phẩm.\n\n" +
                $"Chi tiết lỗi:\n{ex.Message}");
        }
    }


    // ============================================================
    // ESCAPE CSV
    // ============================================================

    private static string EscapeCsv(object? value)
    {
        if (value == null)
            return "";

        var text = Convert.ToString(
            value,
            CultureInfo.InvariantCulture) ?? "";

        // CSV cần đặt trong dấu " nếu có:
        // dấu phẩy
        // xuống dòng
        // dấu "
        if (text.Contains(',') ||
            text.Contains('"') ||
            text.Contains('\n') ||
            text.Contains('\r'))
        {
            text = text.Replace(
                "\"",
                "\"\"");

            return $"\"{text}\"";
        }

        return text;
    }


    // ============================================================
    // LẤY PROPERTY BẰNG REFLECTION
    // ============================================================

    private static object? GetPropertyValue(
        object? obj,
        string propertyName)
    {
        if (obj == null)
            return null;

        var property =
            obj.GetType().GetProperty(propertyName);

        return property?.GetValue(obj);
    }


    // ============================================================
    // FORMAT SỐ
    // ============================================================

    private static string FormatNumber(object? value)
    {
        if (value == null)
            return "";

        if (value is decimal decimalValue)
        {
            return decimalValue.ToString(
                "N0",
                CultureInfo.GetCultureInfo("vi-VN"));
        }

        if (value is double doubleValue)
        {
            return doubleValue.ToString(
                "N0",
                CultureInfo.GetCultureInfo("vi-VN"));
        }

        if (value is float floatValue)
        {
            return floatValue.ToString(
                "N0",
                CultureInfo.GetCultureInfo("vi-VN"));
        }

        if (value is int intValue)
        {
            return intValue.ToString(
                "N0",
                CultureInfo.GetCultureInfo("vi-VN"));
        }

        if (value is long longValue)
        {
            return longValue.ToString(
                "N0",
                CultureInfo.GetCultureInfo("vi-VN"));
        }

        return EscapeCsv(value);
    }

    // ============================================================
    // MESSAGE BOX
    // ============================================================

    private async Task ShowMessageAsync(
        string title,
        string message)
    {
        var window = new Window
        {
            Title = title,
            Width = 500,
            Height = 240,
            WindowStartupLocation =
                WindowStartupLocation.CenterOwner
        };

        var okButton = new Button
        {
            Content = "OK",
            Width = 100,
            HorizontalAlignment =
                Avalonia.Layout.HorizontalAlignment.Center,
            Margin = new Avalonia.Thickness(0, 15, 0, 0)
        };

        var panel = new StackPanel
        {
            Margin = new Avalonia.Thickness(25)
        };

        panel.Children.Add(
            new TextBlock
            {
                Text = message,
                TextWrapping = Avalonia.Media.TextWrapping.Wrap,
                FontSize = 15
            });

        panel.Children.Add(okButton);

        window.Content = panel;

        okButton.Click += (_, _) =>
        {
            window.Close();
        };

        await window.ShowDialog(this);
    }
    private async void OpenUsersButton_OnClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        // Đóng menu tài khoản, không thì flyout đè lên hộp thoại vừa mở.
        (AccountButton.Flyout as Flyout)?.Hide();

        if (DataContext is not MainWindowViewModel viewModel)
            return;

        if (!viewModel.CanManageUsers)
        {
            return;
        }

        var usersWindow = new UsersWindow();
        await usersWindow.ShowDialog(this);
    }
    private void OpenHelpWindow_OnClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        (AccountButton.Flyout as Flyout)?.Hide();
        OpenHelpWindow();
    }

    private void OpenHelpWindow()
    {
        if (_helpWindow is { IsVisible: true })
        {
            _helpWindow.Activate();
            return;
        }

        var helpWindow = new HelpWindow();
        _helpWindow = helpWindow;

        helpWindow.Closed += (_, _) =>
        {
            if (ReferenceEquals(_helpWindow, helpWindow))
                _helpWindow = null;
        };

        helpWindow.Show(this);
    }

    private async void OpenUpdateWindow_OnClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        (AccountButton.Flyout as Flyout)?.Hide();
        var updateWindow = new UpdateWindow();
        await updateWindow.ShowDialog(this);
    }

    private void OnGlobalPointerWheelChanged(object? sender, PointerWheelEventArgs e)
    {
        if (!e.KeyModifiers.HasFlag(KeyModifiers.Control))
            return;

        if (DataContext is not MainWindowViewModel viewModel)
            return;

        if (e.Delta.Y > 0)
            viewModel.ZoomInCommand.Execute(null);
        else if (e.Delta.Y < 0)
            viewModel.ZoomOutCommand.Execute(null);

        e.Handled = true;
    }

    private void OnGlobalKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
            return;

        var control = e.KeyModifiers.HasFlag(KeyModifiers.Control);

        if (control)
        {
            if (e.Key is Key.OemPlus or Key.Add)
            {
                viewModel.ZoomInCommand.Execute(null);
                e.Handled = true;
                return;
            }
            if (e.Key is Key.OemMinus or Key.Subtract)
            {
                viewModel.ZoomOutCommand.Execute(null);
                e.Handled = true;
                return;
            }
            if (e.Key is Key.D0 or Key.NumPad0)
            {
                viewModel.ResetZoomCommand.Execute(null);
                e.Handled = true;
                return;
            }
        }

        if (e.Key == Key.F1)
        {
            OpenHelpWindow();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Enter
            && !control
            && viewModel.SelectedMenu == "Nhập hàng"
            && viewModel.IsNhapHangFormVisible)
        {
            var focusedControl =
                TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() as Control
                ?? e.Source as Control;

            var priceBox = focusedControl is null ? null : FindMoneyTextBoxAncestor(focusedControl);
            if (priceBox is not null
                && GridPhieuNhapItems is not null
                && priceBox.DataContext is ChiTietPhieuNhapHang
                && GridPhieuNhapItems.GetVisualDescendants().Contains(priceBox))
            {
                priceBox.CommitInput();
                e.Handled = true;

                Dispatcher.UIThread.Post(() =>
                {
                    var searchBox = this.FindControl<TextBox>("ImportProductSearchBox");
                    if (searchBox is not null)
                    {
                        searchBox.Focus();
                        searchBox.SelectAll();
                    }
                }, DispatcherPriority.Input);

                return;
            }
        }

        if (e.Key == Key.Escape && viewModel.IsSalesPanelVisible)
        {
            // Ô tìm kiếm đang mở danh sách gợi ý: Escape chỉ đóng danh sách,
            // không đóng cả màn bán hàng và không làm mất giỏ hàng.
            var dangODauTimKiemBanHang =
                e.Source is TextBox { Name: "SaleSearchBox" }
                || TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement()
                    is TextBox { Name: "SaleSearchBox" };

            if (dangODauTimKiemBanHang
                && (viewModel.HienThiKetQuaTimKiemBanHang
                    || viewModel.HienThiThongBaoKhongTimThayBanHang))
            {
                return;
            }

            if (viewModel.DongBanHangAnToanCommand.CanExecute(null))
                _ = viewModel.DongBanHangAnToanCommand.ExecuteAsync(null);

            e.Handled = true;
            return;
        }

        if (control && e.Key == Key.F)
        {
            if (FocusSearchForCurrentSection(viewModel))
                e.Handled = true;

            return;
        }

        if (control && e.Key == Key.K)
        {
            if (viewModel.IsSalesPanelVisible)
                e.Handled = FocusControl("SaleCustomerSearchBox");
            else if (viewModel.SelectedMenu == "Nhập hàng" && viewModel.IsNhapHangFormVisible)
                e.Handled = FocusControl("PhieuNhapNccSearchBox");

            return;
        }

        if (control && e.Key == Key.S
            && viewModel.SelectedMenu == "Nhập hàng"
            && viewModel.IsNhapHangFormVisible)
        {
            if (viewModel.LuuNhapPhieuNhapCommand.CanExecute(null))
                _ = viewModel.LuuNhapPhieuNhapCommand.ExecuteAsync(null);

            e.Handled = true;
            return;
        }

        if (control && e.Key == Key.N)
        {
            if (viewModel.IsSalesPanelVisible)
            {
                if (viewModel.TaoDonBanMoiCommand.CanExecute(null))
                    _ = viewModel.TaoDonBanMoiCommand.ExecuteAsync(null);
                e.Handled = true;
                return;
            }

            if (viewModel.SelectedMenu is "Hàng hóa" or "Khách hàng" or "Nhà cung cấp" or "Phiếu nhập hàng" or "Nhập hàng" or "Sổ quỹ")
            {
                _ = viewModel.TaoMoiTheoNguCanhCommand.ExecuteAsync(null);
                e.Handled = true;
                return;
            }
        }

        if (control && e.Key == Key.W && viewModel.IsSalesPanelVisible)
        {
            if (viewModel.ActiveSaleCartTab != null && viewModel.DongDonBanCommand.CanExecute(viewModel.ActiveSaleCartTab))
                _ = viewModel.DongDonBanCommand.ExecuteAsync(viewModel.ActiveSaleCartTab);
            e.Handled = true;
            return;
        }

        if (control && e.Key == Key.Enter
            && viewModel.IsSalesPanelVisible
            && viewModel.SaleCart.Count > 0)
        {
            // Rời ô đang sửa để giá trị mới nhất được ghi vào mô hình trước khi thanh toán.
            if (TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is TextBox textBox
                && textBox.Parent is Control parent)
            {
                parent.Focus();
            }

            if (viewModel.ThanhToanCommand.CanExecute(null))
                _ = viewModel.ThanhToanCommand.ExecuteAsync(null);

            e.Handled = true;
            return;
        }

        if (e.Key == Key.F5)
        {
            _ = viewModel.LamMoiKhuVucHienTaiCommand.ExecuteAsync(null);
            e.Handled = true;
        }
    }

    private bool FocusSearchForCurrentSection(MainWindowViewModel viewModel)
    {
        if (viewModel.IsSalesPanelVisible)
            return FocusControl("SaleSearchBox");

        return viewModel.SelectedMenu switch
        {
            "Hàng hóa" => FocusControl("ProductSearchBox"),
            "Khách hàng" => FocusControl("CustomerSearchBox"),
            "Hóa đơn" => FocusControl("InvoiceSearchBox"),
            "Nhà cung cấp" => FocusControl("SupplierSearchBox"),
            "Phiếu nhập hàng" => FocusControl("BaoCaoPhieuNhapSearchBox"),
            "Nhập hàng" when viewModel.IsNhapHangFormVisible => FocusControl("ImportProductSearchBox"),
            "Sổ quỹ" => FocusControl("SoQuySearchBox"),
            _ => false,
        };
    }

    private bool FocusControl(string name)
    {
        var control = this.FindControl<TextBox>(name);

        if (control is not { IsVisible: true })
            return false;

        control.Focus();
        control.SelectAll();

        return true;
    }

    private static MoneyTextBox? FindMoneyTextBoxAncestor(Control control)
    {
        Visual? current = control;
        while (current is not null)
        {
            if (current is MoneyTextBox moneyTextBox)
                return moneyTextBox;

            current = current.GetVisualParent();
        }

        return null;
    }

    private async void OnSaleSearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (sender is not TextBox textBox || DataContext is not MainWindowViewModel viewModel)
            return;

        if (e.KeyModifiers.HasFlag(KeyModifiers.Control))
            return;

        switch (e.Key)
        {
            case Key.Down:
                if (viewModel.HienThiKetQuaTimKiemBanHang)
                {
                    viewModel.DiChuyenChonBanHang(1);
                    e.Handled = true;
                }
                return;

            case Key.Up:
                if (viewModel.HienThiKetQuaTimKiemBanHang)
                {
                    viewModel.DiChuyenChonBanHang(-1);
                    e.Handled = true;
                }
                return;

            case Key.Escape:
                if (viewModel.HienThiKetQuaTimKiemBanHang)
                {
                    viewModel.DongKetQuaTimKiemBanHang();
                    e.Handled = true;
                }
                else if (!string.IsNullOrWhiteSpace(textBox.Text) || !string.IsNullOrWhiteSpace(viewModel.EffectiveSaleSearchKeyword))
                {
                    textBox.Text = string.Empty;
                    viewModel.SaleSearchText = string.Empty;
                    viewModel.XuLyThayDoiTuKhoaTimKiemBanHang(string.Empty);
                    _ = viewModel.TimKiemHoaBanNgayAsync(string.Empty);
                    e.Handled = true;
                }
                return;

            case Key.Enter:
                break;

            default:
                return;
        }

        // Enter trong ô tìm kiếm chỉ thêm hàng, không bao giờ kích hoạt Thanh toán.
        e.Handled = true;

        if (_dangThemSanPhamBanHang)
            return;

        var keyword = (!string.IsNullOrWhiteSpace(viewModel.EffectiveSaleSearchKeyword)
            ? viewModel.EffectiveSaleSearchKeyword
            : textBox.Text ?? string.Empty).Trim();
        if (keyword.Length == 0)
            return;

        _dangThemSanPhamBanHang = true;
        try
        {
            SanPham? sanPham = null;

            // 1. Nếu người dùng đã dùng phím mũi tên để chọn rõ một dòng trong danh sách kết quả
            if (viewModel.SaleSearchSelectedIndex >= 0 && viewModel.SaleSearchSelectedProduct is not null)
            {
                sanPham = viewModel.SaleSearchSelectedProduct;
            }
            else
            {
                // 2. Ưu tiên khớp chính xác mã hàng/mã vạch (máy quét barcode).
                sanPham = await viewModel.TimSanPhamKhopChinhXacAsync(keyword);

                if (sanPham is null)
                {
                    // 3. Kết quả đang hiển thị đã đúng từ khóa: dùng dòng đầu tiên.
                    if (viewModel.KetQuaBanHangKhopTuKhoa(keyword))
                    {
                        if (viewModel.ProductSearchResults.Count > 0)
                        {
                            sanPham = viewModel.ProductSearchResults[0];
                        }
                    }
                    else
                    {
                        // 4. Debounce chưa xong: tìm ngay rồi mới quyết định.
                        await viewModel.TimKiemHoaBanNgayAsync(keyword);

                        if (viewModel.ProductSearchResults.Count > 0)
                        {
                            sanPham = viewModel.ProductSearchResults[0];
                        }
                    }
                }
            }

            // Nếu không có sản phẩm phù hợp: thông báo rõ ràng, không tự thêm sản phẩm sai
            if (sanPham is null)
            {
                viewModel.StatusMessage = $"⚠️ Không tìm thấy sản phẩm phù hợp với từ khóa '{keyword}'.";
                textBox.SelectAll();
                return;
            }

            if (!viewModel.ThemVaoGioHangCommand.CanExecute(sanPham))
                return;

            var daThem = await viewModel.ThemSanPhamVaoGioHangVoiKetQuaAsync(sanPham);
            if (!daThem)
            {
                textBox.SelectAll();
                return;
            }
        }
        finally
        {
            _dangThemSanPhamBanHang = false;
        }
    }

    public void FocusCartItemQuantity(SaleCartItem cartItem)
    {
        var itemsControl = this.FindControl<ItemsControl>("SaleCartItemsControl");
        if (itemsControl is null)
            return;

        bool TryFocusNow()
        {
            itemsControl.ApplyTemplate();
            itemsControl.Presenter?.ApplyTemplate();
            itemsControl.UpdateLayout();

            foreach (var cp in itemsControl.GetVisualDescendants().OfType<Avalonia.Controls.Presenters.ContentPresenter>().ToList())
            {
                if (ReferenceEquals(cp.DataContext, cartItem) || ReferenceEquals(cp.Content, cartItem))
                    cp.UpdateChild();
            }

            var targetBox = itemsControl.GetVisualDescendants()
                .OfType<TextBox>()
                .FirstOrDefault(t => ReferenceEquals(t.DataContext, cartItem) && t.Classes.Contains("cartQuantityBox"));

            if (targetBox is null)
                return false;

            targetBox.ApplyTemplate();
            targetBox.BringIntoView();
            targetBox.Focus();

            var expectedText = SoLuongFormat.Raw(cartItem.SoLuong);
            if (string.IsNullOrEmpty(targetBox.Text))
            {
                _suppressQuantityTextChanged = true;
                try
                {
                    targetBox.SetCurrentValue(TextBox.TextProperty, expectedText);
                }
                finally
                {
                    _suppressQuantityTextChanged = false;
                }
            }

            targetBox.SelectAll();
            return true;
        }

        TryFocusNow();

        Dispatcher.UIThread.Post(() =>
        {
            if (!TryFocusNow())
            {
                Dispatcher.UIThread.Post(() => TryFocusNow(), DispatcherPriority.Loaded);
            }
        }, DispatcherPriority.Input);
    }

    private void OnInvoiceSearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && DataContext is MainWindowViewModel viewModel)
        {
            if (viewModel.SearchInvoicesCommand.CanExecute(null))
                _ = viewModel.SearchInvoicesCommand.ExecuteAsync(null);
            e.Handled = true;
        }
    }

    private void OnSaleCustomerSearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (sender is not TextBox || DataContext is not MainWindowViewModel viewModel)
            return;

        if (e.KeyModifiers.HasFlag(KeyModifiers.Control))
            return;

        switch (e.Key)
        {
            case Key.Down:
                if (viewModel.HienThiGoiYKhachHangBan)
                {
                    viewModel.DiChuyenChonKhachHangBan(1);
                    e.Handled = true;
                }
                return;

            case Key.Up:
                if (viewModel.HienThiGoiYKhachHangBan)
                {
                    viewModel.DiChuyenChonKhachHangBan(-1);
                    e.Handled = true;
                }
                return;

            case Key.Escape:
                if (viewModel.HienThiGoiYKhachHangBan || viewModel.HienThiKhongTimThayKhachHangBan)
                {
                    viewModel.DongGoiYKhachHangBan();
                    e.Handled = true;
                }
                return;

            case Key.Enter:
                break;

            default:
                return;
        }

        // Enter trong ô khách hàng chỉ chọn khách, không được kích hoạt Thanh toán.
        e.Handled = true;
        if (_dangChonKhachHangBan)
            return;

        _dangChonKhachHangBan = true;
        try
        {
            viewModel.ChonKhachHangBanDuocHighlight();
        }
        finally
        {
            _dangChonKhachHangBan = false;
        }
    }

    private void OnSaleCustomerSuggestionSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is ListBox listBox && listBox.SelectedItem is not null)
            listBox.ScrollIntoView(listBox.SelectedItem);
    }

    private void OnSaleCustomerSuggestionClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: KhachHang customer }
            || DataContext is not MainWindowViewModel viewModel)
            return;

        if (viewModel.ChonKhachHangBanCommand.CanExecute(customer))
        {
            viewModel.ChonKhachHangBanCommand.Execute(customer);
            e.Handled = true;
        }
    }

    private async void OnImportProductSearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (sender is not TextBox textBox || DataContext is not MainWindowViewModel viewModel)
            return;

        switch (e.Key)
        {
            case Key.Down:
                if (viewModel.HienThiGoiYPhieuNhap)
                {
                    viewModel.DiChuyenChonPhieuNhap(1);
                    e.Handled = true;
                }
                return;

            case Key.Up:
                if (viewModel.HienThiGoiYPhieuNhap)
                {
                    viewModel.DiChuyenChonPhieuNhap(-1);
                    e.Handled = true;
                }
                return;

            case Key.Escape:
                if (viewModel.HienThiGoiYPhieuNhap)
                {
                    viewModel.DongGoiYPhieuNhap();
                    e.Handled = true;
                }
                else if (!string.IsNullOrWhiteSpace(textBox.Text))
                {
                    textBox.Text = string.Empty;
                    viewModel.ImportProductSearch = string.Empty;
                    _ = viewModel.TimKiemSanPhamNhapNgayAsync(string.Empty);
                    e.Handled = true;
                }
                return;

            case Key.Enter:
                break;

            default:
                return;
        }

        e.Handled = true;

        if (_dangThemSanPhamNhapHang)
            return;

        var keyword = (textBox.Text ?? string.Empty).Trim();
        if (keyword.Length == 0)
            return;

        _dangThemSanPhamNhapHang = true;
        try
        {
            SanPham? sanPham = null;

            // 1. Nếu người dùng đã dùng phím mũi tên để chọn rõ một dòng trong gợi ý
            if (viewModel.PhieuNhapSearchSelectedIndex >= 0 && viewModel.PhieuNhapSelectedProduct is not null)
            {
                sanPham = viewModel.PhieuNhapSelectedProduct;
            }
            else
            {
                // 2. Ưu tiên khớp chính xác mã hàng/mã vạch (máy quét barcode).
                sanPham = await viewModel.TimSanPhamKhopChinhXacAsync(keyword);

                if (sanPham is null)
                {
                    // 3. Kết quả đang hiển thị đã đúng từ khóa: dùng dòng đầu tiên.
                    if (viewModel.KetQuaGoiYNhapKhopTuKhoa(keyword))
                    {
                        if (viewModel.PhieuNhapProductSuggestions.Count > 0)
                        {
                            sanPham = viewModel.PhieuNhapProductSuggestions[0];
                        }
                    }
                    else
                    {
                        // 4. Debounce chưa xong: tìm ngay rồi mới quyết định.
                        await viewModel.TimKiemSanPhamNhapNgayAsync(keyword);

                        if (viewModel.PhieuNhapProductSuggestions.Count > 0)
                        {
                            sanPham = viewModel.PhieuNhapProductSuggestions[0];
                        }
                    }
                }
            }

            // Nếu không có sản phẩm phù hợp: thông báo rõ ràng, không tự thêm sản phẩm sai
            if (sanPham is null)
            {
                viewModel.StatusMessage = $"⚠️ Không tìm thấy sản phẩm phù hợp với từ khóa '{keyword}'.";
                textBox.SelectAll();
                return;
            }

            if (!viewModel.ThemSanPhamVaoPhieuNhapCommand.CanExecute(sanPham))
                return;

            viewModel.ThemSanPhamVaoPhieuNhapCommand.Execute(sanPham);

            // Sau khi chọn sản phẩm: tự động đưa con trỏ vào ô Số lượng của sản phẩm vừa chọn và SelectAll
            var importItem = viewModel.PhieuNhapItems.FirstOrDefault(item => item.SanPham.Id == sanPham.Id);
            if (importItem is not null)
            {
                FocusImportItemQuantity(importItem);
            }
        }
        finally
        {
            _dangThemSanPhamNhapHang = false;
        }
    }

    private void FocusImportItemQuantity(ChiTietPhieuNhapHang importItem)
    {
        if (GridPhieuNhapItems is null)
            return;

        GridPhieuNhapItems.SelectedItem = importItem;
        var qtyColumn = GridPhieuNhapItems.Columns.FirstOrDefault(
            c => string.Equals(c.Header?.ToString(), "SỐ LƯỢNG", StringComparison.OrdinalIgnoreCase));
        GridPhieuNhapItems.ScrollIntoView(importItem, qtyColumn);

        bool TryFocusNow()
        {
            var targetBox = GridPhieuNhapItems.GetVisualDescendants()
                .OfType<TextBox>()
                .FirstOrDefault(t => ReferenceEquals(t.DataContext, importItem) && t.Classes.Contains("importQuantityBox"));

            if (targetBox is null)
                return false;

            EnsureQuantityBoxBehavior(targetBox);
            targetBox.BringIntoView();
            targetBox.Focus();
            if (!string.IsNullOrEmpty(targetBox.Text))
                targetBox.SelectAll();
            return true;
        }

        Dispatcher.UIThread.Post(() =>
        {
            if (TryFocusNow())
                return;

            Dispatcher.UIThread.Post(() =>
            {
                if (!TryFocusNow())
                    Dispatcher.UIThread.Post(() => TryFocusNow(), DispatcherPriority.Background);
            }, DispatcherPriority.Loaded);
        }, DispatcherPriority.Input);
    }

    private void FocusImportItemPrice(ChiTietPhieuNhapHang importItem)
    {
        if (GridPhieuNhapItems is null)
            return;

        GridPhieuNhapItems.SelectedItem = importItem;
        var priceColumn = GridPhieuNhapItems.Columns.FirstOrDefault(
            c => string.Equals(c.Header?.ToString(), "GIÁ NHẬP", StringComparison.OrdinalIgnoreCase));
        GridPhieuNhapItems.ScrollIntoView(importItem, priceColumn);

        bool TryFocusNow()
        {
            var targetBox = GridPhieuNhapItems.GetVisualDescendants()
                .OfType<MoneyTextBox>()
                .FirstOrDefault(t => ReferenceEquals(t.DataContext, importItem));

            if (targetBox is null)
                return false;

            targetBox.BringIntoView();
            targetBox.FocusInput();
            return true;
        }

        Dispatcher.UIThread.Post(() =>
        {
            if (TryFocusNow())
                return;

            Dispatcher.UIThread.Post(() =>
            {
                if (!TryFocusNow())
                    Dispatcher.UIThread.Post(() => TryFocusNow(), DispatcherPriority.Background);
            }, DispatcherPriority.Loaded);
        }, DispatcherPriority.Input);
    }

    private void OnSaleSearchResultSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is ListBox listBox && listBox.SelectedItem != null)
        {
            listBox.ScrollIntoView(listBox.SelectedItem);
        }
    }

    private void OnImportSearchResultSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is ListBox listBox && listBox.SelectedItem != null)
        {
            listBox.ScrollIntoView(listBox.SelectedItem);
        }
    }

    private void OnThemSanPhamBanHangClicked(object? sender, RoutedEventArgs e)
    {
        // Khi chọn sản phẩm để thêm vào giỏ hàng:
        // Đã có ThemVaoGioHangCommand xử lý thêm/tăng số lượng trong giỏ hàng.
        // Giữ nguyên danh sách sản phẩm bên trái, vị trí cuộn và nội dung ô tìm kiếm.
    }

    private void OnThemSanPhamNhapHangClicked(object? sender, RoutedEventArgs e)
    {
        // Khi chọn sản phẩm để thêm vào phiếu nhập:
        // Đã có ThemSanPhamVaoPhieuNhapCommand xử lý thêm/tăng số lượng trong bảng hàng nhập.
        // Giữ nguyên danh sách sản phẩm bên trái, vị trí cuộn và nội dung ô tìm kiếm.
    }

    private async void OnImportSupplierSearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (sender is not TextBox textBox || DataContext is not MainWindowViewModel viewModel)
            return;

        switch (e.Key)
        {
            case Key.Down:
                if (viewModel.HienThiGoiYNhaCungCap)
                {
                    viewModel.DiChuyenChonNhaCungCap(1);
                    e.Handled = true;
                }
                else if (viewModel.PhieuNhapSupplierSuggestions.Count > 0)
                {
                    viewModel.IsPhieuNhapSupplierSuggestionsClosed = false;
                    viewModel.DiChuyenChonNhaCungCap(1);
                    e.Handled = true;
                }
                else
                {
                    var kw = (textBox.Text ?? string.Empty).Trim();
                    if (!string.IsNullOrEmpty(kw))
                    {
                        await viewModel.TimKiemNhaCungCapNhapNgayAsync(kw);
                        if (viewModel.PhieuNhapSupplierSuggestions.Count > 0)
                        {
                            viewModel.DiChuyenChonNhaCungCap(0);
                            e.Handled = true;
                        }
                    }
                }
                return;

            case Key.Up:
                if (viewModel.HienThiGoiYNhaCungCap)
                {
                    viewModel.DiChuyenChonNhaCungCap(-1);
                    e.Handled = true;
                }
                else if (viewModel.PhieuNhapSupplierSuggestions.Count > 0)
                {
                    viewModel.IsPhieuNhapSupplierSuggestionsClosed = false;
                    viewModel.DiChuyenChonNhaCungCap(-1);
                    e.Handled = true;
                }
                return;

            case Key.Escape:
                if (!viewModel.IsPhieuNhapSupplierSuggestionsClosed)
                {
                    viewModel.DongGoiYNhaCungCap();
                    e.Handled = true;
                }
                return;

            case Key.Enter:
                break;

            default:
                // Backspace/Delete và các phím soạn thảo khác do TextBox tự xử lý.
                return;
        }

        // Enter trên ô Nhà cung cấp chỉ dùng để chọn gợi ý,
        // không để sự kiện lọt xuống và kích hoạt nhầm nút Lưu phiếu.
        e.Handled = true;

        var keyword = (textBox.Text ?? string.Empty).Trim();
        if (keyword.Length == 0)
            return;

        // Người dùng bấm Enter trước khi kết quả tìm kiếm kịp về:
        // tìm ngay để không bỏ lỡ lựa chọn.
        if (viewModel.PhieuNhapSupplierSuggestions.Count == 0)
            await viewModel.TimKiemNhaCungCapNhapNgayAsync(keyword);

        if (viewModel.PhieuNhapSupplierSuggestions.Count == 0)
            return;

        var nhaCungCap = viewModel.PhieuNhapSelectedSupplier
                         ?? viewModel.PhieuNhapSupplierSuggestions.FirstOrDefault();

        if (nhaCungCap is null || !viewModel.ChonNhaCungCapNhapCommand.CanExecute(nhaCungCap))
            return;

        viewModel.ChonNhaCungCapNhapCommand.Execute(nhaCungCap);
    }

    private void OnImportSupplierSearchResultSelectionChanged(
        object? sender,
        SelectionChangedEventArgs e)
    {
        if (sender is ListBox listBox && listBox.SelectedItem is not null)
            listBox.ScrollIntoView(listBox.SelectedItem);
    }

    private void OnImportSupplierItemTapped(object? sender, Avalonia.Input.TappedEventArgs e)
    {
        if (sender is Visual visual && visual.DataContext is NhaCungCap ncc && DataContext is MainWindowViewModel vm)
        {
            if (vm.ChonNhaCungCapNhapCommand.CanExecute(ncc))
            {
                vm.ChonNhaCungCapNhapCommand.Execute(ncc);
            }
        }
    }

    private void InvoiceRow_OnDoubleTapped(object? sender, Avalonia.Input.TappedEventArgs e)
    {
        if (sender is Border { DataContext: HoaDon hoaDon } && DataContext is MainWindowViewModel vm)
        {
            if (vm.XemHoaDonCommand.CanExecute(hoaDon))
            {
                vm.XemHoaDonCommand.Execute(hoaDon);
            }
        }
    }

    private async void OnSaleCartDonViTinhSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (e.AddedItems.Count == 0
            || sender is not ComboBox comboBox
            || comboBox.DataContext is not SaleCartItem item
            || DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        if (!viewModel.SaleCart.Contains(item))
            return;

        await viewModel.CapNhatDonViTinhBanHangAsync(item);
    }

    private void OnCartQuantityTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (sender is not TextBox tb || WindowsImeTextInputFix.IsComposing(tb))
            return;

        ApplyLiveCartQuantityText(tb, WindowsImeTextInputFix.GetEffectiveText(tb));
    }

    private void ApplyLiveCartQuantityText(TextBox tb, string effectiveText)
    {
        if (WindowsImeTextInputFix.IsComposing(tb))
            return;

        if (_suppressQuantityTextChanged && ReferenceEquals(_suppressQuantityBox, tb))
            return;

        if (tb.DataContext is not SaleCartItem item || DataContext is not MainWindowViewModel viewModel)
            return;

        if (!viewModel.SaleCart.Contains(item))
            return;

        var currentText = tb.Text ?? string.Empty;
        var rawText = (effectiveText ?? string.Empty).Trim();

        // Khi người dùng xóa hết nội dung ô trong lúc đang chỉnh sửa, hoặc đang gõ dở phần thập phân ("1.", "1,"):
        // Giữ nguyên nội dung đang gõ, tuyệt đối không tự ý ghi đè số lượng người dùng vừa nhập.
        if (string.IsNullOrEmpty(rawText)
            || rawText.EndsWith('.')
            || rawText.EndsWith(','))
        {
            return;
        }

        if (!SoLuongFormat.TryParse(rawText, out var soLuong))
            return;

        // Nếu đang gõ "0" (ví dụ chuẩn bị gõ "0.5") hoặc số âm: chưa ghi vào model, chờ gõ tiếp hoặc xử lý khi Enter/LostFocus
        if (soLuong <= 0)
            return;

        // Nếu vượt tồn kho: chưa cắt số ngay lúc đang gõ dở, sẽ kiểm tra và thông báo khi Enter/LostFocus
        var heSoQuyDoi = item.HeSoQuyDoi > 0 ? item.HeSoQuyDoi : 1m;
        if (item.SanPham is not null && item.SanPham.TonKho > 0 && soLuong > item.SanPham.TonKho / heSoQuyDoi)
            return;

        var caret = tb.CaretIndex;
        var selStart = tb.SelectionStart;
        var selEnd = tb.SelectionEnd;

        var suppressBoxCu = _suppressQuantityBox;
        _suppressQuantityTextChanged = true;
        _suppressQuantityBox = tb;
        try
        {
            item.SoLuong = soLuong;
            viewModel.CapNhatTongTienBanHangCommand.Execute(null);

            // Bảo toàn tuyệt đối chuỗi người dùng đang gõ (ví dụ "1,5", "1.0", "05") và vị trí con trỏ
            if (tb.Text != currentText)
            {
                tb.SetCurrentValue(TextBox.TextProperty, currentText);
                tb.CaretIndex = Math.Clamp(caret, 0, currentText.Length);
                tb.SelectionStart = Math.Clamp(selStart, 0, currentText.Length);
                tb.SelectionEnd = Math.Clamp(selEnd, 0, currentText.Length);
            }
        }
        finally
        {
            _suppressQuantityTextChanged = false;
            _suppressQuantityBox = suppressBoxCu;
        }
    }

    private void OnCartQuantityKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            if (sender is TextBox escTb && escTb.DataContext is SaleCartItem escItem)
            {
                _suppressQuantityTextChanged = true;
                try
                {
                    escTb.SetCurrentValue(TextBox.TextProperty, SoLuongFormat.Raw(escItem.SoLuong));
                }
                finally
                {
                    _suppressQuantityTextChanged = false;
                }
            }

            var searchBox = this.FindControl<TextBox>("SaleSearchBox");
            if (searchBox is not null)
            {
                searchBox.Focus();
                searchBox.SelectAll();
            }
            return;
        }

        if (e.Key != Key.Enter || sender is not TextBox tb)
            return;

        e.Handled = true;

        WindowsImeTextInputFix.CommitComposition(tb);

        if (tb.DataContext is not SaleCartItem item || DataContext is not MainWindowViewModel viewModel)
            return;

        var rawText = (tb.Text ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(rawText))
        {
            viewModel.StatusMessage = "⚠️ Số lượng sản phẩm phải lớn hơn 0.";
            tb.SelectAll();
            return;
        }

        if (!SoLuongFormat.TryParse(rawText, out var soLuong))
        {
            viewModel.StatusMessage = "⚠️ Số lượng không đúng định dạng số.";
            tb.SelectAll();
            return;
        }

        if (soLuong <= 0)
        {
            viewModel.StatusMessage = "⚠️ Số lượng sản phẩm phải lớn hơn 0.";
            tb.SelectAll();
            return;
        }

        var heSoQuyDoi = item.HeSoQuyDoi > 0 ? item.HeSoQuyDoi : 1m;
        if (item.SanPham is not null && item.SanPham.TonKho > 0 && soLuong > item.SanPham.TonKho / heSoQuyDoi)
        {
            viewModel.StatusMessage = $"⚠️ Sản phẩm '{item.SanPham.TenSanPham}' chỉ còn tồn kho {item.SanPham.TonKho:N0}!";
            tb.SelectAll();
            return;
        }

        _suppressQuantityTextChanged = true;
        try
        {
            item.SoLuong = soLuong;
            tb.SetCurrentValue(TextBox.TextProperty, SoLuongFormat.Raw(item.SoLuong));
        }
        finally
        {
            _suppressQuantityTextChanged = false;
        }

        viewModel.CapNhatTongTienBanHangCommand.Execute(null);

        // Sau khi xác nhận số lượng: tự động đưa con trỏ trở lại ô tìm kiếm và bôi đen nội dung cũ
        Dispatcher.UIThread.Post(() =>
        {
            var searchBox = this.FindControl<TextBox>("SaleSearchBox");
            if (searchBox is not null)
            {
                searchBox.Focus();
                searchBox.SelectAll();
            }
        }, DispatcherPriority.Input);
    }

    private void OnCartQuantityLostFocus(object? sender, RoutedEventArgs e)
    {
        if (sender is not TextBox tb)
            return;

        CommitCartQuantityTextBox(tb);
    }

    private void CommitCartQuantityTextBox(TextBox tb)
    {
        WindowsImeTextInputFix.CommitComposition(tb);

        if (tb.DataContext is not SaleCartItem item || DataContext is not MainWindowViewModel viewModel)
            return;

        var isItemInActiveCart = viewModel.SaleCart.Contains(item);
        var rawText = (tb.Text ?? string.Empty).Trim();

        _suppressQuantityTextChanged = true;
        try
        {
            if (!string.IsNullOrWhiteSpace(rawText))
            {
                if (!SoLuongFormat.TryParse(rawText, out var parsed))
                {
                    if (isItemInActiveCart)
                        viewModel.StatusMessage = "⚠️ Số lượng không đúng định dạng số.";
                }
                else if (parsed <= 0)
                {
                    if (isItemInActiveCart)
                        viewModel.StatusMessage = "⚠️ Số lượng sản phẩm phải lớn hơn 0.";
                }
                else
                {
                    var heSoQuyDoi = item.HeSoQuyDoi > 0 ? item.HeSoQuyDoi : 1m;
                    var tonTheoDonVi = item.SanPham is not null && item.SanPham.TonKho > 0
                        ? item.SanPham.TonKho / heSoQuyDoi
                        : parsed;

                    if (item.SanPham is not null && item.SanPham.TonKho > 0 && parsed > tonTheoDonVi)
                    {
                        item.SoLuong = tonTheoDonVi;
                        if (isItemInActiveCart)
                        {
                            viewModel.StatusMessage = $"⚠️ Sản phẩm '{item.SanPham.TenSanPham}' chỉ còn tồn kho {item.SanPham.TonKho:N0}. Đã điều chỉnh về mức tối đa.";
                            viewModel.CapNhatTongTienBanHangCommand.Execute(null);
                        }
                    }
                    else
                    {
                        item.SoLuong = parsed;
                        if (isItemInActiveCart)
                            viewModel.CapNhatTongTienBanHangCommand.Execute(null);
                    }
                }
            }

            // Ép chữ trên ô = số thật trong model (dùng SetCurrentValue để bảo toàn OneWay binding)
            tb.SetCurrentValue(TextBox.TextProperty, SoLuongFormat.Raw(item.SoLuong));
        }
        finally
        {
            _suppressQuantityTextChanged = false;
        }
    }

    private void OnImportQuantityLoaded(object? sender, RoutedEventArgs e)
    {
        if (sender is TextBox tb)
            EnsureQuantityBoxBehavior(tb);
    }

    private void OnImportQuantityTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (sender is not TextBox tb || WindowsImeTextInputFix.IsComposing(tb))
            return;

        EnsureQuantityBoxBehavior(tb);
        NumericTextEdit.MarkUserInteracted(tb);
        ApplyLiveImportQuantityText(tb, WindowsImeTextInputFix.GetEffectiveText(tb));
    }

    private void ApplyLiveImportQuantityText(TextBox tb, string effectiveText)
    {
        if (WindowsImeTextInputFix.IsComposing(tb))
            return;

        if (_suppressQuantityTextChanged && ReferenceEquals(_suppressQuantityBox, tb))
            return;

        if (tb.DataContext is not ChiTietPhieuNhapHang item || DataContext is not MainWindowViewModel viewModel)
            return;

        if (!viewModel.PhieuNhapItems.Contains(item))
            return;

        EnsureQuantityBoxBehavior(tb);

        var currentText = tb.Text ?? string.Empty;
        var rawText = (effectiveText ?? string.Empty).Trim();

        if (string.IsNullOrEmpty(rawText)
            || rawText.EndsWith('.')
            || rawText.EndsWith(','))
        {
            return;
        }

        if (!SoLuongFormat.TryParse(rawText, out var soLuong) || soLuong <= 0)
            return;

        // Không bao giờ ghi đè chuỗi hiển thị về rỗng khi effectiveText đến từ bộ gõ/preedit.
        var displayText = !string.IsNullOrEmpty(currentText) ? currentText : rawText;
        var caretOverride = NumericTextEdit.ConsumePendingCaretOverride(tb);
        var caret = caretOverride ?? (!string.IsNullOrEmpty(currentText) ? tb.CaretIndex : displayText.Length);
        var selStart = caretOverride ?? (!string.IsNullOrEmpty(currentText) ? tb.SelectionStart : displayText.Length);
        var selEnd = caretOverride ?? (!string.IsNullOrEmpty(currentText) ? tb.SelectionEnd : displayText.Length);

        var suppressBoxCuNhap = _suppressQuantityBox;
        _suppressQuantityTextChanged = true;
        _suppressQuantityBox = tb;
        try
        {
            item.SoLuong = soLuong;
            viewModel.RecalculatePhieuNhapTongTienHang();

            if (tb.Text != displayText)
                tb.SetCurrentValue(TextBox.TextProperty, displayText);

            if (caretOverride.HasValue || tb.Text != currentText)
            {
                tb.CaretIndex = Math.Clamp(caret, 0, displayText.Length);
                tb.SelectionStart = Math.Clamp(selStart, 0, displayText.Length);
                tb.SelectionEnd = Math.Clamp(selEnd, 0, displayText.Length);
            }
        }
        finally
        {
            _suppressQuantityTextChanged = false;
            _suppressQuantityBox = suppressBoxCuNhap;
        }
    }

    private void OnImportQuantityKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            if (sender is TextBox escTb && escTb.DataContext is ChiTietPhieuNhapHang escItem)
            {
                _suppressQuantityTextChanged = true;
                try
                {
                    escTb.SetCurrentValue(TextBox.TextProperty, SoLuongFormat.Raw(escItem.SoLuong));
                }
                finally
                {
                    _suppressQuantityTextChanged = false;
                }
            }

            var searchBox = this.FindControl<TextBox>("ImportProductSearchBox");
            if (searchBox is not null)
            {
                searchBox.Focus();
                searchBox.SelectAll();
            }
            return;
        }

        if (e.Key == Key.Tab && !e.KeyModifiers.HasFlag(KeyModifiers.Shift) && sender is TextBox tabTb)
        {
            // Issue #138: Tab sau khi nhập số lượng phải chuyển thẳng sang ô giá
            // (không cần dùng chuột), đồng thời giữ lại số lượng vừa gõ.
            e.Handled = true;
            CommitImportQuantityTextBox(tabTb);
            if (tabTb.DataContext is ChiTietPhieuNhapHang tabItem)
                FocusImportItemPrice(tabItem);
            return;
        }

        if (e.Key != Key.Enter || sender is not TextBox tb)
            return;

        e.Handled = true;

        WindowsImeTextInputFix.CommitComposition(tb);

        if (tb.DataContext is not ChiTietPhieuNhapHang item || DataContext is not MainWindowViewModel viewModel)
            return;

        var rawText = (tb.Text ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(rawText))
        {
            viewModel.StatusMessage = "⚠️ Số lượng nhập phải lớn hơn 0.";
            tb.SelectAll();
            return;
        }

        if (!SoLuongFormat.TryParse(rawText, out var soLuong))
        {
            viewModel.StatusMessage = "⚠️ Số lượng nhập không đúng định dạng số.";
            tb.SelectAll();
            return;
        }

        if (soLuong <= 0)
        {
            viewModel.StatusMessage = "⚠️ Số lượng nhập phải lớn hơn 0.";
            tb.SelectAll();
            return;
        }

        _suppressQuantityTextChanged = true;
        try
        {
            item.SoLuong = soLuong;
            tb.SetCurrentValue(TextBox.TextProperty, SoLuongFormat.Raw(item.SoLuong));
        }
        finally
        {
            _suppressQuantityTextChanged = false;
        }

        viewModel.RecalculatePhieuNhapTongTienHang();

        FocusImportItemPrice(item);
    }

    private void OnImportQuantityLostFocus(object? sender, RoutedEventArgs e)
    {
        if (sender is not TextBox tb)
            return;

        CommitImportQuantityTextBox(tb);
    }

    private void CommitImportQuantityTextBox(TextBox tb)
    {
        WindowsImeTextInputFix.CommitComposition(tb);

        if (tb.DataContext is not ChiTietPhieuNhapHang item || DataContext is not MainWindowViewModel viewModel)
            return;

        var isItemInList = viewModel.PhieuNhapItems.Contains(item);
        var rawText = (tb.Text ?? string.Empty).Trim();

        _suppressQuantityTextChanged = true;
        try
        {
            if (!string.IsNullOrWhiteSpace(rawText))
            {
                if (!SoLuongFormat.TryParse(rawText, out var parsed))
                {
                    if (isItemInList)
                        viewModel.StatusMessage = "⚠️ Số lượng nhập không đúng định dạng số.";
                }
                else if (parsed <= 0)
                {
                    if (isItemInList)
                        viewModel.StatusMessage = "⚠️ Số lượng nhập phải lớn hơn 0.";
                }
                else
                {
                    item.SoLuong = parsed;
                    if (isItemInList)
                        viewModel.RecalculatePhieuNhapTongTienHang();
                }
            }

            tb.SetCurrentValue(TextBox.TextProperty, SoLuongFormat.Raw(item.SoLuong));
        }
        finally
        {
            _suppressQuantityTextChanged = false;
        }
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (DataContext is MainWindowViewModel vm && vm.HasPendingSaleCartDraft)
        {
            try
            {
                vm.FlushSaleCartDraftAsync(force: true).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                ShopHoa.Helpers.SafeLog.WriteError("Lỗi lưu nháp đơn bán khi đóng ứng dụng", ex);
            }
        }
    }
}
