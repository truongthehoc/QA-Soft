using System.Drawing;
using System.Windows.Forms;

namespace QASoft.WinForms.Infrastructure;

public static class UiTheme
{
    public static readonly Color PrimaryDark = Color.FromArgb(11, 79, 108);
    public static readonly Color PrimaryAccent = Color.FromArgb(2, 132, 199);
    public static readonly Color SuccessGreen = Color.FromArgb(21, 128, 61);
    public static readonly Color DangerRed = Color.FromArgb(185, 28, 28);
    public static readonly Color WarningAmber = Color.FromArgb(180, 83, 9);
    public static readonly Color SurfaceLight = Color.FromArgb(241, 245, 249);
    public static readonly Color CardWhite = Color.White;
    public static readonly Color BorderSubtle = Color.FromArgb(203, 213, 225);
    public static readonly Color TextPrimary = Color.FromArgb(15, 23, 42);
    public static readonly Color TextMuted = Color.FromArgb(71, 85, 105);

    public static readonly Font FontRegular = new("Segoe UI", 9.5f, FontStyle.Regular);
    public static readonly Font FontBold = new("Segoe UI", 9.5f, FontStyle.Bold);
    public static readonly Font FontHeader = new("Segoe UI", 11.5f, FontStyle.Bold);
    public static readonly Font FontBanner = new("Segoe UI", 13f, FontStyle.Bold);
    public static readonly Font FontMono = new("Consolas", 10f, FontStyle.Regular);

    public static Button CreateActionButton(string text, Color backColor, int width = 135, int height = 34)
    {
        var btn = new Button
        {
            Text = text,
            BackColor = backColor,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = FontBold,
            Size = new Size(width, height),
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false
        };
        btn.FlatAppearance.BorderSize = 0;
        return btn;
    }

    public static Button CreateSecondaryButton(string text, int width = 120, int height = 32)
    {
        var btn = new Button
        {
            Text = text,
            BackColor = Color.White,
            ForeColor = TextPrimary,
            FlatStyle = FlatStyle.Flat,
            Font = FontRegular,
            Size = new Size(width, height),
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false
        };
        btn.FlatAppearance.BorderColor = BorderSubtle;
        btn.FlatAppearance.BorderSize = 1;
        return btn;
    }

    public static void StyleDataGridView(DataGridView grid)
    {
        grid.BackgroundColor = Color.White;
        grid.BorderStyle = BorderStyle.FixedSingle;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.GridColor = Color.FromArgb(226, 232, 240);
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = PrimaryDark,
            ForeColor = Color.White,
            Font = FontBold,
            Padding = new Padding(4)
        };
        grid.ColumnHeadersHeight = 34;
        grid.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Color.White,
            ForeColor = TextPrimary,
            SelectionBackColor = Color.FromArgb(224, 242, 254),
            SelectionForeColor = Color.FromArgb(12, 74, 110),
            Font = FontRegular,
            Padding = new Padding(3)
        };
        grid.RowHeadersVisible = false;
        grid.RowTemplate.Height = 30;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.MultiSelect = false;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.ReadOnly = true;
    }
}
