using System.Drawing;
using System.Windows.Forms;
using QASoft.Core.Data;
using QASoft.Core.Models;
using QASoft.Core.Services;
using QASoft.WinForms.Infrastructure;

namespace QASoft.WinForms.Forms;

/// <summary>
/// Màn hình Cấu hình &amp; Tham số hệ thống (Mục 4.2):
/// 1. Kết nối MySQL (VPS / Hosting / Local) + Khởi tạo CSDL tự động
/// 2. Thư mục lưu trữ Local &amp; Quy tắc tự sinh Folder (Auto-create directory)
/// 3. Quy tắc sinh Mã bệnh nhân kèm Xem trước trực tiếp (Live Preview)
/// 4. Thông tin Phòng khám &amp; Logo hiển thị lên báo cáo .rdl
/// 5. Cấu hình kiểm tra &amp; cập nhật phiên bản tự động
/// </summary>
public sealed class FrmSystemSettings : Form
{
    private readonly AppRuntime _runtime;

    // Tab 1: MySQL
    private TextBox _txtHost = null!;
    private NumericUpDown _numPort = null!;
    private TextBox _txtDatabase = null!;
    private TextBox _txtUser = null!;
    private TextBox _txtPassword = null!;
    private ComboBox _cboSslMode = null!;
    private Label _lblDbStatus = null!;

    // Tab 2: Local Storage & Auto-create folder
    private TextBox _txtRootPath = null!;
    private ComboBox _cboFolderPattern = null!;
    private Label _lblFolderPreview = null!;
    private CheckBox _chkAutoCreateDir = null!;
    private CheckBox _chkAutoExportPdf = null!;
    private TextBox _txtReportsFolder = null!;
    private TextBox _txtCaptureFolder = null!;

    // Tab 3: Patient Code Rule
    private TextBox _txtPrefix = null!;
    private ComboBox _cboDateFormat = null!;
    private TextBox _txtSeparator = null!;
    private NumericUpDown _numSeqLength = null!;
    private ComboBox _cboResetPolicy = null!;
    private Label _lblCodePreview = null!;

    // Tab 4: Clinic Info
    private TextBox _txtClinicName = null!;
    private TextBox _txtDoctorName = null!;
    private TextBox _txtClinicAddress = null!;
    private TextBox _txtClinicPhone = null!;
    private TextBox _txtLogoPath = null!;
    private PictureBox _picLogoPreview = null!;

    // Tab 5: Auto-Update
    private CheckBox _chkUpdateViaMySql = null!;
    private TextBox _txtManifestUrl = null!;
    private NumericUpDown _numCheckMinutes = null!;

    public FrmSystemSettings(AppRuntime runtime)
    {
        _runtime = runtime;

        Text = "Cấu hình & Tham số Hệ thống - QA-Soft Siêu âm v1.3";
        Size = new Size(760, 560);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = UiTheme.SurfaceLight;
        Font = UiTheme.FontRegular;

        var tabControl = new TabControl
        {
            Dock = DockStyle.Fill,
            Padding = new Point(12, 6)
        };

        tabControl.TabPages.Add(BuildMySqlTab());
        tabControl.TabPages.Add(BuildLocalStorageTab());
        tabControl.TabPages.Add(BuildPatientCodeTab());
        tabControl.TabPages.Add(BuildClinicInfoTab());
        tabControl.TabPages.Add(BuildUpdateTab());

        var bottomBar = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 56,
            BackColor = Color.White,
            Padding = new Padding(16, 10, 16, 10)
        };

        var btnSave = UiTheme.CreateActionButton("Lưu toàn bộ cấu hình", UiTheme.PrimaryDark, 190, 36);
        btnSave.Location = new Point(390, 10);
        btnSave.Click += async (_, _) => await SaveSettingsAsync();

        var btnCancel = UiTheme.CreateSecondaryButton("Đóng", 130, 36);
        btnCancel.Location = new Point(595, 10);
        btnCancel.Click += (_, _) => Close();

        bottomBar.Controls.Add(btnSave);
        bottomBar.Controls.Add(btnCancel);

        var container = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10, 10, 10, 4) };
        container.Controls.Add(tabControl);

        Controls.Add(container);
        Controls.Add(bottomBar);

        LoadCurrentConfigIntoControls();
    }

    private TabPage BuildMySqlTab()
    {
        var page = new TabPage("1. Kết nối MySQL") { BackColor = Color.White, Padding = new Padding(18) };

        int y = 18;
        AddLabel(page, "Máy chủ MySQL (Host / IP VPS):", 20, y);
        _txtHost = AddTextBox(page, 250, y, 280);
        AddLabel(page, "Port:", 545, y);
        _numPort = new NumericUpDown { Location = new Point(590, y - 2), Size = new Size(95, 28), Minimum = 1, Maximum = 65535, Value = 3306 };
        page.Controls.Add(_numPort);

        y += 42;
        AddLabel(page, "Tên Cơ sở dữ liệu (Database):", 20, y);
        _txtDatabase = AddTextBox(page, 250, y, 435);

        y += 42;
        AddLabel(page, "Tài khoản (Username):", 20, y);
        _txtUser = AddTextBox(page, 250, y, 435);

        y += 42;
        AddLabel(page, "Mật khẩu (Mã hóa AES-256):", 20, y);
        _txtPassword = AddTextBox(page, 250, y, 435);
        _txtPassword.UseSystemPasswordChar = true;

        y += 42;
        AddLabel(page, "Chế độ bảo mật SSL:", 20, y);
        _cboSslMode = new ComboBox
        {
            Location = new Point(250, y - 2),
            Size = new Size(220, 28),
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        _cboSslMode.Items.AddRange(new object[] { "Preferred", "None", "Required" });
        page.Controls.Add(_cboSslMode);

        y += 48;
        var btnTest = UiTheme.CreateActionButton("Kiểm tra kết nối", UiTheme.PrimaryAccent, 180, 36);
        btnTest.Location = new Point(250, y);
        btnTest.Click += async (_, _) => await TestMySqlConnectionAsync();

        var btnInitDb = UiTheme.CreateActionButton("Khởi tạo cấu trúc CSDL & Mẫu", UiTheme.SuccessGreen, 245, 36);
        btnInitDb.Location = new Point(440, y);
        btnInitDb.Click += async (_, _) => await InitializeSchemaAsync();

        page.Controls.Add(btnTest);
        page.Controls.Add(btnInitDb);

        y += 52;
        _lblDbStatus = new Label
        {
            Location = new Point(20, y),
            Size = new Size(665, 65),
            ForeColor = UiTheme.TextMuted,
            Text = "Lưu ý: CSDL MySQL chỉ lưu dữ liệu hành chính và văn bản kết quả siêu âm (không lưu ảnh BLOB)."
        };
        page.Controls.Add(_lblDbStatus);

        return page;
    }

    private TabPage BuildLocalStorageTab()
    {
        var page = new TabPage("2. Lưu trữ Local & Folder") { BackColor = Color.White, Padding = new Padding(18) };
        int y = 18;

        AddLabel(page, "Thư mục gốc lưu ảnh & PDF:", 20, y);
        _txtRootPath = AddTextBox(page, 245, y, 360);
        _txtRootPath.TextChanged += (_, _) => RefreshFolderPreview();
        var btnBrowseRoot = UiTheme.CreateSecondaryButton("Chọn...", 75, 28);
        btnBrowseRoot.Location = new Point(612, y - 2);
        btnBrowseRoot.Click += (_, _) => BrowseFolder(_txtRootPath);
        page.Controls.Add(btnBrowseRoot);

        y += 42;
        AddLabel(page, "Quy tắc phân cấp thư mục con:", 20, y);
        _cboFolderPattern = new ComboBox
        {
            Location = new Point(245, y - 2),
            Size = new Size(442, 28),
            DropDownStyle = ComboBoxStyle.DropDown
        };
        _cboFolderPattern.Items.AddRange(new object[]
        {
            @"{Year}\{Month}\{Day}\{PatientCode}_{VisitCode}",
            @"{YYYY}\{MM}\{MaBenhNhan}_{MaPhieu}",
            @"{Year}\{Month}\{PatientCode}\{VisitCode}",
            @"{Year}\{PatientCode}"
        });
        _cboFolderPattern.TextChanged += (_, _) => RefreshFolderPreview();
        page.Controls.Add(_cboFolderPattern);

        y += 38;
        _lblFolderPreview = new Label
        {
            Location = new Point(245, y),
            Size = new Size(445, 36),
            ForeColor = UiTheme.PrimaryDark,
            Font = UiTheme.FontBold
        };
        page.Controls.Add(_lblFolderPreview);

        y += 42;
        _chkAutoCreateDir = new CheckBox
        {
            Text = "Tự động kiểm tra và tạo đầy đủ cây thư mục nếu chưa tồn tại (Auto-create directory)",
            Location = new Point(245, y),
            Size = new Size(455, 26),
            Checked = true,
            Font = UiTheme.FontBold
        };
        page.Controls.Add(_chkAutoCreateDir);

        y += 32;
        _chkAutoExportPdf = new CheckBox
        {
            Text = "Tự động xuất kèm 01 tệp PDF báo cáo hoàn chỉnh lưu vào thư mục Local của ca khám",
            Location = new Point(245, y),
            Size = new Size(455, 26),
            Checked = true
        };
        page.Controls.Add(_chkAutoExportPdf);

        y += 42;
        AddLabel(page, "Thư mục tệp mẫu báo cáo (.rdl):", 20, y);
        _txtReportsFolder = AddTextBox(page, 245, y, 360);
        var btnBrowseRdl = UiTheme.CreateSecondaryButton("Chọn...", 75, 28);
        btnBrowseRdl.Location = new Point(612, y - 2);
        btnBrowseRdl.Click += (_, _) => BrowseFolder(_txtReportsFolder);
        page.Controls.Add(btnBrowseRdl);

        y += 42;
        AddLabel(page, "Thư mục lấy ảnh máy siêu âm:", 20, y);
        _txtCaptureFolder = AddTextBox(page, 245, y, 360);
        var btnBrowseCap = UiTheme.CreateSecondaryButton("Chọn...", 75, 28);
        btnBrowseCap.Location = new Point(612, y - 2);
        btnBrowseCap.Click += (_, _) => BrowseFolder(_txtCaptureFolder);
        page.Controls.Add(btnBrowseCap);

        return page;
    }

    private TabPage BuildPatientCodeTab()
    {
        var page = new TabPage("3. Quy tắc Mã Bệnh nhân") { BackColor = Color.White, Padding = new Padding(18) };
        int y = 20;

        AddLabel(page, "Tiền tố cố định (Prefix - VD: SA, BN):", 20, y);
        _txtPrefix = AddTextBox(page, 280, y, 160);
        _txtPrefix.TextChanged += (_, _) => RefreshCodePreview();

        y += 42;
        AddLabel(page, "Định dạng thời gian đi kèm:", 20, y);
        _cboDateFormat = new ComboBox
        {
            Location = new Point(280, y - 2),
            Size = new Size(280, 28),
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        _cboDateFormat.Items.AddRange(new object[]
        {
            "NONE - Không chèn thời gian",
            "YY - Theo năm 2 chữ số (VD: 26)",
            "YYMM - Theo năm-tháng (VD: 2612)",
            "YYMMDD - Theo năm-tháng-ngày (VD: 261209)"
        });
        _cboDateFormat.SelectedIndexChanged += (_, _) => RefreshCodePreview();
        page.Controls.Add(_cboDateFormat);

        y += 42;
        AddLabel(page, "Ký tự ngăn cách (VD: - hoặc để trống):", 20, y);
        _txtSeparator = AddTextBox(page, 280, y, 100);
        _txtSeparator.TextChanged += (_, _) => RefreshCodePreview();

        y += 42;
        AddLabel(page, "Độ dài phần số tự tăng (chữ số):", 20, y);
        _numSeqLength = new NumericUpDown
        {
            Location = new Point(280, y - 2),
            Size = new Size(100, 28),
            Minimum = 3,
            Maximum = 8,
            Value = 4
        };
        _numSeqLength.ValueChanged += (_, _) => RefreshCodePreview();
        page.Controls.Add(_numSeqLength);

        y += 42;
        AddLabel(page, "Cơ chế reset số thứ tự về 1:", 20, y);
        _cboResetPolicy = new ComboBox
        {
            Location = new Point(280, y - 2),
            Size = new Size(280, 28),
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        _cboResetPolicy.Items.AddRange(new object[]
        {
            "NEVER - Liên tục không reset",
            "DAILY - Reset theo ngày",
            "MONTHLY - Reset theo tháng",
            "YEARLY - Reset theo năm"
        });
        _cboResetPolicy.SelectedIndexChanged += (_, _) => RefreshCodePreview();
        page.Controls.Add(_cboResetPolicy);

        y += 56;
        var previewCard = new Panel
        {
            Location = new Point(20, y),
            Size = new Size(665, 84),
            BackColor = Color.FromArgb(240, 249, 255),
            BorderStyle = BorderStyle.FixedSingle
        };
        var lblPrevCaption = new Label
        {
            Text = "XEM TRƯỚC ĐỊNH DẠNG MÃ BỆNH NHÂN SẼ SINH RA (PREVIEW):",
            Font = UiTheme.FontBold,
            ForeColor = UiTheme.TextMuted,
            Location = new Point(16, 12),
            AutoSize = true
        };
        _lblCodePreview = new Label
        {
            Text = "SA2612-0001",
            Font = new Font("Consolas", 18f, FontStyle.Bold),
            ForeColor = UiTheme.PrimaryDark,
            Location = new Point(16, 36),
            AutoSize = true
        };
        previewCard.Controls.Add(lblPrevCaption);
        previewCard.Controls.Add(_lblCodePreview);
        page.Controls.Add(previewCard);

        return page;
    }

    private TabPage BuildClinicInfoTab()
    {
        var page = new TabPage("4. Thông tin Phòng khám") { BackColor = Color.White, Padding = new Padding(18) };
        int y = 20;

        AddLabel(page, "Tên Phòng khám (Tiêu đề báo cáo):", 20, y);
        _txtClinicName = AddTextBox(page, 255, y, 430);

        y += 42;
        AddLabel(page, "Bác sĩ phụ trách mặc định:", 20, y);
        _txtDoctorName = AddTextBox(page, 255, y, 430);

        y += 42;
        AddLabel(page, "Địa chỉ Phòng khám:", 20, y);
        _txtClinicAddress = AddTextBox(page, 255, y, 430);

        y += 42;
        AddLabel(page, "Số điện thoại liên hệ:", 20, y);
        _txtClinicPhone = AddTextBox(page, 255, y, 430);

        y += 42;
        AddLabel(page, "Tệp ảnh Logo Phòng khám:", 20, y);
        _txtLogoPath = AddTextBox(page, 255, y, 350);
        var btnBrowseLogo = UiTheme.CreateSecondaryButton("Chọn ảnh", 75, 28);
        btnBrowseLogo.Location = new Point(612, y - 2);
        btnBrowseLogo.Click += (_, _) =>
        {
            using var ofd = new OpenFileDialog
            {
                Title = "Chọn ảnh Logo phòng khám",
                Filter = "Tệp hình ảnh (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp"
            };
            if (ofd.ShowDialog(this) == DialogResult.OK)
            {
                _txtLogoPath.Text = ofd.FileName;
                LoadLogoPreview(ofd.FileName);
            }
        };
        page.Controls.Add(btnBrowseLogo);

        y += 42;
        _picLogoPreview = new PictureBox
        {
            Location = new Point(255, y),
            Size = new Size(120, 100),
            BorderStyle = BorderStyle.FixedSingle,
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = UiTheme.SurfaceLight
        };
        page.Controls.Add(_picLogoPreview);

        return page;
    }

    private TabPage BuildUpdateTab()
    {
        var page = new TabPage("5. Cập nhật Phiên bản") { BackColor = Color.White, Padding = new Padding(18) };
        int y = 24;

        var lblCurrent = new Label
        {
            Text = $"Phiên bản hiện tại trên máy trạm: v{VersionCheckerService.GetCurrentClientVersion()}",
            Font = UiTheme.FontHeader,
            ForeColor = UiTheme.PrimaryDark,
            Location = new Point(20, y),
            AutoSize = true
        };
        page.Controls.Add(lblCurrent);

        y += 44;
        _chkUpdateViaMySql = new CheckBox
        {
            Text = "Kiểm tra phiên bản mới từ bảng `app_versions` trên MySQL Server",
            Location = new Point(20, y),
            Size = new Size(520, 28),
            Checked = true,
            Font = UiTheme.FontBold
        };
        page.Controls.Add(_chkUpdateViaMySql);

        y += 42;
        AddLabel(page, "URL / Đường dẫn tệp version.json:", 20, y);
        _txtManifestUrl = AddTextBox(page, 255, y, 430);

        y += 42;
        AddLabel(page, "Chu kỳ kiểm tra tự động (phút):", 20, y);
        _numCheckMinutes = new NumericUpDown
        {
            Location = new Point(255, y - 2),
            Size = new Size(100, 28),
            Minimum = 5,
            Maximum = 720,
            Value = 30
        };
        page.Controls.Add(_numCheckMinutes);

        y += 54;
        var btnCheckNow = UiTheme.CreateActionButton("Kiểm tra phiên bản ngay", UiTheme.PrimaryAccent, 220, 36);
        btnCheckNow.Location = new Point(255, y);
        btnCheckNow.Click += async (_, _) =>
        {
            var tempCfg = CollectConfigFromControls();
            _runtime.ReloadAndSaveConfig(tempCfg);
            var res = await _runtime.CheckForUpdatesAsync();
            if (res.HasNewVersion && res.LatestManifest is not null)
            {
                using var dlg = new FrmForceUpdate(_runtime, res);
                dlg.ShowDialog(this);
            }
            else
            {
                MessageBox.Show(
                    $"Máy trạm đang chạy phiên bản mới nhất (v{res.CurrentVersion}).",
                    "Kiểm tra cập nhật",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
        };
        page.Controls.Add(btnCheckNow);

        return page;
    }

    private void LoadCurrentConfigIntoControls()
    {
        var cfg = _runtime.Config;

        _txtHost.Text = cfg.MySql.Host;
        _numPort.Value = cfg.MySql.Port == 0 ? 3306 : cfg.MySql.Port;
        _txtDatabase.Text = cfg.MySql.Database;
        _txtUser.Text = cfg.MySql.Username;
        _txtPassword.Text = LocalConfigManager.DecryptSecret(cfg.MySql.EncryptedPassword);
        _cboSslMode.SelectedItem = _cboSslMode.Items.Contains(cfg.MySql.SslMode) ? cfg.MySql.SslMode : "Preferred";

        _txtRootPath.Text = cfg.Storage.RootPath;
        _cboFolderPattern.Text = cfg.Storage.SubfolderPattern;
        _chkAutoCreateDir.Checked = cfg.Storage.AutoCreateDirectory;
        _chkAutoExportPdf.Checked = cfg.Storage.AutoExportPdfOnSave;
        _txtReportsFolder.Text = cfg.Storage.ReportsFolderPath;
        _txtCaptureFolder.Text = cfg.Storage.DefaultCaptureSourceFolder;

        _txtPrefix.Text = cfg.PatientCode.Prefix;
        SelectComboByPrefix(_cboDateFormat, cfg.PatientCode.DateFormat);
        _txtSeparator.Text = cfg.PatientCode.Separator;
        _numSeqLength.Value = Math.Clamp(cfg.PatientCode.SequenceLength, 3, 8);
        SelectComboByPrefix(_cboResetPolicy, cfg.PatientCode.ResetPolicy);

        _txtClinicName.Text = cfg.Clinic.ClinicName;
        _txtDoctorName.Text = cfg.Clinic.DoctorName;
        _txtClinicAddress.Text = cfg.Clinic.Address;
        _txtClinicPhone.Text = cfg.Clinic.Phone;
        _txtLogoPath.Text = cfg.Clinic.LogoFilePath;
        LoadLogoPreview(cfg.Clinic.LogoFilePath);

        _chkUpdateViaMySql.Checked = cfg.Update.CheckFromMySql;
        _txtManifestUrl.Text = cfg.Update.ManifestUrl;
        _numCheckMinutes.Value = Math.Clamp(cfg.Update.PeriodicCheckIntervalMinutes, 5, 720);

        RefreshFolderPreview();
        RefreshCodePreview();
    }

    private LocalAppConfig CollectConfigFromControls()
    {
        var cfg = new LocalAppConfig();
        cfg.MySql.Host = _txtHost.Text.Trim();
        cfg.MySql.Port = (uint)_numPort.Value;
        cfg.MySql.Database = _txtDatabase.Text.Trim();
        cfg.MySql.Username = _txtUser.Text.Trim();
        cfg.MySql.EncryptedPassword = LocalConfigManager.EncryptSecret(_txtPassword.Text);
        cfg.MySql.SslMode = _cboSslMode.SelectedItem?.ToString() ?? "Preferred";

        cfg.Storage.RootPath = _txtRootPath.Text.Trim();
        cfg.Storage.SubfolderPattern = _cboFolderPattern.Text.Trim();
        cfg.Storage.AutoCreateDirectory = _chkAutoCreateDir.Checked;
        cfg.Storage.AutoExportPdfOnSave = _chkAutoExportPdf.Checked;
        cfg.Storage.ReportsFolderPath = _txtReportsFolder.Text.Trim();
        cfg.Storage.DefaultCaptureSourceFolder = _txtCaptureFolder.Text.Trim();

        cfg.PatientCode = BuildCurrentRuleFromControls();

        cfg.Clinic.ClinicName = _txtClinicName.Text.Trim();
        cfg.Clinic.DoctorName = _txtDoctorName.Text.Trim();
        cfg.Clinic.Address = _txtClinicAddress.Text.Trim();
        cfg.Clinic.Phone = _txtClinicPhone.Text.Trim();
        cfg.Clinic.LogoFilePath = _txtLogoPath.Text.Trim();

        cfg.Update.CheckFromMySql = _chkUpdateViaMySql.Checked;
        cfg.Update.ManifestUrl = _txtManifestUrl.Text.Trim();
        cfg.Update.PeriodicCheckIntervalMinutes = (int)_numCheckMinutes.Value;

        return cfg;
    }

    private PatientCodeRule BuildCurrentRuleFromControls()
    {
        return new PatientCodeRule
        {
            Prefix = _txtPrefix.Text.Trim(),
            DateFormat = ExtractPrefixToken(_cboDateFormat.SelectedItem?.ToString(), CodeDateFormats.YYMM),
            Separator = _txtSeparator.Text,
            SequenceLength = (int)_numSeqLength.Value,
            ResetPolicy = ExtractPrefixToken(_cboResetPolicy.SelectedItem?.ToString(), CodeResetPolicies.Monthly)
        };
    }

    private void RefreshFolderPreview()
    {
        if (_lblFolderPreview is null) return;
        var rel = _runtime.StorageService.BuildRelativeFolder(
            _cboFolderPattern.Text, "SA2612-0001", "PK261209-0001", DateTime.Now);
        var full = _runtime.StorageService.ResolveAbsoluteVisitFolder(_txtRootPath.Text.Trim(), rel);
        _lblFolderPreview.Text = $"Ví dụ đường dẫn tự sinh: {full}";
    }

    private void RefreshCodePreview()
    {
        if (_lblCodePreview is null) return;
        var rule = BuildCurrentRuleFromControls();
        var sample1 = PatientCodeGenerator.PreviewSample(rule, 1);
        var sample2 = PatientCodeGenerator.PreviewSample(rule, 25);
        _lblCodePreview.Text = $"{sample1}   |   {sample2}";
    }

    private async Task TestMySqlConnectionAsync()
    {
        var tempCfg = CollectConfigFromControls();
        var factory = new MySqlConnectionFactory(tempCfg.MySql);
        _lblDbStatus.ForeColor = UiTheme.TextMuted;
        _lblDbStatus.Text = "Đang kiểm tra kết nối MySQL...";
        var (ok, msg) = await factory.TestConnectionAsync();
        _lblDbStatus.ForeColor = ok ? UiTheme.SuccessGreen : UiTheme.DangerRed;
        _lblDbStatus.Text = msg;
    }

    private async Task InitializeSchemaAsync()
    {
        try
        {
            var tempCfg = CollectConfigFromControls();
            var factory = new MySqlConnectionFactory(tempCfg.MySql);
            _lblDbStatus.ForeColor = UiTheme.TextMuted;
            _lblDbStatus.Text = "Đang khởi tạo Database, cấu trúc bảng Hybrid Storage và danh mục mẫu...";

            var initializer = new DatabaseSchemaInitializer(factory, tempCfg.MySql.Database);
            await initializer.InitializeDatabaseAndTablesAsync();

            _lblDbStatus.ForeColor = UiTheme.SuccessGreen;
            _lblDbStatus.Text = $"Đã khởi tạo thành công CSDL '{tempCfg.MySql.Database}' cùng bộ danh mục dịch vụ & mẫu mô tả siêu âm!";
            MessageBox.Show(_lblDbStatus.Text, "Khởi tạo CSDL thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            _lblDbStatus.ForeColor = UiTheme.DangerRed;
            _lblDbStatus.Text = $"Lỗi khởi tạo CSDL: {ex.Message}";
            MessageBox.Show(_lblDbStatus.Text, "Lỗi MySQL", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task SaveSettingsAsync()
    {
        try
        {
            var updated = CollectConfigFromControls();
            _runtime.ReloadAndSaveConfig(updated);

            // Đồng bộ thông tin phòng khám & quy tắc sinh mã bệnh nhân lên MySQL nếu kết nối sẵn sàng
            try
            {
                await _runtime.SystemParameters.SaveSharedParametersAsync(updated.Clinic, updated.PatientCode);
            }
            catch
            {
                // Cho phép lưu cấu hình Local ngay cả khi máy chủ MySQL chưa bật
            }

            DialogResult = DialogResult.OK;
            MessageBox.Show("Đã lưu cấu hình hệ thống thành công!", "Lưu cấu hình", MessageBoxButtons.OK, MessageBoxIcon.Information);
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Lỗi khi lưu cấu hình: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void LoadLogoPreview(string? path)
    {
        if (_picLogoPreview.Image is not null)
        {
            var old = _picLogoPreview.Image;
            _picLogoPreview.Image = null;
            old.Dispose();
        }

        if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
        {
            try
            {
                using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                _picLogoPreview.Image = Image.FromStream(fs);
            }
            catch
            {
                // Ignore invalid preview file
            }
        }
    }

    private void BrowseFolder(TextBox targetBox)
    {
        using var fbd = new FolderBrowserDialog
        {
            SelectedPath = Directory.Exists(targetBox.Text) ? targetBox.Text : string.Empty
        };
        if (fbd.ShowDialog(this) == DialogResult.OK)
        {
            targetBox.Text = fbd.SelectedPath;
        }
    }

    private static Label AddLabel(Control parent, string text, int x, int y)
    {
        var lbl = new Label { Text = text, Location = new Point(x, y + 3), AutoSize = true };
        parent.Controls.Add(lbl);
        return lbl;
    }

    private static TextBox AddTextBox(Control parent, int x, int y, int width)
    {
        var txt = new TextBox { Location = new Point(x, y), Size = new Size(width, 27) };
        parent.Controls.Add(txt);
        return txt;
    }

    private static void SelectComboByPrefix(ComboBox combo, string prefix)
    {
        for (var i = 0; i < combo.Items.Count; i++)
        {
            if (combo.Items[i]?.ToString()?.StartsWith(prefix + " ", StringComparison.OrdinalIgnoreCase) == true)
            {
                combo.SelectedIndex = i;
                return;
            }
        }
        if (combo.Items.Count > 0) combo.SelectedIndex = 0;
    }

    private static string ExtractPrefixToken(string? text, string fallback)
    {
        if (string.IsNullOrWhiteSpace(text)) return fallback;
        var idx = text.IndexOf(' ');
        return idx > 0 ? text[..idx].Trim() : text.Trim();
    }
}
