-- ============================================================================
-- QA-SOFT: PHẦN MỀM CHẨN ĐOÁN HÌNH ẢNH (MODULE SIÊU ÂM) - PHIÊN BẢN 1.3
-- MySQL Schema (Hybrid Storage Architecture - Text Only on Server, No BLOBs)
-- Tương thích: MySQL 8.0+ / MariaDB 10.5+
-- ============================================================================

CREATE DATABASE IF NOT EXISTS `qasoft_ultrasound`
  CHARACTER SET utf8mb4
  COLLATE utf8mb4_unicode_ci;

USE `qasoft_ultrasound`;

-- ----------------------------------------------------------------------------
-- 1. Bảng tham số hệ thống đồng bộ phòng khám (system_parameters)
-- ----------------------------------------------------------------------------
CREATE TABLE IF NOT EXISTS `system_parameters` (
  `param_key` VARCHAR(100) NOT NULL,
  `param_value` TEXT NULL,
  `description` VARCHAR(255) NULL,
  `updated_at` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`param_key`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- ----------------------------------------------------------------------------
-- 2. Bảng bộ đếm sinh mã tự động theo chu kỳ (code_sequences)
-- Hỗ trợ reset: NEVER, DAILY, MONTHLY, YEARLY an toàn đa luồng (atomic lock)
-- ----------------------------------------------------------------------------
CREATE TABLE IF NOT EXISTS `code_sequences` (
  `sequence_type` VARCHAR(32) NOT NULL COMMENT 'PATIENT hoặc VISIT',
  `period_key` VARCHAR(32) NOT NULL COMMENT 'ALL, YYYY, YYYYMM, hoặc YYYYMMDD',
  `last_value` INT UNSIGNED NOT NULL DEFAULT 0,
  `updated_at` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`sequence_type`, `period_key`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- ----------------------------------------------------------------------------
-- 3. Danh mục Bệnh nhân (patients)
-- ----------------------------------------------------------------------------
CREATE TABLE IF NOT EXISTS `patients` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `patient_code` VARCHAR(32) NOT NULL COMMENT 'Mã bệnh nhân tự sinh theo tham số (VD: SA2612-0001)',
  `full_name` VARCHAR(150) NOT NULL COMMENT 'Họ và tên chuẩn hóa',
  `birth_date` DATE NULL COMMENT 'Ngày tháng năm sinh đầy đủ (nếu có)',
  `birth_year` SMALLINT UNSIGNED NOT NULL COMMENT 'Năm sinh phục vụ tính tuổi nhanh',
  `gender` VARCHAR(16) NOT NULL DEFAULT 'Nữ' COMMENT 'Nam / Nữ / Khác',
  `phone` VARCHAR(25) NULL DEFAULT '',
  `address` VARCHAR(300) NULL DEFAULT '',
  `medical_notes` VARCHAR(500) NULL DEFAULT '',
  `created_at` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  `updated_at` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_patients_code` (`patient_code`),
  KEY `idx_patients_fullname` (`full_name`),
  KEY `idx_patients_phone` (`phone`),
  KEY `idx_patients_created` (`created_at`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- ----------------------------------------------------------------------------
-- 4. Danh mục Dịch vụ Siêu âm (ultrasound_services)
-- ----------------------------------------------------------------------------
CREATE TABLE IF NOT EXISTS `ultrasound_services` (
  `id` INT UNSIGNED NOT NULL AUTO_INCREMENT,
  `service_code` VARCHAR(32) NOT NULL,
  `service_name` VARCHAR(200) NOT NULL,
  `price` DECIMAL(15, 2) NOT NULL DEFAULT 0.00,
  `show_price` TINYINT(1) NOT NULL DEFAULT 0,
  `default_template_id` INT UNSIGNED NULL COMMENT 'Mẫu mô tả mặc định liên kết',
  `report_rdl_file` VARCHAR(150) NOT NULL DEFAULT 'SieuAmDoi_2Anh.rdl' COMMENT 'Tên file .rdl trong thư mục \\Reports\\',
  `is_active` TINYINT(1) NOT NULL DEFAULT 1 COMMENT '1: Đang hoạt động, 0: Ngừng áp dụng',
  `sort_order` INT NOT NULL DEFAULT 0,
  `created_at` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  `updated_at` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_services_code` (`service_code`),
  KEY `idx_services_active` (`is_active`, `sort_order`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- ----------------------------------------------------------------------------
-- 5. Danh mục Mô tả / Thư viện mẫu kết quả (description_templates)
-- ----------------------------------------------------------------------------
CREATE TABLE IF NOT EXISTS `description_templates` (
  `id` INT UNSIGNED NOT NULL AUTO_INCREMENT,
  `template_code` VARCHAR(40) NOT NULL,
  `template_name` VARCHAR(200) NOT NULL COMMENT 'Tên mẫu hiển thị',
  `shortcut_keyword` VARCHAR(100) NULL DEFAULT '' COMMENT 'Từ khóa gợi nhớ tìm nhanh',
  `service_id` INT UNSIGNED NULL COMMENT 'Liên kết với Dịch vụ siêu âm tương ứng',
  `gender_filter` VARCHAR(16) NULL DEFAULT '' COMMENT 'Rỗng: Tất cả, Nam, Nữ',
  `findings_content` MEDIUMTEXT NOT NULL COMMENT 'Nội dung Mô tả hình ảnh',
  `conclusion_content` TEXT NOT NULL COMMENT 'Nội dung Kết luận chẩn đoán',
  `recommendation_content` TEXT NULL COMMENT 'Lời khuyên / Đề nghị tái khám',
  `is_active` TINYINT(1) NOT NULL DEFAULT 1,
  `created_at` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  `updated_at` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_templates_code` (`template_code`),
  KEY `idx_templates_service` (`service_id`, `is_active`),
  KEY `idx_templates_keyword` (`shortcut_keyword`),
  CONSTRAINT `fk_templates_service`
    FOREIGN KEY (`service_id`) REFERENCES `ultrasound_services` (`id`)
    ON DELETE SET NULL ON UPDATE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- ----------------------------------------------------------------------------
-- 6. Phiếu khám & Kết quả Siêu âm (ultrasound_visits)
-- CHỈ LƯU TEXT & ĐƯỜNG DẪN TƯƠNG ĐỐI THAM CHIẾU LOCAL (KHÔNG LƯU BLOB/BASE64)
-- ----------------------------------------------------------------------------
CREATE TABLE IF NOT EXISTS `ultrasound_visits` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `visit_code` VARCHAR(32) NOT NULL COMMENT 'Mã phiếu khám (VD: PK261209-0001)',
  `patient_id` BIGINT UNSIGNED NOT NULL,
  `service_id` INT UNSIGNED NOT NULL,
  `doctor_name` VARCHAR(150) NOT NULL DEFAULT '',
  `clinical_diagnosis` VARCHAR(300) NULL DEFAULT '' COMMENT 'Triệu chứng / Chỉ định lâm sàng',
  `findings_content` MEDIUMTEXT NOT NULL COMMENT 'Nội dung mô tả siêu âm (Text)',
  `conclusion_content` TEXT NOT NULL COMMENT 'Kết luận siêu âm (Text)',
  `recommendation_content` TEXT NULL COMMENT 'Lời khuyên / Đề nghị (Text)',
  `report_rdl_file` VARCHAR(150) NOT NULL DEFAULT 'SieuAmDoi_2Anh.rdl',
  `local_relative_folder` VARCHAR(400) NOT NULL DEFAULT '' COMMENT 'Đường dẫn tương đối tính từ RootPath Local (VD: 2026\\12\\09\\SA2612-0001_PK261209-0001)',
  `exported_pdf_filename` VARCHAR(200) NULL DEFAULT '' COMMENT 'Tên tệp PDF báo cáo đã lưu tại Local folder',
  `image_count` TINYINT UNSIGNED NOT NULL DEFAULT 0,
  `service_price` DECIMAL(15, 2) NOT NULL DEFAULT 0.00,
  `visit_date` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  `status` VARCHAR(20) NOT NULL DEFAULT 'COMPLETED' COMMENT 'DRAFT / COMPLETED / CANCELLED',
  `created_at` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  `updated_at` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_visits_code` (`visit_code`),
  KEY `idx_visits_patient_date` (`patient_id`, `visit_date` DESC),
  KEY `idx_visits_date` (`visit_date` DESC),
  KEY `idx_visits_service` (`service_id`),
  CONSTRAINT `fk_visits_patient`
    FOREIGN KEY (`patient_id`) REFERENCES `patients` (`id`)
    ON DELETE RESTRICT ON UPDATE CASCADE,
  CONSTRAINT `fk_visits_service`
    FOREIGN KEY (`service_id`) REFERENCES `ultrasound_services` (`id`)
    ON DELETE RESTRICT ON UPDATE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- ----------------------------------------------------------------------------
-- 7. Tham chiếu tệp hình ảnh Local của ca siêu âm (ultrasound_visit_images)
-- Chỉ lưu tên tệp ảnh, thứ tự sắp xếp (1..4) và chú thích ngắn (KHÔNG LƯU BLOB)
-- ----------------------------------------------------------------------------
CREATE TABLE IF NOT EXISTS `ultrasound_visit_images` (
  `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
  `visit_id` BIGINT UNSIGNED NOT NULL,
  `sort_order` TINYINT UNSIGNED NOT NULL DEFAULT 1 COMMENT 'Thứ tự hiển thị trên Report (1..4)',
  `file_name` VARCHAR(200) NOT NULL COMMENT 'Tên tệp ảnh trong thư mục Local của ca khám',
  `caption` VARCHAR(200) NULL DEFAULT '' COMMENT 'Chú thích ngắn dưới khung ảnh',
  `created_at` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  PRIMARY KEY (`id`),
  KEY `idx_visit_images_visit` (`visit_id`, `sort_order`),
  CONSTRAINT `fk_visit_images_visit`
    FOREIGN KEY (`visit_id`) REFERENCES `ultrasound_visits` (`id`)
    ON DELETE CASCADE ON UPDATE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- ----------------------------------------------------------------------------
-- 8. Quản lý Phiên bản & Bắt buộc Cập nhật (app_versions)
-- Phục vụ Force Auto-Update khi khởi động và định kỳ
-- ----------------------------------------------------------------------------
CREATE TABLE IF NOT EXISTS `app_versions` (
  `id` INT UNSIGNED NOT NULL AUTO_INCREMENT,
  `version_number` VARCHAR(32) NOT NULL COMMENT 'Số phiên bản SemVer (VD: 1.3.0)',
  `is_mandatory` TINYINT(1) NOT NULL DEFAULT 1 COMMENT '1: Bắt buộc nâng cấp (chặn phiên bản cũ)',
  `min_supported_version` VARCHAR(32) NOT NULL DEFAULT '1.3.0',
  `download_url` VARCHAR(500) NOT NULL COMMENT 'URL tải gói ZIP bản cập nhật trên Hosting/Server',
  `sha256_checksum` VARCHAR(128) NULL DEFAULT '' COMMENT 'Mã kiểm tra toàn vẹn tệp ZIP (tùy chọn)',
  `release_notes` TEXT NULL COMMENT 'Nội dung thay đổi hiển thị trên hộp thoại cảnh báo',
  `published_at` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  `is_active` TINYINT(1) NOT NULL DEFAULT 1,
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_app_versions_ver` (`version_number`),
  KEY `idx_app_versions_active` (`is_active`, `published_at` DESC)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
