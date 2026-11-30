using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia.Controls;
using ShopHoa.Models;

namespace ShopHoa.Views;

/// <summary>
/// Hộp thoại cảnh báo sản phẩm có giá nhập bằng 0 trước khi hoàn thành phiếu nhập (Issue #138).
/// Trả về true nếu người dùng chủ động bỏ qua, false nếu quay lại thiết lập giá.
/// </summary>
public partial class CanhBaoGiaNhapWindow : Window
{
    private readonly TaskCompletionSource<bool> _tcs = new();
    private bool _daChon;

    internal Task<bool> KetQuaTask => _tcs.Task;

    public CanhBaoGiaNhapWindow()
    {
        InitializeComponent();
    }

    public CanhBaoGiaNhapWindow(IReadOnlyList<SanPhamChuaCoGia> danhSach) : this()
    {
        DanhSachItems.ItemsSource = danhSach;
    }

    public static async Task<bool> ShowAsync(Window owner, IReadOnlyList<SanPhamChuaCoGia> danhSach)
    {
        var dialog = new CanhBaoGiaNhapWindow(danhSach);
        await dialog.ShowDialog(owner);
        return await dialog._tcs.Task;
    }

    private void Chon(bool boQua)
    {
        if (_daChon)
            return;

        _daChon = true;
        QuayLaiButton.IsEnabled = false;
        BoQuaButton.IsEnabled = false;
        _tcs.TrySetResult(boQua);
        Close();
    }

    private void QuayLaiButton_OnClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        => Chon(false);

    private void BoQuaButton_OnClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        => Chon(true);

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        _tcs.TrySetResult(false);
    }
}
