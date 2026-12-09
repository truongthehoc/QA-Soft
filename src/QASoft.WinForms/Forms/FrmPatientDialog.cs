using System.Drawing;
using System.Windows.Forms;
using QASoft.Core.Models;
using QASoft.Core.Services;
using QASoft.WinForms.Infrastructure;

namespace QASoft.WinForms.Forms;

/// <summary>
/// Hộp thoại Tiếp nhận mới / Cập nhật thông tin hành chính Bệnh nhân (Mục 2.1).
/// Mã bệnh nhân tự sinh theo tham số, chuẩn hóa họ tên, tự động tính tuổi theo ngày sinh hoặc năm sinh.
/// </summary>
public sealed class FrmPatientDialog : Form
{
    private readonly AppRuntime _runtime;
    private readonly TextBox _txtCode;
    private readonly TextBox _txtFullName;
    private readonly CheckBox _chkExactDob;
    private readonly DateTimePicker _dtpBirthDate;
    private readonly NumericUpDown _numBirthYear;
    private readonly Label _lblCalculatedAge;
    private readonly ComboBox _cboGender;
    private readonly TextBox _txtPhone;
    private readonly TextBox _txtAddress;
    private readonly TextBox _txtNotes;

    public Patient EditingPatient { get; private set; }

    public FrmPatientDialog(AppRuntime runtime, Patient? existing = null)
    {
        _runtime = runtime;
        EditingPatient = existing is null
            ? new Patient { BirthYear = DateTime.Today.Year - 30, Gender = "Nữ" }
            : new Patient
            {
                Id = existing.Id,
                PatientCode = existing.PatientCode,
                FullName = existing.FullName,
                BirthDate = existing.BirthDate,
                BirthYear = existing.BirthYear,
                Gender = existing.Gender,
                Phone = existing.Phone,
                Address = existing.Address,
                MedicalNotes = existing.MedicalNotes
            };

        Text = existing is null ? "Tiếp nhận Bệnh nhân mới" : $"Cập nhật Bệnh nhân: {existing.PatientCode}";
        Size = new Size(560, 470);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Color.White;
        Font = UiTheme.FontRegular;

        int y = 20;
        AddLabel("Mã bệnh nhân:", 22, y);
        _txtCode = new TextBox
        {
            Location = new Point(165, y),
            Size = new Size(195, 27),
            ReadOnly = true,
            BackColor = UiTheme.SurfaceLight,
            Font = UiTheme.FontBold,
            Text = existing is null
                ? $"(Tự sinh: {PatientCodeGenerator.PreviewSample(_runtime.Config.PatientCode)})"
                : existing.PatientCode
        };
        Controls.Add(_txtCode);

        y += 40;
        AddLabel("Họ và tên (*):", 22, y);
        _txtFullName = new TextBox
        {
            Location = new Point(165, y),
            Size = new Size(350, 27),
            Text = EditingPatient.FullName
        };
        _txtFullName.Leave += (_, _) => _txtFullName.Text = TextAndAgeHelper.NormalizePersonName(_txtFullName.Text);
        Controls.Add(_txtFullName);

        y += 40;
        AddLabel("Ngày / Năm sinh:", 22, y);
        _chkExactDob = new CheckBox
        {
            Text = "Nhập đủ ngày",
            Location = new Point(165, y + 2),
            Size = new Size(115, 25),
            Checked = EditingPatient.BirthDate.HasValue
        };
        _dtpBirthDate = new DateTimePicker
        {
            Location = new Point(282, y),
            Size = new Size(125, 27),
            Format = DateTimePickerFormat.Custom,
            CustomFormat = "dd/MM/yyyy",
            Value = EditingPatient.BirthDate ?? new DateTime(Math.Clamp(EditingPatient.BirthYear, 1905, DateTime.Today.Year), 1, 1),
            Enabled = EditingPatient.BirthDate.HasValue
        };
        _numBirthYear = new NumericUpDown
        {
            Location = new Point(415, y),
            Size = new Size(100, 27),
            Minimum = 1900,
            Maximum = DateTime.Today.Year,
            Value = Math.Clamp(EditingPatient.BirthYear > 1900 ? EditingPatient.BirthYear : 1990, 1900, DateTime.Today.Year),
            Enabled = !EditingPatient.BirthDate.HasValue
        };

        _chkExactDob.CheckedChanged += (_, _) =>
        {
            _dtpBirthDate.Enabled = _chkExactDob.Checked;
            _numBirthYear.Enabled = !_chkExactDob.Checked;
            if (_chkExactDob.Checked)
            {
                _numBirthYear.Value = _dtpBirthDate.Value.Year;
            }
            UpdateAgeLabel();
        };
        _dtpBirthDate.ValueChanged += (_, _) =>
        {
            _numBirthYear.Value = Math.Clamp(_dtpBirthDate.Value.Year, (int)_numBirthYear.Minimum, (int)_numBirthYear.Maximum);
            UpdateAgeLabel();
        };
        _numBirthYear.ValueChanged += (_, _) => UpdateAgeLabel();

        Controls.Add(_chkExactDob);
        Controls.Add(_dtpBirthDate);
        Controls.Add(_numBirthYear);

        y += 32;
        _lblCalculatedAge = new Label
        {
            Location = new Point(165, y),
            Size = new Size(350, 22),
            ForeColor = UiTheme.PrimaryDark,
            Font = UiTheme.FontBold
        };
        Controls.Add(_lblCalculatedAge);

        y += 32;
        AddLabel("Giới tính:", 22, y);
        _cboGender = new ComboBox
        {
            Location = new Point(165, y),
            Size = new Size(130, 27),
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        _cboGender.Items.AddRange(new object[] { "Nữ", "Nam", "Khác" });
        _cboGender.SelectedItem = _cboGender.Items.Contains(EditingPatient.Gender) ? EditingPatient.Gender : "Nữ";
        Controls.Add(_cboGender);

        AddLabel("Điện thoại:", 310, y);
        _txtPhone = new TextBox
        {
            Location = new Point(390, y),
            Size = new Size(125, 27),
            Text = EditingPatient.Phone
        };
        Controls.Add(_txtPhone);

        y += 40;
        AddLabel("Địa chỉ:", 22, y);
        _txtAddress = new TextBox
        {
            Location = new Point(165, y),
            Size = new Size(350, 27),
            Text = EditingPatient.Address
        };
        Controls.Add(_txtAddress);

        y += 40;
        AddLabel("Ghi chú lâm sàng:", 22, y);
        _txtNotes = new TextBox
        {
            Location = new Point(165, y),
            Size = new Size(350, 62),
            Multiline = true,
            Text = EditingPatient.MedicalNotes
        };
        Controls.Add(_txtNotes);

        y += 82;
        var btnSave = UiTheme.CreateActionButton("Lưu hồ sơ Bệnh nhân", UiTheme.SuccessGreen, 195, 36);
        btnSave.Location = new Point(195, y);
        btnSave.Click += async (_, _) => await SavePatientAsync();

        var btnCancel = UiTheme.CreateSecondaryButton("Hủy", 115, 36);
        btnCancel.Location = new Point(400, y);
        btnCancel.Click += (_, _) => Close();

        Controls.Add(btnSave);
        Controls.Add(btnCancel);

        UpdateAgeLabel();
        Shown += (_, _) => _txtFullName.Focus();
    }

    private void UpdateAgeLabel()
    {
        DateTime? dob = _chkExactDob.Checked ? _dtpBirthDate.Value.Date : null;
        var year = (int)_numBirthYear.Value;
        _lblCalculatedAge.Text = $"Tuổi hiển thị trên phiếu: {TextAndAgeHelper.FormatClinicalAge(dob, year)}";
    }

    private async Task SavePatientAsync()
    {
        var normalizedName = TextAndAgeHelper.NormalizePersonName(_txtFullName.Text);
        if (string.IsNullOrWhiteSpace(normalizedName))
        {
            MessageBox.Show("Vui lòng nhập Họ và tên bệnh nhân.", "Thiếu thông tin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _txtFullName.Focus();
            return;
        }

        try
        {
            EditingPatient.FullName = normalizedName;
            EditingPatient.BirthDate = _chkExactDob.Checked ? _dtpBirthDate.Value.Date : null;
            EditingPatient.BirthYear = _chkExactDob.Checked ? _dtpBirthDate.Value.Year : (int)_numBirthYear.Value;
            EditingPatient.Gender = _cboGender.SelectedItem?.ToString() ?? "Nữ";
            EditingPatient.Phone = _txtPhone.Text.Trim();
            EditingPatient.Address = _txtAddress.Text.Trim();
            EditingPatient.MedicalNotes = _txtNotes.Text.Trim();

            EditingPatient = await _runtime.Patients.SaveAsync(EditingPatient, _runtime.Config.PatientCode);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Không thể lưu bệnh nhân lên MySQL:\n{ex.Message}", "Lỗi CSDL", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void AddLabel(string text, int x, int y)
    {
        Controls.Add(new Label { Text = text, Location = new Point(x, y + 4), AutoSize = true });
    }
}
