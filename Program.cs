using Avalonia;
using System;
using System.Globalization;
using System.Threading;
using Velopack;

namespace ShopHoa;

internal sealed class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        try
        {
            // Toàn bộ ứng dụng dùng định dạng vi-VN cố định: dấu chấm phân cách
            // hàng nghìn, dấu phẩy thập phân, không đổi theo bàn phím/Windows culture.
            var vietnamese = CultureInfo.GetCultureInfo("vi-VN");
            CultureInfo.DefaultThreadCurrentCulture = vietnamese;
            CultureInfo.DefaultThreadCurrentUICulture = vietnamese;
            Thread.CurrentThread.CurrentCulture = vietnamese;
            Thread.CurrentThread.CurrentUICulture = vietnamese;

            VelopackApp.Build().Run();

            BuildAvaloniaApp()
                .StartWithClassicDesktopLifetime(args);
        }
        catch (Exception ex)
        {
            try
            {
                var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ShopHoa");
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "crash.log"), DateTime.Now + Environment.NewLine + ex.ToString());
            }
            catch { }
            throw;
        }
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}