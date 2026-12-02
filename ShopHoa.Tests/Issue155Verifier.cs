using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ClosedXML.Excel;
using Dapper;
using MySqlConnector;
using ShopHoa.Helpers;
using ShopHoa.Models;
using ShopHoa.Services;

namespace ShopHoa.Tests;

/// <summary>
/// Kiểm thử hồi quy đầy đủ cho Issue #155:
/// Đồng bộ phiếu thu từ Sổ quỹ và file Import vào lịch sử công nợ khách hàng,
/// chống tính trùng giữa hóa đơn / thanh_toan / lich_su_thanh_toan / phieu_chi,
/// và đối chiếu công nợ thực tế trên database.
/// </summary>
internal static class Issue155Verifier
{
    public static int Run(bool includeDatabase = true)
    {
        Console.WriteLine("==========================================================================================");
        Console.WriteLine("  KIỂM THỬ ISSUE #155: ĐỒNG BỘ PHIẾU THU SỔ QUỸ VÀO LỊCH SỬ CÔNG NỢ KHÁCH HÀNG");
        Console.WriteLine("==========================================================================================");

        try
        {
            VerifyUiColumnsAndBindings();
            VerifyScenario1_InvoiceOnly();
            VerifyScenario2_ABinh_73MMinus50M();
            VerifyScenario3_ImportedReceiptFromCashbook();
            VerifyScenario4_DirectLinkedInvoiceReceiptNoDoubleCount();
            VerifyScenario5_MultipleReceiptsDifferentDays();
            VerifyScenario6_PrepaidOverpaymentAndCarryForward();
            VerifyScenario7_MultipleInvoicesPartialPayments();
            VerifyScenario8_SameDayOrderingStable();
            VerifyScenario9_ReimportNoDuplicatesAndKiotVietAntiDoubleCount();
            VerifyScenario10_OpeningChangesClosingReconciliation();
            VerifyScenario11_RefundReturnAndAdjustment();

            if (includeDatabase)
            {
                VerifyDatabaseIntegrationAsync().GetAwaiter().GetResult();
            }

            Console.WriteLine("\n>>> ISSUE #155: TẤT CẢ 11 KỊCH BẢN NGHIỆP VỤ + ĐỐI CHIẾU DATABASE ĐÃ ĐẠT 100%! <<<");
            return 0;
        }
        catch (Exception ex)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"\n[THẤT BẠI] Issue #155: {ex.Message}");
            Console.WriteLine(ex.StackTrace);
            Console.ResetColor();
            return 1;
        }
    }

    private static void VerifyUiColumnsAndBindings()
    {
        var root = TimThuMucGocRepo();
        var mainXaml = File.ReadAllText(Path.Combine(root, "Views", "MainWindow.axaml"));

        var requiredHeaders = new[]
        {
            "Header=\"Mã phiếu\"",
            "Header=\"Thời gian\"",
            "Header=\"Loại giao dịch\"",
            "Header=\"Tổng tiền hóa đơn\"",
            "Header=\"Số tiền thanh toán\"",
            "Header=\"Nguồn giao dịch\"",
            "Header=\"Phát sinh công nợ\"",
            "Header=\"Công nợ sau giao dịch\"",
            "Header=\"Thao tác\""
        };

        foreach (var header in requiredHeaders)
            KiemTra(mainXaml.Contains(header, StringComparison.Ordinal), $"Thiếu cột bắt buộc trên tab Công nợ: {header}");

        KiemTra(mainXaml.Contains("Binding=\"{Binding NguonGiaoDichHienThi}\"", StringComparison.Ordinal),
            "Cột Nguồn giao dịch phải bind NguonGiaoDichHienThi.");
        KiemTra(mainXaml.Contains("Binding=\"{Binding PhatSinhCongNoText}\"", StringComparison.Ordinal),
            "Cột Phát sinh công nợ phải bind PhatSinhCongNoText.");

        Console.WriteLine("  [OK] UI Tab Công nợ: đủ toàn bộ cột bắt buộc (Mã phiếu, Thời gian, Loại, Tổng tiền HĐ, Thanh toán, Nguồn, Phát sinh, Công nợ sau, Thao tác).");
    }

    private static void VerifyScenario1_InvoiceOnly()
    {
        var giaoDichs = CustomerDebtTransactionMerger.HopNhat(
            hoaDons: [new HoaDonCongNoNguon { Id = 1, MaHoaDon = "HD001", ThoiGian = new DateTime(2026, 11, 20, 9, 0, 0), KhachCanTra = 12_000_000m, KhachDaThanhToan = 0m }],
            thanhToanPhanBos: [],
            lichSuThanhToanCongNos: [],
            phieuQuys: []);

        var kq = DebtSnapshotCalculator.TinhLai(giaoDichs);
        var th = DebtSnapshotCalculator.TongHop(kq.TatCaSnapshot);
        KiemTra(kq.TatCaSnapshot.Count == 1
                && kq.CongNoCuoi == 12_000_000m
                && kq.TatCaSnapshot[0].PhatSinhCongNo == 12_000_000m
                && th.TongTienDaMua == 12_000_000m
                && th.TongTienDaThanhToan == 0m
                && th.CongNoHienTai == 12_000_000m,
            "Kịch bản 1 (chỉ có hóa đơn, chưa có phiếu thu) tính sai.");
        Console.WriteLine("  [OK] Kịch bản 1: Khách hàng có hóa đơn nhưng không có phiếu thu.");
    }

    private static void VerifyScenario2_ABinh_73MMinus50M()
    {
        // Ví dụ bắt buộc kiểm thử: Khách hàng A Bình
        // 20/11 HD001 Bán hàng +73.000.000 -> 73.000.000
        // 22/11 PT001 Phiếu thu (Sổ quỹ độc lập) -50.000.000 -> 23.000.000
        var giaoDichs = CustomerDebtTransactionMerger.HopNhat(
            hoaDons:
            [
                new HoaDonCongNoNguon
                {
                    Id = 1,
                    MaHoaDon = "HD001",
                    ThoiGian = new DateTime(2026, 11, 20, 10, 0, 0),
                    KhachCanTra = 73_000_000m,
                    KhachDaThanhToan = 0m
                }
            ],
            thanhToanPhanBos: [],
            lichSuThanhToanCongNos: [],
            phieuQuys:
            [
                new PhieuQuyKhachHangNguon
                {
                    Id = 10,
                    MaPhieu = "PT001",
                    LoaiPhieu = "THU",
                    MaNhomChiPhi = "THU_KHACH_HANG",
                    ThoiGian = new DateTime(2026, 11, 22, 10, 2, 0),
                    SoTien = 50_000_000m,
                    KhachHangId = 903,
                    MaKhachHang = "KH000134",
                    NguoiNopNhan = "A Bình"
                }
            ]);

        var kq = DebtSnapshotCalculator.TinhLai(giaoDichs);
        var th = DebtSnapshotCalculator.TongHop(kq.TatCaSnapshot);

        KiemTra(kq.TatCaSnapshot.Count == 2, "A Bình phải có đúng 2 dòng giao dịch (HD001 và PT001).");
        var hd = kq.TatCaSnapshot[0];
        var pt = kq.TatCaSnapshot[1];

        KiemTra(hd.MaChungTu == "HD001"
                && hd.CongNoTruoc == 0m
                && hd.PhatSinhCongNo == 73_000_000m
                && hd.CongNoSau == 73_000_000m,
            "A Bình: dòng HD001 phải phát sinh +73.000.000 và dư nợ 73.000.000.");

        KiemTra(pt.MaChungTu == "PT001"
                && pt.Loai == LoaiGiaoDichCongNo.ThuNo
                && pt.NguonGiaoDich == "SO_QUY"
                && pt.CongNoTruoc == 73_000_000m
                && pt.PhatSinhCongNo == -50_000_000m
                && pt.CongNoSau == 23_000_000m,
            $"A Bình: dòng PT001 ngày 22/11 phải xuất hiện với phát sinh -50.000.000 và dư nợ 23.000.000 (thực tế: {pt.CongNoSau:N0}).");

        KiemTra(kq.CongNoCuoi == 23_000_000m
                && th.TongTienDaMua == 73_000_000m
                && th.TongTienDaThanhToan == 50_000_000m
                && th.CongNoHienTai == 23_000_000m
                && th.SoDuTraTruoc == 0m,
            "A Bình: tổng hợp công nợ hiện tại phải khớp chính xác 23.000.000 đ.");

        Console.WriteLine("  [OK] Kịch bản 2 (A Bình bắt buộc): HD001 +73.000.000 -> PT001 (22/11) -50.000.000 -> dư nợ 23.000.000 đ.");
    }

    private static void VerifyScenario3_ImportedReceiptFromCashbook()
    {
        var giaoDichs = CustomerDebtTransactionMerger.HopNhat(
            hoaDons:
            [
                new HoaDonCongNoNguon
                {
                    Id = 1, MaHoaDon = "HD084703", ThoiGian = new DateTime(2026, 11, 21, 13, 49, 0),
                    KhachCanTra = 10_000_000m, KhachDaThanhToan = 0m, DoanhSoDaGhiNhan = false
                }
            ],
            thanhToanPhanBos: [],
            lichSuThanhToanCongNos: [],
            phieuQuys:
            [
                new PhieuQuyKhachHangNguon
                {
                    Id = 20, MaPhieu = "TT020983", LoaiPhieu = "THU", MaNhomChiPhi = "THU_KHACH_HANG",
                    ThoiGian = new DateTime(2026, 11, 22, 10, 2, 0), SoTien = 5_033_700m,
                    KhachHangId = 903, NguoiNopNhan = "A Bình Vị Thanh"
                }
            ]);

        var kq = DebtSnapshotCalculator.TinhLai(giaoDichs);
        var pt = kq.TatCaSnapshot.Single(x => x.MaChungTu == "TT020983");
        KiemTra(pt.NguonGiaoDich == "IMPORT"
                && pt.NguonGiaoDichHienThi == "Import"
                && pt.ThoiGian == new DateTime(2026, 11, 22, 10, 2, 0)
                && pt.CongNoSau == 4_966_300m,
            "Kịch bản 3: phiếu thu import TT020983 phải giữ nguyên ngày giờ, nguồn Import và trừ đúng công nợ.");
        Console.WriteLine("  [OK] Kịch bản 3: Phiếu thu import từ file (TT020983) hiển thị đúng nguồn Import và ngày giờ gốc.");
    }

    private static void VerifyScenario4_DirectLinkedInvoiceReceiptNoDoubleCount()
    {
        // 1) Thanh toán tại quầy (hoa_don_ban_hang_id = 1) -> không trừ lần 2.
        // 2) Thu nợ hóa đơn sau khi bán (ThuNoHoaDonAsync: ma_hoa_don = HD002, có thanh_toan) -> xuất hiện 1 lần, không trừ lần 2.
        // 3) Thu nợ khách hàng (ThuNoKhachHangAsync: có ở cả lich_su_thanh_toan + phieu_chi + thanh_toan) -> xuất hiện 1 lần, không trừ lần 2.
        var giaoDichs = CustomerDebtTransactionMerger.HopNhat(
            hoaDons:
            [
                new HoaDonCongNoNguon { Id = 1, MaHoaDon = "HD001", ThoiGian = new DateTime(2026, 11, 1, 9, 0, 0), KhachCanTra = 5_000_000m, KhachDaThanhToan = 2_000_000m },
                new HoaDonCongNoNguon { Id = 2, MaHoaDon = "HD002", ThoiGian = new DateTime(2026, 11, 2, 9, 0, 0), KhachCanTra = 4_000_000m, KhachDaThanhToan = 3_500_000m }
            ],
            thanhToanPhanBos:
            [
                // HD002 trả 1.000.000 qua ThuNoHoaDon (PT_HD2) và 2.500.000 qua ThuNoKhachHang (PT_KH)
                new ThanhToanPhanBoNguon { Id = 100, HoaDonId = 2, SoTien = 1_000_000m, MaGiaoDich = "PT_HD2", ThoiGian = new DateTime(2026, 11, 5, 10, 0, 0) },
                new ThanhToanPhanBoNguon { Id = 101, HoaDonId = 2, SoTien = 2_500_000m, MaGiaoDich = "PT_KH", ThoiGian = new DateTime(2026, 11, 8, 10, 0, 0) }
            ],
            lichSuThanhToanCongNos:
            [
                new PhieuThuCongNoNguon { Id = 200, MaGiaoDich = "PT_KH", ThoiGian = new DateTime(2026, 11, 8, 10, 0, 0), SoTien = 2_500_000m }
            ],
            phieuQuys:
            [
                // Phiếu thu tại quầy của HD001 (phải bị loại khỏi danh sách phiếu thu độc lập)
                new PhieuQuyKhachHangNguon { Id = 300, MaPhieu = "PT_QUAY_1", LoaiPhieu = "THU", ThoiGian = new DateTime(2026, 11, 1, 9, 0, 0), SoTien = 2_000_000m, HoaDonBanHangId = 1, MaHoaDon = "HD001" },
                // Phiếu thu nợ 1 hóa đơn HD002
                new PhieuQuyKhachHangNguon { Id = 301, MaPhieu = "PT_HD2", LoaiPhieu = "THU", ThoiGian = new DateTime(2026, 11, 5, 10, 0, 0), SoTien = 1_000_000m, HoaDonBanHangId = null, MaHoaDon = "HD002" },
                // Bản ghi sổ quỹ tương ứng với PT_KH (đã có trong lich_su_thanh_toan_cong_no_khach_hang -> không nhân đôi)
                new PhieuQuyKhachHangNguon { Id = 302, MaPhieu = "PT_KH", LoaiPhieu = "THU", ThoiGian = new DateTime(2026, 11, 8, 10, 0, 0), SoTien = 2_500_000m }
            ]);

        var kq = DebtSnapshotCalculator.TinhLai(giaoDichs);
        var th = DebtSnapshotCalculator.TongHop(kq.TatCaSnapshot);

        // Tổng mua = 9.000.000; tổng trả = 2.000.000 (quầy HD001) + 1.000.000 (PT_HD2) + 2.500.000 (PT_KH) = 5.500.000 -> còn nợ 3.500.000!
        KiemTra(kq.TatCaSnapshot.Count == 4, $"Phải có đúng 4 dòng (HD001, HD002, PT_HD2, PT_KH), thực tế {kq.TatCaSnapshot.Count}.");
        KiemTra(kq.TatCaSnapshot.All(x => x.MaChungTu != "PT_QUAY_1"), "PT_QUAY_1 gắn hóa đơn lúc bán không được tách thành dòng trùng.");
        KiemTra(kq.TatCaSnapshot.Count(x => x.MaChungTu == "PT_KH") == 1, "PT_KH không được tính trùng giữa sổ quỹ và lịch sử thanh toán.");
        KiemTra(kq.CongNoCuoi == 3_500_000m
                && th.TongTienDaMua == 9_000_000m
                && th.TongTienDaThanhToan == 5_500_000m
                && th.CongNoHienTai == 3_500_000m,
            $"Kịch bản 4 chống tính trùng sai: dư nợ={kq.CongNoCuoi:N0}, đã trả={th.TongTienDaThanhToan:N0}.");

        Console.WriteLine("  [OK] Kịch bản 4: Chống tính trùng tuyệt đối giữa hóa đơn, thanh_toan, lịch sử công nợ và Sổ quỹ.");
    }

    private static void VerifyScenario5_MultipleReceiptsDifferentDays()
    {
        var giaoDichs = CustomerDebtTransactionMerger.HopNhat(
            hoaDons: [new HoaDonCongNoNguon { Id = 1, MaHoaDon = "HD001", ThoiGian = new DateTime(2026, 11, 1, 9, 0, 0), KhachCanTra = 30_000_000m }],
            thanhToanPhanBos: [],
            lichSuThanhToanCongNos: [],
            phieuQuys:
            [
                new PhieuQuyKhachHangNguon { Id = 1, MaPhieu = "PT001", LoaiPhieu = "THU", ThoiGian = new DateTime(2026, 11, 5, 10, 0, 0), SoTien = 10_000_000m },
                new PhieuQuyKhachHangNguon { Id = 2, MaPhieu = "PT002", LoaiPhieu = "THU", ThoiGian = new DateTime(2026, 11, 12, 11, 0, 0), SoTien = 8_000_000m },
                new PhieuQuyKhachHangNguon { Id = 3, MaPhieu = "PT003", LoaiPhieu = "THU", ThoiGian = new DateTime(2026, 11, 22, 15, 0, 0), SoTien = 7_000_000m }
            ]);

        var kq = DebtSnapshotCalculator.TinhLai(giaoDichs);
        var duNo = kq.TatCaSnapshot.Select(x => x.CongNoSau).ToArray();
        KiemTra(duNo.SequenceEqual(new[] { 30_000_000m, 20_000_000m, 12_000_000m, 5_000_000m }),
            "Kịch bản 5: chuỗi dư nợ nhiều phiếu thu khác ngày phải là 30M -> 20M -> 12M -> 5M.");
        Console.WriteLine("  [OK] Kịch bản 5: Nhiều phiếu thu ở các ngày khác nhau (30M -> 20M -> 12M -> 5M).");
    }

    private static void VerifyScenario6_PrepaidOverpaymentAndCarryForward()
    {
        var giaoDichs = CustomerDebtTransactionMerger.HopNhat(
            hoaDons:
            [
                new HoaDonCongNoNguon { Id = 1, MaHoaDon = "HD001", ThoiGian = new DateTime(2026, 11, 1, 9, 0, 0), KhachCanTra = 10_000_000m },
                new HoaDonCongNoNguon { Id = 2, MaHoaDon = "HD002", ThoiGian = new DateTime(2026, 11, 10, 9, 0, 0), KhachCanTra = 3_000_000m }
            ],
            thanhToanPhanBos: [],
            lichSuThanhToanCongNos: [],
            phieuQuys:
            [
                new PhieuQuyKhachHangNguon { Id = 1, MaPhieu = "PT_DU", LoaiPhieu = "THU", ThoiGian = new DateTime(2026, 11, 5, 9, 0, 0), SoTien = 15_000_000m }
            ]);

        var kq = DebtSnapshotCalculator.TinhLai(giaoDichs);
        var pt = kq.TatCaSnapshot.Single(x => x.MaChungTu == "PT_DU");
        var hd2 = kq.TatCaSnapshot.Single(x => x.MaChungTu == "HD002");

        KiemTra(pt.CongNoSau == 0m && pt.SoDuTraTruocSau == 5_000_000m
                && hd2.CongNoSau == 0m && hd2.SoDuTraTruocSau == 2_000_000m
                && kq.CongNoCuoi == 0m && kq.SoDuTraTruocCuoi == 2_000_000m,
            "Kịch bản 6: thanh toán dư tạo số dư trả trước 5M, hóa đơn 3M tự cấn trừ còn trả trước 2M.");
        Console.WriteLine("  [OK] Kịch bản 6: Công nợ trả trước (thu dư 15M cho HD 10M -> trả trước 5M -> cấn trừ HD 3M -> còn 2M).");
    }

    private static void VerifyScenario7_MultipleInvoicesPartialPayments()
    {
        var giaoDichs = CustomerDebtTransactionMerger.HopNhat(
            hoaDons:
            [
                new HoaDonCongNoNguon { Id = 1, MaHoaDon = "HD001", ThoiGian = new DateTime(2026, 11, 1, 9, 0, 0), KhachCanTra = 10_000_000m, KhachDaThanhToan = 2_000_000m },
                new HoaDonCongNoNguon { Id = 2, MaHoaDon = "HD002", ThoiGian = new DateTime(2026, 11, 3, 9, 0, 0), KhachCanTra = 15_000_000m, KhachDaThanhToan = 3_000_000m },
                new HoaDonCongNoNguon { Id = 3, MaHoaDon = "HD003", ThoiGian = new DateTime(2026, 11, 10, 9, 0, 0), KhachCanTra = 8_000_000m, KhachDaThanhToan = 0m }
            ],
            thanhToanPhanBos: [],
            lichSuThanhToanCongNos: [],
            phieuQuys:
            [
                new PhieuQuyKhachHangNguon { Id = 1, MaPhieu = "PT001", LoaiPhieu = "THU", ThoiGian = new DateTime(2026, 11, 6, 14, 0, 0), SoTien = 10_000_000m }
            ]);

        var kq = DebtSnapshotCalculator.TinhLai(giaoDichs);
        var th = DebtSnapshotCalculator.TongHop(kq.TatCaSnapshot);
        // HD001: +8M (8M); HD002: +12M (20M); PT001: -10M (10M); HD003: +8M (18M)
        KiemTra(kq.CongNoCuoi == 18_000_000m
                && th.TongTienDaMua == 33_000_000m
                && th.TongTienDaThanhToan == 15_000_000m,
            "Kịch bản 7: nhiều hóa đơn thanh toán một phần + phiếu thu độc lập sai.");
        Console.WriteLine("  [OK] Kịch bản 7: Nhiều hóa đơn và thanh toán một phần (mua 33M, trả 15M, còn nợ 18M).");
    }

    private static void VerifyScenario8_SameDayOrderingStable()
    {
        var t = new DateTime(2026, 11, 22, 10, 0, 0);
        var hd = new HoaDonCongNoNguon { Id = 1, MaHoaDon = "HD001", ThoiGian = t, KhachCanTra = 20_000_000m };
        var pt = new PhieuQuyKhachHangNguon { Id = 2, MaPhieu = "PT001", LoaiPhieu = "THU", ThoiGian = t, SoTien = 12_000_000m };

        var gd = CustomerDebtTransactionMerger.HopNhat([hd], [], [], [pt]);
        var kq1 = DebtSnapshotCalculator.TinhLai(gd);
        var kq2 = DebtSnapshotCalculator.TinhLai(gd.Reverse());

        KiemTra(kq1.TatCaSnapshot[0].MaChungTu == "HD001"
                && kq1.TatCaSnapshot[1].MaChungTu == "PT001"
                && kq1.CongNoCuoi == 8_000_000m
                && kq2.CongNoCuoi == 8_000_000m
                && DebtSnapshotCalculator.TongHop(kq1.TatCaSnapshot).CongNoHienTai == 8_000_000m,
            "Kịch bản 8: giao dịch cùng thời điểm phải xếp hóa đơn trước phiếu thu, ổn định mọi thứ tự đầu vào.");
        Console.WriteLine("  [OK] Kịch bản 8: Giao dịch cùng ngày/cùng thời điểm ổn định và nhất quán.");
    }

    private static void VerifyScenario9_ReimportNoDuplicatesAndKiotVietAntiDoubleCount()
    {
        // Giả lập khách KiotViet (KH001021 - Thanh Hương VT):
        // HD077950.01.01 (1.010.000, datra=1.010.000 do KiotViet phân bổ ngược từ TT020194)
        // HD079566 (637.000, datra=0), HD080628 (470.000, datra=0), HD083968 (1.135.000, datra=0)
        // Phiếu thu import: TT020194 (1.010.000), TT020855 (637.000) + giả lập dòng trùng mã TT020855!
        var giaoDichs = CustomerDebtTransactionMerger.HopNhat(
            hoaDons:
            [
                new HoaDonCongNoNguon { Id = 1, MaHoaDon = "HD077950.01.01", ThoiGian = new DateTime(2026, 10, 16, 12, 14, 0), KhachCanTra = 1_010_000m, KhachDaThanhToan = 1_010_000m, DoanhSoDaGhiNhan = false },
                new HoaDonCongNoNguon { Id = 2, MaHoaDon = "HD079566", ThoiGian = new DateTime(2026, 10, 23, 17, 14, 0), KhachCanTra = 637_000m, KhachDaThanhToan = 0m, DoanhSoDaGhiNhan = false },
                new HoaDonCongNoNguon { Id = 3, MaHoaDon = "HD080628", ThoiGian = new DateTime(2026, 10, 29, 16, 19, 0), KhachCanTra = 470_000m, KhachDaThanhToan = 0m, DoanhSoDaGhiNhan = false },
                new HoaDonCongNoNguon { Id = 4, MaHoaDon = "HD083968", ThoiGian = new DateTime(2026, 11, 18, 15, 56, 0), KhachCanTra = 1_135_000m, KhachDaThanhToan = 0m, DoanhSoDaGhiNhan = false }
            ],
            thanhToanPhanBos: [],
            lichSuThanhToanCongNos: [],
            phieuQuys:
            [
                new PhieuQuyKhachHangNguon { Id = 10, MaPhieu = "TT020194", LoaiPhieu = "THU", ThoiGian = new DateTime(2026, 10, 23, 17, 14, 0), SoTien = 1_010_000m },
                new PhieuQuyKhachHangNguon { Id = 11, MaPhieu = "TT020855", LoaiPhieu = "THU", ThoiGian = new DateTime(2026, 11, 17, 7, 7, 0), SoTien = 637_000m },
                // Trùng mã TT020855 (khi import lại)
                new PhieuQuyKhachHangNguon { Id = 12, MaPhieu = "TT020855", LoaiPhieu = "THU", ThoiGian = new DateTime(2026, 11, 17, 7, 7, 0), SoTien = 637_000m }
            ]);

        var kq = DebtSnapshotCalculator.TinhLai(giaoDichs);
        KiemTra(kq.TatCaSnapshot.Count == 6
                && kq.TatCaSnapshot.Count(x => x.MaChungTu == "TT020855") == 1
                && kq.CongNoCuoi == 1_605_000m
                && kq.SoDuTraTruocCuoi == 0m,
            $"Kịch bản 9 sai: dư nợ={kq.CongNoCuoi:N0} (kỳ vọng 1.605.000), trả trước={kq.SoDuTraTruocCuoi:N0}.");

        // Kiểm tra TTHD kèm hóa đơn import không bị trừ 2 lần
        var gdTthd = CustomerDebtTransactionMerger.HopNhat(
            hoaDons: [new HoaDonCongNoNguon { Id = 1, MaHoaDon = "HD079323", ThoiGian = new DateTime(2026, 10, 22, 10, 56, 0), KhachCanTra = 647_000m, KhachDaThanhToan = 647_000m, DoanhSoDaGhiNhan = false }],
            thanhToanPhanBos: [],
            lichSuThanhToanCongNos: [],
            phieuQuys: [new PhieuQuyKhachHangNguon { Id = 20, MaPhieu = "TTHD079323", LoaiPhieu = "THU", ThoiGian = new DateTime(2026, 10, 22, 10, 56, 0), SoTien = 647_000m }]);
        var kqTthd = DebtSnapshotCalculator.TinhLai(gdTthd);
        KiemTra(kqTthd.TatCaSnapshot.Count == 1 && kqTthd.CongNoCuoi == 0m && kqTthd.SoDuTraTruocCuoi == 0m,
            "TTHD079323 đã ghi nhận trên HD079323 không được trừ công nợ lần thứ hai.");

        Console.WriteLine("  [OK] Kịch bản 9: Chống trùng khi import lại và chống trừ kép KiotViet (TT / TTHD).");
    }

    private static void VerifyScenario10_OpeningChangesClosingReconciliation()
    {
        var giaoDichs = CustomerDebtTransactionMerger.HopNhat(
            hoaDons:
            [
                new HoaDonCongNoNguon { Id = 1, MaHoaDon = "HD001", ThoiGian = new DateTime(2026, 10, 15, 9, 0, 0), KhachCanTra = 40_000_000m },
                new HoaDonCongNoNguon { Id = 2, MaHoaDon = "HD002", ThoiGian = new DateTime(2026, 11, 10, 9, 0, 0), KhachCanTra = 33_000_000m }
            ],
            thanhToanPhanBos: [],
            lichSuThanhToanCongNos: [],
            phieuQuys:
            [
                new PhieuQuyKhachHangNguon { Id = 1, MaPhieu = "PT001", LoaiPhieu = "THU", ThoiGian = new DateTime(2026, 11, 22, 10, 0, 0), SoTien = 50_000_000m }
            ]);

        var tatCa = DebtSnapshotCalculator.TinhLai(giaoDichs).TatCaSnapshot;
        var trongThang11 = tatCa.Where(x => x.ThoiGian >= new DateTime(2026, 11, 1)).ToList();
        var ky = TongHopCongNoKy.TuSnapshot(trongThang11);

        KiemTra(ky.NoDauKy == 40_000_000m
                && ky.PhatSinhTang == 33_000_000m
                && ky.PhatSinhGiam == 50_000_000m
                && ky.NoCuoiKy == 23_000_000m
                && ky.NoDauKy + ky.PhatSinhTang - ky.PhatSinhGiam == ky.NoCuoiKy,
            "Kịch bản 10: Công nợ đầu kỳ (40M) + phát sinh tăng (33M) - phát sinh giảm (50M) phải = cuối kỳ (23M).");
        Console.WriteLine("  [OK] Kịch bản 10: Đối chiếu đầu kỳ (40M) + tăng (33M) - giảm (50M) = cuối kỳ (23M).");
    }

    private static void VerifyScenario11_RefundReturnAndAdjustment()
    {
        var giaoDichs = CustomerDebtTransactionMerger.HopNhat(
            hoaDons: [new HoaDonCongNoNguon { Id = 1, MaHoaDon = "HD001", ThoiGian = new DateTime(2026, 11, 1, 9, 0, 0), KhachCanTra = 20_000_000m }],
            thanhToanPhanBos: [],
            lichSuThanhToanCongNos: [],
            phieuQuys:
            [
                new PhieuQuyKhachHangNguon { Id = 1, MaPhieu = "PT001", LoaiPhieu = "THU", ThoiGian = new DateTime(2026, 11, 2, 9, 0, 0), SoTien = 10_000_000m },
                new PhieuQuyKhachHangNguon { Id = 2, MaPhieu = "PC_HOAN", LoaiPhieu = "CHI", MaNhomChiPhi = "HOAN_TIEN_KHACH", ThoiGian = new DateTime(2026, 11, 4, 9, 0, 0), SoTien = 2_000_000m }
            ],
            dieuChinhs: [new DieuChinhCongNoNguon { Id = 1, MaChungTu = "DC001", ThoiGian = new DateTime(2026, 11, 5, 9, 0, 0), SoTienDieuChinh = -1_500_000m }],
            phieuTraHangs: [new PhieuTraHangNguon { Id = 1, MaPhieuTra = "TH001", ThoiGian = new DateTime(2026, 11, 3, 9, 0, 0), TongTienTra = 3_000_000m }]);

        var kq = DebtSnapshotCalculator.TinhLai(giaoDichs);
        // 20M - 10M (PT001) - 3M (TH001) + 2M (PC_HOAN) - 1.5M (DC001) = 7.5M
        KiemTra(kq.TatCaSnapshot.Count == 5 && kq.CongNoCuoi == 7_500_000m,
            $"Kịch bản 11 (trả hàng + hoàn tiền + điều chỉnh) sai: dư nợ={kq.CongNoCuoi:N0}, kỳ vọng 7.500.000.");
        Console.WriteLine("  [OK] Kịch bản 11: Trả hàng, hoàn tiền và điều chỉnh công nợ tính đúng trình tự thời gian.");
    }

    private static async Task VerifyDatabaseIntegrationAsync()
    {
        Console.WriteLine("\n--- Kiểm thử tích hợp với Database thực tế ---");
        var db = new DatabaseService();
        var cfg = new DatabaseConfigService().Load();
        var csb = new MySqlConnectionStringBuilder
        {
            Server = cfg.Server,
            Port = (uint)cfg.Port,
            Database = cfg.Database,
            UserID = cfg.User,
            Password = cfg.Password,
            SslMode = MySqlSslMode.None,
            CharacterSet = "utf8mb4"
        };

        await using var conn = new MySqlConnection(csb.ConnectionString);
        await conn.OpenAsync();

        // 1. Kiểm tra dữ liệu thực tế khách hàng A Bình Vị Thanh (KH000134)
        var aBinhId = await conn.ExecuteScalarAsync<uint?>(
            "SELECT id FROM khach_hang WHERE ma_khach_hang = 'KH000134' LIMIT 1;");
        if (aBinhId is > 0)
        {
            await db.RecalculateDebtSnapshotsAsync(true, aBinhId.Value);
            var snaps = await db.GetDebtSnapshotsAsync(true, aBinhId.Value, null, null, null, 1, 1000);
            var tt2211 = snaps.FirstOrDefault(x => string.Equals(x.MaChungTu, "TT020983", StringComparison.OrdinalIgnoreCase));
            var soPhieuThu = snaps.Count(x => x.Loai == LoaiGiaoDichCongNo.ThuNo);
            var thongKe = await db.GetThongKeMuaHangCuaKhachHangAsync(aBinhId.Value);

            KiemTra(tt2211 is not null, "A Bình Vị Thanh (KH000134): phải xuất hiện phiếu thu TT020983 ngày 22/11 trong lịch sử công nợ.");
            KiemTra(tt2211!.ThoiGian.Month == 11 && tt2211.ThoiGian.Day == 22 && tt2211.SoTienThanhToan == 5_033_700m,
                "TT020983 phải đúng ngày 22/11 và số tiền 5.033.700 đ.");
            KiemTra(soPhieuThu >= 100, $"A Bình Vị Thanh phải có đủ các phiếu thu Sổ quỹ (thực tế: {soPhieuThu}).");
            KiemTra(thongKe.TongDaThanhToan > 0m, "A Bình Vị Thanh: Tổng tiền đã thanh toán không được bằng 0 đ.");

            Console.WriteLine($"  [OK] DB thật KH000134 (A Bình Vị Thanh): {snaps.Count} giao dịch ({soPhieuThu} phiếu thu), có TT020983 ngày 22/11 (-{tt2211.SoTienThanhToan:N0} đ), tổng thanh toán {thongKe.TongDaThanhToan:N0} đ, công nợ hiện tại {thongKe.TongConNoHienTai:N0} đ.");
        }

        // 2. Kiểm tra khách hàng KiotViet đối chiếu khớp tuyệt đối (KH001021 - Thanh Hương VT & KH001039 - Phương Thảo CT)
        foreach (var (maKh, expectedNo) in new[] { ("KH001021", 1_605_000m), ("KH001039", 4_473_000m) })
        {
            var id = await conn.ExecuteScalarAsync<uint?>(
                "SELECT id FROM khach_hang WHERE ma_khach_hang = @Ma LIMIT 1;", new { Ma = maKh });
            if (id is > 0)
            {
                await db.RecalculateDebtSnapshotsAsync(true, id.Value);
                var sum = await db.GetDebtSnapshotSummaryAsync(true, id.Value);
                KiemTra(sum.CongNoHienTai == expectedNo,
                    $"DB thật {maKh}: công nợ cuối snapshot {sum.CongNoHienTai:N0} đ phải khớp chính xác {expectedNo:N0} đ.");
                Console.WriteLine($"  [OK] DB thật {maKh}: snapshot khớp chính xác {expectedNo:N0} đ (không tính trùng).");
            }
        }

        // 3. Kiểm tra quy trình end-to-end với khách hàng tạm (A Bình test 73M - 50M = 23M) + import file Excel + import lại không trùng!
        var tag = $"T155_{DateTime.Now:yyyyMMddHHmmss}";
        var maKhTest = $"KH_{tag}";
        var tenKhTest = $"A Bình Test {tag}";
        var maHdTest = $"HD_{tag}";
        var maPtImport = $"PT_{tag}";
        string? tempExcelPath = null;
        uint testKhId = 0;

        try
        {
            var chiNhanhId = await conn.ExecuteScalarAsync<uint>("SELECT id FROM chi_nhanh ORDER BY id LIMIT 1;");
            if (chiNhanhId == 0) chiNhanhId = 1;

            await conn.ExecuteAsync(
                """
                INSERT INTO khach_hang (ma_khach_hang, ten_khach_hang, loai_khach_hang, trang_thai, chi_nhanh_id, ngay_tao)
                VALUES (@Ma, @Ten, 'CA_NHAN', 1, @Cn, NOW());
                """,
                new { Ma = maKhTest, Ten = tenKhTest, Cn = chiNhanhId });
            testKhId = await conn.ExecuteScalarAsync<uint>(
                "SELECT id FROM khach_hang WHERE ma_khach_hang = @Ma LIMIT 1;", new { Ma = maKhTest });

            // Tạo hóa đơn 73.000.000 ngày 20/11 (nợ 100%)
            await conn.ExecuteAsync(
                """
                INSERT INTO hoa_don_ban_hang
                (ma_hoa_don, chi_nhanh_id, khach_hang_id, thoi_gian_ban, tong_tien_hang, giam_gia, thu_khac,
                 khach_can_tra, khach_da_thanh_toan, con_no, trang_thai_thanh_toan, trang_thai_hoa_don,
                 doanh_so_da_ghi_nhan, cong_no_da_ghi_nhan)
                VALUES
                (@MaHd, @Cn, @KhId, '2026-11-20 10:00:00', 73000000, 0, 0,
                 73000000, 0, 73000000, 'CHUA_THANH_TOAN', 'HOAN_THANH', 1, 1);
                """,
                new { MaHd = maHdTest, Cn = chiNhanhId, KhId = testKhId });

            // Tạo file Excel sổ quỹ chứa phiếu thu 50.000.000 ngày 22/11 (có Mã khách hàng) và import qua SoQuyImportService
            tempExcelPath = Path.Combine(Path.GetTempPath(), $"soquy_{tag}.xlsx");
            using (var wb = new XLWorkbook())
            {
                var ws = wb.Worksheets.Add("SoQuy");
                ws.Cell(1, 1).Value = "Mã phiếu";
                ws.Cell(1, 2).Value = "Ngày giờ";
                ws.Cell(1, 3).Value = "Loại phiếu";
                ws.Cell(1, 4).Value = "Mã khách hàng";
                ws.Cell(1, 5).Value = "Người nộp/nhận";
                ws.Cell(1, 6).Value = "Loại thu/chi";
                ws.Cell(1, 7).Value = "Số tiền";
                ws.Cell(1, 8).Value = "Trạng thái";
                ws.Cell(1, 9).Value = "Ghi chú";

                ws.Cell(2, 1).Value = maPtImport;
                ws.Cell(2, 2).Value = new DateTime(2026, 11, 22, 14, 30, 0);
                ws.Cell(2, 3).Value = "Thu";
                ws.Cell(2, 4).Value = maKhTest;
                ws.Cell(2, 5).Value = tenKhTest;
                ws.Cell(2, 6).Value = "Thu khách hàng";
                ws.Cell(2, 7).Value = 50_000_000m;
                ws.Cell(2, 8).Value = "Đã thanh toán";
                ws.Cell(2, 9).Value = "Import kiểm thử Issue #155";
                wb.SaveAs(tempExcelPath);
            }

            // Cấp quyền import tạm cho Session khi test
            var prevUser = Session.CurrentUser;
            var prevPerms = Session.PermissionList.ToArray();
            try
            {
                Session.SetCurrentUser(
                    new NguoiDung
                    {
                        Id = 1,
                        TenDangNhap = "admin_test",
                        HoTen = "Admin Test",
                        ChiNhanhId = chiNhanhId,
                        MaVaiTro = Quyen.QuanTri
                    },
                    new[] { PermissionKeys.CashBookImport });

                var importSvc = new SoQuyImportService();
                var preview1 = await importSvc.DocFileAsync(tempExcelPath);
                KiemTra(preview1.SoDongHopLe == 1 && preview1.SoDongLoi == 0,
                    $"Preview import lần 1 phải hợp lệ 1 dòng (lỗi: {string.Join("; ", preview1.DanhSachLoi.Select(l => l.MoTa))}).");
                KiemTra(preview1.DanhSachDong[0].KhachHangId == testKhId
                        && preview1.DanhSachDong[0].ThoiGian == new DateTime(2026, 11, 22, 14, 30, 0),
                    "Dòng import phải ánh xạ đúng KhachHangId và giữ nguyên ngày giờ 22/11 14:30.");

                var kqImport1 = await importSvc.NhapAsync(preview1, XuLyPhieuTrung.BoQua);
                KiemTra(kqImport1.SoThemMoi == 1 && !kqImport1.DaRollback, "Import lần 1 phải thêm mới 1 phiếu thu.");

                // Import lại lần 2 -> không phát sinh trùng!
                var preview2 = await importSvc.DocFileAsync(tempExcelPath);
                KiemTra(preview2.SoDongTrungMa == 1, "Import lần 2 phải nhận diện 1 dòng trùng mã.");
                var kqImport2 = await importSvc.NhapAsync(preview2, XuLyPhieuTrung.BoQua);
                KiemTra(kqImport2.SoThemMoi == 0 && kqImport2.SoBoQua == 1, "Import lại với BoQua không được tạo dòng trùng.");
            }
            finally
            {
                if (prevUser is not null)
                    Session.SetCurrentUser(prevUser, prevPerms);
                else
                    Session.Logout();
            }

            // Kiểm tra lịch sử snapshot, thống kê chi tiết và danh sách khách hàng đều khớp 23.000.000 đ!
            var snapshots = await db.GetDebtSnapshotsAsync(true, testKhId, null, null, null, 1, 50);
            var thongKeTest = await db.GetThongKeMuaHangCuaKhachHangAsync(testKhId);
            var (listKh, _) = await db.GetKhachHangPagedAsync(maKhTest, 1, 10);
            var khInList = listKh.FirstOrDefault(x => x.Id == testKhId);

            KiemTra(snapshots.Count == 2, $"Khách test phải có đúng 2 dòng snapshot (HD + PT), thực tế {snapshots.Count}.");
            var snapPt = snapshots.Single(x => x.MaChungTu == maPtImport);
            var snapHd = snapshots.Single(x => x.MaChungTu == maHdTest);

            KiemTra(snapHd.CongNoSau == 73_000_000m && snapPt.CongNoTruoc == 73_000_000m && snapPt.CongNoSau == 23_000_000m,
                $"Snapshot test sai: HD={snapHd.CongNoSau:N0}, PT={snapPt.CongNoSau:N0}.");
            KiemTra(thongKeTest.TongTienDaMua == 73_000_000m
                    && thongKeTest.TongDaThanhToan == 50_000_000m
                    && thongKeTest.TongConNoHienTai == 23_000_000m
                    && thongKeTest.SoDuTraTruoc == 0m,
                $"Thống kê chi tiết Tab Công nợ sai: mua={thongKeTest.TongTienDaMua:N0}, trả={thongKeTest.TongDaThanhToan:N0}, nợ={thongKeTest.TongConNoHienTai:N0}.");
            KiemTra(khInList is not null && khInList.NoHienTai == 23_000_000m,
                $"Danh sách khách hàng phải khớp công nợ 23.000.000 đ (thực tế: {khInList?.NoHienTai:N0}).");

            Console.WriteLine("  [OK] E2E DB (A Bình test): Import Excel -> không trùng khi import lại -> Timeline (73M -> 23M), Tab Công nợ (23M) và Danh sách KH (23M) khớp 100%!");
        }
        finally
        {
            if (tempExcelPath is not null && File.Exists(tempExcelPath))
                try { File.Delete(tempExcelPath); } catch { }

            if (testKhId > 0)
            {
                await conn.ExecuteAsync("DELETE FROM lich_su_snapshot_cong_no_khach_hang WHERE khach_hang_id = @Id;", new { Id = testKhId });
                await conn.ExecuteAsync("DELETE FROM phieu_chi WHERE ma_phieu_chi = @Ma;", new { Ma = maPtImport });
                await conn.ExecuteAsync("DELETE FROM hoa_don_ban_hang WHERE ma_hoa_don = @Ma;", new { Ma = maHdTest });
                await conn.ExecuteAsync("DELETE FROM khach_hang WHERE id = @Id;", new { Id = testKhId });
            }
        }
    }

    private static string TimThuMucGocRepo()
    {
        var thuMuc = AppContext.BaseDirectory;
        while (thuMuc is not null && !File.Exists(Path.Combine(thuMuc, "ShopHoa.sln")))
            thuMuc = Directory.GetParent(thuMuc)?.FullName;
        return thuMuc ?? Directory.GetCurrentDirectory();
    }

    private static void KiemTra(bool dieuKien, string thongBao)
    {
        if (!dieuKien)
            throw new InvalidOperationException(thongBao);
    }
}
