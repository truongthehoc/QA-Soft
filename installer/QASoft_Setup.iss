; ============================================================================
; BỘ CÀI ĐẶT CHUẨN WINDOWS (INNO SETUP 6+) - QA-SOFT SIÊU ÂM v1.3.0
; Biên dịch bằng Inno Setup Compiler (ISCC.exe installer\QASoft_Setup.iss)
; sau khi chạy scripts\publish-win-x64.ps1
; ============================================================================

#define MyAppName "QA-Soft Chẩn Đoán Hình Ảnh (Siêu Âm)"
#define MyAppVersion "1.3.0"
#define MyAppPublisher "QA-Soft Medical Systems"
#define MyAppExeName "QASoft.Ultrasound.exe"

[Setup]
AppId={{8E942A1B-6D23-4C91-9A5E-7C18B4D20130}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\QASoft\Ultrasound
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
OutputDir=..\artifacts\installer
OutputBaseFilename=QASoft_Ultrasound_Setup_v{#MyAppVersion}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Tạo biểu tượng ngoài màn hình nền (Desktop)"; GroupDescription: "Biểu tượng nhanh:"

[Dirs]
Name: "{app}\Reports"; Permissions: users-modify

[Files]
; Ghi đè các tệp chương trình thực thi & thư viện (trừ thư mục Reports tùy biến)
Source: "..\publish\win-x64\*"; DestDir: "{app}"; Excludes: "Reports\*.rdl,appsettings.local.json"; Flags: ignoreversion recursesubdirs createallsubdirs

; Chỉ chép các tệp mẫu .rdl mặc định nếu tại máy phòng khám CHƯA có sẵn tệp trùng tên (bảo vệ bố cục phòng khám đã tùy chỉnh)
Source: "..\publish\win-x64\Reports\*.rdl"; DestDir: "{app}\Reports"; Flags: onlyifdoesntexist uninsneveruninstall

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Khởi chạy {#MyAppName}"; Flags: nowait postinstall skipifsilent
