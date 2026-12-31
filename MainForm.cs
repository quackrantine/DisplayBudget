using System.Drawing.Drawing2D;

namespace DisplayBudget;

/// <summary>
/// DisplayBudget main window. The layout is a fixed logical 1260 x 860 canvas (DPI-scaled by WinForms):
/// header, Monitor Inspector on the left, and Mode / Link budget / Optimizer cards on the right.
/// This file holds fields, construction and the header + inspector layout; the other partial files hold
/// the remaining layout, the recalculation logic and the actions.
/// </summary>
public sealed partial class MainForm : Form
{
    private const int ClientW = 1260;
    private const int ClientH = 860;
    private const int LeftX = 20;
    private const int LeftW = 376;
    private const int RightX = 410;
    private const int RightW = 830;
    private const int TopY = 72;
    private const int ContentH = 770;

    // ---- Option tables -------------------------------------------------------------------------

    private static readonly int[] DepthValues = [8, 10, 12];
    private static readonly string[] DepthItems = ["8-bit", "10-bit", "12-bit"];

    private static readonly ChromaFormat[] ChromaValues = [ChromaFormat.Rgb444, ChromaFormat.YCbCr422, ChromaFormat.YCbCr420];
    private static readonly string[] ChromaItems = ["RGB 4:4:4", "YCbCr 4:2:2", "YCbCr 4:2:0"];

    private static readonly TimingModel[] TimingValues = [TimingModel.CvtRbV2, TimingModel.CvtRbV1, TimingModel.Custom];
    private static readonly string[] TimingItems = ["CVT-RBv2", "CVT-RB v1", "Custom pixel clock"];

    private static readonly double[] DscValues = [3.0, 2.75, 2.5, 2.25, 2.0];
    private static readonly string[] DscItems = ["3.0:1", "2.75:1", "2.5:1", "2.25:1", "2.0:1"];

    private static readonly double[] AudioValues = [0, 1.5, 3, 6, 10];
    private static readonly string[] AudioItems = ["None (0 Mbps)", "1.5 Mbps", "3 Mbps", "6 Mbps", "10 Mbps"];

    // ---- Persistent state ----------------------------------------------------------------------

    private readonly AppSettings _settings;
    private readonly GpuInfo _gpu;
    private readonly List<DisplayInfo> _monitors = [];
    private DisplayInfo? _monitor;

    private readonly List<LinkSpec> _linkOptions = [];
    private readonly List<(int W, int H)> _resOptions = [];
    private readonly List<int> _refreshOptions = [];
    private readonly List<MonitorMode> _modeListItems = [];

    private bool _suppress;
    private bool _userNoDsc = true; // safe default: never assume the monitor supports DSC
    private bool _hdrBusy;
    private string? _inputError;
    private ModeConfig? _config;
    private TimingInfo? _timing;
    private BudgetResult? _budget;
    private OptimizerResult? _optimizer;
    private int _selectedAlt = -1;

    private string _phHeadline = "";
    private string _phBody = "";

    // ---- Controls: header ----------------------------------------------------------------------

    private LogoMark _logo = null!;
    private Label _title = null!, _subtitle = null!;
    private PillLabel _gpuPill = null!;
    private UiButton _helpBtn = null!, _rescanBtn = null!;

    // ---- Controls: inspector -------------------------------------------------------------------

    private CardPanel _inspectorCard = null!;
    private PillLabel _primaryPill = null!;
    private UiSelect _monitorSelect = null!;
    private Label _monName = null!, _monId = null!;
    private PillLabel[] _pills = [];
    private Label _curMode = null!, _curClock = null!, _curColor = null!;
    private Label _hdrState = null!, _hdrMsg = null!;
    private UiButton _hdrBtn = null!;
    private Label[] _detailValues = [];
    private Label _modesCount = null!;
    private RoundedPanel _modeListHost = null!;
    private ModeListBox _modeList = null!;
    private ListScrollIndicator _scrollIndicator = null!;

    // ---- Controls: mode card -------------------------------------------------------------------

    private CardPanel _modeCard = null!;
    private UiButton _resetBtn = null!;
    private UiSelect _linkSelect = null!, _resSelect = null!, _refreshSelect = null!, _depthSelect = null!, _chromaSelect = null!;
    private UiSelect _timingSelect = null!, _audioSelect = null!, _dscSelect = null!;
    private TextField _customHz = null!, _customPclk = null!;
    private ToggleCheck _noDsc = null!;
    private UiButton _dscHelpBtn = null!;
    private Label _linkInfo = null!, _timingHint = null!;

    // ---- Controls: budget card -----------------------------------------------------------------

    private CardPanel _budgetCard = null!;
    private PillLabel _budgetPill = null!;
    private Label _budgetBig = null!, _budgetUnit = null!, _budgetPct = null!, _budgetPctCaption = null!, _budgetNote = null!;
    private BudgetBar _budgetBar = null!;
    private Label[] _statLabels = [], _statValues = [];

    // ---- Controls: optimizer card --------------------------------------------------------------

    private CardPanel _optimizerCard = null!;
    private SegmentedControl _prioritySeg = null!;
    private UiButton _findBtn = null!, _applyBtn = null!, _copyBtn = null!, _gpuBtn = null!, _winBtn = null!;
    private PlaceholderPanel _placeholder = null!;
    private Panel _resultPanel = null!;
    private PillLabel _resPill = null!, _resFlagPill = null!;
    private Label _resTitle = null!, _resSub = null!, _resNote = null!, _altLabel = null!, _altEmpty = null!;
    private AltRow[] _altRows = [];
    private Label _actionStatus = null!;

    private readonly ToolTip _tip = new() { AutoPopDelay = 16000, InitialDelay = 350, ReshowDelay = 100, ShowAlways = true };

    private sealed record DesignSnapshot(
        string LinkId, int Width, int Height, int Hz,
        string CustomHzText, int Depth, ChromaFormat Chroma, TimingModel Timing, string CustomPclkText,
        int DscIndex, bool UserNoDsc, int AudioIndex);

    // ============================================================================================
    // Construction
    // ============================================================================================

    public MainForm()
    {
        _settings = AppSettings.Load();
        _gpu = DisplaySystem.DetectGpu();

        SuspendLayout();
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "DisplayBudget";
        Font = Theme.UiFont(9f);
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        ClientSize = new Size(ClientW, ClientH);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        KeyPreview = true;
        DoubleBuffered = true;

        try { Icon = AppIcon.Load(); } catch { /* keep the default icon */ }

        BuildHeader();
        BuildInspector();
        BuildModeCard();
        BuildBudgetCard();
        BuildOptimizerCard();

        ResumeLayout(false);

        LoadInitialMonitors();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try
        {
            int dark = 1;
            if (NativeInterop.DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int)) != 0)
                NativeInterop.DwmSetWindowAttribute(Handle, 19, ref dark, sizeof(int));
        }
        catch { /* dark title bar is cosmetic */ }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _settings.Save();
        base.OnFormClosed(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.F5)
        {
            RescanClicked(this, EventArgs.Empty);
            e.Handled = true;
        }
        else if (e.KeyCode == Keys.F1)
        {
            HelpClicked(this, EventArgs.Empty);
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    // ============================================================================================
    // Small layout helpers
    // ============================================================================================

    private int S(int logical) => Math.Max(1, (int)Math.Round(logical * DeviceDpi / 96f));

    private Label AddLabel(Control parent, string text, int x, int y, int w, int h, Font font, Color fore,
        Color? back = null, ContentAlignment align = ContentAlignment.MiddleLeft, bool ellipsis = false)
    {
        var label = new Label
        {
            Text = text,
            AutoSize = false,
            Location = new Point(x, y),
            Size = new Size(w, h),
            Font = font,
            ForeColor = fore,
            BackColor = back ?? Theme.Card,
            TextAlign = align,
            UseMnemonic = false,
            AutoEllipsis = ellipsis,
        };
        parent.Controls.Add(label);
        return label;
    }

    private Label Eyebrow(Control parent, string text, int x, int y, int w = 300) =>
        AddLabel(parent, text, x, y, w, 14, Theme.UiFont(7.8f, FontStyle.Bold), Theme.TextMuted);

    private static void AddSeparator(Control parent, int x, int y, int w)
    {
        parent.Controls.Add(new Panel { Location = new Point(x, y), Size = new Size(w, 1), BackColor = Theme.BorderSoft });
    }

    private void Tip(Control control, string text) => _tip.SetToolTip(control, text);

    private class MeasureContext : IDisposable
    {
        public void Dispose() { }
    }

    private static void SetSelect(UiSelect select, IEnumerable<string> items, int index) =>
        select.SetItems(items, index);

    // ============================================================================================
    // Header
    // ============================================================================================

    private void BuildHeader()
    {
        _logo = new LogoMark { Location = new Point(LeftX, 16), Size = new Size(42, 42), BackColor = Theme.Bg };
        Controls.Add(_logo);

        _title = AddLabel(this, "DisplayBudget", 74, 11, 420, 32, Theme.UiFont(18f, FontStyle.Bold), Theme.Text, Theme.Bg);
        _subtitle = AddLabel(this, "DisplayPort & HDMI link-budget calculator and picture-quality planner", 75, 43, 620, 20,
            Theme.UiFont(9f), Theme.TextSecondary, Theme.Bg);

        _helpBtn = new UiButton
        {
            Kind = UiButtonKind.Ghost,
            Text = "How it works",
            Font = Theme.UiFont(9f, FontStyle.Bold),
            Location = new Point(ClientW - LeftX - 116, 22),
            Size = new Size(116, 32),
        };
        _helpBtn.Click += HelpClicked;
        Tip(_helpBtn, "Formulas, assumptions and limitations (F1)");
        Controls.Add(_helpBtn);

        _rescanBtn = new UiButton
        {
            Kind = UiButtonKind.Ghost,
            Text = "Rescan",
            Font = Theme.UiFont(9f, FontStyle.Bold),
            Location = new Point(ClientW - LeftX - 116 - 8 - 96, 22),
            Size = new Size(96, 32),
        };
        _rescanBtn.Click += RescanClicked;
        Tip(_rescanBtn, "Re-read monitors, connectors, EDID and the mode list (F5)");
        Controls.Add(_rescanBtn);

        _gpuPill = new PillLabel { BackColor = Theme.Bg };
        Controls.Add(_gpuPill);
        string gpuText = _gpu.Name.Length > 0 ? _gpu.Name : "GPU not identified";
        if (gpuText.Length > 34) gpuText = gpuText[..33] + "…";
        _gpuPill.Set(gpuText, Theme.NeutralBg, Theme.TextSecondary);
        _gpuPill.Location = new Point(_rescanBtn.Left - 12 - _gpuPill.Width, 27);
        Tip(_gpuPill, "Primary graphics adapter detected from the display driver registry keys");
    }

    // ============================================================================================
    // Monitor Inspector (left column)
    // ============================================================================================

    private void BuildInspector()
    {
        _inspectorCard = new CardPanel { Location = new Point(LeftX, TopY), Size = new Size(LeftW, ContentH) };
        Controls.Add(_inspectorCard);
        var c = _inspectorCard;
        const int contentW = LeftW - 32; // 344

        // Keep the eyebrow label short so its opaque background can never run under the PRIMARY pill at high DPI.
        Eyebrow(c, "MONITOR INSPECTOR", 16, 14, LeftW - 32 - 116);

        _primaryPill = new PillLabel { BackColor = Theme.Card, Visible = false };
        _primaryPill.Set("PRIMARY", Theme.ItemSelected, Theme.Accent);
        _primaryPill.Location = new Point(LeftW - 16 - _primaryPill.Width, 11);
        c.Controls.Add(_primaryPill);

        _monitorSelect = new UiSelect { Location = new Point(16, 34), Size = new Size(contentW, 34), Font = Theme.UiFont(9.5f, FontStyle.Bold) };
        _monitorSelect.SelectedIndexChanged += MonitorSelect_SelectedIndexChanged;
        Tip(_monitorSelect, "Choose which connected display to plan for");
        c.Controls.Add(_monitorSelect);

        _monName = AddLabel(c, "", 16, 78, contentW, 26, Theme.UiFont(13f, FontStyle.Bold), Theme.Text, ellipsis: true);
        _monId = AddLabel(c, "", 16, 104, contentW, 17, Theme.UiFont(8.6f), Theme.TextSecondary, ellipsis: true);

        _pills = new PillLabel[4];
        for (int i = 0; i < _pills.Length; i++)
        {
            _pills[i] = new PillLabel { BackColor = Theme.Card, Visible = false };
            c.Controls.Add(_pills[i]);
        }

        AddSeparator(c, 16, 156, contentW);
        Eyebrow(c, "CURRENT SIGNAL", 16, 166);

        _curMode = AddLabel(c, "—", 16, 182, 258, 28, Theme.UiFont(14.5f, FontStyle.Bold), Theme.Text, ellipsis: true);
        _curClock = AddLabel(c, "", 272, 186, 88, 22, Theme.UiFont(8.6f), Theme.TextSecondary, align: ContentAlignment.MiddleRight);
        Tip(_curClock, "Pixel clock reported by QueryDisplayConfig for the live signal");
        _curColor = AddLabel(c, "", 16, 210, contentW, 18, Theme.UiFont(8.9f), Theme.TextSecondary, ellipsis: true);
        Tip(_curColor, "Live colour depth, encoding and HDR state reported by Windows advanced colour info");

        _hdrState = AddLabel(c, "HDR", 16, 234, 244, 28, Theme.UiFont(9.3f, FontStyle.Bold), Theme.TextSecondary, ellipsis: true);
        _hdrBtn = new UiButton
        {
            Kind = UiButtonKind.Secondary,
            Text = "Turn on",
            Font = Theme.UiFont(8.6f, FontStyle.Bold),
            Location = new Point(LeftW - 16 - 92, 234),
            Size = new Size(92, 28),
        };
        _hdrBtn.Click += HdrButton_Click;
        Tip(_hdrBtn, "Toggle Windows HDR (advanced colour) for this display. HDR may change the active bit depth; use the GPU control panel for full control.");
        c.Controls.Add(_hdrBtn);

        _hdrMsg = AddLabel(c, "", 16, 265, contentW, 17, Theme.UiFont(8.1f), Theme.TextMuted, ellipsis: true);

        AddSeparator(c, 16, 286, contentW);
        Eyebrow(c, "DETAILS", 16, 296);

        string[] detailNames = ["Panel", "Input (EDID)", "Max pixel clock", "Refresh range", "Chroma support", "HDR formats", "Preferred timing"];
        _detailValues = new Label[detailNames.Length];
        int dy = 314;
        for (int i = 0; i < detailNames.Length; i++)
        {
            AddLabel(c, detailNames[i], 16, dy, 110, 20, Theme.UiFont(8.5f), Theme.TextMuted, ellipsis: true);
            _detailValues[i] = AddLabel(c, "—", 128, dy, contentW - 112, 20, Theme.UiFont(8.5f), Theme.Text, ellipsis: true);
            dy += 21;
        }

        AddSeparator(c, 16, 470, contentW);
        Eyebrow(c, "DETECTED MODES", 16, 480);
        _modesCount = AddLabel(c, "", 150, 480, contentW - 134, 14, Theme.UiFont(7.8f), Theme.TextMuted, align: ContentAlignment.MiddleRight, ellipsis: true);

        _modeListHost = new RoundedPanel { Location = new Point(16, 500), Size = new Size(contentW, 252), FillColor = Theme.Input, BorderColor = Theme.Border, Radius = 9 };
        c.Controls.Add(_modeListHost);

        _modeList = new ModeListBox { Location = new Point(5, 5), Size = new Size(contentW - 20, 242), BackColor = Theme.Input };
        _modeList.SelectedIndexChanged += ModeList_SelectedIndexChanged;
        _modeListHost.Controls.Add(_modeList);

        _scrollIndicator = new ListScrollIndicator(_modeList) { Location = new Point(contentW - 17, 9), Size = new Size(10, 234) };
        _modeListHost.Controls.Add(_scrollIndicator);
        Tip(_modeList, "Modes the driver reports for this display. Click one to load it into the design controls; scroll with the wheel, keyboard or the bar on the right.");
    }
}
