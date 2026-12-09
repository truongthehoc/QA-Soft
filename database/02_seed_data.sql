-- ============================================================================
-- QA-SOFT: DỮ LIỆU KHỞI TẠO MẪU (SEED DATA) - MODULE SIÊU ÂM v1.3
-- ============================================================================

USE `qasoft_ultrasound`;

-- 1. Tham số hệ thống mặc định
INSERT INTO `system_parameters` (`param_key`, `param_value`, `description`) VALUES
  ('CLINIC_NAME', 'PHÒNG KHÁM CHẨN ĐOÁN HÌNH ẢNH - SIÊU ÂM CHẤT LƯỢNG CAO', 'Tên phòng khám hiển thị trên tiêu đề báo cáo'),
  ('CLINIC_DOCTOR', 'BS.CKI. Nguyễn Văn Minh', 'Bác sĩ phụ trách ký phiếu kết quả'),
  ('CLINIC_ADDRESS', '125 Nguyễn Chí Thanh, Quận Đống Đa, Hà Nội', 'Địa chỉ phòng khám'),
  ('CLINIC_PHONE', '0901 234 567 - (024) 3888 9999', 'Số điện thoại liên hệ'),
  ('PATIENT_CODE_PREFIX', 'SA', 'Tiền tố mã bệnh nhân (VD: BN, SA)'),
  ('PATIENT_CODE_DATE_FORMAT', 'YYMM', 'Định dạng thời gian: NONE, YY, YYMM, YYMMDD'),
  ('PATIENT_CODE_SEPARATOR', '-', 'Ký tự nối giữa tiền tố/thời gian và số thứ tự'),
  ('PATIENT_CODE_SEQ_LENGTH', '4', 'Độ dài phần số tự tăng (4, 5 hoặc 6)'),
  ('PATIENT_CODE_RESET_POLICY', 'MONTHLY', 'Chu kỳ reset số thứ tự: NEVER, DAILY, MONTHLY, YEARLY')
ON DUPLICATE KEY UPDATE
  `description` = VALUES(`description`);

-- 2. Danh mục Dịch vụ Siêu âm mẫu
INSERT INTO `ultrasound_services` (`id`, `service_code`, `service_name`, `price`, `show_price`, `default_template_id`, `report_rdl_file`, `is_active`, `sort_order`) VALUES
  (1, 'SA-OBUNG', 'Siêu âm ổ bụng tổng quát', 150000.00, 0, 1, 'SieuAmDoi_2Anh.rdl', 1, 1),
  (2, 'SA-GIAP', 'Siêu âm tuyến giáp (2D + Doppler màu)', 150000.00, 0, 3, 'SieuAmDoi_2Anh.rdl', 1, 2),
  (3, 'SA-VU', 'Siêu âm tuyến vú hai bên', 180000.00, 0, 5, 'SieuAmDoi_2Anh.rdl', 1, 3),
  (4, 'SA-THAI', 'Siêu âm thai (2D / 4D)', 200000.00, 0, 6, 'SieuAmDoi_4Anh.rdl', 1, 4),
  (5, 'SA-MACH', 'Siêu âm Doppler mạch máu chi dưới', 250000.00, 0, 7, 'SieuAmDoi_4Anh.rdl', 1, 5),
  (6, 'SA-TIM', 'Siêu âm tim - màng tim Doppler màu', 250000.00, 0, 8, 'SieuAmDoi_2Anh.rdl', 1, 6)
ON DUPLICATE KEY UPDATE
  `service_name` = VALUES(`service_name`),
  `report_rdl_file` = VALUES(`report_rdl_file`);

-- 3. Danh mục Mô tả (Thư viện mẫu kết quả siêu âm chuẩn hóa)
INSERT INTO `description_templates`
  (`id`, `template_code`, `template_name`, `shortcut_keyword`, `service_id`, `gender_filter`, `findings_content`, `conclusion_content`, `recommendation_content`, `is_active`)
VALUES
  (1, 'M-OB-BT', 'Ổ bụng tổng quát bình thường (Nữ)', 'obung bt nu', 1, 'Nữ',
'- GAN: Kích thước không to, bờ đều, nhu mô đồng nhất, không thấy khối khu trú bất thường. Tĩnh mạch cửa không giãn, không có huyết khối.
- ĐƯỜNG MẬT - TÚI MẬT: Đường mật trong và ngoài gan không giãn, không có sỏi. Túi mật kích thước bình thường, thành mỏng đều, dịch mật trong, không có sỏi.
- TỤY: Kích thước bình thường, cấu trúc nhu mô đồng nhất, ống tụy không giãn.
- LÁCH: Kích thước bình thường, nhu mô đồng nhất.
- THẬN PHẢI & THẬN TRÁI: Kích thước bình thường, nhu mô dày đều, phân biệt tủy - vỏ rõ, đài bể thận không giãn, không có sỏi cản âm. Niệu quản hai bên không giãn.
- BÀNG QUANG: Thành mỏng đều, nước tiểu trong, không thấy sỏi.
- TỬ CUNG - PHẦN PHỤ: Tử cung kích thước bình thường, cơ tử cung đồng nhất. Hai phần phụ không thấy khối bất thường.
- Ổ BỤNG: Không có dịch tự do ổ bụng.',
'Hiện tại hình ảnh siêu âm ổ bụng tổng quát trong giới hạn bình thường.',
'Khám sức khỏe định kỳ mỗi 6 - 12 tháng.', 1),

  (2, 'M-OB-GNM1', 'Gan nhiễm mỡ độ I (Nam)', 'gan nhiem mo 1', 1, 'Nam',
'- GAN: Kích thước không to, bờ đều, nhu mô gan tăng âm nhẹ lan tỏa, giảm âm vùng thấp ít, không thấy khối khu trú. Tĩnh mạch cửa không giãn.
- ĐƯỜNG MẬT - TÚI MẬT: Đường mật trong và ngoài gan không giãn. Túi mật thành mỏng, không sỏi.
- TỤY - LÁCH: Kích thước và cấu trúc nhu mô bình thường.
- THẬN HAI BÊN: Đài bể thận hai bên không giãn, không thấy sỏi cản âm.
- BÀNG QUANG: Thành đều, không sỏi.
- TIỀN LIỆT TUYẾN: Kích thước bình thường (~ 22 gram), nhu mô đồng nhất.
- Ổ BỤNG: Không có dịch tự do.',
'Hình ảnh Gan nhiễm mỡ độ I.',
'Điều chỉnh chế độ ăn giảm mỡ, hạn chế rượu bia, tăng vận động và xét nghiệm mỡ máu - men gan định kỳ.', 1),

  (3, 'M-TG-BT', 'Tuyến giáp hai thùy bình thường', 'giap bt', 2, '',
'- THÙY PHẢI: Kích thước không to, bờ đều, nhu mô đồng nhất, không thấy nhân hay nang khu trú. Tưới máu nhu mô trên Doppler màu bình thường.
- THÙY TRÁI: Kích thước không to, bờ đều, nhu mô đồng nhất, không thấy nhân hay nang khu trú. Tưới máu nhu mô bình thường.
- EO TUYẾN GIÁP: Mỏng, nhu mô đồng nhất.
- HẠCH CỔ HAI BÊN: Không thấy hạch to bệnh lý dọc bó mạch cảnh hai bên.',
'Hình ảnh siêu âm tuyến giáp hiện tại bình thường (TIRADS 1).',
'Theo dõi định kỳ hằng năm.', 1),

  (4, 'M-TG-TIRADS2', 'Nang keo tuyến giáp lành tính (TIRADS 2)', 'nang giap tirads2', 2, '',
'- THÙY PHẢI: Kích thước bình thường, vùng cực dưới có nang trống âm bờ đều rõ, kích thước ~ 5 x 4 mm, bên trong có chấm tăng âm đuôi sao chổi (keo giáp), không tăng sinh mạch.
- THÙY TRÁI & EO GIÁP: Kích thước và cấu trúc nhu mô đồng nhất, không thấy tổn thương khu trú.
- HẠCH CỔ HAI BÊN: Không thấy hạch bệnh lý.',
'Nang keo nhỏ thùy phải tuyến giáp lành tính (ACR-TIRADS 2).',
'Kiểm tra siêu âm tuyến giáp định kỳ sau 6 - 12 tháng.', 1),

  (5, 'M-VU-BT', 'Tuyến vú hai bên bình thường (BIRADS 1)', 'vu bt birads1', 3, 'Nữ',
'- TUYẾN VÚ PHẢI: Mô tuyến vú phân bố đều theo tuổi, không thấy khối đặc hay nang bất thường, ống tuyến vú không giãn, không thấy vi vôi hóa nghi ngờ.
- TUYẾN VÚ TRÁI: Mô tuyến vú đồng nhất, không thấy tổn thương khu trú, ống tuyến không giãn.
- HỐ NÁCH HAI BÊN: Không thấy hạch to bất thường.',
'Hình ảnh siêu âm tuyến vú hai bên bình thường (BI-RADS 1).',
'Tự khám vú hằng tháng và tầm soát định kỳ mỗi 6 - 12 tháng.', 1),

  (6, 'M-THAI-12T', 'Siêu âm thai đơn sống trong tử cung', 'thai don bt', 4, 'Nữ',
'- Số lượng thai: 01 thai sống trong buồng tử cung.
- Tim thai: Đều rõ, tần số ~ 152 lần/phút. Cử động thai tốt.
- Các chỉ số sinh học thai nhi: BPD, HC, AC, FL tương ứng tuổi thai.
- Nhau thai: Bám mặt sau tử cung, độ trưởng thành độ I, không thấy tụ dịch sau nhau.
- Nước ối: Lượng nước ối bình thường, trong.
- Khảo sát hình thái học sơ bộ: Chưa phát hiện bất thường hình thái trên siêu âm thời điểm hiện tại.',
'Một thai sống trong tử cung phát triển tương đương tuổi thai.',
'Khám thai định kỳ theo lịch hẹn của bác sĩ sản khoa.', 1),

  (7, 'M-MACH-BT', 'Doppler mạch máu chi dưới bình thường', 'doppler chi duoi bt', 5, '',
'- HỆ ĐỘNG MẠCH CHI DƯỚI HAI BÊN (ĐM đùi chung, đùi nông, khoeo, chày trước, chày sau): Thành mạch mềm mại, lòng mạch thông thoáng, không thấy mảng xơ vữa gây hẹp có ý nghĩa huyết động. Phổ Doppler 3 pha chuẩn hai bên.
- HỆ TĨNH MẠCH SÂU HAI BÊN: Ấn xẹp hoàn toàn với đầu dò, lòng mạch thông thoáng, không có huyết khối, phổ dòng chảy biến thiên theo nhịp thở tốt.
- HỆ TĨNH MẠCH NÔNG (TM hiển lớn, hiển bé hai bên): Không giãn, không thấy dòng trào ngược bệnh lý khi làm nghiệm pháp Valsalva.',
'Hệ động - tĩnh mạch chi dưới hai bên hiện tại lưu thông bình thường, không có huyết khối, không suy van tĩnh mạch.',
'Duy trì vận động đều đặn, tái khám khi có triệu chứng đau cách hồi hoặc phù chân.', 1),

  (8, 'M-TIM-BT', 'Siêu âm tim Doppler màu trong giới hạn bình thường', 'tim bt', 6, '',
'- Các buồng tim không giãn. Vách liên thất và thành sau thất trái không dày, vận động đồng bộ.
- Chức năng tâm thu thất trái bảo tồn tốt (EF Simpson ~ 65%).
- Van hai lá, van động mạch chủ, van ba lá, van động mạch phổi thanh mảnh, đóng mở tốt, không hẹp hở bệnh lý.
- Áp lực động mạch phổi ước tính bình thường (PAPs ~ 22 mmHg).
- Vách liên nhĩ, vách liên thất nguyên vẹn.
- Màng ngoài tim không có dịch.',
'Hình ảnh siêu âm tim - Doppler màu hiện tại trong giới hạn bình thường, chức năng tâm thu thất trái tốt (EF ~ 65%).',
'Theo dõi sức khỏe tim mạch định kỳ.', 1)
ON DUPLICATE KEY UPDATE
  `template_name` = VALUES(`template_name`),
  `findings_content` = VALUES(`findings_content`),
  `conclusion_content` = VALUES(`conclusion_content`);

-- Cập nhật liên kết default_template_id sau khi tạo mẫu
UPDATE `ultrasound_services` SET `default_template_id` = 1 WHERE `id` = 1;
UPDATE `ultrasound_services` SET `default_template_id` = 3 WHERE `id` = 2;
UPDATE `ultrasound_services` SET `default_template_id` = 5 WHERE `id` = 3;
UPDATE `ultrasound_services` SET `default_template_id` = 6 WHERE `id` = 4;
UPDATE `ultrasound_services` SET `default_template_id` = 7 WHERE `id` = 5;
UPDATE `ultrasound_services` SET `default_template_id` = 8 WHERE `id` = 6;

-- 4. Khai báo phiên bản hiện hành 1.3.0 trên Server
INSERT INTO `app_versions`
  (`version_number`, `is_mandatory`, `min_supported_version`, `download_url`, `sha256_checksum`, `release_notes`, `is_active`)
VALUES
  ('1.3.0', 1, '1.3.0', 'https://updates.example-clinic.vn/qasoft/QASoft_v1.3.0_Update.zip', '',
   '- Phát hành phiên bản 1.3.0: Kiến trúc Hybrid Storage (Text trên MySQL + Hình ảnh & PDF tự sinh thư mục tại Local).\n- Hỗ trợ Report đôi (.rdl) 2 ảnh và 4 ảnh.\n- Tích hợp tự sinh Mã bệnh nhân theo tham số và cơ chế Force Auto-Update.', 1)
ON DUPLICATE KEY UPDATE
  `release_notes` = VALUES(`release_notes`);
