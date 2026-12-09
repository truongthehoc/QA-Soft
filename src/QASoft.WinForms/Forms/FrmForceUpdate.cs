using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using QASoft.Core.Models;
using QASoft.WinForms.Infrastructure;

namespace QASoft.WinForms.Forms;

/// <summary>
/// Hộp thoại Cảnh báo &amp; Bắt buộc Cập nhật (Force Auto-Update - Mục 4.1).
/// Chặn hoàn toàn thao tác vào màn hình làm việc cũ khi phát hiện bản cập nhật bắt buộc từ Server.
/// </summary>
public sealed class FrmForceUpdate : Form
{
    private readonly AppRuntime _runtime;
    private readonly UpdateCheckResult _checkResult;
    private readonly ProgressBar _progressBar;
    private readonly Label _lblStatus;
    private readonly Button _btnUpdateNow;
    private readonly Button _btnExitOrSkip;
    private bool _allowClose;

    public bool UpdateTriggeredAndExiting { get; private set; }

    public FrmForceUpdate(AppRuntime runtime, UpdateCheckResult checkResult)
    {
        _runtime = runtime;
        _checkResult = checkResult;
        var manifest = checkResult.LatestManifest ?? new AppVersionManifest();

        Text = checkResult.IsMandatory
            ? "CẢNH BÁO BẮT BUỘC CẬP NHẬT PHẦN MỀM - QA-SOFT"
            : "Thông báo phiên bản mới - QA-SOFT";
        Size = new Size(640, 470);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        MaximizeBox = false;
        MinimizeBox = false;
        ControlBox = !checkResult.IsMandatory;
        BackColor = UiTheme.SurfaceLight;
        Font = UiTheme.FontRegular;

        var bannerPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 76,
            BackColor = checkResult.IsMandatory ? UiTheme.DangerRed : UiTheme.PrimaryDark,
            Padding = new Padding(18, 12, 18, 10)
        };

        var lblTitle = new Label
        {
            Text = checkResult.IsMandatory
                ? "PHÁT HIỆN PHIÊN BẢN BẮT BUỘC CẬP NHẬT MỚI!"
                : "ĐÃ CÓ PHIÊN BẢN CẬP NHẬT MỚI",
            ForeColor = Color.White,
            Font = UiTheme.FontBanner,
            AutoSize = true,
            Location = new Point(18, 12)
        };

        var lblSub = new Label
        {
            Text = $"Phiên bản trên máy: v{checkResult.CurrentVersion}   ➔   Phiên bản mới trên Server: v{manifest.VersionNumber}",
            ForeColor = Color.FromArgb(254, 242, 242),
            Font = UiTheme.FontBold,
            AutoSize = true,
            Location = new Point(18, 44)
        };
        bannerPanel.Controls.Add(lblTitle);
        bannerPanel.Controls.Add(lblSub);

        var bodyPanel = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(20, 14, 20, 14)
        };

        var lblBlockingNotice = new Label
        {
            Text = checkResult.IsMandatory
                ? "Hệ thống yêu cầu nâng cấp lên phiên bản mới để đồng bộ cấu trúc CSDL và nghiệp vụ với Server.\nBạn không thể bỏ qua thông báo này để tiếp tục dùng phiên bản cũ."
                : "Khuyến nghị nâng cấp ngay để nhận các cải tiến mới nhất (dữ liệu cấu hình & mẫu .rdl được giữ nguyên).",
            ForeColor = checkResult.IsMandatory ? UiTheme.DangerRed : UiTheme.TextPrimary,
            Font = UiTheme.FontBold,
            AutoSize = false,
            Location = new Point(20, 12),
            Size = new Size(585, 44)
        };

        var lblNotesHeader = new Label
        {
            Text = "Nội dung thay đổi (Release Notes):",
            Font = UiTheme.FontBold,
            Location = new Point(20, 62),
            AutoSize = true
        };

        var txtReleaseNotes = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BackColor = Color.White,
            Location = new Point(20, 86),
            Size = new Size(585, 165),
            Text = string.IsNullOrWhiteSpace(manifest.ReleaseNotes)
                ? "- Cập nhật đồng bộ nghiệp vụ chẩn đoán hình ảnh và cấu trúc dữ liệu hệ thống."
                : manifest.ReleaseNotes.Replace("\n", Environment.NewLine)
        };

        _lblStatus = new Label
        {
            Text = "Sẵn sàng tải gói nâng cấp tự động...",
            ForeColor = UiTheme.TextMuted,
            Location = new Point(20, 260),
            Size = new Size(585, 22)
        };

        _progressBar = new ProgressBar
        {
            Location = new Point(20, 284),
            Size = new Size(585, 22),
            Minimum = 0,
            Maximum = 100,
            Value = 0
        };

        _btnUpdateNow = UiTheme.CreateActionButton("Tải & Cập nhật tự động ngay", UiTheme.SuccessGreen, 250, 38);
        _btnUpdateNow.Location = new Point(200, 318);
        _btnUpdateNow.Click += async (_, _) => await ExecuteAutoUpdateAsync();

        _btnExitOrSkip = UiTheme.CreateSecondaryButton(
            checkResult.IsMandatory ? "Đóng phần mềm" : "Để sau", 145, 38);
        _btnExitOrSkip.Location = new Point(460, 318);
        _btnExitOrSkip.Click += (_, _) =>
        {
            _allowClose = true;
            DialogResult = checkResult.IsMandatory ? DialogResult.Abort : DialogResult.Cancel;
            Close();
        };

        bodyPanel.Controls.AddRange(new Control[]
        {
            lblBlockingNotice, lblNotesHeader, txtReleaseNotes,
            _lblStatus, _progressBar, _btnUpdateNow, _btnExitOrSkip
        });

        Controls.Add(bodyPanel);
        Controls.Add(bannerPanel);

        FormClosing += (_, e) =>
        {
            if (checkResult.IsMandatory && !_allowClose && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                MessageBox.Show(
                    "Bản cập nhật này là BẮT BUỘC. Vui lòng bấm 'Tải & Cập nhật tự động ngay' hoặc 'Đóng phần mềm'.",
                    "Bắt buộc nâng cấp",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
        };
    }

    private async Task ExecuteAutoUpdateAsync()
    {
        if (_checkResult.LatestManifest is null)
        {
            return;
        }

        _btnUpdateNow.Enabled = false;
        _btnExitOrSkip.Enabled = false;
        _lblStatus.Text = "Đang tải gói cập nhật từ Server...";

        try
        {
            var progress = new Progress<double>(pct =>
            {
                var val = (int)Math.Clamp(pct, 0, 100);
                _progressBar.Value = val;
                _lblStatus.Text = $"Đang tải gói cập nhật: {pct:0.0}%";
            });

            var downloadedZip = await _runtime.VersionChecker.DownloadUpdatePackageAsync(
                _checkResult.LatestManifest, progress);

            _lblStatus.Text = "Tải hoàn tất. Đang khởi chạy trình cập nhật (QASoft.Updater)...";
            var installDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
            var updaterExe = Path.Combine(installDir, "QASoft.Updater.exe");

            if (!File.Exists(updaterExe))
            {
                throw new FileNotFoundException(
                    $"Không tìm thấy trình cập nhật tại: {updaterExe}. Gói đã tải về tại: {downloadedZip}");
            }

            var currentPid = Environment.ProcessId;
            var mainExeName = Process.GetCurrentProcess().MainModule?.FileName ?? "QASoft.Ultrasound.exe";

            var psi = new ProcessStartInfo
            {
                FileName = updaterExe,
                Arguments = $"--zip \"{downloadedZip}\" --target \"{installDir}\" --pid {currentPid} --exe \"{Path.GetFileName(mainExeName)}\"",
                WorkingDirectory = installDir,
                UseShellExecute = true
            };

            Process.Start(psi);

            UpdateTriggeredAndExiting = true;
            _allowClose = true;
            DialogResult = DialogResult.OK;
            Application.Exit();
        }
        catch (Exception ex)
        {
            _btnUpdateNow.Enabled = true;
            _btnExitOrSkip.Enabled = true;
            _lblStatus.Text = $"Lỗi cập nhật: {ex.Message}";
            MessageBox.Show(
                $"Không thể hoàn tất tải/chạy gói cập nhật:\n{ex.Message}",
                "Lỗi cập nhật phiên bản",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }
}
