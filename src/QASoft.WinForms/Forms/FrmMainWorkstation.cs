using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using QASoft.Core.Models;
using QASoft.Core.Services;
using QASoft.WinForms.Infrastructure;

namespace QASoft.WinForms.Forms;

/// <summary>
/// Màn hình làm việc trung tâm của Bác sĩ Siêu âm (Mục 3.1 - Quy trình khép kín):
/// - Cột Trái: Tìm nhanh Bệnh nhân, Tiếp nhận mới [F1] và Xem lại Lịch sử Siêu âm thông minh (MySQL Text + Local Ảnh/PDF).
/// - Cột Giữa: Chọn Dịch vụ siêu âm (tự nạp mẫu mặc định &amp; file .rdl), chọn Mẫu mô tả [F4], soạn thảo Mô tả - Kết luận - Lời khuyên, Lưu thành mẫu mới [F6].
/// - Cột Phải: Đính kèm 2-4 hình ảnh siêu âm (hỗ trợ chọn file &amp; kéo thả), sắp xếp thứ tự ▲/▼, nhập chú thích từng ảnh, xem trước lưới 2x2, Lưu đồng bộ [F2] và Xem/In Report đôi [F5].
/// </summary>
public sealed class FrmMainWorkstation : Form
{
    private readonly AppRuntime _runtime;
    private readonly System.Windows.Forms.Timer _periodicUpdateTimer;

    // Left column controls
    private TextBox _txtQuickPatientSearch = null!;
    private DataGridView _gridPatients = null!;
    private DataGridView _gridPatientHistory = null!;
    private Button _btnOpenHistoryPdf = null!;
    private Button _btnOpenHistoryFolder = null!;

    // Center column controls
    private Label _lblPatientBannerTitle = null!;
    private Label _lblPatientBannerSub = null!;
    private ComboBox _cboService = null!;
    private ComboBox _cboQuickTemplate = null!;
    private TextBox _txtDoctorName = null!;
    private TextBox _txtClinicalDiagnosis = null!;
    private TextBox _txtFindings = null!;
    private TextBox _txtConclusion = null!;
    private TextBox _txtRecommendation = null!;

    // Right column controls
    private ComboBox _cboRdlReport = null!;
    private ListBox _lstImages = null!;
    private TextBox _txtImageCaption = null!;
    private readonly PictureBox[] _thumbBoxes = new PictureBox[4];
    private readonly Label[] _thumbLabels = new Label[4];
    private Label _lblStatusFooter = null!;

    // State
    private List<Patient> _patientList = new();
    private List<UltrasoundVisit> _historyList = new();
    private List<UltrasoundService> _activeServices = new();
    private List<DescriptionTemplate> _serviceTemplates = new();
    private readonly List<VisitImageItem> _currentImages = new();

    private Patient? _activePatient;
    private UltrasoundVisit? _editingVisit;
    private bool _suppressServiceChangeTemplateLoad;
    private bool _suppressCaptionSync;
    private bool _isCheckingUpdate;

    public FrmMainWorkstation(AppRuntime runtime)
    {
        _runtime = runtime;

        Text = $"QA-SOFT SIÊU ÂM v{VersionCheckerService.GetCurrentClientVersion()} — {_runtime.Config.Clinic.ClinicName}";
        Size = new Size(1440, 860);
        MinimumSize = new Size(1220, 740);
        StartPosition = FormStartPosition.CenterScreen;
        WindowState = FormWindowState.Maximized;
        KeyPreview = true;
        BackColor = UiTheme.SurfaceLight;
        Font = UiTheme.FontRegular;

        BuildLayout();

        _periodicUpdateTimer = new System.Windows.Forms.Timer
        {
            Interval = Math.Max(5, _runtime.Config.Update.PeriodicCheckIntervalMinutes) * 60 * 1000
        };
        _periodicUpdateTimer.Tick += async (_, _) => await RunPeriodicUpdateCheckAsync();

        KeyDown += HandleWorkstationShortcuts;
        Shown += async (_, _) => await InitializeWorkstationDataAsync();
        FormClosed += (_, _) =>
        {
            _periodicUpdateTimer.Stop();
            _periodicUpdateTimer.Dispose();
            ClearThumbnails();
        };
    }

    private void BuildLayout()
    {
        // 1. Top Menu & Navigation Strip
        var topNav = new Panel
        {
            Dock = DockStyle.Top,
            Height = 48,
            BackColor = UiTheme.PrimaryDark,
            Padding = new Padding(12, 7, 12, 7)
        };

        var lblBrand = new Label
        {
            Text = "QA-SOFT SIÊU ÂM  |  HYBRID STORAGE",
            ForeColor = Color.White,
            Font = UiTheme.FontHeader,
            Location = new Point(14, 12),
            AutoSize = true
        };
        topNav.Controls.Add(lblBrand);

        var navButtonsFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            Width = 920,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = Color.Transparent
        };

        var btnSettings = CreateNavButton("⚙ Cài đặt hệ thống [F9]", 175);
        btnSettings.Click += async (_, _) => await OpenSystemSettingsAsync();

        var btnTemplates = CreateNavButton("📋 Thư viện Mẫu mô tả [F4]", 195);
        btnTemplates.Click += async (_, _) => await OpenTemplateCatalogAsync(pickerMode: false);

        var btnServices = CreateNavButton("🩺 Danh mục Dịch vụ", 160);
        btnServices.Click += async (_, _) => await OpenServiceCatalogAsync();

        var btnPatients = CreateNavButton("👥 Danh mục Bệnh nhân", 175);
        btnPatients.Click += async (_, _) => await OpenPatientCatalogAsync();

        var btnNewCase = UiTheme.CreateActionButton("+ Ca khám mới [F1]", UiTheme.SuccessGreen, 160, 33);
        btnNewCase.Click += async (_, _) => await StartNewPatientIntakeAsync();

        navButtonsFlow.Controls.AddRange(new Control[] { btnSettings, btnTemplates, btnServices, btnPatients, btnNewCase });
        topNav.Controls.Add(navButtonsFlow);

        // 2. Status Bar
        var footerBar = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 28,
            BackColor = Color.FromArgb(30, 41, 59),
            Padding = new Padding(12, 4, 12, 4)
        };
        _lblStatusFooter = new Label
        {
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(226, 232, 240),
            Text = "Phím tắt: [F1] Tiếp nhận BN mới  |  [F2] Lưu kết quả (Server+Local)  |  [F3] Tìm BN  |  [F4] Chọn mẫu mô tả  |  [F5] Xem & In .rdl  |  [F6] Lưu thành mẫu mới  |  [F9] Cài đặt"
        };
        footerBar.Controls.Add(_lblStatusFooter);

        // 3. Three-Column Responsive TableLayoutPanel
        var mainGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            Padding = new Padding(8)
        };
        mainGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 26f)); // Left: Patient & History
        mainGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45f)); // Center: Clinical Editor
        mainGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 29f)); // Right: Images & Report Actions
        mainGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        mainGrid.Controls.Add(BuildLeftPatientAndHistoryColumn(), 0, 0);
        mainGrid.Controls.Add(BuildCenterExamEditorColumn(), 1, 0);
        mainGrid.Controls.Add(BuildRightImagesAndActionsColumn(), 2, 0);

        Controls.Add(mainGrid);
        Controls.Add(footerBar);
        Controls.Add(topNav);
    }

    private Control BuildLeftPatientAndHistoryColumn()
    {
        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            SplitterDistance = 360,
            BackColor = UiTheme.SurfaceLight
        };

        // Top: Patient Search & Quick List
        var patientCard = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(8) };
        var topSearchPanel = new Panel { Dock = DockStyle.Top, Height = 68 };

        var lblTitle = new Label
        {
            Text = "1. TIẾP NHẬN / CHỌN BỆNH NHÂN [F3]",
            Font = UiTheme.FontBold,
            ForeColor = UiTheme.PrimaryDark,
            Location = new Point(2, 2),
            AutoSize = true
        };

        _txtQuickPatientSearch = new TextBox
        {
            Location = new Point(2, 26),
            Size = new Size(210, 28),
            PlaceholderText = "Mã BN, Họ tên hoặc SĐT..."
        };
        _txtQuickPatientSearch.TextChanged += async (_, _) => await RefreshPatientListAsync();

        var btnAddPt = UiTheme.CreateActionButton("+ Mới", UiTheme.SuccessGreen, 62, 28);
        btnAddPt.Location = new Point(218, 25);
        btnAddPt.Click += async (_, _) => await StartNewPatientIntakeAsync();

        var btnEditPt = UiTheme.CreateSecondaryButton("Sửa", 52, 28);
        btnEditPt.Location = new Point(284, 25);
        btnEditPt.Click += async (_, _) => await EditActivePatientAsync();

        topSearchPanel.Controls.AddRange(new Control[] { lblTitle, _txtQuickPatientSearch, btnAddPt, btnEditPt });

        _gridPatients = new DataGridView { Dock = DockStyle.Fill, AutoGenerateColumns = false };
        UiTheme.StyleDataGridView(_gridPatients);
        _gridPatients.Columns.AddRange(
            new DataGridViewTextBoxColumn { HeaderText = "Mã BN", DataPropertyName = "PatientCode", Width = 98 },
            new DataGridViewTextBoxColumn { HeaderText = "Họ và tên", DataPropertyName = "FullName", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill },
            new DataGridViewTextBoxColumn { HeaderText = "NS", DataPropertyName = "BirthYear", Width = 48 },
            new DataGridViewTextBoxColumn { HeaderText = "SĐT", DataPropertyName = "Phone", Width = 88 }
        );
        _gridPatients.SelectionChanged += async (_, _) =>
        {
            if (_gridPatients.CurrentRow?.DataBoundItem is Patient pt && pt.Id != _activePatient?.Id)
            {
                await SelectPatientForNewOrHistoryExamAsync(pt);
            }
        };

        patientCard.Controls.Add(_gridPatients);
        patientCard.Controls.Add(topSearchPanel);
        split.Panel1.Controls.Add(patientCard);

        // Bottom: Smart Patient Ultrasound History
        var historyCard = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(8) };
        var histHeader = new Panel { Dock = DockStyle.Top, Height = 58 };
        var lblHist = new Label
        {
            Text = "LỊCH SỬ SIÊU ÂM CỦA BỆNH NHÂN (Mới nhất trên cùng)",
            Font = UiTheme.FontBold,
            ForeColor = UiTheme.PrimaryDark,
            Location = new Point(2, 2),
            AutoSize = true
        };

        var btnNewVisitForPt = UiTheme.CreateActionButton("+ Tạo phiếu mới", UiTheme.PrimaryAccent, 122, 27);
        btnNewVisitForPt.Location = new Point(2, 26);
        btnNewVisitForPt.Click += (_, _) => PrepareBlankVisitForActivePatient();

        _btnOpenHistoryPdf = UiTheme.CreateSecondaryButton("Mở PDF lưu", 98, 27);
        _btnOpenHistoryPdf.Location = new Point(130, 26);
        _btnOpenHistoryPdf.Click += (_, _) => OpenActiveVisitLocalPdf();

        _btnOpenHistoryFolder = UiTheme.CreateSecondaryButton("Mở Folder ảnh", 108, 27);
        _btnOpenHistoryFolder.Location = new Point(232, 26);
        _btnOpenHistoryFolder.Click += (_, _) => OpenActiveVisitLocalFolder();

        histHeader.Controls.AddRange(new Control[] { lblHist, btnNewVisitForPt, _btnOpenHistoryPdf, _btnOpenHistoryFolder });

        _gridPatientHistory = new DataGridView { Dock = DockStyle.Fill, AutoGenerateColumns = false };
        UiTheme.StyleDataGridView(_gridPatientHistory);
        _gridPatientHistory.Columns.AddRange(
            new DataGridViewTextBoxColumn { HeaderText = "Ngày khám", DataPropertyName = "VisitDate", Width = 108, DefaultCellStyle = { Format = "dd/MM/yy HH:mm" } },
            new DataGridViewTextBoxColumn { HeaderText = "Dịch vụ / Kết luận", DataPropertyName = "ServiceName", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill },
            new DataGridViewTextBoxColumn { HeaderText = "Ảnh", DataPropertyName = "ImageCount", Width = 42 }
        );
        _gridPatientHistory.CellClick += (_, _) =>
        {
            if (_gridPatientHistory.CurrentRow?.DataBoundItem is UltrasoundVisit pastVisit)
            {
                LoadHistoricalVisitIntoEditor(pastVisit);
            }
        };

        historyCard.Controls.Add(_gridPatientHistory);
        historyCard.Controls.Add(histHeader);
        split.Panel2.Controls.Add(historyCard);

        return split;
    }

    private Control BuildCenterExamEditorColumn()
    {
        var card = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(12) };

        // Patient Banner
        var banner = new Panel
        {
            Dock = DockStyle.Top,
            Height = 62,
            BackColor = Color.FromArgb(240, 249, 255),
            BorderStyle = BorderStyle.FixedSingle,
            Padding = new Padding(10, 6, 10, 6)
        };
        _lblPatientBannerTitle = new Label
        {
            Text = "CHƯA CHỌN BỆNH NHÂN (Bấm F1 để tiếp nhận mới hoặc chọn bên trái)",
            Font = UiTheme.FontHeader,
            ForeColor = UiTheme.PrimaryDark,
            Location = new Point(10, 6),
            AutoSize = true
        };
        _lblPatientBannerSub = new Label
        {
            Text = "Mã BN: ---  |  Tuổi: ---  |  Giới tính: ---  |  Địa chỉ: ---",
            ForeColor = UiTheme.TextMuted,
            Location = new Point(10, 34),
            AutoSize = true
        };
        banner.Controls.Add(_lblPatientBannerTitle);
        banner.Controls.Add(_lblPatientBannerSub);

        // Service & Template Selector Strip
        var selectorPanel = new Panel { Dock = DockStyle.Top, Height = 108, Padding = new Padding(0, 8, 0, 4) };

        selectorPanel.Controls.Add(new Label { Text = "2. Dịch vụ Siêu âm:", Location = new Point(2, 11), AutoSize = true, Font = UiTheme.FontBold });
        _cboService = new ComboBox
        {
            Location = new Point(138, 7),
            Size = new Size(275, 28),
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        _cboService.SelectedIndexChanged += async (_, _) => await OnServiceSelectionChangedAsync();

        selectorPanel.Controls.Add(new Label { Text = "Bác sĩ:", Location = new Point(422, 11), AutoSize = true });
        _txtDoctorName = new TextBox
        {
            Location = new Point(472, 7),
            Size = new Size(155, 27),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            Text = _runtime.Config.Clinic.DoctorName
        };

        selectorPanel.Controls.Add(new Label { Text = "3. Mẫu mô tả:", Location = new Point(2, 43), AutoSize = true, Font = UiTheme.FontBold });
        _cboQuickTemplate = new ComboBox
        {
            Location = new Point(138, 39),
            Size = new Size(275, 28),
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        _cboQuickTemplate.SelectedIndexChanged += (_, _) => ApplyQuickSelectedTemplate();

        var btnBrowseTemplates = UiTheme.CreateSecondaryButton("Thư viện [F4]", 102, 28);
        btnBrowseTemplates.Location = new Point(418, 39);
        btnBrowseTemplates.Click += async (_, _) => await OpenTemplateCatalogAsync(pickerMode: true);

        var btnSaveAsTpl = UiTheme.CreateSecondaryButton("+ Lưu mẫu [F6]", 105, 28);
        btnSaveAsTpl.Location = new Point(524, 39);
        btnSaveAsTpl.Click += (_, _) => SaveCurrentDraftAsNewTemplate();

        selectorPanel.Controls.Add(new Label { Text = "Chỉ định / Lâm sàng:", Location = new Point(2, 76), AutoSize = true });
        _txtClinicalDiagnosis = new TextBox
        {
            Location = new Point(138, 72),
            Size = new Size(489, 27),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            PlaceholderText = "Triệu chứng lâm sàng / Yêu cầu khảo sát..."
        };

        selectorPanel.Controls.AddRange(new Control[]
        {
            _cboService, _txtDoctorName, _cboQuickTemplate,
            btnBrowseTemplates, btnSaveAsTpl, _txtClinicalDiagnosis
        });

        // Editors Table (Findings / Conclusion / Recommendation)
        var editorsGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 6
        };
        editorsGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        editorsGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 24f));
        editorsGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 64f)); // Findings
        editorsGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 24f));
        editorsGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 22f)); // Conclusion
        editorsGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 24f));
        editorsGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 14f)); // Recommendation

        editorsGrid.Controls.Add(new Label
        {
            Text = "MÔ TẢ CHI TIẾT HÌNH ẢNH SIÊU ÂM:",
            Font = UiTheme.FontBold,
            ForeColor = UiTheme.PrimaryDark,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.BottomLeft
        }, 0, 0);

        _txtFindings = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            AcceptsReturn = true,
            Font = new Font("Segoe UI", 10f)
        };
        editorsGrid.Controls.Add(_txtFindings, 0, 1);

        editorsGrid.Controls.Add(new Label
        {
            Text = "KẾT LUẬN CHẨN ĐOÁN (*):",
            Font = UiTheme.FontBold,
            ForeColor = UiTheme.DangerRed,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.BottomLeft
        }, 0, 2);

        _txtConclusion = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            ForeColor = Color.FromArgb(153, 27, 27),
            BackColor = Color.FromArgb(254, 242, 242)
        };
        editorsGrid.Controls.Add(_txtConclusion, 0, 3);

        editorsGrid.Controls.Add(new Label
        {
            Text = "LỜI KHUYÊN / ĐỀ NGHỊ:",
            Font = UiTheme.FontBold,
            ForeColor = UiTheme.TextMuted,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.BottomLeft
        }, 0, 4);

        _txtRecommendation = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ScrollBars = ScrollBars.Vertical
        };
        editorsGrid.Controls.Add(_txtRecommendation, 0, 5);

        card.Controls.Add(editorsGrid);
        card.Controls.Add(selectorPanel);
        card.Controls.Add(banner);

        return card;
    }

    private Control BuildRightImagesAndActionsColumn()
    {
        var card = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(10),
            AllowDrop = true
        };
        card.DragEnter += (_, e) =>
        {
            if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true)
            {
                e.Effect = DragDropEffects.Copy;
            }
        };
        card.DragDrop += (_, e) =>
        {
            if (e.Data?.GetData(DataFormats.FileDrop) is string[] files)
            {
                AppendImageFiles(files);
            }
        };

        var topControls = new Panel { Dock = DockStyle.Top, Height = 195 };

        topControls.Controls.Add(new Label
        {
            Text = "4. HÌNH ẢNH SIÊU ÂM (2 - 4 ẢNH) & REPORT ĐÔI",
            Font = UiTheme.FontBold,
            ForeColor = UiTheme.PrimaryDark,
            Location = new Point(2, 2),
            AutoSize = true
        });

        topControls.Controls.Add(new Label { Text = "Mẫu .rdl:", Location = new Point(2, 30), AutoSize = true });
        _cboRdlReport = new ComboBox
        {
            Location = new Point(72, 26),
            Size = new Size(285, 27),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        topControls.Controls.Add(_cboRdlReport);

        var btnPickImages = UiTheme.CreateActionButton("+ Chọn ảnh Capture...", UiTheme.PrimaryAccent, 165, 30);
        btnPickImages.Location = new Point(2, 60);
        btnPickImages.Click += (_, _) => PickImagesFromDialog();

        var btnUp = UiTheme.CreateSecondaryButton("▲", 38, 30);
        btnUp.Location = new Point(173, 60);
        btnUp.Click += (_, _) => MoveSelectedImage(-1);

        var btnDown = UiTheme.CreateSecondaryButton("▼", 38, 30);
        btnDown.Location = new Point(215, 60);
        btnDown.Click += (_, _) => MoveSelectedImage(1);

        var btnRemoveImg = UiTheme.CreateSecondaryButton("Xóa ảnh", 72, 30);
        btnRemoveImg.Location = new Point(257, 60);
        btnRemoveImg.Click += (_, _) => RemoveSelectedImage();

        var btnClearImgs = UiTheme.CreateSecondaryButton("Xóa hết", 68, 30);
        btnClearImgs.Location = new Point(332, 60);
        btnClearImgs.Click += (_, _) =>
        {
            _currentImages.Clear();
            RefreshImageListAndThumbnails();
        };

        _lstImages = new ListBox
        {
            Location = new Point(2, 95),
            Size = new Size(380, 64),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        _lstImages.SelectedIndexChanged += (_, _) => SyncCaptionEditorFromSelectedImage();

        topControls.Controls.Add(new Label { Text = "Chú thích ảnh:", Location = new Point(2, 166), AutoSize = true });
        _txtImageCaption = new TextBox
        {
            Location = new Point(98, 163),
            Size = new Size(284, 26),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            PlaceholderText = "VD: Gan phải / Thận trái / Nang thùy phải..."
        };
        _txtImageCaption.TextChanged += (_, _) => UpdateSelectedImageCaption();

        topControls.Controls.AddRange(new Control[]
        {
            btnPickImages, btnUp, btnDown, btnRemoveImg, btnClearImgs,
            _lstImages, _txtImageCaption
        });

        // 2x2 Thumbnail Grid
        var thumbGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            Padding = new Padding(2, 6, 2, 6)
        };
        thumbGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        thumbGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        thumbGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
        thumbGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));

        for (var i = 0; i < 4; i++)
        {
            var cell = new Panel
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Color.FromArgb(15, 23, 42),
                Margin = new Padding(3)
            };

            var lbl = new Label
            {
                Dock = DockStyle.Bottom,
                Height = 22,
                Text = $"Khung ảnh {i + 1} (Trống)",
                ForeColor = Color.White,
                BackColor = Color.FromArgb(30, 41, 59),
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 8.5f)
            };

            var pic = new PictureBox
            {
                Dock = DockStyle.Fill,
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.FromArgb(15, 23, 42)
            };
            var capturedIndex = i;
            pic.Click += (_, _) =>
            {
                if (capturedIndex < _lstImages.Items.Count)
                {
                    _lstImages.SelectedIndex = capturedIndex;
                }
            };

            cell.Controls.Add(pic);
            cell.Controls.Add(lbl);
            _thumbBoxes[i] = pic;
            _thumbLabels[i] = lbl;
            thumbGrid.Controls.Add(cell, i % 2, i / 2);
        }

        // Bottom Action Buttons (Save Sync + Print/Preview .rdl + Export PDF)
        var actionPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 92,
            ColumnCount = 2,
            RowCount = 2,
            Padding = new Padding(0, 6, 0, 0)
        };
        actionPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        actionPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        actionPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 55f));
        actionPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 45f));

        var btnSaveSync = UiTheme.CreateActionButton("💾 LƯU KẾT QUẢ [F2]", UiTheme.SuccessGreen);
        btnSaveSync.Dock = DockStyle.Fill;
        btnSaveSync.Margin = new Padding(3);
        btnSaveSync.Click += async (_, _) => await SaveVisitHybridSyncAsync(openPreviewAfterSave: false);

        var btnSaveAndPrint = UiTheme.CreateActionButton("🖨 XEM & IN .RDL [F5]", UiTheme.PrimaryDark);
        btnSaveAndPrint.Dock = DockStyle.Fill;
        btnSaveAndPrint.Margin = new Padding(3);
        btnSaveAndPrint.Click += async (_, _) => await OpenReportPreviewAsync();

        var btnQuickPdf = UiTheme.CreateSecondaryButton("📄 Xuất PDF riêng");
        btnQuickPdf.Dock = DockStyle.Fill;
        btnQuickPdf.Margin = new Padding(3);
        btnQuickPdf.Click += async (_, _) => await QuickExportPdfToDesktopOrDialogAsync();

        var btnOpenLocalFolder = UiTheme.CreateSecondaryButton("📁 Mở thư mục Local");
        btnOpenLocalFolder.Dock = DockStyle.Fill;
        btnOpenLocalFolder.Margin = new Padding(3);
        btnOpenLocalFolder.Click += (_, _) => OpenActiveVisitLocalFolder();

        actionPanel.Controls.Add(btnSaveSync, 0, 0);
        actionPanel.Controls.Add(btnSaveAndPrint, 1, 0);
        actionPanel.Controls.Add(btnQuickPdf, 0, 1);
        actionPanel.Controls.Add(btnOpenLocalFolder, 1, 1);

        card.Controls.Add(thumbGrid);
        card.Controls.Add(actionPanel);
        card.Controls.Add(topControls);

        return card;
    }

    private async Task InitializeWorkstationDataAsync()
    {
        try
        {
            _runtime.StorageService.EnsureWorkspaceDirectories(_runtime.Config.Storage);
            ReloadRdlDropdown();

            _activeServices = await _runtime.Services.GetAllAsync(activeOnly: true);
            _cboService.DataSource = null;
            _cboService.DisplayMember = nameof(UltrasoundService.ServiceName);
            _cboService.ValueMember = nameof(UltrasoundService.Id);
            _cboService.DataSource = _activeServices;

            await RefreshPatientListAsync();
            _periodicUpdateTimer.Start();
        }
        catch (Exception ex)
        {
            SetStatus($"Chưa thể tải dữ liệu từ MySQL: {ex.Message}. Nhấn F9 để kiểm tra cấu hình kết nối.");
        }
    }

    private void ReloadRdlDropdown()
    {
        var current = _cboRdlReport.SelectedItem?.ToString();
        _cboRdlReport.Items.Clear();

        var dir = _runtime.Config.Storage.ReportsFolderPath;
        if (Directory.Exists(dir))
        {
            foreach (var f in Directory.GetFiles(dir, "*.rdl").Select(Path.GetFileName).Where(n => n is not null))
            {
                _cboRdlReport.Items.Add(f!);
            }
        }

        if (!_cboRdlReport.Items.Contains("SieuAmDoi_2Anh.rdl"))
            _cboRdlReport.Items.Add("SieuAmDoi_2Anh.rdl");
        if (!_cboRdlReport.Items.Contains("SieuAmDoi_4Anh.rdl"))
            _cboRdlReport.Items.Add("SieuAmDoi_4Anh.rdl");

        if (!string.IsNullOrWhiteSpace(current) && _cboRdlReport.Items.Contains(current))
        {
            _cboRdlReport.SelectedItem = current;
        }
        else
        {
            _cboRdlReport.SelectedIndex = 0;
        }
    }

    private async Task RefreshPatientListAsync()
    {
        try
        {
            _patientList = await _runtime.Patients.SearchAsync(_txtQuickPatientSearch.Text, 80);
            _gridPatients.DataSource = _patientList;
        }
        catch
        {
            // Keep UI responsive if DB temporarily offline
        }
    }

    private async Task SelectPatientForNewOrHistoryExamAsync(Patient patient)
    {
        _activePatient = patient;
        UpdatePatientBanner(patient, null);

        try
        {
            _historyList = await _runtime.Visits.GetHistoryByPatientIdAsync(patient.Id);
            _gridPatientHistory.DataSource = _historyList;
        }
        catch
        {
            _historyList = new List<UltrasoundVisit>();
            _gridPatientHistory.DataSource = null;
        }

        PrepareBlankVisitForActivePatient();
    }

    private void PrepareBlankVisitForActivePatient()
    {
        _editingVisit = null;
        _txtClinicalDiagnosis.Text = string.Empty;
        _txtDoctorName.Text = _runtime.Config.Clinic.DoctorName;
        _currentImages.Clear();
        RefreshImageListAndThumbnails();

        if (_activePatient is not null)
        {
            UpdatePatientBanner(_activePatient, null);
            ApplyDefaultTemplateOfCurrentService();
            SetStatus($"Đã sẵn sàng tạo ca siêu âm mới cho bệnh nhân {_activePatient.FullName} ({_activePatient.PatientCode}).");
        }
    }

    /// <summary>
    /// Cơ chế xem lại lịch sử thông minh (Mục 2.1):
    /// Nạp văn bản mô tả từ MySQL đồng thời ánh xạ đường dẫn Local để hiển thị lại đầy đủ bộ ảnh siêu âm &amp; tệp PDF.
    /// </summary>
    private void LoadHistoricalVisitIntoEditor(UltrasoundVisit visit)
    {
        if (_activePatient is null) return;
        _editingVisit = visit;

        _suppressServiceChangeTemplateLoad = true;
        try
        {
            var matchedSvc = _activeServices.FirstOrDefault(s => s.Id == visit.ServiceId);
            if (matchedSvc is not null)
            {
                _cboService.SelectedItem = matchedSvc;
            }
        }
        finally
        {
            _suppressServiceChangeTemplateLoad = false;
        }

        _txtDoctorName.Text = string.IsNullOrWhiteSpace(visit.DoctorName)
            ? _runtime.Config.Clinic.DoctorName
            : visit.DoctorName;
        _txtClinicalDiagnosis.Text = visit.ClinicalDiagnosis;
        _txtFindings.Text = (visit.FindingsContent ?? string.Empty).Replace("\n", Environment.NewLine);
        _txtConclusion.Text = (visit.ConclusionContent ?? string.Empty).Replace("\n", Environment.NewLine);
        _txtRecommendation.Text = (visit.RecommendationContent ?? string.Empty).Replace("\n", Environment.NewLine);

        if (!string.IsNullOrWhiteSpace(visit.ReportRdlFile) && _cboRdlReport.Items.Contains(visit.ReportRdlFile))
        {
            _cboRdlReport.SelectedItem = visit.ReportRdlFile;
        }

        var localAssets = _runtime.StorageService.ResolveHistoryAssets(_runtime.Config.Storage, visit);
        _currentImages.Clear();
        _currentImages.AddRange(localAssets.Images);
        RefreshImageListAndThumbnails();

        UpdatePatientBanner(_activePatient, visit);
        var foundImgCount = localAssets.Images.Count(i => i.ExistsLocally);
        var pdfStatus = localAssets.SavedPdfExists ? "Có sẵn bản lưu PDF" : "Chưa có PDF lưu";
        SetStatus($"Đang xem lại phiếu cũ [{visit.VisitCode}] ngày {visit.VisitDate:dd/MM/yyyy HH:mm} — Tìm thấy {foundImgCount}/{visit.ImageCount} ảnh gốc tại Local ({pdfStatus}).");
    }

    private void UpdatePatientBanner(Patient patient, UltrasoundVisit? visit)
    {
        var ageText = TextAndAgeHelper.FormatClinicalAge(patient.BirthDate, patient.BirthYear, visit?.VisitDate);
        var modeBadge = visit is null ? "[CA KHÁM MỚI]" : $"[XEM / SỬA PHIẾU: {visit.VisitCode}]";
        _lblPatientBannerTitle.Text = $"{patient.FullName.ToUpperInvariant()}   —   Mã BN: {patient.PatientCode}   {modeBadge}";
        _lblPatientBannerSub.Text = $"Tuổi: {ageText}   |   Giới tính: {patient.Gender}   |   SĐT: {patient.Phone}   |   Địa chỉ: {patient.Address}";
    }

    private async Task OnServiceSelectionChangedAsync()
    {
        if (_cboService.SelectedItem is not UltrasoundService svc) return;

        if (!string.IsNullOrWhiteSpace(svc.ReportRdlFile) && _cboRdlReport.Items.Contains(svc.ReportRdlFile))
        {
            _cboRdlReport.SelectedItem = svc.ReportRdlFile;
        }

        try
        {
            _serviceTemplates = await _runtime.Templates.SearchAsync(svc.Id, keyword: null, activeOnly: true);
            _cboQuickTemplate.DataSource = null;
            _cboQuickTemplate.DisplayMember = nameof(DescriptionTemplate.TemplateName);
            _cboQuickTemplate.ValueMember = nameof(DescriptionTemplate.Id);
            _cboQuickTemplate.DataSource = _serviceTemplates;
        }
        catch
        {
            _serviceTemplates = new List<DescriptionTemplate>();
        }

        if (!_suppressServiceChangeTemplateLoad && _editingVisit is null)
        {
            ApplyDefaultTemplateOfCurrentService();
        }
    }

    private void ApplyDefaultTemplateOfCurrentService()
    {
        if (_cboService.SelectedItem is not UltrasoundService svc) return;

        DescriptionTemplate? target = null;
        if (svc.DefaultTemplateId.HasValue)
        {
            target = _serviceTemplates.FirstOrDefault(t => t.Id == svc.DefaultTemplateId.Value);
        }
        target ??= _serviceTemplates.FirstOrDefault();

        if (target is not null)
        {
            _cboQuickTemplate.SelectedItem = target;
            ApplyTemplateContent(target);
        }
    }

    private void ApplyQuickSelectedTemplate()
    {
        if (_suppressServiceChangeTemplateLoad || _editingVisit is not null) return;
        if (_cboQuickTemplate.SelectedItem is DescriptionTemplate tpl)
        {
            ApplyTemplateContent(tpl);
        }
    }

    private void ApplyTemplateContent(DescriptionTemplate tpl)
    {
        _txtFindings.Text = (tpl.FindingsContent ?? string.Empty).Replace("\n", Environment.NewLine);
        _txtConclusion.Text = (tpl.ConclusionContent ?? string.Empty).Replace("\n", Environment.NewLine);
        _txtRecommendation.Text = (tpl.RecommendationContent ?? string.Empty).Replace("\n", Environment.NewLine);
    }

    private void PickImagesFromDialog()
    {
        using var ofd = new OpenFileDialog
        {
            Title = "Chọn hình ảnh siêu âm (Tối đa 4 ảnh cho một phiếu)",
            Filter = "Hình ảnh siêu âm (*.jpg;*.jpeg;*.png;*.bmp;*.tif)|*.jpg;*.jpeg;*.png;*.bmp;*.tif",
            Multiselect = true
        };

        if (!string.IsNullOrWhiteSpace(_runtime.Config.Storage.DefaultCaptureSourceFolder)
            && Directory.Exists(_runtime.Config.Storage.DefaultCaptureSourceFolder))
        {
            ofd.InitialDirectory = _runtime.Config.Storage.DefaultCaptureSourceFolder;
        }

        if (ofd.ShowDialog(this) == DialogResult.OK)
        {
            AppendImageFiles(ofd.FileNames);
        }
    }

    private void AppendImageFiles(IEnumerable<string> filePaths)
    {
        foreach (var file in filePaths)
        {
            if (_currentImages.Count >= 4)
            {
                MessageBox.Show("Mỗi phiếu Report đôi hỗ trợ tối đa 4 khung hình ảnh siêu âm.", "Giới hạn 4 ảnh",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                break;
            }

            if (!File.Exists(file)) continue;

            var nextIdx = _currentImages.Count + 1;
            _currentImages.Add(new VisitImageItem
            {
                SortOrder = nextIdx,
                FileName = Path.GetFileName(file),
                Caption = $"Hình {nextIdx}",
                SourceOrLocalPath = file
            });
        }

        // Nếu chọn > 2 ảnh thì tự động chuyển gợi ý sang mẫu Report đôi 4 ảnh
        if (_currentImages.Count > 2 && _cboRdlReport.Items.Contains("SieuAmDoi_4Anh.rdl"))
        {
            _cboRdlReport.SelectedItem = "SieuAmDoi_4Anh.rdl";
        }

        RefreshImageListAndThumbnails();
    }

    private void MoveSelectedImage(int direction)
    {
        var idx = _lstImages.SelectedIndex;
        var targetIdx = idx + direction;
        if (idx < 0 || targetIdx < 0 || targetIdx >= _currentImages.Count) return;

        (_currentImages[idx], _currentImages[targetIdx]) = (_currentImages[targetIdx], _currentImages[idx]);
        ReindexImages();
        RefreshImageListAndThumbnails();
        _lstImages.SelectedIndex = targetIdx;
    }

    private void RemoveSelectedImage()
    {
        var idx = _lstImages.SelectedIndex;
        if (idx < 0 || idx >= _currentImages.Count) return;
        _currentImages.RemoveAt(idx);
        ReindexImages();
        RefreshImageListAndThumbnails();
    }

    private void ReindexImages()
    {
        for (var i = 0; i < _currentImages.Count; i++)
        {
            _currentImages[i].SortOrder = i + 1;
        }
    }

    private void SyncCaptionEditorFromSelectedImage()
    {
        var idx = _lstImages.SelectedIndex;
        _suppressCaptionSync = true;
        try
        {
            _txtImageCaption.Text = (idx >= 0 && idx < _currentImages.Count)
                ? _currentImages[idx].Caption
                : string.Empty;
        }
        finally
        {
            _suppressCaptionSync = false;
        }
    }

    private void UpdateSelectedImageCaption()
    {
        if (_suppressCaptionSync) return;
        var idx = _lstImages.SelectedIndex;
        if (idx < 0 || idx >= _currentImages.Count) return;

        _currentImages[idx].Caption = _txtImageCaption.Text;
        _thumbLabels[idx].Text = string.IsNullOrWhiteSpace(_txtImageCaption.Text)
            ? $"Ảnh {idx + 1}"
            : $"{idx + 1}. {_txtImageCaption.Text}";
    }

    private void RefreshImageListAndThumbnails()
    {
        ReindexImages();
        var prevIdx = _lstImages.SelectedIndex;

        _lstImages.Items.Clear();
        foreach (var img in _currentImages)
        {
            var status = img.ExistsLocally ? "" : " [Thiếu file Local]";
            _lstImages.Items.Add($"#{img.SortOrder}: {img.FileName} — {img.Caption}{status}");
        }

        if (_lstImages.Items.Count > 0)
        {
            _lstImages.SelectedIndex = Math.Clamp(prevIdx < 0 ? 0 : prevIdx, 0, _lstImages.Items.Count - 1);
        }

        ClearThumbnails();
        for (var i = 0; i < 4; i++)
        {
            if (i < _currentImages.Count)
            {
                var item = _currentImages[i];
                _thumbLabels[i].Text = string.IsNullOrWhiteSpace(item.Caption)
                    ? $"Ảnh {i + 1}: {item.FileName}"
                    : $"{i + 1}. {item.Caption}";

                if (item.ExistsLocally)
                {
                    try
                    {
                        using var fs = new FileStream(item.SourceOrLocalPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                        _thumbBoxes[i].Image = Image.FromStream(fs);
                    }
                    catch
                    {
                        _thumbLabels[i].Text = $"Ảnh {i + 1}: Không đọc được tệp";
                    }
                }
            }
            else
            {
                _thumbLabels[i].Text = $"Khung ảnh {i + 1} (Trống)";
            }
        }
    }

    private void ClearThumbnails()
    {
        for (var i = 0; i < 4; i++)
        {
            if (_thumbBoxes[i]?.Image is not null)
            {
                var old = _thumbBoxes[i].Image;
                _thumbBoxes[i].Image = null;
                old?.Dispose();
            }
        }
    }

    /// <summary>
    /// Lưu trữ đồng bộ (Server + Local) theo Mục 3.1 Bước 5:
    /// 1. Sinh mã phiếu khám &amp; tự động kiểm tra/khởi tạo đầy đủ cây thư mục Local (Auto-create directory).
    /// 2. Sao chép các tệp ảnh vào thư mục Local vừa tạo + tự động kết xuất 1 bản PDF hoàn chỉnh từ mẫu .rdl.
    /// 3. Ghi thông tin văn bản (Text) và đường dẫn tương đối tham chiếu lên MySQL (không lưu BLOB).
    /// </summary>
    private async Task<UltrasoundVisit?> SaveVisitHybridSyncAsync(bool openPreviewAfterSave)
    {
        if (_activePatient is null)
        {
            MessageBox.Show("Vui lòng chọn hoặc tiếp nhận Bệnh nhân trước khi lưu kết quả (Phím tắt F1).",
                "Chưa chọn bệnh nhân", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return null;
        }

        if (_cboService.SelectedItem is not UltrasoundService selectedService)
        {
            MessageBox.Show("Vui lòng chọn Dịch vụ siêu âm.", "Thiếu dịch vụ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return null;
        }

        if (string.IsNullOrWhiteSpace(_txtConclusion.Text))
        {
            MessageBox.Show("Vui lòng nhập Kết luận siêu âm trước khi lưu.", "Thiếu kết luận", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _txtConclusion.Focus();
            return null;
        }

        try
        {
            Cursor = Cursors.WaitCursor;
            var visit = _editingVisit ?? new UltrasoundVisit
            {
                PatientId = _activePatient.Id,
                PatientCode = _activePatient.PatientCode,
                PatientFullName = _activePatient.FullName,
                VisitDate = DateTime.Now
            };

            if (string.IsNullOrWhiteSpace(visit.VisitCode))
            {
                visit.VisitCode = await _runtime.Visits.GenerateNextVisitCodeAsync(visit.VisitDate);
            }

            visit.PatientId = _activePatient.Id;
            visit.PatientCode = _activePatient.PatientCode;
            visit.PatientFullName = _activePatient.FullName;
            visit.ServiceId = selectedService.Id;
            visit.ServiceName = selectedService.ServiceName;
            visit.ServicePrice = selectedService.Price;
            visit.DoctorName = _txtDoctorName.Text.Trim();
            visit.ClinicalDiagnosis = _txtClinicalDiagnosis.Text.Trim();
            visit.FindingsContent = _txtFindings.Text.Trim();
            visit.ConclusionContent = _txtConclusion.Text.Trim();
            visit.RecommendationContent = _txtRecommendation.Text.Trim();
            visit.ReportRdlFile = _cboRdlReport.SelectedItem?.ToString() ?? selectedService.ReportRdlFile;
            visit.Status = "COMPLETED";

            if (string.IsNullOrWhiteSpace(visit.LocalRelativeFolder))
            {
                visit.LocalRelativeFolder = _runtime.StorageService.BuildRelativeFolder(
                    _runtime.Config.Storage.SubfolderPattern,
                    _activePatient.PatientCode,
                    visit.VisitCode,
                    visit.VisitDate);
            }

            // Bước 5b & 5c: Tự động sinh cây thư mục Local & sao lưu bộ ảnh gốc trước
            var snapshotInputs = _currentImages.ToList();
            var localSaved = _runtime.StorageService.SaveVisitAssetsLocally(
                _runtime.Config.Storage, visit, snapshotInputs, pdfReportBytes: null);

            // Nếu bật chế độ tự động xuất PDF lưu tại Local thì render ngay từ file .rdl với ảnh vừa sao lưu
            if (_runtime.Config.Storage.AutoExportPdfOnSave)
            {
                try
                {
                    var rdlPath = RdlReportRenderer.ResolveRdlFilePath(
                        _runtime.Config.Storage.ReportsFolderPath, visit.ReportRdlFile);
                    var pdfBytes = _runtime.ReportRenderer.RenderToPdfBytes(
                        rdlPath, _runtime.Config.Clinic, _activePatient, visit, localSaved.Images);
                    localSaved = _runtime.StorageService.SaveVisitAssetsLocally(
                        _runtime.Config.Storage, visit, localSaved.Images, pdfBytes);
                }
                catch
                {
                    // Không chặn lưu hồ sơ nếu máy trạm đang chỉnh sửa dở file .rdl
                }
            }

            // Bước 5a: Ghi dữ liệu Text + đường dẫn tương đối lên MySQL
            visit = await _runtime.Visits.SaveVisitAsync(visit);
            _editingVisit = visit;

            _currentImages.Clear();
            _currentImages.AddRange(localSaved.Images);
            RefreshImageListAndThumbnails();
            UpdatePatientBanner(_activePatient, visit);

            _historyList = await _runtime.Visits.GetHistoryByPatientIdAsync(_activePatient.Id);
            _gridPatientHistory.DataSource = _historyList;

            SetStatus($"✔ Đã lưu đồng bộ phiếu [{visit.VisitCode}] lên MySQL & thư mục Local: {localSaved.AbsoluteFolderPath}");

            if (!openPreviewAfterSave)
            {
                MessageBox.Show(
                    $"Đã lưu kết quả siêu âm thành công!\n\n- Mã phiếu: {visit.VisitCode}\n- Đã đồng bộ văn bản lên MySQL\n- Đã lưu {visit.ImageCount} ảnh & PDF tại:\n  {localSaved.AbsoluteFolderPath}",
                    "Lưu đồng bộ hoàn tất",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }

            return visit;
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Lỗi khi lưu kết quả siêu âm:\n{ex.Message}", "Lỗi lưu dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return null;
        }
        finally
        {
            Cursor = Cursors.Default;
        }
    }

    private async Task OpenReportPreviewAsync()
    {
        if (_activePatient is null)
        {
            MessageBox.Show("Vui lòng chọn bệnh nhân trước khi xem/in phiếu kết quả.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        // Tự động lưu đồng bộ trước khi mở cửa sổ in nếu là phiếu mới chưa lưu
        var visitToPrint = _editingVisit;
        if (visitToPrint is null)
        {
            if (!string.IsNullOrWhiteSpace(_txtConclusion.Text))
            {
                visitToPrint = await SaveVisitHybridSyncAsync(openPreviewAfterSave: true);
            }
            if (visitToPrint is null)
            {
                // Cho phép xem trước bản nháp chưa lưu vào DB
                var svc = _cboService.SelectedItem as UltrasoundService;
                visitToPrint = new UltrasoundVisit
                {
                    VisitCode = "XEM-TRUOC",
                    PatientCode = _activePatient.PatientCode,
                    PatientFullName = _activePatient.FullName,
                    ServiceName = svc?.ServiceName ?? "SIÊU ÂM CHẨN ĐOÁN",
                    DoctorName = _txtDoctorName.Text.Trim(),
                    ClinicalDiagnosis = _txtClinicalDiagnosis.Text.Trim(),
                    FindingsContent = _txtFindings.Text.Trim(),
                    ConclusionContent = _txtConclusion.Text.Trim(),
                    RecommendationContent = _txtRecommendation.Text.Trim(),
                    ReportRdlFile = _cboRdlReport.SelectedItem?.ToString() ?? "SieuAmDoi_2Anh.rdl",
                    VisitDate = DateTime.Now
                };
            }
        }
        else
        {
            // Đồng bộ nội dung đang sửa trên màn hình vào bản xem trước
            visitToPrint.DoctorName = _txtDoctorName.Text.Trim();
            visitToPrint.ClinicalDiagnosis = _txtClinicalDiagnosis.Text.Trim();
            visitToPrint.FindingsContent = _txtFindings.Text.Trim();
            visitToPrint.ConclusionContent = _txtConclusion.Text.Trim();
            visitToPrint.RecommendationContent = _txtRecommendation.Text.Trim();
            visitToPrint.ReportRdlFile = _cboRdlReport.SelectedItem?.ToString() ?? visitToPrint.ReportRdlFile;
        }

        using var previewForm = new FrmReportPreview(_runtime, _activePatient, visitToPrint, _currentImages);
        previewForm.ShowDialog(this);
    }

    private async Task QuickExportPdfToDesktopOrDialogAsync()
    {
        if (_activePatient is null) return;
        var saved = await SaveVisitHybridSyncAsync(openPreviewAfterSave: true);
        if (saved is null) return;

        try
        {
            var rdlPath = RdlReportRenderer.ResolveRdlFilePath(_runtime.Config.Storage.ReportsFolderPath, saved.ReportRdlFile);
            using var sfd = new SaveFileDialog
            {
                Title = "Lưu tệp PDF phiếu kết quả siêu âm",
                Filter = "PDF Document (*.pdf)|*.pdf",
                FileName = $"{_activePatient.PatientCode}_{saved.VisitCode}.pdf"
            };
            if (sfd.ShowDialog(this) == DialogResult.OK)
            {
                var pdfBytes = _runtime.ReportRenderer.RenderToPdfBytes(
                    rdlPath, _runtime.Config.Clinic, _activePatient, saved, _currentImages);
                File.WriteAllBytes(sfd.FileName, pdfBytes);
                Process.Start(new ProcessStartInfo { FileName = sfd.FileName, UseShellExecute = true });
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Lỗi xuất PDF: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void SaveCurrentDraftAsNewTemplate()
    {
        if (string.IsNullOrWhiteSpace(_txtFindings.Text) && string.IsNullOrWhiteSpace(_txtConclusion.Text))
        {
            MessageBox.Show("Nội dung Mô tả hoặc Kết luận đang trống.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var svcId = (_cboService.SelectedItem as UltrasoundService)?.Id;
        using var dlg = new FrmSaveAsTemplateDialog(
            _runtime, svcId, _txtFindings.Text.Trim(), _txtConclusion.Text.Trim(), _txtRecommendation.Text.Trim());

        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            _ = OnServiceSelectionChangedAsync();
            SetStatus($"Đã lưu mẫu mô tả mới '{dlg.CreatedTemplate?.TemplateName}' vào thư viện.");
        }
    }

    private async Task StartNewPatientIntakeAsync()
    {
        using var dlg = new FrmPatientDialog(_runtime);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            await RefreshPatientListAsync();
            await SelectPatientForNewOrHistoryExamAsync(dlg.EditingPatient);
        }
    }

    private async Task EditActivePatientAsync()
    {
        if (_activePatient is null) return;
        using var dlg = new FrmPatientDialog(_runtime, _activePatient);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            _activePatient = dlg.EditingPatient;
            UpdatePatientBanner(_activePatient, _editingVisit);
            await RefreshPatientListAsync();
        }
    }

    private async Task OpenPatientCatalogAsync()
    {
        using var dlg = new FrmPatientCatalog(_runtime);
        if (dlg.ShowDialog(this) == DialogResult.OK && dlg.SelectedPatientForExam is not null)
        {
            await SelectPatientForNewOrHistoryExamAsync(dlg.SelectedPatientForExam);
            if (dlg.SelectedVisitToOpen is not null)
            {
                LoadHistoricalVisitIntoEditor(dlg.SelectedVisitToOpen);
            }
        }
    }

    private async Task OpenServiceCatalogAsync()
    {
        using var dlg = new FrmServiceCatalog(_runtime);
        dlg.ShowDialog(this);
        _activeServices = await _runtime.Services.GetAllAsync(activeOnly: true);
        _cboService.DataSource = _activeServices;
    }

    private async Task OpenTemplateCatalogAsync(bool pickerMode)
    {
        var svcId = (_cboService.SelectedItem as UltrasoundService)?.Id;
        using var dlg = new FrmTemplateCatalog(_runtime, pickerMode, svcId);
        if (dlg.ShowDialog(this) == DialogResult.OK && pickerMode && dlg.SelectedTemplate is not null)
        {
            ApplyTemplateContent(dlg.SelectedTemplate);
        }
        await OnServiceSelectionChangedAsync();
    }

    private async Task OpenSystemSettingsAsync()
    {
        using var dlg = new FrmSystemSettings(_runtime);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            Text = $"QA-SOFT SIÊU ÂM v{VersionCheckerService.GetCurrentClientVersion()} — {_runtime.Config.Clinic.ClinicName}";
            _periodicUpdateTimer.Interval = Math.Max(5, _runtime.Config.Update.PeriodicCheckIntervalMinutes) * 60 * 1000;
            await InitializeWorkstationDataAsync();
        }
    }

    private void OpenActiveVisitLocalPdf()
    {
        var targetVisit = _editingVisit ?? (_gridPatientHistory.CurrentRow?.DataBoundItem as UltrasoundVisit);
        if (targetVisit is null) return;

        var assets = _runtime.StorageService.ResolveHistoryAssets(_runtime.Config.Storage, targetVisit);
        if (assets.SavedPdfExists && assets.SavedPdfPath is not null)
        {
            Process.Start(new ProcessStartInfo { FileName = assets.SavedPdfPath, UseShellExecute = true });
        }
        else
        {
            MessageBox.Show("Chưa có tệp PDF lưu sẵn trong thư mục Local của phiếu này. Bạn có thể bấm F5 để xem và xuất lại PDF.",
                "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private void OpenActiveVisitLocalFolder()
    {
        var targetVisit = _editingVisit ?? (_gridPatientHistory.CurrentRow?.DataBoundItem as UltrasoundVisit);
        if (targetVisit is not null)
        {
            var assets = _runtime.StorageService.ResolveHistoryAssets(_runtime.Config.Storage, targetVisit);
            if (assets.FolderExists)
            {
                Process.Start(new ProcessStartInfo { FileName = assets.AbsoluteFolderPath, UseShellExecute = true });
                return;
            }
        }

        var root = _runtime.Config.Storage.RootPath;
        _runtime.StorageService.EnsureWorkspaceDirectories(_runtime.Config.Storage);
        if (Directory.Exists(root))
        {
            Process.Start(new ProcessStartInfo { FileName = root, UseShellExecute = true });
        }
    }

    private async Task RunPeriodicUpdateCheckAsync()
    {
        if (_isCheckingUpdate) return;
        _isCheckingUpdate = true;
        try
        {
            var result = await _runtime.CheckForUpdatesAsync();
            if (result.HasNewVersion && result.IsMandatory && result.LatestManifest is not null)
            {
                _periodicUpdateTimer.Stop();
                using var forceDlg = new FrmForceUpdate(_runtime, result);
                var dlgRes = forceDlg.ShowDialog(this);
                if (!forceDlg.UpdateTriggeredAndExiting && dlgRes == DialogResult.Abort)
                {
                    Application.Exit();
                }
            }
        }
        finally
        {
            _isCheckingUpdate = false;
        }
    }

    private async void HandleWorkstationShortcuts(object? sender, KeyEventArgs e)
    {
        switch (e.KeyCode)
        {
            case Keys.F1:
                e.Handled = true;
                await StartNewPatientIntakeAsync();
                break;
            case Keys.F2:
                e.Handled = true;
                await SaveVisitHybridSyncAsync(openPreviewAfterSave: false);
                break;
            case Keys.F3:
                e.Handled = true;
                _txtQuickPatientSearch.Focus();
                _txtQuickPatientSearch.SelectAll();
                break;
            case Keys.F4:
                e.Handled = true;
                await OpenTemplateCatalogAsync(pickerMode: true);
                break;
            case Keys.F5:
                e.Handled = true;
                await OpenReportPreviewAsync();
                break;
            case Keys.F6:
                e.Handled = true;
                SaveCurrentDraftAsNewTemplate();
                break;
            case Keys.F9:
                e.Handled = true;
                await OpenSystemSettingsAsync();
                break;
        }
    }

    private void SetStatus(string message)
    {
        _lblStatusFooter.Text = message;
    }

    private static Button CreateNavButton(string text, int width)
    {
        var btn = new Button
        {
            Text = text,
            Size = new Size(width, 33),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(18, 102, 138),
            ForeColor = Color.White,
            Font = UiTheme.FontBold,
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false
        };
        btn.FlatAppearance.BorderSize = 0;
        return btn;
    }
}
