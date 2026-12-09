using Dapper;

namespace QASoft.Core.Data;

/// <summary>
/// Hỗ trợ khởi tạo tự động Database, các bảng cấu trúc chuẩn Hybrid Storage v1.3 và dữ liệu danh mục mẫu
/// ngay từ màn hình Cấu hình hệ thống khi triển khai lần đầu tại phòng khám.
/// </summary>
public sealed class DatabaseSchemaInitializer
{
    private readonly MySqlConnectionFactory _connectionFactory;
    private readonly string _databaseName;

    public DatabaseSchemaInitializer(MySqlConnectionFactory connectionFactory, string databaseName)
    {
        _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
        _databaseName = string.IsNullOrWhiteSpace(databaseName) ? "qasoft_ultrasound" : databaseName.Trim();
    }

    public async Task InitializeDatabaseAndTablesAsync(CancellationToken cancellationToken = default)
    {
        var safeDbName = _databaseName.Replace("`", string.Empty);

        await using (var serverConn = _connectionFactory.CreateConnection(includeDatabase: false))
        {
            await serverConn.OpenAsync(cancellationToken).ConfigureAwait(false);
            await serverConn.ExecuteAsync(
                $"CREATE DATABASE IF NOT EXISTS `{safeDbName}` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;")
                .ConfigureAwait(false);
        }

        await using var dbConn = _connectionFactory.CreateConnection(includeDatabase: true);
        await dbConn.OpenAsync(cancellationToken).ConfigureAwait(false);

        const string ddl = """
            CREATE TABLE IF NOT EXISTS `system_parameters` (
              `param_key` VARCHAR(100) NOT NULL,
              `param_value` TEXT NULL,
              `description` VARCHAR(255) NULL,
              `updated_at` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
              PRIMARY KEY (`param_key`)
            ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

            CREATE TABLE IF NOT EXISTS `code_sequences` (
              `sequence_type` VARCHAR(32) NOT NULL,
              `period_key` VARCHAR(32) NOT NULL,
              `last_value` INT UNSIGNED NOT NULL DEFAULT 0,
              `updated_at` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
              PRIMARY KEY (`sequence_type`, `period_key`)
            ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

            CREATE TABLE IF NOT EXISTS `patients` (
              `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
              `patient_code` VARCHAR(32) NOT NULL,
              `full_name` VARCHAR(150) NOT NULL,
              `birth_date` DATE NULL,
              `birth_year` SMALLINT UNSIGNED NOT NULL,
              `gender` VARCHAR(16) NOT NULL DEFAULT 'Nữ',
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

            CREATE TABLE IF NOT EXISTS `ultrasound_services` (
              `id` INT UNSIGNED NOT NULL AUTO_INCREMENT,
              `service_code` VARCHAR(32) NOT NULL,
              `service_name` VARCHAR(200) NOT NULL,
              `price` DECIMAL(15, 2) NOT NULL DEFAULT 0.00,
              `show_price` TINYINT(1) NOT NULL DEFAULT 0,
              `default_template_id` INT UNSIGNED NULL,
              `report_rdl_file` VARCHAR(150) NOT NULL DEFAULT 'SieuAmDoi_2Anh.rdl',
              `is_active` TINYINT(1) NOT NULL DEFAULT 1,
              `sort_order` INT NOT NULL DEFAULT 0,
              `created_at` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
              `updated_at` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
              PRIMARY KEY (`id`),
              UNIQUE KEY `uk_services_code` (`service_code`),
              KEY `idx_services_active` (`is_active`, `sort_order`)
            ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

            CREATE TABLE IF NOT EXISTS `description_templates` (
              `id` INT UNSIGNED NOT NULL AUTO_INCREMENT,
              `template_code` VARCHAR(40) NOT NULL,
              `template_name` VARCHAR(200) NOT NULL,
              `shortcut_keyword` VARCHAR(100) NULL DEFAULT '',
              `service_id` INT UNSIGNED NULL,
              `gender_filter` VARCHAR(16) NULL DEFAULT '',
              `findings_content` MEDIUMTEXT NOT NULL,
              `conclusion_content` TEXT NOT NULL,
              `recommendation_content` TEXT NULL,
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

            CREATE TABLE IF NOT EXISTS `ultrasound_visits` (
              `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
              `visit_code` VARCHAR(32) NOT NULL,
              `patient_id` BIGINT UNSIGNED NOT NULL,
              `service_id` INT UNSIGNED NOT NULL,
              `doctor_name` VARCHAR(150) NOT NULL DEFAULT '',
              `clinical_diagnosis` VARCHAR(300) NULL DEFAULT '',
              `findings_content` MEDIUMTEXT NOT NULL,
              `conclusion_content` TEXT NOT NULL,
              `recommendation_content` TEXT NULL,
              `report_rdl_file` VARCHAR(150) NOT NULL DEFAULT 'SieuAmDoi_2Anh.rdl',
              `local_relative_folder` VARCHAR(400) NOT NULL DEFAULT '',
              `exported_pdf_filename` VARCHAR(200) NULL DEFAULT '',
              `image_count` TINYINT UNSIGNED NOT NULL DEFAULT 0,
              `service_price` DECIMAL(15, 2) NOT NULL DEFAULT 0.00,
              `visit_date` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
              `status` VARCHAR(20) NOT NULL DEFAULT 'COMPLETED',
              `created_at` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
              `updated_at` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
              PRIMARY KEY (`id`),
              UNIQUE KEY `uk_visits_code` (`visit_code`),
              KEY `idx_visits_patient_date` (`patient_id`, `visit_date` DESC),
              KEY `idx_visits_date` (`visit_date` DESC),
              CONSTRAINT `fk_visits_patient`
                FOREIGN KEY (`patient_id`) REFERENCES `patients` (`id`)
                ON DELETE RESTRICT ON UPDATE CASCADE,
              CONSTRAINT `fk_visits_service`
                FOREIGN KEY (`service_id`) REFERENCES `ultrasound_services` (`id`)
                ON DELETE RESTRICT ON UPDATE CASCADE
            ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

            CREATE TABLE IF NOT EXISTS `ultrasound_visit_images` (
              `id` BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
              `visit_id` BIGINT UNSIGNED NOT NULL,
              `sort_order` TINYINT UNSIGNED NOT NULL DEFAULT 1,
              `file_name` VARCHAR(200) NOT NULL,
              `caption` VARCHAR(200) NULL DEFAULT '',
              `created_at` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
              PRIMARY KEY (`id`),
              KEY `idx_visit_images_visit` (`visit_id`, `sort_order`),
              CONSTRAINT `fk_visit_images_visit`
                FOREIGN KEY (`visit_id`) REFERENCES `ultrasound_visits` (`id`)
                ON DELETE CASCADE ON UPDATE CASCADE
            ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

            CREATE TABLE IF NOT EXISTS `app_versions` (
              `id` INT UNSIGNED NOT NULL AUTO_INCREMENT,
              `version_number` VARCHAR(32) NOT NULL,
              `is_mandatory` TINYINT(1) NOT NULL DEFAULT 1,
              `min_supported_version` VARCHAR(32) NOT NULL DEFAULT '1.3.0',
              `download_url` VARCHAR(500) NOT NULL,
              `sha256_checksum` VARCHAR(128) NULL DEFAULT '',
              `release_notes` TEXT NULL,
              `published_at` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
              `is_active` TINYINT(1) NOT NULL DEFAULT 1,
              PRIMARY KEY (`id`),
              UNIQUE KEY `uk_app_versions_ver` (`version_number`),
              KEY `idx_app_versions_active` (`is_active`, `published_at` DESC)
            ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
            """;

        await dbConn.ExecuteAsync(ddl).ConfigureAwait(false);

        var existingServices = await dbConn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM ultrasound_services;").ConfigureAwait(false);
        if (existingServices == 0)
        {
            await SeedDefaultCatalogAsync(dbConn).ConfigureAwait(false);
        }
    }

    private static async Task SeedDefaultCatalogAsync(System.Data.IDbConnection dbConn)
    {
        const string seedSql = """
            INSERT IGNORE INTO `ultrasound_services` (`id`, `service_code`, `service_name`, `price`, `show_price`, `report_rdl_file`, `is_active`, `sort_order`) VALUES
              (1, 'SA-OBUNG', 'Siêu âm ổ bụng tổng quát', 150000, 0, 'SieuAmDoi_2Anh.rdl', 1, 1),
              (2, 'SA-GIAP', 'Siêu âm tuyến giáp (2D + Doppler màu)', 150000, 0, 'SieuAmDoi_2Anh.rdl', 1, 2),
              (3, 'SA-VU', 'Siêu âm tuyến vú hai bên', 180000, 0, 'SieuAmDoi_2Anh.rdl', 1, 3),
              (4, 'SA-THAI', 'Siêu âm thai (2D / 4D)', 200000, 0, 'SieuAmDoi_4Anh.rdl', 1, 4),
              (5, 'SA-MACH', 'Siêu âm Doppler mạch máu chi dưới', 250000, 0, 'SieuAmDoi_4Anh.rdl', 1, 5);

            INSERT IGNORE INTO `description_templates` (`id`, `template_code`, `template_name`, `shortcut_keyword`, `service_id`, `findings_content`, `conclusion_content`, `recommendation_content`, `is_active`) VALUES
              (1, 'M-OB-BT', 'Ổ bụng tổng quát bình thường', 'obung bt', 1,
               '- GAN: Kích thước không to, bờ đều, nhu mô đồng nhất, không thấy khối khu trú. Tĩnh mạch cửa không giãn.\n- ĐƯỜNG MẬT - TÚI MẬT: Đường mật không giãn, túi mật thành mỏng, không có sỏi.\n- TỤY - LÁCH: Kích thước và cấu trúc nhu mô đồng nhất.\n- THẬN HAI BÊN: Đài bể thận hai bên không giãn, không có sỏi cản âm.\n- BÀNG QUANG: Thành mỏng đều, không sỏi.\n- Ổ BỤNG: Không có dịch tự do ổ bụng.',
               'Hiện tại hình ảnh siêu âm ổ bụng tổng quát trong giới hạn bình thường.',
               'Khám sức khỏe định kỳ mỗi 6 - 12 tháng.', 1),
              (2, 'M-TG-BT', 'Tuyến giáp hai thùy bình thường', 'giap bt', 2,
               '- THÙY PHẢI & THÙY TRÁI: Kích thước không to, bờ đều, nhu mô đồng nhất, không thấy nhân hay nang khu trú. Tưới máu nhu mô bình thường.\n- EO TUYẾN GIÁP: Mỏng, đồng nhất.\n- HẠCH CỔ HAI BÊN: Không thấy hạch bệnh lý.',
               'Hình ảnh siêu âm tuyến giáp hiện tại bình thường (TIRADS 1).',
               'Theo dõi định kỳ hằng năm.', 1),
              (3, 'M-VU-BT', 'Tuyến vú hai bên bình thường', 'vu bt', 3,
               '- TUYẾN VÚ HAI BÊN: Mô tuyến vú đồng nhất, không thấy khối đặc hay nang khu trú, ống tuyến không giãn.\n- HỐ NÁCH HAI BÊN: Không thấy hạch bất thường.',
               'Hình ảnh siêu âm tuyến vú hai bên bình thường (BI-RADS 1).',
               'Tầm soát định kỳ mỗi 6 - 12 tháng.', 1),
              (4, 'M-THAI-BT', 'Siêu âm thai đơn sống trong tử cung', 'thai don', 4,
               '- Số lượng thai: 01 thai sống trong buồng tử cung.\n- Tim thai đều rõ, cử động thai tốt.\n- Nhau thai bám mặt sau, không tụ dịch sau nhau. Lượng nước ối bình thường.',
               'Một thai sống trong tử cung phát triển tương ứng tuổi thai.',
               'Khám thai định kỳ theo hẹn.', 1),
              (5, 'M-MACH-BT', 'Doppler mạch máu chi dưới bình thường', 'mach bt', 5,
               '- Hệ động mạch chi dưới hai bên thông thoáng, phổ Doppler 3 pha chuẩn.\n- Hệ tĩnh mạch sâu và nông ấn xẹp hoàn toàn, không huyết khối, không dòng trào ngược bệnh lý.',
               'Hệ động - tĩnh mạch chi dưới hai bên lưu thông bình thường.',
               'Tái khám khi có triệu chứng bất thường.', 1);

            UPDATE `ultrasound_services` SET `default_template_id` = 1 WHERE `id` = 1;
            UPDATE `ultrasound_services` SET `default_template_id` = 2 WHERE `id` = 2;
            UPDATE `ultrasound_services` SET `default_template_id` = 3 WHERE `id` = 3;
            UPDATE `ultrasound_services` SET `default_template_id` = 4 WHERE `id` = 4;
            UPDATE `ultrasound_services` SET `default_template_id` = 5 WHERE `id` = 5;

            INSERT IGNORE INTO `app_versions` (`version_number`, `is_mandatory`, `min_supported_version`, `download_url`, `release_notes`, `is_active`)
            VALUES ('1.3.0', 1, '1.3.0', '', 'Phiên bản khởi tạo v1.3.0 chuẩn Hybrid Storage.', 1);
            """;

        await dbConn.ExecuteAsync(seedSql).ConfigureAwait(false);
    }
}
