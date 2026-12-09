# TÀI LIỆU ĐẶC TẢ PHẦN MỀM CHẨN ĐOÁN HÌNH ẢNH (MODULE SIÊU ÂM)

**Phiên bản:** 1.3  
**Mô hình triển khai:** Phòng khám siêu âm đơn lẻ (Single-clinic)  
**Nền tảng:** Ứng dụng Desktop Windows (`.exe` / Bộ cài đặt chuẩn Windows)

## 1. TỔNG QUAN & KIẾN TRÚC LƯU TRỮ KẾT HỢP (HYBRID STORAGE)

### 1.1. Mục tiêu
Xây dựng ứng dụng quản lý quy trình khám siêu âm khép kín cho phòng khám độc lập, tập trung vào tốc độ thao tác nhanh cho bác sĩ, chuẩn hóa nội dung kết quả, tối ưu chi phí/dung lượng lưu trữ máy chủ và đảm bảo khả năng xem lại hồ sơ đầy đủ hình ảnh một cách tức thì.

### 1.2. Kiến trúc lưu trữ & Triển khai
- **Ứng dụng Client (Windows App):** C# .NET 8 WinForms (`QASoft.Ultrasound.exe`), giao diện trực quan, hỗ trợ thao tác phím tắt (`F1`–`F9`) và tích hợp cơ chế kiểm tra/cập nhật phiên bản tự động (`QASoft.Updater.exe`).
- **Cơ sở dữ liệu từ xa (MySQL trên VPS / Hosting / Local Server):** Chỉ lưu dữ liệu hành chính bệnh nhân, danh mục hệ thống, thông tin quản lý phiên bản ứng dụng và nội dung kết quả siêu âm dạng văn bản (Text) cùng mã định danh/đường dẫn tương đối tham chiếu. Không lưu tệp hình ảnh gốc (BLOB/Base64).
- **Lưu trữ cục bộ tại máy cài đặt (Local Storage) & Tự động tạo thư mục:**
  - Lưu trữ các tệp mẫu báo cáo (`.rdl`) tại `\Reports\` và cấu hình hệ thống mã hóa tại `%LocalAppData%\QASoft\appsettings.local.json`.
  - Tự động lưu bản sao kết quả đầy đủ (gồm bộ ảnh gốc 2–4 ảnh và tệp PDF báo cáo hoàn chỉnh).
  - Tự động kiểm tra và khởi tạo đầy đủ cây thư mục gốc & thư mục con theo quy tắc tham số (`{RootPath}\{Year}\{Month}\{Day}\{PatientCode}_{VisitCode}\`) trước khi ghi tệp.

## 2. SƠ ĐỒ LUỒNG DỮ LIỆU HYBRID STORAGE

```mermaid
flowchart LR
    Doc["Bác sĩ Siêu âm\n(QASoft.Ultrasound.exe)"]
    Cap["Máy Siêu âm / Capture\n(2 - 4 ảnh gốc)"]
    MySQL[("MySQL Server\n(VPS / Hosting / Local)\nChỉ lưu Text + Đường dẫn tương đối")]
    Local["Local Storage\n(Auto-create Folder)\nẢnh gốc + PDF + Mẫu .rdl"]
    Printer["ReportViewer (.rdl)\nIn trực tiếp / Xuất PDF"]

    Cap -->|"Chọn ảnh / Kéo thả"| Doc
    Doc -->|"1. Ghi Text & Metadata"| MySQL
    Doc -->|"2. Tự sinh cây thư mục\n& sao lưu Ảnh + PDF"| Local
    MySQL -->|"Tải nội dung mô tả cũ"| Doc
    Local -->|"Ánh xạ tức thì bộ ảnh sắc nét"| Doc
    Doc -->|"Truyền tham số Text + URI Ảnh"| Printer
```
