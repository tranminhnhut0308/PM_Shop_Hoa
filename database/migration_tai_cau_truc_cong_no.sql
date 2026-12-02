-- Tái cấu trúc công nợ khách hàng & nhà cung cấp theo dòng thời gian (snapshot + phân bổ trả trước).
-- Script chạy lại nhiều lần an toàn (idempotent), không xóa dữ liệu giao dịch gốc và không tạo giao dịch sổ quỹ giả.
-- Khuyến nghị sao lưu trước khi chạy trên môi trường production:
--   mysqldump --single-transaction --routines --triggers shophoa_Huy_Final > backup_truoc_tai_cau_truc_cong_no.sql

CREATE TABLE IF NOT EXISTS `lich_su_snapshot_cong_no_khach_hang` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `khach_hang_id` INT UNSIGNED NOT NULL,
  `thu_tu_tinh` INT NOT NULL DEFAULT 0,
  `giao_dich_id` BIGINT UNSIGNED NOT NULL DEFAULT 0,
  `nguon_giao_dich` VARCHAR(30) NOT NULL DEFAULT '',
  `ma_chung_tu` VARCHAR(50) NOT NULL,
  `loai_giao_dich` VARCHAR(30) NOT NULL,
  `thoi_gian` DATETIME NOT NULL,
  `tong_tien_hoa_don` DECIMAL(15,2) NOT NULL DEFAULT 0.00,
  `so_tien_thanh_toan` DECIMAL(15,2) NOT NULL DEFAULT 0.00,
  `tien_thanh_toan_thuc_te` DECIMAL(15,2) NOT NULL DEFAULT 0.00,
  `tien_tra_truoc_su_dung` DECIMAL(15,2) NOT NULL DEFAULT 0.00,
  `nguon_tien_tt` VARCHAR(50) NOT NULL DEFAULT '',
  `cong_no_truoc` DECIMAL(15,2) NOT NULL DEFAULT 0.00,
  `cong_no_sau` DECIMAL(15,2) NOT NULL DEFAULT 0.00,
  `so_du_tra_truoc_truoc` DECIMAL(15,2) NOT NULL DEFAULT 0.00,
  `so_du_tra_truoc_sau` DECIMAL(15,2) NOT NULL DEFAULT 0.00,
  `cap_nhat_luc` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_snapshot_kh_chung_tu` (`khach_hang_id`, `ma_chung_tu`),
  KEY `idx_snapshot_kh_thoi_gian` (`khach_hang_id`, `thoi_gian` DESC, `thu_tu_tinh` DESC, `id` DESC)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS `lich_su_snapshot_cong_no_nha_cung_cap` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `nha_cung_cap_id` INT UNSIGNED NOT NULL,
  `thu_tu_tinh` INT NOT NULL DEFAULT 0,
  `giao_dich_id` BIGINT UNSIGNED NOT NULL DEFAULT 0,
  `nguon_giao_dich` VARCHAR(30) NOT NULL DEFAULT '',
  `ma_chung_tu` VARCHAR(50) NOT NULL,
  `loai_giao_dich` VARCHAR(30) NOT NULL,
  `thoi_gian` DATETIME NOT NULL,
  `tong_tien_hoa_don` DECIMAL(15,2) NOT NULL DEFAULT 0.00,
  `so_tien_thanh_toan` DECIMAL(15,2) NOT NULL DEFAULT 0.00,
  `tien_thanh_toan_thuc_te` DECIMAL(15,2) NOT NULL DEFAULT 0.00,
  `tien_tra_truoc_su_dung` DECIMAL(15,2) NOT NULL DEFAULT 0.00,
  `nguon_tien_tt` VARCHAR(50) NOT NULL DEFAULT '',
  `cong_no_truoc` DECIMAL(15,2) NOT NULL DEFAULT 0.00,
  `cong_no_sau` DECIMAL(15,2) NOT NULL DEFAULT 0.00,
  `so_du_tra_truoc_truoc` DECIMAL(15,2) NOT NULL DEFAULT 0.00,
  `so_du_tra_truoc_sau` DECIMAL(15,2) NOT NULL DEFAULT 0.00,
  `cap_nhat_luc` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_snapshot_ncc_chung_tu` (`nha_cung_cap_id`, `ma_chung_tu`),
  KEY `idx_snapshot_ncc_thoi_gian` (`nha_cung_cap_id`, `thoi_gian` DESC, `thu_tu_tinh` DESC, `id` DESC)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- Bảng truy vết phân bổ số dư trả trước vào từng hóa đơn / phiếu nhập cụ thể (không tạo phiếu thu/chi giả).
CREATE TABLE IF NOT EXISTS `phan_bo_tra_truoc_cong_no` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `doi_tac_loai` VARCHAR(20) NOT NULL,
  `doi_tac_id` INT UNSIGNED NOT NULL,
  `ma_chung_tu_hoa_don` VARCHAR(50) NOT NULL,
  `giao_dich_id` BIGINT UNSIGNED NOT NULL DEFAULT 0,
  `thoi_gian` DATETIME NOT NULL,
  `so_tien_phan_bo` DECIMAL(15,2) NOT NULL DEFAULT 0.00,
  `so_du_truoc` DECIMAL(15,2) NOT NULL DEFAULT 0.00,
  `so_du_sau` DECIMAL(15,2) NOT NULL DEFAULT 0.00,
  `cap_nhat_luc` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_pbtt_doi_tac_chung_tu` (`doi_tac_loai`, `doi_tac_id`, `ma_chung_tu_hoa_don`),
  KEY `idx_pbtt_doi_tac_thoi_gian` (`doi_tac_loai`, `doi_tac_id`, `thoi_gian` DESC)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
