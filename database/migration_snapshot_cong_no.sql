-- Issue #142:Snapshot công nợ khách hàng / nhà cung cấp theo dòng thời gian.
-- Chạy lại nhiều lần an toàn: CREATE TABLE IF NOT EXISTS + khóa duy nhất (đối tác, mã chứng từ).
-- Dữ liệu snapshot được tính lại từ dữ liệu gốc bởi RecalculateDebtSnapshotsAsync;
-- không thay đổi dữ liệu giao dịch gốc.

CREATE TABLE IF NOT EXISTS `lich_su_snapshot_cong_no_khach_hang` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `khach_hang_id` INT UNSIGNED NOT NULL,
  `ma_chung_tu` VARCHAR(50) NOT NULL,
  `loai_giao_dich` VARCHAR(30) NOT NULL,
  `thoi_gian` DATETIME NOT NULL,
  `tong_tien_hoa_don` DECIMAL(15,2) NOT NULL DEFAULT 0.00,
  `so_tien_thanh_toan` DECIMAL(15,2) NOT NULL DEFAULT 0.00,
  `nguon_tien_tt` VARCHAR(50) NOT NULL DEFAULT '',
  `cong_no_truoc` DECIMAL(15,2) NOT NULL DEFAULT 0.00,
  `cong_no_sau` DECIMAL(15,2) NOT NULL DEFAULT 0.00,
  `so_du_tra_truoc_sau` DECIMAL(15,2) NOT NULL DEFAULT 0.00,
  `cap_nhat_luc` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_snapshot_kh_chung_tu` (`khach_hang_id`, `ma_chung_tu`),
  KEY `idx_snapshot_kh_thoi_gian` (`khach_hang_id`, `thoi_gian` DESC, `id` DESC)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS `lich_su_snapshot_cong_no_nha_cung_cap` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `nha_cung_cap_id` INT UNSIGNED NOT NULL,
  `ma_chung_tu` VARCHAR(50) NOT NULL,
  `loai_giao_dich` VARCHAR(30) NOT NULL,
  `thoi_gian` DATETIME NOT NULL,
  `tong_tien_hoa_don` DECIMAL(15,2) NOT NULL DEFAULT 0.00,
  `so_tien_thanh_toan` DECIMAL(15,2) NOT NULL DEFAULT 0.00,
  `nguon_tien_tt` VARCHAR(50) NOT NULL DEFAULT '',
  `cong_no_truoc` DECIMAL(15,2) NOT NULL DEFAULT 0.00,
  `cong_no_sau` DECIMAL(15,2) NOT NULL DEFAULT 0.00,
  `so_du_tra_truoc_sau` DECIMAL(15,2) NOT NULL DEFAULT 0.00,
  `cap_nhat_luc` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_snapshot_ncc_chung_tu` (`nha_cung_cap_id`, `ma_chung_tu`),
  KEY `idx_snapshot_ncc_thoi_gian` (`nha_cung_cap_id`, `thoi_gian` DESC, `id` DESC)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
