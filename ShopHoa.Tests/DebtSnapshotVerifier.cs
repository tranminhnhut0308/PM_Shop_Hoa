using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Avalonia.Headless;
using ShopHoa.Helpers;
using ShopHoa.Models;

namespace ShopHoa.Tests;

/// <summary>
/// Kiểm thử logic snapshot công nợ theo dòng thời gian cho cả khách hàng và nhà cung cấp.
/// </summary>
internal static class DebtSnapshotVerifier
{
    private static readonly DateTime Ngay1 = new(2026, 11, 1, 9, 0, 0);
    private static readonly DateTime Ngay2 = new(2026, 11, 5, 10, 0, 0);
    private static readonly DateTime Ngay3 = new(2026, 11, 10, 11, 0, 0);

    public static bool Run()
    {
        if (Environment.GetEnvironmentVariable("SHOHOA_TEST_DEBT_DB") == "1"
            && (!VerifyDatabaseIntegration()
                || !PrepaidSnapshotVerifier.RunAsync().GetAwaiter().GetResult()))
        {
            return false;
        }

        if (Environment.GetEnvironmentVariable("SHOHOA_TEST_DEBT_UI") == "1"
            && !VerifyWindows())
        {
            return false;
        }

        if (!VerifyPlacement()
            || !VerifyScenario1()
            || !VerifyScenario2Backdate()
            || !VerifyScenario3Overpayment()
            || !VerifyScenario4PrepaidInvoice()
            || !VerifyScenario5SecondInvoice()
            || !VerifyScenario6EditPayment()
            || !VerifyScenario7DeletePayment()
            || !VerifyScenario8SameTimestamp()
            || !VerifyScenario9Supplier()
            || !VerifyScenario10Idempotent()
            || !VerifyExplicitPrepaidTimeline()
            || !ReceiptVerifier.Run())
        {
            return false;
        }

        Console.WriteLine("Logic snapshot công nợ khách hàng/nhà cung cấp: 11/11 tình huống nghiệp vụ đạt.");
        return true;
    }

    private static bool VerifyPlacement()
    {
        var root = TimThuMucGocRepo();
        var mainXaml = File.ReadAllText(Path.Combine(root, "Views", "MainWindow.axaml"));

        if (!mainXaml.Contains("Lịch sử công nợ và thanh toán", StringComparison.Ordinal)
            || mainXaml.Split("Detail.SnapshotCongNos").Length - 1 < 2)
        {
            return KiemTra(false, "Bảng lịch sử công nợ phải nằm trong 2 tab Công nợ của MainWindow.");
        }

        if (mainXaml.Contains("Danh sách hóa đơn còn nợ", StringComparison.Ordinal))
            return KiemTra(false, "Tiêu đề 'Danh sách hóa đơn còn nợ' phải được đổi thành 'Lịch sử công nợ và thanh toán'.");

        foreach (var tenFile in new[]
                 {
                     "LichSuThanhToanKhachHangWindow.axaml",
                     "LichSuThanhToanNhaCungCapWindow.axaml"
                 })
        {
            var oldWindow = File.ReadAllText(Path.Combine(root, "Views", tenFile));
            if (oldWindow.Contains("SnapshotGrid", StringComparison.Ordinal)
                || oldWindow.Contains("ChkSnapshotMode", StringComparison.Ordinal))
            {
                return KiemTra(false, $"Cửa sổ {tenFile} phải giữ nguyên giao diện lịch sử thanh toán cũ.");
            }
        }

        var flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        if (typeof(ShopHoa.ViewModels.KhachHangDetailViewModel).GetProperty("SnapshotCongNos") is null
            || typeof(ShopHoa.ViewModels.NhaCungCapDetailViewModel).GetProperty("SnapshotCongNos") is null
            || typeof(ShopHoa.ViewModels.MainWindowViewModel).GetMethod("CustomerSnapshotTrangSauAsync", flags) is null
            || typeof(ShopHoa.ViewModels.MainWindowViewModel).GetMethod("SupplierSnapshotTrangSauAsync", flags) is null)
        {
            return KiemTra(false, "ViewModel chi tiết phải có collection snapshot và lệnh phân trang.");
        }

        return true;
    }

    private static string TimThuMucGocRepo()
    {
        var thuMuc = AppContext.BaseDirectory;
        while (thuMuc is not null && !File.Exists(Path.Combine(thuMuc, "ShopHoa.sln")))
            thuMuc = Directory.GetParent(thuMuc)?.FullName;
        return thuMuc ?? Directory.GetCurrentDirectory();
    }

    private static bool VerifyScenario1()
    {
        var giaoDichs = new[]
        {
            HD("HD001", Ngay1, 3_000_000m),
            TT("PT001", Ngay2, 2_000_000m)
        };

        var ketQua = DebtSnapshotCalculator.TinhLai(giaoDichs);
        var cuoi = ketQua.TatCaSnapshot.Last();
        return KiemTra(cuoi.CongNoSau == 1_000_000m, "Scenario 1: mua 3.000.000, trả 2.000.000 → nợ 1.000.000.");
    }

    private static bool VerifyScenario2Backdate()
    {
        var banDau = DebtSnapshotCalculator.TinhLai(new[]
        {
            HD("HD001", Ngay1, 3_000_000m),
            TT("PT001", Ngay3, 2_000_000m)
        });
        var coThem = DebtSnapshotCalculator.TinhLai(new[]
        {
            HD("HD001", Ngay1, 3_000_000m),
            TT("PT000", Ngay2, 500_000m),
            TT("PT001", Ngay3, 2_000_000m)
        }, Ngay2);

        var snapshotSauKhiThem = coThem.TatCaSnapshot.Single(x => x.MaChungTu == "PT001");
        var snapshotCu = banDau.TatCaSnapshot.Single(x => x.MaChungTu == "PT001");
        var capNhatTuNgay2 = coThem.SnapshotCanCapNhat.Select(x => x.MaChungTu).OrderBy(x => x).ToArray();

        return KiemTra(snapshotSauKhiThem.CongNoTruoc == 2_500_000m
                       && snapshotSauKhiThem.CongNoSau == 500_000m
                       && snapshotCu.CongNoSau == 1_000_000m
                       && capNhatTuNgay2.SequenceEqual(new[] { "PT000", "PT001" }),
            "Scenario 2: phiếu thu backdate làm đổi snapshot các giao dịch phía sau.");
    }

    private static bool VerifyScenario3Overpayment()
    {
        var ketQua = DebtSnapshotCalculator.TinhLai(new[]
        {
            HD("HD001", Ngay1, 3_000_000m),
            TT("PT001", Ngay2, 3_500_000m)
        });
        var cuoi = ketQua.TatCaSnapshot.Last();

        return KiemTra(cuoi.CongNoSau == 0m && cuoi.SoDuTraTruocSau == 500_000m,
            "Scenario 3: thanh toán dư 500.000 → nợ 0, trả trước 500.000.");
    }

    private static bool VerifyScenario4PrepaidInvoice()
    {
        var ketQua = DebtSnapshotCalculator.TinhLai(new[]
        {
            HD("HD001", Ngay1, 3_000_000m),
            TT("PT001", Ngay2, 3_500_000m),
            HD("HD002", Ngay3, 300_000m)
        });
        var hoaDonMoi = ketQua.TatCaSnapshot.Single(x => x.MaChungTu == "HD002");

        return KiemTra(hoaDonMoi.SoDuTraTruocSau == 200_000m
                       && hoaDonMoi.CongNoSau == 0m
                       && hoaDonMoi.NguonTienThanhToan == "SO_DU_TRA_TRUOC",
            "Scenario 4: hóa đơn 300.000 dùng 300.000 trả trước, còn dư 200.000.");
    }

    private static bool VerifyScenario5SecondInvoice()
    {
        var ketQua = DebtSnapshotCalculator.TinhLai(new[]
        {
            HD("HD001", Ngay1, 3_000_000m),
            TT("PT001", Ngay2, 3_500_000m),
            HD("HD002", Ngay3, 300_000m),
            HD("HD003", Ngay3.AddHours(1), 400_000m)
        });
        var hoaDonCuoi = ketQua.TatCaSnapshot.Single(x => x.MaChungTu == "HD003");

        return KiemTra(hoaDonCuoi.SoDuTraTruocSau == 0m
                       && hoaDonCuoi.CongNoSau == 200_000m
                       && hoaDonCuoi.NguonTienThanhToan == "SO_DU_TRA_TRUOC",
            "Scenario 5: hóa đơn 400.000 dùng 200.000 trả trước, còn nợ 200.000.");
    }

    private static bool VerifyScenario6EditPayment()
    {
        var cu = DebtSnapshotCalculator.TinhLai(new[]
        {
            HD("HD001", Ngay1, 3_000_000m),
            TT("PT001", Ngay2, 500_000m)
        });
        var daSua = DebtSnapshotCalculator.TinhLai(new[]
        {
            HD("HD001", Ngay1, 3_000_000m),
            TT("PT001", Ngay2, 1_000_000m)
        }, Ngay2);

        return KiemTra(cu.CongNoCuoi == 2_500_000m
                       && daSua.CongNoCuoi == 2_000_000m
                       && daSua.SnapshotCanCapNhat.Count == 1
                       && daSua.SnapshotCanCapNhat[0].MaChungTu == "PT001",
            "Scenario 6: sửa phiếu thu cũ → chỉ tính lại giao dịch đó và phía sau.");
    }

    private static bool VerifyScenario7DeletePayment()
    {
        var coPhiếu = DebtSnapshotCalculator.TinhLai(new[]
        {
            HD("HD001", Ngay1, 3_000_000m),
            TT("PT001", Ngay2, 500_000m)
        });
        var daXoa = DebtSnapshotCalculator.TinhLai(new[]
        {
            HD("HD001", Ngay1, 3_000_000m)
        });

        return KiemTra(coPhiếu.CongNoCuoi == 2_500_000m
                       && daXoa.CongNoCuoi == 3_000_000m
                       && daXoa.TatCaSnapshot.All(x => x.MaChungTu != "PT001"),
            "Scenario 7: xóa phiếu thu cũ → snapshot phía sau được tính lại.");
    }

    private static bool VerifyScenario8SameTimestamp()
    {
        var giaoDichs = new[]
        {
            TT("PT002", Ngay2, 500_000m),
            HD("HD002", Ngay2, 1_000_000m),
            TT("PT001", Ngay2, 300_000m),
            HD("HD001", Ngay2, 2_000_000m)
        };

        var lan1 = DebtSnapshotCalculator.TinhLai(giaoDichs).TatCaSnapshot
            .Select(x => $"{x.MaChungTu}:{x.CongNoSau}").ToArray();
        var lan2 = DebtSnapshotCalculator.TinhLai(giaoDichs.Reverse()).TatCaSnapshot
            .Select(x => $"{x.MaChungTu}:{x.CongNoSau}").ToArray();

        return KiemTra(lan1.SequenceEqual(lan2)
                       && lan1.Length == 4
                       && lan1[0].StartsWith("HD001", StringComparison.Ordinal),
            "Scenario 8: nhiều giao dịch cùng thời điểm → thứ tự ổn định, kết quả không đổi.");
    }

    private static bool VerifyScenario9Supplier()
    {
        var ketQua = DebtSnapshotCalculator.TinhLai(new[]
        {
            PN("PN001", Ngay1, 5_000_000m),
            TTNCC("TT001", Ngay2, 6_000_000m),
            PN("PN002", Ngay3, 1_500_000m)
        });
        var tatCa = ketQua.TatCaSnapshot;

        return KiemTra(tatCa[0].Loai == LoaiGiaoDichCongNo.NhapHang
                       && tatCa[0].CongNoSau == 5_000_000m
                       && tatCa[1].CongNoSau == 0m
                       && tatCa[1].SoDuTraTruocSau == 1_000_000m
                       && tatCa[2].CongNoSau == 500_000m
                       && tatCa[2].SoDuTraTruocSau == 0m
                       && ketQua.CongNoCuoi == 500_000m,
            "Scenario 9: NCC nhập 5.000.000, trả dư 6.000.000, nhập 1.500.000 → dùng 1.000.000 trả trước, nợ 500.000.");
    }

    private static bool VerifyScenario10Idempotent()
    {
        var giaoDichs = new[]
        {
            HD("HD001", Ngay1, 3_000_000m),
            TT("PT001", Ngay2, 3_500_000m),
            HD("HD002", Ngay3, 300_000m)
        };

        var lan1 = DebtSnapshotCalculator.TinhLai(giaoDichs);
        var lan2 = DebtSnapshotCalculator.TinhLai(giaoDichs);
        var lan3 = DebtSnapshotCalculator.TinhLai(giaoDichs, Ngay1);

        var bang1 = string.Join("|", lan1.TatCaSnapshot.Select(x => $"{x.MaChungTu},{x.CongNoSau},{x.SoDuTraTruocSau}"));
        var bang2 = string.Join("|", lan2.TatCaSnapshot.Select(x => $"{x.MaChungTu},{x.CongNoSau},{x.SoDuTraTruocSau}"));
        var tongHop = DebtSnapshotCalculator.TongHop(lan1.TatCaSnapshot);

        return KiemTra(bang1 == bang2
                       && lan3.TatCaSnapshot.Count == lan1.TatCaSnapshot.Count
                       && tongHop.TongTienDaMua == 3_300_000m
                       && tongHop.TongTienDaThanhToan == 3_500_000m
                       && tongHop.CongNoHienTai == 0m
                       && tongHop.SoDuTraTruoc == 200_000m,
            "Scenario 10: chạy lại nhiều lần không cộng trừ trùng, thống kê khớp snapshot.");
    }

    private static bool VerifyWindows()
    {
        try
        {
            Avalonia.AppBuilder.Configure<App>()
                .UseHeadless(new Avalonia.Headless.AvaloniaHeadlessPlatformOptions())
                .SetupWithoutStarting();

            var db = new ShopHoa.Services.DatabaseService();
            _ = new ShopHoa.Views.MainWindow();
            _ = new ShopHoa.Views.LichSuThanhToanKhachHangWindow(db, 0, "", "Kiểm thử");
            _ = new ShopHoa.Views.LichSuThanhToanNhaCungCapWindow(db, null, "", "Kiểm thử");
            Console.WriteLine("UI: hai cửa sổ lịch sử công nợ khách hàng/nhà cung cấp khởi tạo thành công.");
            return true;
        }
        catch (Exception ex)
        {
            return KiemTra(false, "UI: lỗi khởi tạo cửa sổ lịch sử công nợ - " + ex.Message);
        }
    }

    private static bool VerifyDatabaseIntegration()
    {
        try
        {
            var db = new ShopHoa.Services.DatabaseService();
            var khachHang = db.GetKhachHangAsync().GetAwaiter().GetResult().FirstOrDefault();
            var nhaCungCap = db.GetNhaCungCapAsync().GetAwaiter().GetResult().FirstOrDefault();

            if (khachHang is not null)
            {
                db.RecalculateDebtSnapshotsAsync(true, khachHang.Id).GetAwaiter().GetResult();
                var snapshots = db.GetDebtSnapshotsAsync(true, khachHang.Id, null, null, null, 1, 100)
                    .GetAwaiter().GetResult();
                var summary = db.GetDebtSnapshotSummaryAsync(true, khachHang.Id).GetAwaiter().GetResult();
                if (summary.TongSoGiaoDich != snapshots.Count)
                    return KiemTra(false, "DB: tổng snapshot khách hàng không khớp số dòng đọc được.");
            }

            if (nhaCungCap is not null)
            {
                db.RecalculateDebtSnapshotsAsync(false, nhaCungCap.Id).GetAwaiter().GetResult();
                var snapshots = db.GetDebtSnapshotsAsync(false, nhaCungCap.Id, null, null, null, 1, 100)
                    .GetAwaiter().GetResult();
                var summary = db.GetDebtSnapshotSummaryAsync(false, nhaCungCap.Id).GetAwaiter().GetResult();
                if (summary.TongSoGiaoDich != snapshots.Count)
                    return KiemTra(false, "DB: tổng snapshot nhà cung cấp không khớp số dòng đọc được.");
            }

            Console.WriteLine("DB: tạo schema snapshot, tính lại và đọc lại dữ liệu khách hàng/nhà cung cấp thành công.");
            return true;
        }
        catch (Exception ex)
        {
            return KiemTra(false, "DB: lỗi tích hợp snapshot công nợ - " + ex.Message);
        }
    }

    private static bool VerifyExplicitPrepaidTimeline()
    {
        var giaoDichs = new[]
        {
            new GiaoDichCongNo
            {
                MaChungTu = "PT_DU", Loai = LoaiGiaoDichCongNo.ThuNo, ThoiGian = Ngay1,
                SoTienThanhToan = 5_000_000m, SoDuTraTruocTaiThoiDiem = 5_000_000m
            },
            new GiaoDichCongNo
            {
                MaChungTu = "HD_2", Loai = LoaiGiaoDichCongNo.BanHang, ThoiGian = Ngay2,
                TongTienHoaDon = 2_000_000m, SoDuTraTruocTaiThoiDiem = 3_000_000m
            },
            new GiaoDichCongNo
            {
                MaChungTu = "HD_4", Loai = LoaiGiaoDichCongNo.BanHang, ThoiGian = Ngay3,
                TongTienHoaDon = 4_000_000m, SoDuTraTruocTaiThoiDiem = 0m
            }
        };

        var ketQua = DebtSnapshotCalculator.TinhLai(giaoDichs);
        var ptDu = ketQua.TatCaSnapshot.Single(x => x.MaChungTu == "PT_DU");
        var hd2 = ketQua.TatCaSnapshot.Single(x => x.MaChungTu == "HD_2");
        var hd4 = ketQua.TatCaSnapshot.Single(x => x.MaChungTu == "HD_4");
        var tongHop = DebtSnapshotCalculator.TongHop(ketQua.TatCaSnapshot);

        var ok = ptDu.CongNoSau == 0m && ptDu.SoDuTraTruocSau == 5_000_000m
            && hd2.CongNoSau == 0m && hd2.SoDuTraTruocSau == 3_000_000m
            && hd2.NguonTienThanhToan == "SO_DU_TRA_TRUOC"
            && hd4.CongNoSau == 1_000_000m && hd4.SoDuTraTruocSau == 0m
            && tongHop.CongNoHienTai == 1_000_000m && tongHop.SoDuTraTruoc == 0m;

        if (!ok)
            return KiemTra(false, "Snapshot trả trước thực tế: thanh toán dư 5.000.000 → HD 2.000.000 → HD 4.000.000 sai.");

        var lan2 = DebtSnapshotCalculator.TinhLai(giaoDichs);
        return KiemTra(
            lan2.TatCaSnapshot.Select(x => $"{x.MaChungTu}:{x.CongNoSau}:{x.SoDuTraTruocSau}")
                .SequenceEqual(ketQua.TatCaSnapshot.Select(x => $"{x.MaChungTu}:{x.CongNoSau}:{x.SoDuTraTruocSau}")),
            "Chạy lại với snapshot trả trước thực tế không được cộng trừ trùng.");
    }

    private static GiaoDichCongNo HD(string ma, DateTime thoiGian, decimal tongTien) => new()
    {
        MaChungTu = ma, Loai = LoaiGiaoDichCongNo.BanHang, ThoiGian = thoiGian,
        TongTienHoaDon = tongTien
    };

    private static GiaoDichCongNo PN(string ma, DateTime thoiGian, decimal tongTien) => new()
    {
        MaChungTu = ma, Loai = LoaiGiaoDichCongNo.NhapHang, ThoiGian = thoiGian,
        TongTienHoaDon = tongTien
    };

    private static GiaoDichCongNo TT(string ma, DateTime thoiGian, decimal soTien) => new()
    {
        MaChungTu = ma, Loai = LoaiGiaoDichCongNo.ThuNo, ThoiGian = thoiGian,
        SoTienThanhToan = soTien
    };

    private static GiaoDichCongNo TTNCC(string ma, DateTime thoiGian, decimal soTien) => new()
    {
        MaChungTu = ma, Loai = LoaiGiaoDichCongNo.ThanhToan, ThoiGian = thoiGian,
        SoTienThanhToan = soTien
    };

    private static bool KiemTra(bool dieuKien, string thongBao)
    {
        if (!dieuKien)
            Console.WriteLine(thongBao);
        return dieuKien;
    }
}
