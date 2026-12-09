# QA-SOFT: Phần mềm Chẩn đoán Hình ảnh (Module Siêu âm) — v1.3.0

Ứng dụng Windows Desktop (`.exe` / C# .NET 8 WinForms) quản lý quy trình khám siêu âm khép kín cho phòng khám độc lập theo kiến trúc **Lưu trữ kết hợp (Hybrid Storage)**:
- **MySQL Server (VPS / Hosting / Local Server):** Chỉ lưu dữ liệu hành chính bệnh nhân, danh mục dịch vụ, thư viện mẫu mô tả, thông tin quản lý phiên bản và nội dung kết quả siêu âm dạng **Văn bản (Text)** cùng đường dẫn tương đối tham chiếu — **tuyệt đối không lưu ảnh gốc BLOB/Base64** trên MySQL.
- **Local Storage (Tại máy cài đặt):** Lưu các tệp mẫu **Report đôi (`.rdl`)**, cấu hình mã hóa AES-256 và **tự động khởi tạo cây thư mục phân cấp (Auto-create directory)** để lưu bộ hình ảnh siêu âm sắc nét (2–4 ảnh) kèm tệp PDF báo cáo hoàn chỉnh của từng ca khám.

---

## 1. Cấu trúc Dự án

```text
QA-Soft/
├── QA-Soft.sln                         # Solution .NET 8
├── database/
│   ├── 01_schema.sql                   # Cấu trúc 8 bảng MySQL chuẩn Hybrid Storage (UTF8MB4)
│   └── 02_seed_data.sql                # Dữ liệu khởi tạo dịch vụ & thư viện mẫu mô tả tiếng Việt
├── src/
│   ├── QASoft.Core/                    # Thư viện nghiệp vụ lõi, Dapper MySQL, HybridStorage, RDL->PDF
│   ├── QASoft.WinForms/                # Ứng dụng Windows Desktop chính (QASoft.Ultrasound.exe)
│   │   └── Reports/
│   │       ├── SieuAmDoi_2Anh.rdl      # Mẫu Report đôi 2 khung ảnh siêu âm (A4 ngang)
│   │       └── SieuAmDoi_4Anh.rdl      # Mẫu Report đôi 4 khung ảnh lưới 2x2 (A4 ngang)
│   └── QASoft.Updater/                 # Trình cập nhật độc lập (QASoft.Updater.exe) bảo toàn cấu hình & .rdl
├── tests/
│   └── QASoft.Tests/                   # Bộ kiểm thử tự động xUnit (sinh mã, lưu trữ Local, RDL->PDF, Updater)
├── installer/
│   ├── QASoft_Setup.nsi                # Kịch bản đóng gói bộ cài Windows (.exe) đa nền tảng bằng NSIS 3 Unicode
│   ├── QASoft_Setup.iss                # Kịch bản đóng gói bộ cài Windows (.exe) thay thế bằng Inno Setup 6
│   └── version.sample.json             # Mẫu tệp manifest kiểm tra Force Auto-Update trên Hosting
└── scripts/
    ├── publish-win-x64.ps1             # Script xuất bản .exe & gói ZIP cập nhật kèm mã SHA-256 (Windows)
    └── publish-win-x64.sh              # Script cross-compile xuất bản .exe win-x64 (Linux / CI)
```

---

## 2. Tính năng Nghiệp vụ Đã Hiện thực (Theo Đặc tả v1.3)

### 2.1. Phân hệ Danh mục & Sinh mã tự động
- **Danh mục Bệnh nhân (`patients`):**
  - Chuẩn hóa định dạng Họ và tên tiếng Việt tự động.
  - Hỗ trợ nhập đầy đủ Ngày/tháng/năm sinh hoặc chỉ nhập Năm sinh, tự động tính tuổi lâm sàng hiển thị trên phiếu (tự tính theo *ngày/tháng tuổi* đối với trẻ nhỏ < 24 tháng).
  - **Cơ chế tự sinh Mã bệnh nhân theo tham số** (Tiền tố `SA`/`BN`, định dạng thời gian `NONE`/`YY`/`YYMM`/`YYMMDD`, ký tự phân cách, độ dài số tự tăng 3–8 chữ số, cơ chế reset `Liên tục` / `Theo ngày` / `Theo tháng` / `Theo năm` sử dụng khóa nguyên tử `code_sequences` trên MySQL) kèm khung **Xem trước (Live Preview)**.
  - **Xem lại lịch sử thông minh:** Tìm tức thì theo Mã BN / Họ tên / SĐT; chọn lần khám cũ sẽ nạp văn bản từ MySQL và tự động ánh xạ cây thư mục Local để hiển thị lại đầy đủ hình ảnh siêu âm hoặc mở ngay tệp PDF đã lưu.
- **Danh mục Dịch vụ Siêu âm (`ultrasound_services`):** Liên kết sẵn mẫu mô tả mặc định và tệp `.rdl` tương ứng.
- **Danh mục Mô tả (`description_templates`):** Thêm, sửa, **Nhân bản mẫu**, tìm theo từ khóa gợi nhớ hoặc **Lưu trực tiếp nội dung vừa soạn trên màn hình khám thành mẫu mới (`F6`)**.

### 2.2. Màn hình Làm việc Khép kín & Hệ thống Phím tắt Bác sĩ
- `F1`: Tiếp nhận Bệnh nhân mới
- `F2`: Lưu kết quả đồng bộ (Ghi Text lên MySQL + Tự động tạo cây thư mục Local + Sao lưu 2–4 ảnh + Xuất lưu PDF)
- `F3`: Tìm kiếm tức thì Bệnh nhân
- `F4`: Mở thư viện chọn nhanh Mẫu mô tả
- `F5`: Xem trước & In phiếu **Report đôi (`.rdl`)**
- `F6`: Lưu nội dung đang soạn thành Mẫu mô tả mới
- `F9`: Mở màn hình Cấu hình & Tham số hệ thống

### 2.3. Hệ thống Báo cáo & In ấn Report đôi (`.rdl`)
- Lưu trực tiếp tại thư mục `\Reports\` cạnh tệp `.exe`.
- Phòng khám có thể mở bằng **Microsoft Report Builder** hoặc trình sửa XML để đổi bố cục, phông chữ, logo, tiêu đề hoặc khung ảnh mà **không cần biên dịch lại phần mềm** (hỗ trợ nút **Nạp lại mẫu `.rdl`** ngay trên cửa sổ Preview).
- Hình ảnh truyền động qua tham số `External` URI (`file:///...`) từ Local Storage với chế độ `FitProportional` giữ nguyên tỷ lệ khung hình siêu âm sắc nét.

### 2.4. Cảnh báo & Bắt buộc Cập nhật (Force Auto-Update)
- Đối chiếu phiên bản ngay khi khởi động (và kiểm tra định kỳ khi đang chạy) từ bảng `app_versions` trên MySQL và/hoặc URL `version.json` trên Hosting.
- Khi có bản cập nhật bắt buộc (`is_mandatory = 1`), hộp thoại cảnh báo chặn truy cập vào phiên bản cũ, hiển thị Release Notes, tải gói `.zip` kèm kiểm tra mã băm `SHA-256`, tự đóng ứng dụng chính và gọi `QASoft.Updater.exe` ghi đè tệp chương trình mới trong khi **giữ nguyên 100% cấu hình kết nối MySQL, các tệp mẫu `.rdl` đã tùy biến của phòng khám và dữ liệu ảnh Local**, sau đó tự khởi động lại phần mềm.

---

## 3. Hướng dẫn Cài đặt & Đóng gói Bộ cài Windows (`.exe`)

### 3.1. Khởi tạo Cơ sở dữ liệu MySQL
- **Cách 1 (Trực tiếp trên giao diện phần mềm):** Mở ứng dụng lần đầu ➔ Nhập Host/IP, Port, Tên DB, User, Password tại Tab **1. Kết nối MySQL** ➔ Bấm nút **"Khởi tạo cấu trúc CSDL & Mẫu"**.
- **Cách 2 (Chạy script SQL thủ công trên VPS/Hosting):**
  ```bash
  mysql -u root -p < database/01_schema.sql
  mysql -u root -p < database/02_seed_data.sql
  ```

### 3.2. Biên dịch & Xuất bản Tệp `.exe` Windows (64-bit)
Trên Windows PowerShell (cần cài .NET 8 SDK):
```powershell
.\scripts\publish-win-x64.ps1 -Version "1.3.0" -SelfContained
```
Hoặc cross-compile từ Linux / CI:
```bash
chmod +x scripts/publish-win-x64.sh
./scripts/publish-win-x64.sh 1.3.0 false
```
Sau khi chạy xong:
- Thư mục `publish/win-x64/` chứa trọn bộ `QASoft.Ultrasound.exe`, `QASoft.Updater.exe` và thư mục `Reports\*.rdl`.
- Thư mục `artifacts/` chứa gói `QASoft_Update_v1.3.0.zip` kèm mã `SHA-256` để đưa lên Hosting phục vụ Auto-Update.
- Mở `installer/QASoft_Setup.iss` bằng **Inno Setup Compiler** để xuất tệp cài đặt chuẩn Windows `QASoft_Ultrasound_Setup_v1.3.0.exe`.
