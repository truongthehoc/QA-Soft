using System.Drawing;
using System.Windows.Forms;
using QASoft.Core.Models;
using QASoft.WinForms.Infrastructure;

namespace QASoft.WinForms.Forms;

/// <summary>
/// Phân hệ Danh mục Dịch vụ Siêu âm (Mục 2.2).
/// Quản lý Mã, Tên kỹ thuật siêu âm, Đơn giá, Mẫu mô tả mặc định liên kết, Tệp mẫu báo cáo (.rdl) và Trạng thái sử dụng.
/// </summary>
public sealed class FrmServiceCatalog : Form
{
    private readonly AppRuntime _runtime;
    private readonly DataGridView _grid;
    private readonly TextBox _txtCode;
    private readonly TextBox _txtName;
    private readonly NumericUpDown _numPrice;
    private readonly CheckBox _chkShowPrice;
    private readonly ComboBox _cboDefaultTemplate;
    private readonly ComboBox _cboRdlFile;
    private readonly NumericUpDown _numSort;
    private readonly CheckBox _chkActive;

    private List<UltrasoundService> _services = new();
    private List<DescriptionTemplate> _templates = new();
    private uint _editingId;

    public FrmServiceCatalog(AppRuntime runtime)
    {
        _runtime = runtime;
        Text = "Danh mục Dịch vụ Siêu âm";
        Size = new Size(1020, 600);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = UiTheme.SurfaceLight;
        Font = UiTheme.FontRegular;

        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            SplitterDistance = 580,
            Padding = new Padding(10)
        };

        _grid = new DataGridView { Dock = DockStyle.Fill, AutoGenerateColumns = false };
        UiTheme.StyleDataGridView(_grid);
        _grid.Columns.AddRange(
            new DataGridViewTextBoxColumn { HeaderText = "Mã DV", DataPropertyName = "ServiceCode", Width = 105 },
            new DataGridViewTextBoxColumn { HeaderText = "Tên dịch vụ siêu âm", DataPropertyName = "ServiceName", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill },
            new DataGridViewTextBoxColumn { HeaderText = "Đơn giá", DataPropertyName = "Price", Width = 95, DefaultCellStyle = { Format = "N0" } },
            new DataGridViewTextBoxColumn { HeaderText = "Mẫu .rdl", DataPropertyName = "ReportRdlFile", Width = 150 },
            new DataGridViewCheckBoxColumn { HeaderText = "Hoạt động", DataPropertyName = "IsActive", Width = 80 }
        );
        _grid.SelectionChanged += (_, _) => PopulateEditorFromSelection();
        split.Panel1.Controls.Add(_grid);

        var editor = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(16) };
        var lblHeader = new Label
        {
            Text = "THÔNG TIN KỸ THUẬT SIÊU ÂM",
            Font = UiTheme.FontHeader,
            ForeColor = UiTheme.PrimaryDark,
            Location = new Point(16, 14),
            AutoSize = true
        };
        editor.Controls.Add(lblHeader);

        int y = 52;
        AddLabel(editor, "Mã dịch vụ (*):", 16, y);
        _txtCode = new TextBox { Location = new Point(155, y), Size = new Size(220, 27) };
        editor.Controls.Add(_txtCode);

        y += 38;
        AddLabel(editor, "Tên dịch vụ (*):", 16, y);
        _txtName = new TextBox { Location = new Point(155, y), Size = new Size(220, 27) };
        editor.Controls.Add(_txtName);

        y += 38;
        AddLabel(editor, "Đơn giá (VNĐ):", 16, y);
        _numPrice = new NumericUpDown
        {
            Location = new Point(155, y),
            Size = new Size(140, 27),
            Maximum = 100_000_000,
            Increment = 10000,
            ThousandsSeparator = true
        };
        _chkShowPrice = new CheckBox { Text = "Hiển thị giá", Location = new Point(302, y + 2), AutoSize = true };
        editor.Controls.Add(_numPrice);
        editor.Controls.Add(_chkShowPrice);

        y += 38;
        AddLabel(editor, "Mẫu mô tả mặc định:", 16, y);
        _cboDefaultTemplate = new ComboBox
        {
            Location = new Point(155, y),
            Size = new Size(220, 27),
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        editor.Controls.Add(_cboDefaultTemplate);

        y += 38;
        AddLabel(editor, "Tệp báo cáo (.rdl):", 16, y);
        _cboRdlFile = new ComboBox
        {
            Location = new Point(155, y),
            Size = new Size(220, 27),
            DropDownStyle = ComboBoxStyle.DropDown
        };
        editor.Controls.Add(_cboRdlFile);

        y += 38;
        AddLabel(editor, "Thứ tự sắp xếp:", 16, y);
        _numSort = new NumericUpDown { Location = new Point(155, y), Size = new Size(90, 27), Minimum = 0, Maximum = 999 };
        _chkActive = new CheckBox { Text = "Đang hoạt động", Location = new Point(255, y + 2), AutoSize = true, Checked = true };
        editor.Controls.Add(_numSort);
        editor.Controls.Add(_chkActive);

        y += 52;
        var btnNew = UiTheme.CreateSecondaryButton("Làm mới / Thêm", 125, 35);
        btnNew.Location = new Point(16, y);
        btnNew.Click += (_, _) => ClearEditor();

        var btnSave = UiTheme.CreateActionButton("Lưu dịch vụ", UiTheme.SuccessGreen, 130, 35);
        btnSave.Location = new Point(150, y);
        btnSave.Click += async (_, _) => await SaveServiceAsync();

        var btnDelete = UiTheme.CreateActionButton("Xóa", UiTheme.DangerRed, 85, 35);
        btnDelete.Location = new Point(290, y);
        btnDelete.Click += async (_, _) => await DeleteServiceAsync();

        editor.Controls.AddRange(new Control[] { btnNew, btnSave, btnDelete });
        split.Panel2.Controls.Add(editor);

        Controls.Add(split);

        Shown += async (_, _) => await ReloadAllAsync();
    }

    private async Task ReloadAllAsync()
    {
        LoadAvailableRdlFiles();
        _templates = await _runtime.Templates.SearchAsync(activeOnly: false);

        _cboDefaultTemplate.Items.Clear();
        _cboDefaultTemplate.Items.Add(new TemplateOption(null, "-- Không gán mặc định --"));
        foreach (var t in _templates)
        {
            _cboDefaultTemplate.Items.Add(new TemplateOption(t.Id, $"{t.TemplateCode} - {t.TemplateName}"));
        }
        _cboDefaultTemplate.SelectedIndex = 0;

        _services = await _runtime.Services.GetAllAsync(activeOnly: false);
        _grid.DataSource = _services;
    }

    private void LoadAvailableRdlFiles()
    {
        _cboRdlFile.Items.Clear();
        var reportsDir = _runtime.Config.Storage.ReportsFolderPath;
        if (Directory.Exists(reportsDir))
        {
            foreach (var file in Directory.GetFiles(reportsDir, "*.rdl").Select(Path.GetFileName).Where(f => f is not null))
            {
                _cboRdlFile.Items.Add(file!);
            }
        }

        if (!_cboRdlFile.Items.Contains("SieuAmDoi_2Anh.rdl"))
            _cboRdlFile.Items.Add("SieuAmDoi_2Anh.rdl");
        if (!_cboRdlFile.Items.Contains("SieuAmDoi_4Anh.rdl"))
            _cboRdlFile.Items.Add("SieuAmDoi_4Anh.rdl");

        _cboRdlFile.SelectedIndex = 0;
    }

    private void PopulateEditorFromSelection()
    {
        if (_grid.CurrentRow?.DataBoundItem is not UltrasoundService svc) return;
        _editingId = svc.Id;
        _txtCode.Text = svc.ServiceCode;
        _txtName.Text = svc.ServiceName;
        _numPrice.Value = Math.Clamp(svc.Price, 0, _numPrice.Maximum);
        _chkShowPrice.Checked = svc.ShowPrice;
        _cboRdlFile.Text = svc.ReportRdlFile;
        _numSort.Value = Math.Clamp(svc.SortOrder, 0, 999);
        _chkActive.Checked = svc.IsActive;

        _cboDefaultTemplate.SelectedIndex = 0;
        for (var i = 0; i < _cboDefaultTemplate.Items.Count; i++)
        {
            if (_cboDefaultTemplate.Items[i] is TemplateOption opt && opt.Id == svc.DefaultTemplateId)
            {
                _cboDefaultTemplate.SelectedIndex = i;
                break;
            }
        }
    }

    private void ClearEditor()
    {
        _editingId = 0;
        _txtCode.Text = "SA-";
        _txtName.Text = string.Empty;
        _numPrice.Value = 150000;
        _chkShowPrice.Checked = false;
        _cboDefaultTemplate.SelectedIndex = 0;
        _cboRdlFile.Text = "SieuAmDoi_2Anh.rdl";
        _chkActive.Checked = true;
        _txtCode.Focus();
    }

    private async Task SaveServiceAsync()
    {
        if (string.IsNullOrWhiteSpace(_txtCode.Text) || string.IsNullOrWhiteSpace(_txtName.Text))
        {
            MessageBox.Show("Vui lòng nhập Mã dịch vụ và Tên dịch vụ siêu âm.", "Thiếu thông tin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        try
        {
            var selectedTpl = (_cboDefaultTemplate.SelectedItem as TemplateOption)?.Id;
            var svc = new UltrasoundService
            {
                Id = _editingId,
                ServiceCode = _txtCode.Text.Trim().ToUpperInvariant(),
                ServiceName = _txtName.Text.Trim(),
                Price = _numPrice.Value,
                ShowPrice = _chkShowPrice.Checked,
                DefaultTemplateId = selectedTpl,
                ReportRdlFile = string.IsNullOrWhiteSpace(_cboRdlFile.Text) ? "SieuAmDoi_2Anh.rdl" : _cboRdlFile.Text.Trim(),
                SortOrder = (int)_numSort.Value,
                IsActive = _chkActive.Checked
            };

            await _runtime.Services.SaveAsync(svc);
            await ReloadAllAsync();
            MessageBox.Show("Đã lưu dịch vụ siêu âm thành công!", "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Lỗi lưu dịch vụ: {ex.Message}", "Lỗi MySQL", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task DeleteServiceAsync()
    {
        if (_editingId == 0) return;
        if (MessageBox.Show("Bạn có chắc muốn xóa dịch vụ này? (Khuyến nghị bỏ chọn 'Đang hoạt động' nếu đã có phiếu khám cũ)",
                "Xác nhận xóa", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
        {
            return;
        }

        try
        {
            await _runtime.Services.DeleteAsync(_editingId);
            ClearEditor();
            await ReloadAllAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Không thể xóa dịch vụ (đã phát sinh ca khám liên kết). Hãy chuyển trạng thái sang Ngừng áp dụng.\nChi tiết: {ex.Message}",
                "Không thể xóa", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private static void AddLabel(Control parent, string text, int x, int y)
    {
        parent.Controls.Add(new Label { Text = text, Location = new Point(x, y + 4), AutoSize = true });
    }

    private sealed record TemplateOption(uint? Id, string Display)
    {
        public override string ToString() => Display;
    }
}
