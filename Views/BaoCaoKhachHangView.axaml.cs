using Avalonia.Controls;
using Avalonia.Input;
using ShopHoa.Models;
using ShopHoa.ViewModels;

namespace ShopHoa.Views;

/// <summary>
/// Code-behind của màn "Báo cáo khách hàng". DataContext được gán từ
/// <c>MainWindowViewModel</c> (<c>DataContext="{Binding BaoCaoKhachHang}"</c>).
/// </summary>
public partial class BaoCaoKhachHangView : UserControl
{
    public BaoCaoKhachHangView()
    {
        InitializeComponent();
    }

    private void OnCustomerRowPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is Border { DataContext: BaoCaoKhachHangDong customer }
            && DataContext is BaoCaoKhachHangViewModel viewModel)
        {
            viewModel.ChonKhachHangCommand.Execute(customer);
            e.Handled = true;
        }
    }
}
