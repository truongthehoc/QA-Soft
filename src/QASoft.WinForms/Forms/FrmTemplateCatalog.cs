using System.Drawing;
using System.Windows.Forms;
using QASoft.Core.Models;
using QASoft.WinForms.Infrastructure;

namespace QASoft.WinForms.Forms;

/// <summary>
/// Phân hệ Danh mục Mô tả - Thư viện mẫu kết quả siêu âm (Mục 2.3).
/// Hỗ trợ Thêm mới, Chỉnh sửa, Nhân bản mẫu (Duplicate), Tìm theo dịch vụ/từ khóa và áp dụng vào màn hình khám.
/// </summary>
public sealed class FrmTemplateCatalog : Form
{
    private readonly AppRuntime _runtime;
    private readonly bool _pickerMode;
    private readonly ComboBox _cboFilterService;
    private readonly TextBox _txtSearchKeyword;
    private readonly DataGridView _grid;

    private readonly TextBox _txtCode;
    private readonly TextBox _txtName;
    private readonly TextBox _txtKeyword;
    private readonly ComboBox _cboService;
    private readonly ComboBox _cboGender;
    private readonly CheckBox _chkActive;
    private readonly TextBox _txtFindings;
    private readonly TextBox _txtConclusion;
    private readonly TextBox _txtRecommendation;

    private List<UltrasoundService> _services = new();
    private List<DescriptionTemplate> _templates = new();
    private uint _editingId;
    private readonly uint? _initialServiceFilter;

    public DescriptionTemplate? SelectedTemplate { get; private set; }

    public FrmTemplateCatalog(AppRuntime runtime, bool pickerMode = false, uint? initialServiceId = null)
    {
        _runtime = runtime;
        _pickerMode = pickerMode;
        _initialServiceFilter = initialServiceId;

        Text = pickerMode
            ? "Chọn Mẫu mô tả từ Thư viện chuẩn hóa"
            : "Danh mục Mô tả (Thư viện Mẫu kết quả Siêu âm)";
        Size = new Size(1160, 720);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = UiTheme.SurfaceLight;
        Font = UiTheme.FontRegular;

        var topFilter = new Panel
        {
            Dock = DockStyle.Top,
            Height = 52,
            BackColor = Color.White,
            Padding = new Padding(12, 10, 12, 10)
        };

        topFilter.Controls.Add(new Label { Text = "Lọc theo Dịch vụ:", Location = new Point(12, 16), AutoSize = true, Font = UiTheme.FontBold });
        _cboFilterService = new ComboBox { Location = new Point(138, 12), Size = new Size(250, 28), DropDownStyle = ComboBoxStyle.DropDownList };
        _cboFilterService.SelectedIndexChanged += async (_, _) => await LoadTemplatesAsync();

        topFilter.Controls.Add(new Label { Text = "Từ khóa / Tên mẫu:", Location = new Point(404, 16), AutoSize = true });
        _txtSearchKeyword = new TextBox { Location = new Point(540, 12), Size = new Size(230, 28) };
        _txtSearchKeyword.TextChanged += async (_, _) => await LoadTemplatesAsync();

        var btnDuplicate = UiTheme.CreateSecondaryButton("Nhân bản mẫu", 130, 32);
        btnDuplicate.Location = new Point(785, 10);
        btnDuplicate.Click += async (_, _) => await DuplicateSelectedAsync();
        topFilter.Controls.Add(btnDuplicate);

        if (_pickerMode)
        {
            var btnApply = UiTheme.CreateActionButton("Áp dụng vào ca khám ➔", UiTheme.PrimaryDark, 200, 32);
            btnApply.Location = new Point(928, 10);
            btnApply.Click += (_, _) => ApplySelectionAndClose();
            topFilter.Controls.Add(btnApply);
        }

        topFilter.Controls.Add(_cboFilterService);
        topFilter.Controls.Add(_txtSearchKeyword);

        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            SplitterDistance = 470,
            Padding = new Padding(10)
        };

        _grid = new DataGridView { Dock = DockStyle.Fill, AutoGenerateColumns = false };
        UiTheme.StyleDataGridView(_grid);
        _grid.Columns.AddRange(
            new DataGridViewTextBoxColumn { HeaderText = "Mã mẫu", DataPropertyName = "TemplateCode", Width = 95 },
            new DataGridViewTextBoxColumn { HeaderText = "Tên mẫu mô tả", DataPropertyName = "TemplateName", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill },
            new DataGridViewTextBoxColumn { HeaderText = "Từ khóa", DataPropertyName = "ShortcutKeyword", Width = 100 },
            new DataGridViewCheckBoxColumn { HeaderText = "Dùng", DataPropertyName = "IsActive", Width = 55 }
        );
        _grid.SelectionChanged += (_, _) => PopulateEditorFromSelection();
        if (_pickerMode)
        {
            _grid.CellDoubleClick += (_, _) => ApplySelectionAndClose();
        }
        split.Panel1.Controls.Add(_grid);

        var editor = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(14) };
        int y = 12;
        editor.Controls.Add(new Label { Text = "Mã mẫu:", Location = new Point(14, y + 4), AutoSize = true });
        _txtCode = new TextBox { Location = new Point(105, y), Size = new Size(140, 27) };
        editor.Controls.Add(new Label { Text = "Từ khóa:", Location = new Point(260, y + 4), AutoSize = true });
        _txtKeyword = new TextBox { Location = new Point(328, y), Size = new Size(165, 27) };
        _chkActive = new CheckBox { Text = "Đang dùng", Location = new Point(510, y + 3), AutoSize = true, Checked = true };
        editor.Controls.AddRange(new Control[] { _txtCode, _txtKeyword, _chkActive });

        y += 36;
        editor.Controls.Add(new Label { Text = "Tên mẫu (*):", Location = new Point(14, y + 4), AutoSize = true });
        _txtName = new TextBox { Location = new Point(105, y), Size = new Size(520, 27) };
        editor.Controls.Add(_txtName);

        y += 36;
        editor.Controls.Add(new Label { Text = "Dịch vụ:", Location = new Point(14, y + 4), AutoSize = true });
        _cboService = new ComboBox { Location = new Point(105, y), Size = new Size(310, 27), DropDownStyle = ComboBoxStyle.DropDownList };
        editor.Controls.Add(new Label { Text = "Giới tính:", Location = new Point(430, y + 4), AutoSize = true });
        _cboGender = new ComboBox { Location = new Point(505, y), Size = new Size(120, 27), DropDownStyle = ComboBoxStyle.DropDownList };
        _cboGender.Items.AddRange(new object[] { "", "Nữ", "Nam" });
        _cboGender.SelectedIndex = 0;
        editor.Controls.Add(_cboService);
        editor.Controls.Add(_cboGender);

        y += 38;
        editor.Controls.Add(new Label { Text = "Nội dung Mô tả hình ảnh chi tiết:", Location = new Point(14, y), AutoSize = true, Font = UiTheme.FontBold });
        y += 22;
        _txtFindings = new TextBox
        {
            Location = new Point(14, y),
            Size = new Size(615, 235),
            Multiline = true,
            ScrollBars = ScrollBars.Vertical
        };
        editor.Controls.Add(_txtFindings);

        y += 244;
        editor.Controls.Add(new Label { Text = "Nội dung Kết luận chuẩn hóa:", Location = new Point(14, y), AutoSize = true, Font = UiTheme.FontBold });
        y += 22;
        _txtConclusion = new TextBox
        {
            Location = new Point(14, y),
            Size = new Size(615, 68),
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            Font = UiTheme.FontBold
        };
        editor.Controls.Add(_txtConclusion);

        y += 76;
        editor.Controls.Add(new Label { Text = "Lời khuyên / Đề nghị:", Location = new Point(14, y), AutoSize = true });
        y += 22;
        _txtRecommendation = new TextBox
        {
            Location = new Point(14, y),
            Size = new Size(615, 48),
            Multiline = true
        };
        editor.Controls.Add(_txtRecommendation);

        y += 58;
        var btnNew = UiTheme.CreateSecondaryButton("+ Thêm mẫu mới", 135, 34);
        btnNew.Location = new Point(14, y);
        btnNew.Click += (_, _) => ClearEditor();

        var btnSave = UiTheme.CreateActionButton("Lưu mẫu mô tả", UiTheme.SuccessGreen, 155, 34);
        btnSave.Location = new Point(160, y);
        btnSave.Click += async (_, _) => await SaveCurrentTemplateAsync();

        var btnDelete = UiTheme.CreateActionButton("Xóa mẫu", UiTheme.DangerRed, 105, 34);
        btnDelete.Location = new Point(326, y);
        btnDelete.Click += async (_, _) => await DeleteCurrentTemplateAsync();

        editor.Controls.AddRange(new Control[] { btnNew, btnSave, btnDelete });
        split.Panel2.Controls.Add(editor);

        Controls.Add(split);
        Controls.Add(topFilter);

        Shown += async (_, _) => await InitializeCatalogAsync();
    }

    private async Task InitializeCatalogAsync()
    {
        _services = await _runtime.Services.GetAllAsync(activeOnly: false);

        _cboFilterService.Items.Clear();
        _cboFilterService.Items.Add(new ServiceOption(null, "-- Tất cả dịch vụ --"));
        _cboService.Items.Clear();
        _cboService.Items.Add(new ServiceOption(null, "-- Dùng chung mọi dịch vụ --"));

        var filterIdx = 0;
        foreach (var s in _services)
        {
            var opt = new ServiceOption(s.Id, s.ServiceName);
            _cboFilterService.Items.Add(opt);
            _cboService.Items.Add(opt);
            if (_initialServiceFilter.HasValue && s.Id == _initialServiceFilter.Value)
            {
                filterIdx = _cboFilterService.Items.Count - 1;
            }
        }

        _cboService.SelectedIndex = 0;
        _cboFilterService.SelectedIndex = filterIdx;
        await LoadTemplatesAsync();
    }

    private async Task LoadTemplatesAsync()
    {
        var filterSvc = (_cboFilterService.SelectedItem as ServiceOption)?.Id;
        _templates = await _runtime.Templates.SearchAsync(filterSvc, _txtSearchKeyword.Text, activeOnly: _pickerMode);
        _grid.DataSource = _templates;
    }

    private void PopulateEditorFromSelection()
    {
        if (_grid.CurrentRow?.DataBoundItem is not DescriptionTemplate tpl) return;
        _editingId = tpl.Id;
        _txtCode.Text = tpl.TemplateCode;
        _txtName.Text = tpl.TemplateName;
        _txtKeyword.Text = tpl.ShortcutKeyword;
        _chkActive.Checked = tpl.IsActive;
        _cboGender.SelectedItem = _cboGender.Items.Contains(tpl.GenderFilter) ? tpl.GenderFilter : "";
        _txtFindings.Text = (tpl.FindingsContent ?? string.Empty).Replace("\n", Environment.NewLine);
        _txtConclusion.Text = (tpl.ConclusionContent ?? string.Empty).Replace("\n", Environment.NewLine);
        _txtRecommendation.Text = (tpl.RecommendationContent ?? string.Empty).Replace("\n", Environment.NewLine);

        _cboService.SelectedIndex = 0;
        for (var i = 0; i < _cboService.Items.Count; i++)
        {
            if (_cboService.Items[i] is ServiceOption opt && opt.Id == tpl.ServiceId)
            {
                _cboService.SelectedIndex = i;
                break;
            }
        }
    }

    private void ClearEditor()
    {
        _editingId = 0;
        _txtCode.Text = $"M-{DateTime.Now:yyMMddHHmm}";
        _txtName.Text = string.Empty;
        _txtKeyword.Text = string.Empty;
        _chkActive.Checked = true;
        _txtFindings.Text = string.Empty;
        _txtConclusion.Text = string.Empty;
        _txtRecommendation.Text = string.Empty;
        _txtName.Focus();
    }

    private async Task SaveCurrentTemplateAsync()
    {
        if (string.IsNullOrWhiteSpace(_txtName.Text))
        {
            MessageBox.Show("Vui lòng nhập Tên mẫu mô tả.", "Thiếu thông tin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        try
        {
            var svcId = (_cboService.SelectedItem as ServiceOption)?.Id;
            var tpl = new DescriptionTemplate
            {
                Id = _editingId,
                TemplateCode = _txtCode.Text.Trim().ToUpperInvariant(),
                TemplateName = _txtName.Text.Trim(),
                ShortcutKeyword = _txtKeyword.Text.Trim(),
                ServiceId = svcId,
                GenderFilter = _cboGender.SelectedItem?.ToString() ?? string.Empty,
                FindingsContent = _txtFindings.Text.Trim(),
                ConclusionContent = _txtConclusion.Text.Trim(),
                RecommendationContent = _txtRecommendation.Text.Trim(),
                IsActive = _chkActive.Checked
            };

            await _runtime.Templates.SaveAsync(tpl);
            await LoadTemplatesAsync();
            MessageBox.Show("Đã lưu mẫu mô tả thành công!", "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Lỗi lưu mẫu mô tả: {ex.Message}", "Lỗi MySQL", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task DuplicateSelectedAsync()
    {
        if (_grid.CurrentRow?.DataBoundItem is not DescriptionTemplate tpl) return;
        try
        {
            await _runtime.Templates.DuplicateAsync(tpl.Id);
            await LoadTemplatesAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Lỗi nhân bản mẫu: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task DeleteCurrentTemplateAsync()
    {
        if (_editingId == 0) return;
        if (MessageBox.Show("Bạn có chắc muốn xóa mẫu mô tả này?", "Xác nhận xóa",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
        {
            return;
        }

        await _runtime.Templates.DeleteAsync(_editingId);
        ClearEditor();
        await LoadTemplatesAsync();
    }

    private void ApplySelectionAndClose()
    {
        if (_grid.CurrentRow?.DataBoundItem is not DescriptionTemplate tpl) return;
        SelectedTemplate = tpl;
        DialogResult = DialogResult.OK;
        Close();
    }

    private sealed record ServiceOption(uint? Id, string Display)
    {
        public override string ToString() => Display;
    }
}
