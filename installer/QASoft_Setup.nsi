; ============================================================================
; BỘ CÀI ĐẶT CHUẨN WINDOWS (.EXE) - NSIS 3 UNICODE MODERN UI
; QA-SOFT CHẨN ĐOÁN HÌNH ẢNH (MODULE SIÊU ÂM) v1.3.0
; Biên dịch trên cả Windows hoặc Linux: makensis installer/QASoft_Setup.nsi
; ============================================================================

Unicode True
!include "MUI2.nsh"
!include "x64.nsh"

!define APP_NAME "QA-Soft Siêu Âm"
!define APP_FULL_NAME "QA-Soft Chẩn Đoán Hình Ảnh (Module Siêu Âm)"
!define APP_VERSION "1.3.0"
!define APP_PUBLISHER "QA-Soft Medical Systems"
!define APP_EXE "QASoft.Ultrasound.exe"
!define UNINSTALL_REG_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\QASoftUltrasound"

!ifndef PUBLISH_SOURCE
  !define PUBLISH_SOURCE "../publish/win-x64"
!endif
!ifndef OUT_EXE
  !define OUT_EXE "../artifacts/QASoft_Ultrasound_Setup_v${APP_VERSION}.exe"
!endif

Name "${APP_FULL_NAME} v${APP_VERSION}"
OutFile "${OUT_EXE}"
InstallDir "$PROGRAMFILES64\QASoft\Ultrasound"
InstallDirRegKey HKLM "${UNINSTALL_REG_KEY}" "InstallLocation"
RequestExecutionLevel admin
SetCompressor /SOLID lzma

!define MUI_ABORTWARNING
!define MUI_FINISHPAGE_RUN "$INSTDIR\${APP_EXE}"
!define MUI_FINISHPAGE_RUN_TEXT "Khởi chạy ${APP_FULL_NAME} ngay sau khi đóng"

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "Vietnamese"
!insertmacro MUI_LANGUAGE "English"

Function .onInit
  ${If} ${RunningX64}
    SetRegView 64
  ${EndIf}
FunctionEnd

Section "Cài đặt Phần mềm Chính" SecMain
  SectionIn RO

  SetOutPath "$INSTDIR"
  SetOverwrite on

  ; Sao chép toàn bộ tệp chương trình
  ; Ngoại trừ thư mục Reports và tệp cấu hình cục bộ để bảo toàn tùy biến của phòng khám
  File /r /x "Reports" /x "appsettings.local.json" "${PUBLISH_SOURCE}/*"

  ; Tạo thư mục Reports và CHỈ chép mẫu .rdl mặc định nếu máy phòng khám chưa có tệp trùng tên
  CreateDirectory "$INSTDIR\Reports"
  SetOutPath "$INSTDIR\Reports"
  SetOverwrite off
  File "${PUBLISH_SOURCE}/Reports/*.rdl"
  SetOverwrite on

  SetOutPath "$INSTDIR"
  WriteUninstaller "$INSTDIR\Uninstall.exe"

  ; Tạo lối tắt Start Menu & Desktop
  CreateDirectory "$SMPROGRAMS\${APP_NAME}"
  CreateShortcut "$SMPROGRAMS\${APP_NAME}\${APP_FULL_NAME}.lnk" "$INSTDIR\${APP_EXE}" "" "$INSTDIR\${APP_EXE}" 0
  CreateShortcut "$SMPROGRAMS\${APP_NAME}\Gỡ cài đặt ${APP_NAME}.lnk" "$INSTDIR\Uninstall.exe"
  CreateShortcut "$DESKTOP\${APP_NAME}.lnk" "$INSTDIR\${APP_EXE}" "" "$INSTDIR\${APP_EXE}" 0

  ; Đăng ký thông tin vào Control Panel -> Programs and Features của Windows
  WriteRegStr HKLM "${UNINSTALL_REG_KEY}" "DisplayName" "${APP_FULL_NAME}"
  WriteRegStr HKLM "${UNINSTALL_REG_KEY}" "DisplayVersion" "${APP_VERSION}"
  WriteRegStr HKLM "${UNINSTALL_REG_KEY}" "Publisher" "${APP_PUBLISHER}"
  WriteRegStr HKLM "${UNINSTALL_REG_KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKLM "${UNINSTALL_REG_KEY}" "DisplayIcon" "$INSTDIR\${APP_EXE}"
  WriteRegStr HKLM "${UNINSTALL_REG_KEY}" "UninstallString" "$\"$INSTDIR\Uninstall.exe$\""
  WriteRegDWORD HKLM "${UNINSTALL_REG_KEY}" "NoModify" 1
  WriteRegDWORD HKLM "${UNINSTALL_REG_KEY}" "NoRepair" 1
SectionEnd

Section "Uninstall"
  ${If} ${RunningX64}
    SetRegView 64
  ${EndIf}

  Delete "$DESKTOP\${APP_NAME}.lnk"
  RMDir /r "$SMPROGRAMS\${APP_NAME}"

  ; Xóa tệp thực thi nhưng giữ lại thư mục Reports nếu phòng khám đã tùy chỉnh mẫu .rdl
  Delete "$INSTDIR\*.exe"
  Delete "$INSTDIR\*.dll"
  Delete "$INSTDIR\*.json"
  Delete "$INSTDIR\*.pdb"
  RMDir /r "$INSTDIR\runtimes"
  RMDir "$INSTDIR"

  DeleteRegKey HKLM "${UNINSTALL_REG_KEY}"
SectionEnd
