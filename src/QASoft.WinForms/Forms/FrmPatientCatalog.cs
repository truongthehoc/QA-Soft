using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using QASoft.Core.Models;
using QASoft.Core.Services;
using QASoft.WinForms.Infrastructure;

namespace QASoft.WinForms.Forms;

/// <summary>
/// Phân hệ Danh mục Bệnh nhân &amp; Tra cứu Lịch sử Siêu âm đầy đủ (Mục 2.1).
/// Hỗ trợ tìm kiếm tức thì theo Mã BN / Họ tên / SĐT và ánh xạ mở lại bộ ảnh/PDF Local của từng lần khám cũ.
/// </summary>
public sealed class FrmPatientCatalog : Form
{
    private readonly AppRuntime _runtime;
    private readonly TextBox _txtSearch;
    private readonly DataGridView _gridPatients;
    private readonly DataGridView _gridHistory;
    private List<Patient> _patients = new();
    private List<UltrasoundVisit> _visits = new();

    public Patient? SelectedPatientForExam { get; private set; }
    public UltrasoundVisit? SelectedVisitToOpen { get; private set; }

    public FrmPatientCatalog(AppRuntime runtime)
    {
        _runtime = runtime;
        Text = "Danh mục Bệnh nhân & Lịch sử Thăm khám Siêu âm";
        Size = new Size(1120, 680);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = UiTheme.SurfaceLight;
        Font = UiTheme.FontRegular;

        var topBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 56,
            BackColor = Color.White,
            Padding = new Padding(14, 10, 14, 10)
        };

        var lblSearch = new Label { Text = "Tìm nhanh (Mã BN / Họ tên / SĐT):", Location = new Point(14, 17), AutoSize = true, Font = UiTheme.FontBold };
        _txtSearch = new TextBox { Location = new Point(255, 13), Size = new Size(290, 28) };
        _txtSearch.TextChanged += async (_, _) => await LoadPatientsAsync();

        var btnAdd = UiTheme.CreateActionButton("+ Tiếp nhận mới", UiTheme.SuccessGreen, 145, 34);
        btnAdd.Location = new Point(560, 11);
        btnAdd.Click += async (_, _) => await AddPatientAsync();

        var btnEdit = UiTheme.CreateSecondaryButton("Sửa hành chính", 130, 34);
        btnEdit.Location = new Point(715, 11);
        btnEdit.Click += async (_, _) => await EditSelectedPatientAsync();

        var btnSelectExam = UiTheme.CreateActionButton("Chọn vào Phòng khám ➔", UiTheme.PrimaryDark, 200, 34);
        btnSelectExam.Location = new Point(860, 11);
        btnSelectExam.Click += (_, _) => ChooseCurrentPatientForExam();

        topBar.Controls.AddRange(new Control[] { lblSearch, _txtSearch, btnAdd, btnEdit, btnSelectExam });

        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            SplitterDistance = 350,
            Padding = new Padding(10)
        };

        _gridPatients = new DataGridView { Dock = DockStyle.Fill, AutoGenerateColumns = false };
        UiTheme.StyleDataGridView(_gridPatients);
        _gridPatients.Columns.AddRange(
            new DataGridViewTextBoxColumn { HeaderText = "Mã BN", DataPropertyName = "PatientCode", Width = 130 },
            new DataGridViewTextBoxColumn { HeaderText = "Họ và tên", DataPropertyName = "FullName", Width = 220 },
            new DataGridViewTextBoxColumn { HeaderText = "Năm sinh", DataPropertyName = "BirthYear", Width = 90 },
            new DataGridViewTextBoxColumn { HeaderText = "Giới tính", DataPropertyName = "Gender", Width = 85 },
            new DataGridViewTextBoxColumn { HeaderText = "Điện thoại", DataPropertyName = "Phone", Width = 135 },
            new DataGridViewTextBoxColumn { HeaderText = "Địa chỉ", DataPropertyName = "Address", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill }
        );
        _gridPatients.SelectionChanged += async (_, _) => await LoadSelectedPatientHistoryAsync();
        _gridPatients.CellDoubleClick += (_, _) => ChooseCurrentPatientForExam();
        split.Panel1.Controls.Add(_gridPatients);

        var historyHeader = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Color.White };
        var lblHist = new Label
        {
            Text = "LỊCH SỬ CÁC LẦN SIÊU ÂM TRƯỚC ĐÓ (Mới nhất lên trên - Nhấp đúp để nạp lại toàn bộ mô tả & hình ảnh Local)",
            Font = UiTheme.FontBold,
            ForeColor = UiTheme.PrimaryDark,
            Location = new Point(10, 10),
            AutoSize = true
        };
        var btnOpenLocalPdf = UiTheme.CreateSecondaryButton("Mở PDF báo cáo đã lưu", 175, 30);
        btnOpenLocalPdf.Location = new Point(905, 5);
        btnOpenLocalPdf.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        btnOpenLocalPdf.Click += (_, _) => OpenSavedPdfOfSelectedVisit();
        historyHeader.Controls.Add(lblHist);
        historyHeader.Controls.Add(btnOpenLocalPdf);

        _gridHistory = new DataGridView { Dock = DockStyle.Fill, AutoGenerateColumns = false };
        UiTheme.StyleDataGridView(_gridHistory);
        _gridHistory.Columns.AddRange(
            new DataGridViewTextBoxColumn { HeaderText = "Mã phiếu", DataPropertyName = "VisitCode", Width = 135 },
            new DataGridViewTextBoxColumn { HeaderText = "Thời gian khám", DataPropertyName = "VisitDate", Width = 145, DefaultCellStyle = { Format = "dd/MM/yyyy HH:mm" } },
            new DataGridViewTextBoxColumn { HeaderText = "Dịch vụ siêu âm", DataPropertyName = "ServiceName", Width = 230 },
            new DataGridViewTextBoxColumn { HeaderText = "Kết luận chẩn đoán", DataPropertyName = "ConclusionContent", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill },
            new DataGridViewTextBoxColumn { HeaderText = "Số ảnh", DataPropertyName = "ImageCount", Width = 75 },
            new DataGridViewTextBoxColumn { HeaderText = "Bác sĩ", DataPropertyName = "DoctorName", Width = 150 }
        );
        _gridHistory.CellDoubleClick += (_, _) => OpenSelectedVisitInWorkstation();

        split.Panel2.Controls.Add(_gridHistory);
        split.Panel2.Controls.Add(historyHeader);

        Controls.Add(split);
        Controls.Add(topBar);

        Shown += async (_, _) => await LoadPatientsAsync();
    }

    private Patient? CurrentPatient =>
        _gridPatients.CurrentRow?.DataBoundItem as Patient;

    private UltrasoundVisit? CurrentVisit =>
        _gridHistory.CurrentRow?.DataBoundItem as UltrasoundVisit;

    private async Task LoadPatientsAsync()
    {
        try
        {
            _patients = await _runtime.Patients.SearchAsync(_txtSearch.Text, 150);
            _gridPatients.DataSource = _patients;
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Lỗi tải danh mục bệnh nhân: {ex.Message}", "Lỗi MySQL", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task LoadSelectedPatientHistoryAsync()
    {
        var p = CurrentPatient;
        if (p is null)
        {
            _gridHistory.DataSource = null;
            return;
        }

        try
        {
            _visits = await _runtime.Visits.GetHistoryByPatientIdAsync(p.Id);
            _gridHistory.DataSource = _visits;
        }
        catch
        {
            _gridHistory.DataSource = null;
        }
    }

    private async Task AddPatientAsync()
    {
        using var dlg = new FrmPatientDialog(_runtime);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            await LoadPatientsAsync();
        }
    }

    private async Task EditSelectedPatientAsync()
    {
        var p = CurrentPatient;
        if (p is null) return;
        using var dlg = new FrmPatientDialog(_runtime, p);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            await LoadPatientsAsync();
        }
    }

    private void ChooseCurrentPatientForExam()
    {
        if (CurrentPatient is null) return;
        SelectedPatientForExam = CurrentPatient;
        DialogResult = DialogResult.OK;
        Close();
    }

    private void OpenSelectedVisitInWorkstation()
    {
        if (CurrentPatient is null || CurrentVisit is null) return;
        SelectedPatientForExam = CurrentPatient;
        SelectedVisitToOpen = CurrentVisit;
        DialogResult = DialogResult.OK;
        Close();
    }

    private void OpenSavedPdfOfSelectedVisit()
    {
        var v = CurrentVisit;
        if (v is null) return;

        var assets = _runtime.StorageService.ResolveHistoryAssets(_runtime.Config.Storage, v);
        if (assets.SavedPdfExists && assets.SavedPdfPath is not null)
        {
            Process.Start(new ProcessStartInfo { FileName = assets.SavedPdfPath, UseShellExecute = true });
        }
        else if (assets.FolderExists)
        {
            Process.Start(new ProcessStartInfo { FileName = assets.AbsoluteFolderPath, UseShellExecute = true });
        }
        else
        {
            MessageBox.Show(
                $"Không tìm thấy bản lưu PDF cục bộ trên máy này tại:\n{assets.AbsoluteFolderPath}\n\nBạn vẫn có thể nhấp đúp dòng lịch sử để xem và in lại phiếu từ dữ liệu MySQL.",
                "Thông báo Local Storage",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
    }
}
