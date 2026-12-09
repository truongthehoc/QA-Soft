using System.Drawing;
using System.Windows.Forms;
using QASoft.Core.Models;
using QASoft.WinForms.Infrastructure;

namespace QASoft.WinForms.Forms;

/// <summary>
/// Hộp thoại lưu nhanh nội dung bác sĩ vừa soạn trên màn hình trả kết quả thành Mẫu mô tả mới (Mục 2.3 - Phím tắt F6).
/// </summary>
public sealed class FrmSaveAsTemplateDialog : Form
{
    private readonly AppRuntime _runtime;
    private readonly uint? _serviceId;
    private readonly string _findings;
    private readonly string _conclusion;
    private readonly string _recommendation;
    private readonly TextBox _txtCode;
    private readonly TextBox _txtName;
    private readonly TextBox _txtKeyword;

    public DescriptionTemplate? CreatedTemplate { get; private set; }

    public FrmSaveAsTemplateDialog(
        AppRuntime runtime,
        uint? serviceId,
        string findings,
        string conclusion,
        string recommendation)
    {
        _runtime = runtime;
        _serviceId = serviceId;
        _findings = findings;
        _conclusion = conclusion;
        _recommendation = recommendation;

        Text = "Lưu nội dung đang soạn thành Mẫu mô tả mới";
        Size = new Size(510, 260);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Color.White;
        Font = UiTheme.FontRegular;

        int y = 22;
        Controls.Add(new Label { Text = "Mã mẫu mô tả:", Location = new Point(20, y + 4), AutoSize = true });
        _txtCode = new TextBox { Location = new Point(165, y), Size = new Size(305, 27), Text = $"M-{DateTime.Now:yyMMddHHmm}" };
        Controls.Add(_txtCode);

        y += 40;
        Controls.Add(new Label { Text = "Tên mẫu kết quả (*):", Location = new Point(20, y + 4), AutoSize = true });
        _txtName = new TextBox { Location = new Point(165, y), Size = new Size(305, 27) };
        Controls.Add(_txtName);

        y += 40;
        Controls.Add(new Label { Text = "Từ khóa gợi nhớ:", Location = new Point(20, y + 4), AutoSize = true });
        _txtKeyword = new TextBox { Location = new Point(165, y), Size = new Size(305, 27) };
        Controls.Add(_txtKeyword);

        y += 52;
        var btnSave = UiTheme.CreateActionButton("Lưu vào Thư viện mẫu", UiTheme.SuccessGreen, 190, 36);
        btnSave.Location = new Point(165, y);
        btnSave.Click += async (_, _) => await SaveTemplateAsync();

        var btnCancel = UiTheme.CreateSecondaryButton("Hủy", 105, 36);
        btnCancel.Location = new Point(365, y);
        btnCancel.Click += (_, _) => Close();

        Controls.Add(btnSave);
        Controls.Add(btnCancel);

        Shown += (_, _) => _txtName.Focus();
    }

    private async Task SaveTemplateAsync()
    {
        if (string.IsNullOrWhiteSpace(_txtName.Text))
        {
            MessageBox.Show("Vui lòng đặt tên cho mẫu mô tả mới.", "Thiếu thông tin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _txtName.Focus();
            return;
        }

        try
        {
            var tpl = new DescriptionTemplate
            {
                TemplateCode = _txtCode.Text.Trim().ToUpperInvariant(),
                TemplateName = _txtName.Text.Trim(),
                ShortcutKeyword = _txtKeyword.Text.Trim(),
                ServiceId = _serviceId,
                FindingsContent = _findings,
                ConclusionContent = _conclusion,
                RecommendationContent = _recommendation,
                IsActive = true
            };

            CreatedTemplate = await _runtime.Templates.SaveAsync(tpl);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Lỗi lưu mẫu mô tả mới: {ex.Message}", "Lỗi MySQL", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
