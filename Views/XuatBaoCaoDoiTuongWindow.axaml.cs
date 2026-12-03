using System;
using System.Threading.Tasks;
using Avalonia.Controls;
using ShopHoa.Models;
using ShopHoa.ViewModels;

namespace ShopHoa.Views;

public partial class XuatBaoCaoDoiTuongWindow : Window
{
    private readonly TaskCompletionSource<YeuCauXuatDoiTuong?> _tcs = new();

    public XuatBaoCaoDoiTuongWindow()
    {
        InitializeComponent();
        ApDungChieuCaoManHinh();
    }

    private void ApDungChieuCaoManHinh()
    {
        var screen = Screens.Primary;
        if (screen is null)
            return;

        var maxCao = Math.Max(420, screen.WorkingArea.Height / screen.Scaling - 60);
        MaxHeight = Math.Min(MaxHeight, maxCao);
        MinHeight = Math.Min(MinHeight, maxCao);
        Height = Math.Min(620, maxCao);
    }

    public static async Task<YeuCauXuatDoiTuong?> ShowDialogAsync(
        Window owner,
        LoaiXuatDoiTuong loai,
        string tenDoiTuong)
    {
        var vm = new XuatBaoCaoDoiTuongViewModel();
        vm.KhoiTao(loai, tenDoiTuong);

        var dialog = new XuatBaoCaoDoiTuongWindow { DataContext = vm };

        vm.CloseAction = result =>
        {
            dialog._tcs.TrySetResult(result);
            dialog.Close();
        };

        dialog.Closed += (_, _) => dialog._tcs.TrySetResult(null);

        await dialog.ShowDialog(owner);
        return await dialog._tcs.Task;
    }
}
