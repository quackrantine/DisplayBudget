namespace DisplayBudget;

public sealed partial class MainForm
{
    // ============================================================================================
    // Mode & link card (top of the right column)
    // ============================================================================================

    private void BuildModeCard()
    {
        _modeCard = new CardPanel { Location = new Point(RightX, TopY), Size = new Size(RightW, 236) };
        Controls.Add(_modeCard);
        var c = _modeCard;

        Eyebrow(c, "DESIGN A MODE", 16, 14);
        _resetBtn = new UiButton
        {
            Kind = UiButtonKind.Ghost,
            Text = "Reset to detected",
            Font = Theme.UiFont(8.2f, FontStyle.Bold),
            Location = new Point(RightW - 16 - 124, 8),
            Size = new Size(124, 24),
        };
        _resetBtn.Click += ResetClicked;
        Tip(_resetBtn, "Load the monitor's current resolution, refresh and colour back into the calculator");
        c.Controls.Add(_resetBtn);

        // ---- Row A: link standard + what it carries -------------------------------------------------
        AddFieldLabel(c, "LINK STANDARD", 16, 42, 286);
        _linkSelect = new UiSelect { Location = new Point(16, 57), Size = new Size(286, 32) };
        _linkSelect.SelectedIndexChanged += LinkSelect_Changed;
        Tip(_linkSelect, "The physical link rate to budget against. The connector alone cannot tell us the trained rate or whether the monitor supports DSC, so confirm both in your GPU control panel, monitor OSD or manual.");
        c.Controls.Add(_linkSelect);

        _linkInfo = AddLabel(c, "", 314, 57, RightW - 330, 32, Theme.UiFont(8.9f), Theme.TextSecondary, ellipsis: true);

        // ---- Row B: resolution, refresh, colour ------------------------------------------------------
        AddFieldLabel(c, "RESOLUTION", 16, 98, 186);
        _resSelect = new UiSelect { Location = new Point(16, 113), Size = new Size(186, 32) };
        _resSelect.SelectedIndexChanged += ResSelect_Changed;
        c.Controls.Add(_resSelect);

        AddFieldLabel(c, "REFRESH", 212, 98, 166);
        _refreshSelect = new UiSelect { Location = new Point(212, 113), Size = new Size(166, 32) };
        _refreshSelect.SelectedIndexChanged += RefreshSelect_Changed;
        Tip(_refreshSelect, "Refresh rates detected for the chosen resolution. Typing a Custom Hz overrides this selection.");
        c.Controls.Add(_refreshSelect);

        AddFieldLabel(c, "CUSTOM HZ", 388, 98, 102);
        _customHz = new TextField { Location = new Point(388, 113), Size = new Size(102, 32), Placeholder = "optional", MaxLength = 4 };
        _customHz.TextChanged += CustomText_Changed;
        Tip(_customHz, "Optional. Typing a refresh here overrides the REFRESH dropdown — use it to plan a custom rate such as 180 Hz on a 144/240 Hz panel. Press F5 to rescan.");
        c.Controls.Add(_customHz);

        AddFieldLabel(c, "COLOR DEPTH", 500, 98, 120);
        _depthSelect = new UiSelect { Location = new Point(500, 113), Size = new Size(120, 32) };
        _depthSelect.SelectedIndexChanged += DesignSelect_Changed;
        Tip(_depthSelect, "Bits per colour channel (bpc)");
        c.Controls.Add(_depthSelect);

        AddFieldLabel(c, "CHROMA", 630, 98, 184);
        _chromaSelect = new UiSelect { Location = new Point(630, 113), Size = new Size(184, 32) };
        _chromaSelect.SelectedIndexChanged += DesignSelect_Changed;
        Tip(_chromaSelect, "RGB / YCbCr 4:4:4 is full quality. 4:2:2 keeps luma at full resolution and halves colour detail; 4:2:0 halves both colour axes.");
        c.Controls.Add(_chromaSelect);

        // ---- Row C: timing, audio, DSC -----------------------------------------------------------
        AddFieldLabel(c, "TIMING MODEL", 16, 153, 186);
        _timingSelect = new UiSelect { Location = new Point(16, 168), Size = new Size(186, 32) };
        _timingSelect.SelectedIndexChanged += TimingSelect_Changed;
        Tip(_timingSelect, "CVT-RBv2 and CVT-RB v1 compute the pixel clock from the refresh. Custom pixel clock uses a clock you supply (implied blanking overhead is then derived from it).");
        c.Controls.Add(_timingSelect);

        AddFieldLabel(c, "PIXEL CLOCK (MHz)", 212, 153, 118);
        _customPclk = new TextField { Location = new Point(212, 168), Size = new Size(118, 32), Placeholder = "e.g. 600", MaxLength = 9 };
        _customPclk.TextChanged += CustomText_Changed;
        Tip(_customPclk, "Only used when TIMING MODEL is Custom pixel clock. Enter the pixel clock in MHz, e.g. 600 or 1025.798.");
        c.Controls.Add(_customPclk);

        AddFieldLabel(c, "AUDIO OVERHEAD", 340, 153, 138);
        _audioSelect = new UiSelect { Location = new Point(340, 168), Size = new Size(138, 32) };
        _audioSelect.SelectedIndexChanged += DesignSelect_Changed;
        Tip(_audioSelect, "Audio bandwidth reserved on the same link. It is added after DSC compression (audio is never DSC-compressed).");
        c.Controls.Add(_audioSelect);

        AddFieldLabel(c, "DSC RATIO", 488, 153, 126);
        _dscSelect = new UiSelect { Location = new Point(488, 168), Size = new Size(126, 32) };
        _dscSelect.SelectedIndexChanged += DscSelect_Changed;
        Tip(_dscSelect, "Visually lossless DSC is typically 2:1 to 3:1. Higher ratios fit more but carry more risk of artefacts; 3.0:1 is the usual VESA target. Only used when No DSC is unchecked and the monitor actually supports DSC.");
        c.Controls.Add(_dscSelect);

        _noDsc = new ToggleCheck { Text = "No DSC", Font = Theme.UiFont(9f) };
        _noDsc.CheckedChanged += NoDsc_CheckedChanged;
        _noDsc.Location = new Point(628, 168 + (32 - _noDsc.Height) / 2);
        Tip(_noDsc, "Keep the signal uncompressed (on by default). Windows cannot tell DisplayBudget whether your monitor supports DSC, so DSC is only used if you uncheck this box — and then every DSC result is labelled ASSUMED.");
        c.Controls.Add(_noDsc);

        _dscHelpBtn = new UiButton
        {
            Kind = UiButtonKind.Ghost,
            Text = "Check DSC",
            Font = Theme.UiFont(8.2f, FontStyle.Bold),
            Location = new Point(RightW - 16 - 98, 170),
            Size = new Size(98, 28),
        };
        _dscHelpBtn.Click += DscHelpClicked;
        Tip(_dscHelpBtn, "How to check whether your monitor supports Display Stream Compression (opens Help at that section)");
        c.Controls.Add(_dscHelpBtn);

        _timingHint = AddLabel(c, "", 16, 208, RightW - 32, 18, Theme.UiFont(8.4f), Theme.TextMuted, ellipsis: true);
    }

    private static void AddFieldLabel(Control parent, string text, int x, int y, int w)
    {
        parent.Controls.Add(new Label
        {
            Text = text,
            AutoSize = false,
            Location = new Point(x, y),
            Size = new Size(w, 12),
            Font = Theme.UiFont(7.4f, FontStyle.Bold),
            ForeColor = Theme.TextMuted,
            BackColor = Theme.Card,
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false,
        });
    }

    // ============================================================================================
    // Link budget card (middle of the right column)
    // ============================================================================================

    private void BuildBudgetCard()
    {
        _budgetCard = new CardPanel { Location = new Point(RightX, TopY + 236 + 12), Size = new Size(RightW, 190) };
        Controls.Add(_budgetCard);
        var c = _budgetCard;

        Eyebrow(c, "LINK BUDGET", 16, 14);

        _budgetPill = new PillLabel { BackColor = Theme.Card, Location = new Point(RightW - 16 - 10, 11) };
        _budgetPill.Set("—", Theme.NeutralBg, Theme.TextMuted);
        c.Controls.Add(_budgetPill);

        _budgetBig = AddLabel(c, "—", 16, 40, 126, 36, Theme.UiFont(20f, FontStyle.Bold), Theme.Text);
        _budgetUnit = AddLabel(c, "", 146, 46, 430, 24, Theme.UiFont(9f), Theme.TextSecondary, ellipsis: true);
        _budgetPctCaption = AddLabel(c, "of link payload used", 590, 48, 122, 22, Theme.UiFont(8.6f), Theme.TextSecondary, align: ContentAlignment.MiddleRight);
        _budgetPct = AddLabel(c, "—", 716, 40, 98, 36, Theme.UiFont(20f, FontStyle.Bold), Theme.Text, align: ContentAlignment.MiddleRight);
        Tip(_budgetPct, "Share of the selected link standard's payload ceiling used by this mode");

        _budgetBar = new BudgetBar { Location = new Point(16, 80), Size = new Size(RightW - 32, 22) };
        Tip(_budgetBar, "Gradient fill = payload used by video + audio (after DSC if applied) as a share of the link's effective payload. Ticks mark 25 / 50 / 75 %.");
        c.Controls.Add(_budgetBar);

        _statLabels = new Label[4];
        _statValues = new Label[4];
        string[] labels = ["PIXEL CLOCK", "RAW VIDEO", "AFTER DSC", "HEADROOM"];
        for (int i = 0; i < 4; i++)
        {
            int x = 16 + i * 202;
            _statLabels[i] = AddLabel(c, labels[i], x, 110, 192, 12, Theme.UiFont(7.2f, FontStyle.Bold), Theme.TextMuted, ellipsis: true);
            _statValues[i] = AddLabel(c, "—", x, 123, 192, 20, Theme.UiFont(9.8f, FontStyle.Bold), Theme.Text, ellipsis: true);
        }
        Tip(_statValues[1], "Pixel clock × bits per pixel, before DSC, plus audio overhead");

        _budgetNote = AddLabel(c, "", 16, 150, RightW - 32, 34, Theme.UiFont(8.4f), Theme.TextSecondary);
    }

    // ============================================================================================
    // Find Max Quality card (bottom of the right column)
    // ============================================================================================

    private void BuildOptimizerCard()
    {
        _optimizerCard = new CardPanel { Location = new Point(RightX, TopY + 236 + 12 + 190 + 12), Size = new Size(RightW, 320) };
        Controls.Add(_optimizerCard);
        var c = _optimizerCard;

        Eyebrow(c, "FIND MAX QUALITY", 16, 18);

        _prioritySeg = new SegmentedControl
        {
            Location = new Point(338, 12),
            Size = new Size(318, 34),
            Items = ["Color accuracy first", "Max refresh first"],
        };
        _prioritySeg.SelectedIndexChanged += Priority_Changed;
        Tip(_prioritySeg, "Color accuracy first: 10-bit RGB 4:4:4 at the highest refresh that fits; only then falls back to 4:2:2, 4:2:0 and 8-bit. Max refresh first: the highest refresh that fits at all, then the best colour at that refresh.");
        c.Controls.Add(_prioritySeg);

        _findBtn = new UiButton
        {
            Kind = UiButtonKind.Primary,
            Text = "Find max quality",
            Font = Theme.UiFont(9.25f, FontStyle.Bold),
            Location = new Point(RightW - 16 - 148, 12),
            Size = new Size(148, 34),
        };
        _findBtn.Click += FindClicked;
        Tip(_findBtn, "Search the refresh rates detected for this resolution (plus any Custom Hz you typed) for the best fitting mode");
        c.Controls.Add(_findBtn);

        // ---- Empty state ---------------------------------------------------------------------------
        _placeholder = new PlaceholderPanel { Location = new Point(16, 58), Size = new Size(RightW - 32, 184) };
        c.Controls.Add(_placeholder);

        // ---- Result state --------------------------------------------------------------------------
        _resultPanel = new Panel { Location = new Point(16, 58), Size = new Size(RightW - 32, 184), BackColor = Theme.Card, Visible = false };
        c.Controls.Add(_resultPanel);

        _resPill = new PillLabel { BackColor = Theme.Card, Location = new Point(0, 0) };
        _resultPanel.Controls.Add(_resPill);
        _resFlagPill = new PillLabel { BackColor = Theme.Card, Location = new Point(0, 0), Visible = false };
        _resultPanel.Controls.Add(_resFlagPill);

        _resTitle = AddLabel(_resultPanel, "", 0, 23, 790, 27, Theme.UiFont(13.5f, FontStyle.Bold), Theme.Text, ellipsis: true);
        _resSub = AddLabel(_resultPanel, "", 0, 51, 790, 18, Theme.UiFont(8.8f), Theme.TextSecondary, ellipsis: true);
        _resNote = AddLabel(_resultPanel, "", 0, 71, 790, 34, Theme.UiFont(8.4f), Theme.TextSecondary, ellipsis: true);
        _altLabel = AddLabel(_resultPanel, "OTHER TRADE-OFFS", 0, 108, 400, 13, Theme.UiFont(7.2f, FontStyle.Bold), Theme.TextMuted);
        _altEmpty = AddLabel(_resultPanel, "", 0, 125, 798, 20, Theme.UiFont(8.5f), Theme.TextMuted, ellipsis: true);

        _altRows = new AltRow[3];
        for (int i = 0; i < 3; i++)
        {
            int index = i;
            _altRows[i] = new AltRow { Location = new Point(i * 268, 124), Size = new Size(260, 58), Visible = false };
            _altRows[i].Click += (_, _) => AltRow_Clicked(index);
            _resultPanel.Controls.Add(_altRows[i]);
        }

        // ---- Actions (always visible; Apply/Copy enable only with a recommendation) ----------------
        _applyBtn = new UiButton
        {
            Kind = UiButtonKind.Primary,
            Text = "Apply this mode",
            Font = Theme.UiFont(9.25f, FontStyle.Bold),
            Location = new Point(16, 250),
            Size = new Size(180, 34),
            Enabled = false,
        };
        _applyBtn.Click += ApplyClicked;
        Tip(_applyBtn, "Switch Windows to this resolution and refresh rate (no admin required). Bits per colour, chroma format and DSC are not exposed by Windows — use Copy GPU settings for those.");
        c.Controls.Add(_applyBtn);

        _copyBtn = new UiButton
        {
            Kind = UiButtonKind.Secondary,
            Text = "Copy GPU settings",
            Font = Theme.UiFont(9.1f, FontStyle.Bold),
            Location = new Point(208, 250),
            Size = new Size(156, 34),
            Enabled = false,
        };
        _copyBtn.Click += CopyClicked;
        Tip(_copyBtn, "Copy the exact bpc, chroma format, DSC and HDR checklist for the GPU control panel to the clipboard");
        c.Controls.Add(_copyBtn);

        _gpuBtn = new UiButton
        {
            Kind = UiButtonKind.Secondary,
            Text = "GPU control panel",
            Font = Theme.UiFont(9.1f, FontStyle.Bold),
            Location = new Point(376, 250),
            Size = new Size(184, 34),
        };
        _gpuBtn.Click += GpuClicked;
        Tip(_gpuBtn, "Open the graphics vendor's control panel (NVIDIA App / AMD Software / Intel Graphics Command Center), falling back to Windows display settings");
        c.Controls.Add(_gpuBtn);

        _winBtn = new UiButton
        {
            Kind = UiButtonKind.Secondary,
            Text = "Windows display settings",
            Font = Theme.UiFont(9.1f, FontStyle.Bold),
            Location = new Point(572, 250),
            Size = new Size(218, 34),
        };
        _winBtn.Click += WinSettingsClicked;
        Tip(_winBtn, "Open Settings → System → Display → Advanced display (HDR, refresh rate and colour)");
        c.Controls.Add(_winBtn);

        _actionStatus = AddLabel(c, "", 16, 292, RightW - 32, 18, Theme.UiFont(8.4f), Theme.TextSecondary, ellipsis: true);
    }

    private static (int X, int Y) CardB() => (RightX, TopY + 236 + 12);
}
