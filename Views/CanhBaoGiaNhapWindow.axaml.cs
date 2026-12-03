using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using ShopHoa.Models;

namespace ShopHoa.Views;

/// <summary>
/// Hộp thoại cảnh báo sản phẩm có giá nhập bằng 0 trước khi hoàn thành phiếu nhập (Issue #138).
/// Trả về true nếu người dùng chủ động bỏ qua, false nếu hủy để quay lại chỉnh sửa.
/// </summary>
public partial class CanhBaoGiaNhapWindow : Window
{
    private readonly TaskCompletionSource<bool> _tcs = new();
    private bool _daChon;

    internal Task<bool> KetQuaTask => _tcs.Task;

    public CanhBaoGiaNhapWindow()
    {
        InitializeComponent();

        // Chặn phím Enter/Escape rò rỉ hoặc vô tình kích hoạt lại nút Hoàn thành ở cửa sổ cha.
        AddHandler(KeyDownEvent, OnDialogKeyDown, RoutingStrategies.Tunnel);

        Opened += (_, _) =>
        {
            Dispatcher.UIThread.Post(() => QuayLaiButton.Focus(), DispatcherPriority.Input);
        };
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

    private void OnDialogKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Chon(false);
            return;
        }

        if (e.Key == Key.Enter)
        {
            // Chặn hoàn toàn phím Enter trong hộp thoại để không vô tình bấm lại Hoàn thành
            // hoặc lưu trùng phiếu; chỉ bỏ qua và tạo phiếu khi nút tương ứng đang có focus.
            e.Handled = true;
            Chon(BoQuaButton.IsFocused);
        }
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

    private void QuayLaiButton_OnClick(object? sender, RoutedEventArgs e)
        => Chon(false);

    private void BoQuaButton_OnClick(object? sender, RoutedEventArgs e)
        => Chon(true);

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        _tcs.TrySetResult(false);
    }
}
