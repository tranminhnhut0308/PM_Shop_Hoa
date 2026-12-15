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
            || !VerifySignedCustomerBalances()
            || !VerifyScenario5SecondInvoice()
            || !VerifyScenario6EditPayment()
            || !VerifyScenario7DeletePayment()
            || !VerifyScenario8SameTimestamp()
            || !VerifyScenario9Supplier()
             || !VerifyScenario10Idempotent()
             || !VerifyScenario12RefundAndAdjustment()
             || !VerifyCustomerTimelinePagination()
             || !ReceiptVerifier.Run())
        {
            return false;
        }

        Console.WriteLine("Logic snapshot công nợ khách hàng/nhà cung cấp: 14/14 tình huống nghiệp vụ đạt.");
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

    private static bool VerifyCustomerTimelinePagination()
    {
        var vm = new ShopHoa.ViewModels.KhachHangDetailViewModel();
        if (!KiemTra(vm.SnapshotPageSize == 20
                     && vm.SnapshotPageSizeOptions.SequenceEqual(new[] { 20, 50, 100 }),
                "Phân trang lịch sử công nợ khách hàng phải mặc định 20 dòng và hỗ trợ 20/50/100."))
            return false;

        IReadOnlyList<LichSuCongNoKhachHangRow> TaoDong(int soLuong) =>
            Enumerable.Range(1, soLuong)
                .Select(i => new LichSuCongNoKhachHangRow { Id = (ulong)i, MaGiaoDich = $"GD{i:D4}" })
                .ToList();

        vm.NapTimeline(TaoDong(20), 350, 1, 20, new TongHopSnapshotCongNo { TongSoGiaoDich = 350 });
        if (!KiemTra(vm.SnapshotRangeText == "Hiển thị 1–20 / 350 giao dịch" && vm.SnapshotTotalPages == 18,
                $"Trang 1/350 sai: {vm.SnapshotRangeText}"))
            return false;

        vm.NapTimeline(TaoDong(20), 350, 2, 20, new TongHopSnapshotCongNo { TongSoGiaoDich = 350 });
        if (!KiemTra(vm.SnapshotRangeText == "Hiển thị 21–40 / 350 giao dịch" && vm.TimelineRows[0].DisplayIndex == 21,
                $"Trang 2/350 sai: {vm.SnapshotRangeText}"))
            return false;

        vm.NapTimeline(TaoDong(10), 350, 18, 20, new TongHopSnapshotCongNo { TongSoGiaoDich = 350 });
        if (!KiemTra(vm.SnapshotRangeText == "Hiển thị 341–350 / 350 giao dịch" && vm.TimelineRows[^1].DisplayIndex == 350,
                $"Trang cuối/350 sai: {vm.SnapshotRangeText}"))
            return false;

        vm.NapTimeline(TaoDong(4), 4, 1, 20, new TongHopSnapshotCongNo { TongSoGiaoDich = 4 });
        if (!KiemTra(vm.SnapshotRangeText == "Hiển thị 1–4 / 4 giao dịch",
                $"Trang 1/4 sai: {vm.SnapshotRangeText}"))
            return false;

        return VerifyCustomerPeriodFilter();
    }

    internal static bool VerifyCustomerPeriodFilter()
    {
        var vm = new ShopHoa.ViewModels.KhachHangDetailViewModel();
        var today = VietnameseCalendar.Today().Date;

        vm.DatLocThoiGianSnapshot("THANG_NAY");
        var monthStart = new DateTime(today.Year, today.Month, 1);
        if (!KiemTra(vm.SnapshotTuNgay == monthStart
                     && vm.SnapshotDenNgay == monthStart.AddMonths(1)
                     && vm.TongTienDaMuaLabelText == "Tổng tiền đã mua (Tháng này)",
                "Bộ lọc công nợ khách hàng theo tháng phải tính đúng khoảng tháng hiện tại."))
            return false;

        vm.DatLocThoiGianSnapshot("QUY_NAY");
        var quarterMonth = ((today.Month - 1) / 3) * 3 + 1;
        var quarterStart = new DateTime(today.Year, quarterMonth, 1);
        if (!KiemTra(vm.SnapshotTuNgay == quarterStart
                     && vm.SnapshotDenNgay == quarterStart.AddMonths(3)
                     && vm.TongTienDaMuaLabelText == "Tổng tiền đã mua (Quý này)",
                "Bộ lọc công nợ khách hàng theo quý phải tính đúng khoảng quý hiện tại."))
            return false;

        vm.DatLocThoiGianSnapshot("NAM_NAY");
        var yearStart = new DateTime(today.Year, 1, 1);
        return KiemTra(vm.SnapshotTuNgay == yearStart
                       && vm.SnapshotDenNgay == yearStart.AddYears(1)
                       && vm.TongTienDaMuaLabelText == "Tổng tiền đã mua (Năm nay)",
            "Bộ lọc công nợ khách hàng theo năm phải tính đúng khoảng năm hiện tại.");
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

        return KiemTra(cuoi.CongNoSau == -500_000m && cuoi.SoDuTraTruocSau == 0m,
            "Scenario 3: thanh toán dư 500.000 → nợ 0, trả trước 500.000.");
    }

    public static bool VerifySignedCustomerBalances()
    {
        static decimal Calc(decimal opening, params GiaoDichCongNo[] events) =>
            DebtSnapshotCalculator.TinhLai(events,
                soDuNoDauKy: opening,
                loaiDoiTac: LoaiDoiTacCongNo.KhachHang).CongNoCuoi;

        // Cases 3 and 6 intentionally cover the same arithmetic via sale payment vs full order checkout.
        var test1 = Calc(1_500_000m, HD("T1", Ngay1, 300_000m));
        var test2 = Calc(1_500_000m, HD("T2", Ngay1, 300_000m), TT("T2-P", Ngay2, 1_000_000m));
        var test3 = Calc(1_500_000m, HD("T3", Ngay1, 300_000m), TT("T3-P", Ngay2, 2_000_000m));
        var test4 = Calc(-500_000m, HD("T4", Ngay1, 200_000m));
        var test5 = Calc(1_500_000m, HD("T5", Ngay1, 300_000m), TT("T5-P", Ngay2, 1_800_000m));
        var test6 = Calc(1_500_000m, HD("T6", Ngay1, 300_000m), TT("T6-P", Ngay2, 2_000_000m));
        var test7 = Calc(-500_000m, HD("T7-1", Ngay1, 200_000m), HD("T7-2", Ngay2, 150_000m));
        var test8 = Calc(1_000_000m, TT("T8-P", Ngay1, 400_000m));
        var test9 = Calc(500_000m, TT("T9-RETURN", Ngay1, 200_000m));
        var migratedOpening = Calc(1_000_000m);
        var legacyOpening = DebtSnapshotCalculator.TinhLai(Array.Empty<GiaoDichCongNo>(),
            soDuNoDauKy: 1_000_000m, soDuTraTruocDauKy: 300_000m,
            loaiDoiTac: LoaiDoiTacCongNo.KhachHang);

        var root = TimThuMucGocRepo();
        var snapshotSql = File.ReadAllText(Path.Combine(root, "Services", "DatabaseService.CongNoSnapshot.cs"));
        var unifiedReads = snapshotSql.Contains("(s.cong_no_sau - COALESCE(s.so_du_tra_truoc_sau, 0)) AS CongNoSau", StringComparison.Ordinal)
                           && snapshotSql.Contains("cong_no_sau - COALESCE(so_du_tra_truoc_sau, 0)", StringComparison.Ordinal);

        return KiemTra(test1 == 1_800_000m && test2 == 800_000m
                       && test3 == -200_000m && test4 == -300_000m
                       && test5 == 0m && test6 == -200_000m
                       && test7 == -150_000m && test8 == 600_000m
                       && test9 == 300_000m && migratedOpening == 1_000_000m
                       && legacyOpening.CongNoCuoi == 700_000m
                       && legacyOpening.SoDuTraTruocCuoi == 0m
                       && unifiedReads,
            $"Signed debt regression tests failed: T1={test1}, T2={test2}, T3={test3}, T4={test4}, T5={test5}, T6={test6}, T7={test7}, T8={test8}, T9={test9}, legacy={legacyOpening.CongNoCuoi}, readsUnified={unifiedReads}.");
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
                       && hoaDonCuoi.NguonTienThanhToan == string.Empty,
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
            _ = new ShopHoa.Views.LichSuHoaDonVaPhieuThuKhachHangWindow(
                db, 0, "", "Kiểm thử", _ => System.Threading.Tasks.Task.CompletedTask, _ => System.Threading.Tasks.Task.CompletedTask);
            Console.WriteLine("UI: các cửa sổ lịch sử công nợ khách hàng/nhà cung cấp khởi tạo thành công.");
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

    private static bool VerifyScenario11PrepaidEventTimeline()
    {
        var ngayThu1 = new DateTime(2026, 11, 27, 13, 34, 0);
        var ngayThu2 = new DateTime(2026, 11, 27, 17, 21, 0);
        var ngayHoaDon = new DateTime(2026, 11, 30, 17, 21, 6);

        // Lịch sử biến động được ghi theo thứ tự thao tác: hóa đơn cấn trừ (id 2)
        // được ghi trước phiếu thu thứ hai (id 3), nhưng ngày giờ của phiếu thu lại sớm hơn.
        var suKiens = new[]
        {
            new SuKienTraTruoc
            {
                Id = 1, MaChungTu = "PT0086", LoaiGiaoDich = "THANH_TOAN_DU",
                SoTien = 200_000m, SoDuTruoc = 0m, SoDuSau = 200_000m, ThoiGian = ngayThu1
            },
            new SuKienTraTruoc
            {
                Id = 2, MaChungTu = "HD261130-004", LoaiGiaoDich = "CAN_TRU_HOA_DON",
                SoTien = 50_000m, SoDuTruoc = 200_000m, SoDuSau = 150_000m, ThoiGian = ngayHoaDon
            },
            new SuKienTraTruoc
            {
                Id = 3, MaChungTu = "PT0092", LoaiGiaoDich = "THANH_TOAN_DU",
                SoTien = 100_000m, SoDuTruoc = 150_000m, SoDuSau = 250_000m, ThoiGian = ngayThu2
            }
        };

        var giaoDichs = new[]
        {
            TT("PT0092", ngayThu2, 100_000m),
            HD("HD261130-004", ngayHoaDon, 50_000m),
            TT("PT0086", ngayThu1, 200_000m)
        };

        var soDu = DebtSnapshotCalculator.TinhSoDuTraTruocTheoLichSu(suKiens, giaoDichs);
        foreach (var giaoDich in giaoDichs)
            giaoDich.SoDuTraTruocTaiThoiDiem = soDu[giaoDich.MaChungTu];

        var ketQua = DebtSnapshotCalculator.TinhLai(giaoDichs);
        var pt86 = ketQua.TatCaSnapshot.Single(x => x.MaChungTu == "PT0086");
        var pt92 = ketQua.TatCaSnapshot.Single(x => x.MaChungTu == "PT0092");
        var hd = ketQua.TatCaSnapshot.Single(x => x.MaChungTu == "HD261130-004");

        var lanDaoNguoc = DebtSnapshotCalculator.TinhSoDuTraTruocTheoLichSu(
            suKiens.Reverse(), giaoDichs.Reverse());
        var onDinh = pt86.SoDuTraTruocSau == lanDaoNguoc["PT0086"]
                     && pt92.SoDuTraTruocSau == lanDaoNguoc["PT0092"]
                     && hd.SoDuTraTruocSau == lanDaoNguoc["HD261130-004"];

        var tongHop = DebtSnapshotCalculator.TongHop(ketQua.TatCaSnapshot);
        return KiemTra(pt86.SoDuTraTruocSau == 200_000m
                       && pt92.SoDuTraTruocSau == 300_000m
                       && hd.SoDuTraTruocSau == 250_000m
                       && hd.NguonTienThanhToan == "SO_DU_TRA_TRUOC"
                       && tongHop.SoDuTraTruoc == 250_000m
                       && onDinh,
            "Scenario 11: PT0086=200.000, PT0092=300.000, HD=250.000 theo thời gian thực tế (không lấy số dư hiện tại áp ngược).");
    }

    private static bool VerifyScenario12RefundAndAdjustment()
    {
        var t1 = new DateTime(2026, 11, 20, 8, 0, 0);
        var t2 = new DateTime(2026, 11, 21, 8, 0, 0);
        var t3 = new DateTime(2026, 11, 22, 8, 0, 0);
        var t4 = new DateTime(2026, 11, 23, 8, 0, 0);

        var suKiens = new[]
        {
            new SuKienTraTruoc { Id = 1, MaChungTu = "PT_DU", LoaiGiaoDich = "THANH_TOAN_DU", SoTien = 500_000m, SoDuTruoc = 0m, SoDuSau = 500_000m, ThoiGian = t1 },
            new SuKienTraTruoc { Id = 2, MaChungTu = "HD_1", LoaiGiaoDich = "CAN_TRU_HOA_DON", SoTien = 200_000m, SoDuTruoc = 500_000m, SoDuSau = 300_000m, ThoiGian = t2 },
            new SuKienTraTruoc { Id = 3, MaChungTu = "PT_HUY", LoaiGiaoDich = "HOAN_TRA", LoaiChungTu = "PHIEU_THU", SoTien = 100_000m, SoDuTruoc = 300_000m, SoDuSau = 200_000m, ThoiGian = t3 },
            new SuKienTraTruoc { Id = 4, MaChungTu = "HD_HUY", LoaiGiaoDich = "HOAN_TRA", LoaiChungTu = "HOA_DON", SoTien = 150_000m, SoDuTruoc = 200_000m, SoDuSau = 350_000m, ThoiGian = t4 }
        };

        var giaoDichs = new[]
        {
            TT("PT_HUY", t3, 0m),
            TT("PT_DU", t1, 500_000m),
            HD("HD_HUY", t4, 0m),
            HD("HD_1", t2, 200_000m)
        };

        var soDu = DebtSnapshotCalculator.TinhSoDuTraTruocTheoLichSu(suKiens, giaoDichs);
        foreach (var giaoDich in giaoDichs)
            giaoDich.SoDuTraTruocTaiThoiDiem = soDu[giaoDich.MaChungTu];

        var snapshots = DebtSnapshotCalculator.TinhLai(giaoDichs).TatCaSnapshot;
        var lay = (string ma) => snapshots.Single(x => x.MaChungTu == ma).SoDuTraTruocSau;

        return KiemTra(lay("PT_DU") == 500_000m
                       && lay("HD_1") == 300_000m
                       && lay("PT_HUY") == 200_000m
                       && lay("HD_HUY") == 350_000m
                       && giaoDichs.All(x => x.SoDuTraTruocTaiThoiDiem.HasValue),
            "Scenario 12: hoàn tiền phiếu thu (trừ) và hoàn tiền hóa đơn hủy (cộng) theo chiều phát sinh thực tế.");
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
