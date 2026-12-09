using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Reporting.WinForms;
using QASoft.Core.Models;
using QASoft.Core.Services;
using QASoft.WinForms.Infrastructure;

namespace QASoft.WinForms.Forms;

/// <summary>
/// Cửa sổ Xem trước &amp; In Báo cáo đôi (.rdl) tích hợp ReportViewerCore.WinForms (Mục 3.2).
/// - Nạp trực tiếp tệp .rdl từ thư mục \Reports\ (phòng khám có thể sửa nóng .rdl không cần biên dịch lại).
/// - Kết hợp dữ liệu văn bản từ MySQL + tệp hình ảnh sắc nét từ Local Storage.
/// - Hỗ trợ In trực tiếp ra máy in hoặc Xuất tệp PDF.
/// </summary>
public sealed class FrmReportPreview : Form
{
    private readonly AppRuntime _runtime;
    private readonly Patient _patient;
    private readonly UltrasoundVisit _visit;
    private readonly IReadOnlyList<VisitImageItem> _images;
    private readonly ReportViewer _reportViewer;
    private readonly ComboBox _cboRdlTemplate;

    public FrmReportPreview(
        AppRuntime runtime,
        Patient patient,
        UltrasoundVisit visit,
        IReadOnlyList<VisitImageItem> images)
    {
        _runtime = runtime;
        _patient = patient;
        _visit = visit;
        _images = images;

        Text = $"Xem trước & In Phiếu Kết Quả Siêu Âm (Report đôi .rdl) - {patient.FullName} [{visit.VisitCode}]";
        Size = new Size(1240, 800);
        StartPosition = FormStartPosition.CenterParent;
        WindowState = FormWindowState.Maximized;
        BackColor = UiTheme.SurfaceLight;
        Font = UiTheme.FontRegular;

        var toolbar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 50,
            BackColor = Color.White,
            Padding = new Padding(12, 8, 12, 8)
        };

        toolbar.Controls.Add(new Label
        {
            Text = "Mẫu Report (.rdl):",
            Location = new Point(12, 15),
            AutoSize = true,
            Font = UiTheme.FontBold
        });

        _cboRdlTemplate = new ComboBox
        {
            Location = new Point(145, 11),
            Size = new Size(230, 28),
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        PopulateRdlList();
        _cboRdlTemplate.SelectedIndexChanged += (_, _) => LoadAndRefreshReport();
        toolbar.Controls.Add(_cboRdlTemplate);

        _reportViewer = new ReportViewer
        {
            Dock = DockStyle.Fill,
            ProcessingMode = ProcessingMode.Local
        };

        var btnPrint = UiTheme.CreateActionButton("In trực tiếp", UiTheme.PrimaryDark, 130, 34);
        btnPrint.Location = new Point(390, 8);
        btnPrint.Click += (_, _) => _reportViewer.PrintDialog();

        var btnExportPdf = UiTheme.CreateActionButton("Xuất tệp PDF...", UiTheme.SuccessGreen, 145, 34);
        btnExportPdf.Location = new Point(530, 8);
        btnExportPdf.Click += (_, _) => ExportPdfWithDialog();

        var btnReloadRdl = UiTheme.CreateSecondaryButton("Nạp lại mẫu .rdl", 140, 34);
        btnReloadRdl.Location = new Point(685, 8);
        btnReloadRdl.Click += (_, _) => LoadAndRefreshReport();

        var btnOpenReportsDir = UiTheme.CreateSecondaryButton("Mở thư mục \\Reports\\", 170, 34);
        btnOpenReportsDir.Location = new Point(835, 8);
        btnOpenReportsDir.Click += (_, _) =>
        {
            var dir = _runtime.Config.Storage.ReportsFolderPath;
            if (Directory.Exists(dir))
            {
                Process.Start(new ProcessStartInfo { FileName = dir, UseShellExecute = true });
            }
        };

        toolbar.Controls.AddRange(new Control[] { btnPrint, btnExportPdf, btnReloadRdl, btnOpenReportsDir });

        Controls.Add(_reportViewer);
        Controls.Add(toolbar);

        Shown += (_, _) => LoadAndRefreshReport();
    }

    private void PopulateRdlList()
    {
        _cboRdlTemplate.Items.Clear();
        var dir = _runtime.Config.Storage.ReportsFolderPath;
        if (Directory.Exists(dir))
        {
            foreach (var f in Directory.GetFiles(dir, "*.rdl").Select(Path.GetFileName).Where(n => n is not null))
            {
                _cboRdlTemplate.Items.Add(f!);
            }
        }

        if (_cboRdlTemplate.Items.Count == 0)
        {
            _cboRdlTemplate.Items.Add("SieuAmDoi_2Anh.rdl");
            _cboRdlTemplate.Items.Add("SieuAmDoi_4Anh.rdl");
        }

        var preferred = string.IsNullOrWhiteSpace(_visit.ReportRdlFile) ? "SieuAmDoi_2Anh.rdl" : _visit.ReportRdlFile;
        if (_cboRdlTemplate.Items.Contains(preferred))
        {
            _cboRdlTemplate.SelectedItem = preferred;
        }
        else
        {
            _cboRdlTemplate.SelectedIndex = 0;
        }
    }

    private void LoadAndRefreshReport()
    {
        try
        {
            var selectedRdl = _cboRdlTemplate.SelectedItem?.ToString() ?? _visit.ReportRdlFile;
            var rdlPath = RdlReportRenderer.ResolveRdlFilePath(_runtime.Config.Storage.ReportsFolderPath, selectedRdl);

            _reportViewer.Reset();
            _reportViewer.ProcessingMode = ProcessingMode.Local;

            ConfigureWinFormsLocalReport(_reportViewer.LocalReport, rdlPath);
            _reportViewer.SetDisplayMode(DisplayMode.PrintLayout);
            _reportViewer.ZoomMode = ZoomMode.PageWidth;
            _reportViewer.RefreshReport();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Không thể tải mẫu báo cáo .rdl:\n{ex.Message}", "Lỗi ReportViewer", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ConfigureWinFormsLocalReport(Microsoft.Reporting.WinForms.LocalReport winReport, string rdlPath)
    {
        winReport.DataSources.Clear();
        winReport.EnableExternalImages = true;
        using var stream = File.OpenRead(rdlPath);
        winReport.LoadReportDefinition(stream);

        var dict = RdlReportRenderer.BuildParameterDictionary(_runtime.Config.Clinic, _patient, _visit, _images);
        var defined = winReport.GetParameters().Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var winParams = dict
            .Where(kv => defined.Count == 0 || defined.Contains(kv.Key))
            .Select(kv => new Microsoft.Reporting.WinForms.ReportParameter(kv.Key, kv.Value))
            .ToList();

        if (winParams.Count > 0)
        {
            winReport.SetParameters(winParams);
        }
    }

    private void ExportPdfWithDialog()
    {
        try
        {
            var selectedRdl = _cboRdlTemplate.SelectedItem?.ToString() ?? _visit.ReportRdlFile;
            var rdlPath = RdlReportRenderer.ResolveRdlFilePath(_runtime.Config.Storage.ReportsFolderPath, selectedRdl);

            using var sfd = new SaveFileDialog
            {
                Title = "Xuất phiếu kết quả siêu âm ra PDF",
                Filter = "Tệp PDF (*.pdf)|*.pdf",
                FileName = $"{_patient.PatientCode}_{_visit.VisitCode}.pdf"
            };

            if (sfd.ShowDialog(this) != DialogResult.OK) return;

            var pdfBytes = _runtime.ReportRenderer.RenderToPdfBytes(
                rdlPath, _runtime.Config.Clinic, _patient, _visit, _images);
            File.WriteAllBytes(sfd.FileName, pdfBytes);

            if (MessageBox.Show("Đã xuất tệp PDF thành công! Bạn có muốn mở tệp PDF ngay không?",
                    "Xuất PDF hoàn tất", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
            {
                Process.Start(new ProcessStartInfo { FileName = sfd.FileName, UseShellExecute = true });
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Lỗi khi xuất PDF:\n{ex.Message}", "Lỗi xuất PDF", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
