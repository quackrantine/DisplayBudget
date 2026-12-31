using System.Globalization;

namespace DisplayBudget;

public sealed partial class MainForm
{
    private const string DefaultPlaceholderHeadline = "Find the best picture that fits this link";
    private const string DefaultPlaceholderBody =
        "Pick a priority and press Find max quality. We test every refresh rate in this monitor's mode list for the chosen resolution (plus any Custom Hz you typed) and keep the best colour and refresh that fit.";

    // ---- Convenience accessors -----------------------------------------------------------------

    private LinkSpec SelectedLink =>
        _linkOptions.Count > 0 && _linkSelect.SelectedIndex >= 0 && _linkSelect.SelectedIndex < _linkOptions.Count
            ? _linkOptions[_linkSelect.SelectedIndex]
            : LinkStandards.Dp14;

    private int SelectedDepth => DepthValues[Math.Clamp(_depthSelect.SelectedIndex, 0, DepthValues.Length - 1)];
    private ChromaFormat SelectedChroma => ChromaValues[Math.Clamp(_chromaSelect.SelectedIndex, 0, ChromaValues.Length - 1)];
    private TimingModel SelectedTiming => TimingValues[Math.Clamp(_timingSelect.SelectedIndex, 0, TimingValues.Length - 1)];
    private double SelectedAudio => AudioValues[Math.Clamp(_audioSelect.SelectedIndex, 0, AudioValues.Length - 1)];
    private double SelectedRatio => DscValues[Math.Clamp(_dscSelect.SelectedIndex, 0, DscValues.Length - 1)];
    private OptimizationPriority SelectedPriority => _prioritySeg.SelectedIndex == 1 ? OptimizationPriority.MaxRefresh : OptimizationPriority.ColorAccuracy;
    private bool AllowDsc => SelectedLink.SupportsDsc && !_userNoDsc;

    private static string RatioText(double ratio) => $"{ratio:0.0#}";

    private static int DepthToIndex(int bpc) => bpc <= 8 ? 0 : bpc <= 10 ? 1 : 2;

    private static int ChromaToIndex(ChromaFormat chroma) => chroma switch
    {
        ChromaFormat.YCbCr422 => 1,
        ChromaFormat.YCbCr420 => 2,
        _ => 0,
    };

    private static int RatioToIndex(double ratio)
    {
        int best = 0;
        for (int i = 1; i < DscValues.Length; i++)
            if (Math.Abs(DscValues[i] - ratio) < Math.Abs(DscValues[best] - ratio)) best = i;
        return best;
    }

    private static int AudioToIndex(double mbps)
    {
        int best = 0;
        for (int i = 1; i < AudioValues.Length; i++)
            if (Math.Abs(AudioValues[i] - mbps) < Math.Abs(AudioValues[best] - mbps)) best = i;
        return best;
    }

    private void WithSuppress(Action action)
    {
        bool prev = _suppress;
        _suppress = true;
        try { action(); }
        finally { _suppress = prev; }
    }

    // ============================================================================================
    // Monitor list / inspector rendering
    // ============================================================================================

    private void LoadInitialMonitors()
    {
        // Restore the saved optimizer priority without treating it as a user edit.
        WithSuppress(() => _prioritySeg.SelectedIndex = _settings.GetPriority() == OptimizationPriority.MaxRefresh ? 1 : 0);

        _monitors.Clear();
        _monitors.AddRange(DisplaySystem.GetMonitors());
        _monitor = _monitors.FirstOrDefault();
        RebuildMonitorSelect();

        if (_monitor == null)
        {
            SetupNoMonitor();
            return;
        }

        WithSuppress(() =>
        {
            ApplyInspector();
            InitDesignFromDetected();
        });
        SetPlaceholder(DefaultPlaceholderHeadline, DefaultPlaceholderBody);
        SetToast("");
        Recalculate(clearResult: true);
    }

    private void RebuildMonitorSelect()
    {
        int idx = _monitor != null ? _monitors.IndexOf(_monitor) : -1;
        _monitorSelect.Enabled = _monitors.Count > 1;
        _monitorSelect.SetItems(_monitors.Count > 0 ? _monitors.Select(m => m.DisplayTitle) : ["No display detected"], idx);
        _monitorSelect.Enabled = _monitors.Count > 1;
    }

    private void SwitchMonitor(DisplayInfo? m)
    {
        _monitor = m;
        _hdrMsg.Text = "";
        _optimizer = null;
        _selectedAlt = -1;

        if (m == null)
        {
            WithSuppress(SetupNoMonitor);
            return;
        }

        WithSuppress(() =>
        {
            ApplyInspector();
            InitDesignFromDetected();
        });
        SetPlaceholder(DefaultPlaceholderHeadline, DefaultPlaceholderBody);
        SetToast("");
        Recalculate(clearResult: true);
    }

    private void ApplyInspector()
    {
        var m = _monitor;
        if (m == null)
        {
            SetupNoMonitor();
            return;
        }

        bool prev = _suppress;
        _suppress = true;
        try
        {
            _primaryPill.Visible = m.IsPrimary;
            // This runs both before DPI auto-scaling (initial load) and after it (Rescan), so derive the
            // scale from the card's live width instead of assuming DeviceDpi already matches its bounds.
            float cardScale = _inspectorCard.Width / (float)LeftW;
            int Sc(float logical) => (int)Math.Round(logical * cardScale);
            _primaryPill.Location = new Point(_inspectorCard.Width - Sc(16) - _primaryPill.Width, Sc(11));
            _monName.Text = m.FriendlyName;
            _monName.ForeColor = Theme.Text;

            // Identity line: manufacturer · size · connector · product id
            var idParts = new List<string>();
            string mfg = m.Edid?.ManufacturerName ?? "";
            if (mfg.Length > 0) idParts.Add(mfg);
            if (m.Edid?.DiagonalInches is double diag) idParts.Add($"{Math.Round(diag):0}\"");
            idParts.Add(m.ConnectorLabel);
            if (m.Edid is { ProductCode: > 0 } edidProduct) idParts.Add($"EDID 0x{edidProduct.ProductCode:X4}");
            _monId.Text = string.Join(" · ", idParts);

            // Feature pills. Control.Visible reads as false while the form is still hidden (initial load),
            // so collect what we showed in a local list and lay that out rather than re-reading Visible.
            for (int i = 0; i < _pills.Length; i++) _pills[i].Visible = false;
            int pillSlot = 0;
            var shownPills = new List<PillLabel>();
            void AddPill(string text, Color bg, Color fore)
            {
                if (pillSlot >= _pills.Length) return;
                var p = _pills[pillSlot++];
                p.Set(text, bg, fore);
                p.Visible = true;
                shownPills.Add(p);
            }

            var e = m.Edid;
            if (e != null)
            {
                if (e.DiagonalInches is double d) AddPill($"{Math.Round(d):0}\" panel", Theme.NeutralBg, Theme.TextSecondary);
                if (e.HasRangeLimits && e.MaxVerticalHz > 0) AddPill($"{e.MaxVerticalHz} Hz max", Theme.NeutralBg, Theme.TextSecondary);
                else if (e.PreferredTiming != null) AddPill($"{e.PreferredTiming.RefreshHz} Hz pref.", Theme.NeutralBg, Theme.TextSecondary);
                if (e.Hdr10Supported || e.HlgSupported) AddPill(e.Hdr10Supported && e.HlgSupported ? "HDR10 + HLG" : e.Hdr10Supported ? "HDR10" : "HLG", Theme.GreenBg, Theme.Green);
                else if (m.HdrSupported) AddPill("HDR capable", Theme.GreenBg, Theme.Green);
                else if (e.CtaPresent) AddPill("SDR", Theme.NeutralBg, Theme.TextMuted);
                if (e.SignalBitDepth is int bits) AddPill($"{bits}-bit EDID", Theme.NeutralBg, Theme.TextSecondary);
            }
            else
            {
                AddPill("No EDID data", Theme.NeutralBg, Theme.TextMuted);
            }

            // Lay out the visible pills in a left-to-right row, wrapping to a second row only if needed.
            // Offsets follow the card's live width so this works before and after DPI auto-scaling.
            int pad = Sc(16);
            int px = pad, py = Sc(126);
            int right = _inspectorCard.Width - pad;
            foreach (var p in shownPills)
            {
                if (px + p.Width > right && px > pad)
                {
                    px = pad;
                    py += p.Height + Sc(4);
                }
                p.Location = new Point(px, py);
                px += p.Width + Sc(6);
            }

            // Current signal
            if (m.CurrentWidth > 0 && m.CurrentHeight > 0)
            {
                _curMode.Text = $"{m.CurrentWidth} × {m.CurrentHeight} @ {m.CurrentRefreshRounded} Hz";
                _curClock.Text = m.CurrentPixelClockMhz > 0 ? $"{m.CurrentPixelClockMhz:0.00} MHz" : "";
            }
            else
            {
                _curMode.Text = "Mode not reported";
                _curClock.Text = "";
            }
            _curColor.Text = m.CurrentColorText;

            // HDR row
            if (!m.AdvancedColorInfoAvailable)
            {
                _hdrState.Text = "HDR state unavailable on this Windows build";
                _hdrState.ForeColor = Theme.TextMuted;
                _hdrBtn.Text = "Turn on";
                _hdrBtn.Enabled = false;
            }
            else if (!m.HdrSupported)
            {
                _hdrState.Text = "HDR is not supported";
                _hdrState.ForeColor = Theme.TextMuted;
                _hdrBtn.Text = "Turn on";
                _hdrBtn.Enabled = false;
            }
            else if (m.HdrEnabled)
            {
                _hdrState.Text = "HDR is on";
                _hdrState.ForeColor = Theme.Green;
                _hdrBtn.Text = "Turn off";
                _hdrBtn.Enabled = !_hdrBusy;
            }
            else
            {
                _hdrState.Text = "HDR is off";
                _hdrState.ForeColor = Theme.TextSecondary;
                _hdrBtn.Text = "Turn on";
                _hdrBtn.Enabled = !_hdrBusy;
            }

            // EDID detail rows
            SetDetail(0, PanelDetail(e));
            SetDetail(1, InputDetail(e));
            SetDetail(2, e is { HasRangeLimits: true, MaxPixelClockMhz: > 0 } ? $"{e.MaxPixelClockMhz} MHz" : Missing);
            SetDetail(3, e is { HasRangeLimits: true } ? $"{e.MinVerticalHz}–{e.MaxVerticalHz} Hz · {e.MinHorizontalKHz}–{e.MaxHorizontalKHz} kHz" : Missing);
            SetDetail(4, e == null || !e.CtaPresent ? Missing : ChromaDetail(e));
            SetDetail(5, e == null || !e.CtaPresent ? Missing : HdrDetail(e));
            SetDetail(6, e?.PreferredTiming is { } pt ? $"{pt.Width} × {pt.Height} @ {pt.RefreshHz} Hz · {pt.PixelClockMhz:0.#} MHz" : Missing);

            // Detected mode list
            RebuildModeList(m);
        }
        finally
        {
            _suppress = prev;
        }
    }

    private const string Missing = "Not in EDID";

    private void SetDetail(int index, string text)
    {
        var label = _detailValues[index];
        label.Text = text;
        label.ForeColor = text == Missing || text == "None reported" || text == "Analog" ? Theme.TextMuted : Theme.Text;
    }

    private static string PanelDetail(EdidInfo? e)
    {
        if (e == null) return Missing;
        if (e.DiagonalInches is double d && e.WidthCm is double w && e.HeightCm is double h)
            return $"{d:0.0}\" · {w:0.#} × {h:0.#} cm";
        if (e.DiagonalInches is double d2) return $"{d2:0.0}\"";
        return Missing;
    }

    private static string InputDetail(EdidInfo? e)
    {
        if (e == null) return Missing;
        string iface = e.InputInterface;
        if (iface == "Digital" || iface.Length == 0) return e.SignalBitDepth is int b ? $"Digital · {b}-bit" : Missing;
        return e.SignalBitDepth is int bits ? $"{iface} · {bits}-bit" : iface;
    }

    private static string ChromaDetail(EdidInfo e)
    {
        var parts = new List<string>();
        if (e.YCbCr444Supported) parts.Add("4:4:4");
        if (e.YCbCr422Supported) parts.Add("4:2:2");
        if (e.YCbCr420Supported) parts.Add("4:2:0");
        return parts.Count == 0 ? "None reported" : string.Join(" · ", parts);
    }

    private static string HdrDetail(EdidInfo e)
    {
        var parts = new List<string>();
        if (e.Hdr10Supported) parts.Add("HDR10 (PQ)");
        if (e.HlgSupported) parts.Add("HLG");
        return parts.Count == 0 ? "None reported" : string.Join(" · ", parts);
    }

    private void RebuildModeList(DisplayInfo m)
    {
        _modeListItems.Clear();
        _modeListItems.AddRange(m.Modes
            .OrderByDescending(x => (long)x.Width * x.Height)
            .ThenByDescending(x => x.Width)
            .ThenByDescending(x => x.RefreshHz));

        bool prev = _suppress;
        _suppress = true;
        try
        {
            _modeList.BeginUpdate();
            _modeList.Items.Clear();
            string? currentText = null;
            foreach (var mm in _modeListItems)
            {
                bool current = mm.Width == m.CurrentWidth && mm.Height == m.CurrentHeight && mm.RefreshHz == m.CurrentRefreshRounded;
                string text = $"{mm.Width} × {mm.Height}  ·  {mm.RefreshHz} Hz{(current ? "   (current)" : "")}";
                if (current) currentText = text;
                _modeList.Items.Add(text);
            }
            _modeList.HighlightText = currentText;
            _modeList.EndUpdate();
            _modeList.SelectedIndex = -1;
            _modeList.TopIndex = 0;
            _modeList.HideNativeScrollBar();
            _scrollIndicator.Invalidate();

            int resolutions = _modeListItems.Select(x => (x.Width, x.Height)).Distinct().Count();
            _modesCount.Text = _modeListItems.Count == 0
                ? "none reported"
                : $"{_modeListItems.Count} modes · {resolutions} resolutions";
        }
        finally
        {
            _suppress = prev;
        }
    }

    // ============================================================================================
    // Design options
    // ============================================================================================

    private void BuildLinkOptions(string? savedId)
    {
        var m = _monitor;
        if (m == null) return;

        var links = LinkStandards.ForFamily(m.Family).OrderBy(l => l.SortOrder).ToList();
        if (links.Count == 0) links = LinkStandards.All.OrderBy(l => l.SortOrder).ToList();
        _linkOptions.Clear();
        _linkOptions.AddRange(links);

        int idx = -1;
        if (!string.IsNullOrEmpty(savedId))
            idx = _linkOptions.FindIndex(l => l.Id.Equals(savedId, StringComparison.OrdinalIgnoreCase));
        if (idx < 0)
        {
            var suggested = LinkStandards.SuggestedFor(m.Family);
            idx = Math.Max(0, _linkOptions.FindIndex(l => l == suggested));
        }
        SetSelect(_linkSelect, _linkOptions.Select(l => l.Name), idx);
    }

    private void BuildResolutionOptions((int W, int H) current)
    {
        var m = _monitor;
        if (m == null) return;

        _resOptions.Clear();
        _resOptions.AddRange(m.Modes.Select(x => (x.Width, x.Height)).Distinct());
        if (current.W > 0 && current.H > 0 && !_resOptions.Contains(current)) _resOptions.Insert(0, current);
        _resOptions.Sort((a, b) =>
        {
            int c = ((long)b.W * b.H).CompareTo((long)a.W * a.H);
            return c != 0 ? c : b.W.CompareTo(a.W);
        });
        SetSelect(_resSelect, _resOptions.Select(r => $"{r.W} × {r.H}"), -1);
    }

    /// <summary>Selects a resolution row (silently) and rebuilds the refresh list, preferring <paramref name="preferredHz"/> or the highest rate.</summary>
    private void SelectResolutionIndex(int resIdx, int preferredHz, bool clearCustom)
    {
        var m = _monitor;
        if (m == null || _resOptions.Count == 0) return;

        resIdx = Math.Clamp(resIdx, 0, _resOptions.Count - 1);
        _resSelect.SelectSilently(resIdx);
        var r = _resOptions[resIdx];

        _refreshOptions.Clear();
        _refreshOptions.AddRange(m.Modes
            .Where(x => x.Width == r.W && x.Height == r.H)
            .Select(x => x.RefreshHz)
            .Distinct()
            .OrderBy(hz => hz));
        if (_refreshOptions.Count == 0 && preferredHz >= 1) _refreshOptions.Add(preferredHz);

        int ridx = _refreshOptions.IndexOf(preferredHz);
        if (ridx < 0) ridx = _refreshOptions.Count - 1;
        SetSelect(_refreshSelect, _refreshOptions.Select(hz => $"{hz} Hz"), ridx);
        if (clearCustom) _customHz.Text = "";
    }

    private void InitDesignFromDetected()
    {
        var m = _monitor;
        if (m == null) return;

        string? savedId = _settings.LinkByMonitor.TryGetValue(m.Key, out string? lid) ? lid : null;
        BuildLinkOptions(savedId);
        BuildResolutionOptions((m.CurrentWidth, m.CurrentHeight));
        int ridx = _resOptions.IndexOf((m.CurrentWidth, m.CurrentHeight));
        if (ridx < 0) ridx = 0;
        SelectResolutionIndex(ridx, m.CurrentRefreshRounded, clearCustom: true);

        // DSC is opt-in per monitor: unchecked "No DSC" is the only thing that permits it.
        _userNoDsc = !_settings.IsDscAllowed(m.Key);
        SetSelect(_depthSelect, DepthItems, DepthToIndex(m.CurrentBitsPerColor > 0 ? m.CurrentBitsPerColor : 10));
        SetSelect(_chromaSelect, ChromaItems, ChromaToIndex(m.CurrentChroma ?? ChromaFormat.Rgb444));
        SetSelect(_timingSelect, TimingItems, 0);
        _customPclk.Text = "";
        SetSelect(_dscSelect, DscItems, RatioToIndex(_settings.DscRatio));
        SetSelect(_audioSelect, AudioItems, AudioToIndex(_settings.AudioMbps));
        _hdrMsg.Text = "";
    }

    private DesignSnapshot CaptureDesign()
    {
        var res = _resOptions.Count > 0 && _resSelect.SelectedIndex >= 0 ? _resOptions[_resSelect.SelectedIndex] : (W: 0, H: 0);
        int hz = _refreshOptions.Count > 0 && _refreshSelect.SelectedIndex >= 0 ? _refreshOptions[_refreshSelect.SelectedIndex] : 60;
        return new DesignSnapshot(
            SelectedLink.Id, res.W, res.H, hz,
            _customHz.Text, SelectedDepth, SelectedChroma, SelectedTiming, _customPclk.Text,
            Math.Clamp(_dscSelect.SelectedIndex, 0, DscValues.Length - 1), _userNoDsc,
            Math.Clamp(_audioSelect.SelectedIndex, 0, AudioValues.Length - 1));
    }

    /// <summary>Restores as much of a previous design as the (possibly changed) monitor still supports. Caller suppresses events.</summary>
    private void RestoreDesign(DesignSnapshot snap)
    {
        var m = _monitor;
        if (m == null) return;

        BuildLinkOptions(snap.LinkId);
        int li = _linkOptions.FindIndex(l => l.Id.Equals(snap.LinkId, StringComparison.OrdinalIgnoreCase));
        if (li >= 0) _linkSelect.SelectSilently(li);

        BuildResolutionOptions((m.CurrentWidth, m.CurrentHeight));
        int ridx = _resOptions.IndexOf((snap.Width, snap.Height));
        if (ridx >= 0)
        {
            SelectResolutionIndex(ridx, snap.Hz, clearCustom: false);
            _customHz.Text = snap.CustomHzText;
        }
        else
        {
            int fallbackIdx = _resOptions.IndexOf((m.CurrentWidth, m.CurrentHeight));
            if (fallbackIdx < 0) fallbackIdx = 0;
            SelectResolutionIndex(fallbackIdx, m.CurrentRefreshRounded, clearCustom: true);
        }

        _userNoDsc = snap.UserNoDsc;
        SetSelect(_depthSelect, DepthItems, DepthToIndex(snap.Depth));
        SetSelect(_chromaSelect, ChromaItems, ChromaToIndex(snap.Chroma));
        SetSelect(_timingSelect, TimingItems, Math.Clamp((int)snap.Timing, 0, 2));
        _customPclk.Text = snap.CustomPclkText;
        SetSelect(_dscSelect, DscItems, Math.Clamp(snap.DscIndex, 0, DscValues.Length - 1));
        SetSelect(_audioSelect, AudioItems, Math.Clamp(snap.AudioIndex, 0, AudioValues.Length - 1));
    }

    // ============================================================================================
    // Recalculation
    // ============================================================================================

    private void Recalculate(bool clearResult)
    {
        if (_monitor == null) return;

        bool hadResult = _optimizer != null;
        if (clearResult)
        {
            _optimizer = null;
            _selectedAlt = -1;
            if (hadResult)
            {
                SetPlaceholder("Settings changed", "Press Find max quality to refresh the recommendation for the new link, refresh, colour or DSC settings.");
                SetToast("");
            }
        }

        UpdateModeUi();

        ModeConfig? cfg = null;
        TimingInfo? timing = null;
        string? error = null;

        try
        {
            if (_resOptions.Count == 0 || _resSelect.SelectedIndex < 0)
                throw new ArgumentException("Choose a resolution to continue.");

            var (w, h) = _resOptions[_resSelect.SelectedIndex];

            int hz;
            string hzText = _customHz.Text.Trim();
            if (hzText.Length > 0)
            {
                if (!int.TryParse(hzText, NumberStyles.None, CultureInfo.InvariantCulture, out hz) || hz < 1 || hz > 1000)
                    throw new ArgumentException("Custom Hz must be a whole number between 1 and 1000.");
            }
            else
            {
                if (_refreshSelect.SelectedIndex < 0 || _refreshSelect.SelectedIndex >= _refreshOptions.Count)
                    throw new ArgumentException("Choose a refresh rate, or type a Custom Hz.");
                hz = _refreshOptions[_refreshSelect.SelectedIndex];
            }

            var timingModel = SelectedTiming;
            double pclk = 0;
            if (timingModel == TimingModel.Custom)
            {
                string pclkText = _customPclk.Text.Trim();
                if (pclkText.Length == 0)
                    throw new ArgumentException("Enter a pixel clock in MHz for Custom pixel clock timing.");
                if (!double.TryParse(pclkText, NumberStyles.Float, CultureInfo.InvariantCulture, out pclk) || pclk < 1 || pclk > 5000)
                    throw new ArgumentException("Pixel clock must be a number between 1 and 5000 MHz.");
            }

            int depth = SelectedDepth;
            var chroma = SelectedChroma;
            double audio = SelectedAudio;
            cfg = new ModeConfig(w, h, hz, depth, chroma, timingModel, pclk, audio);
            timing = LinkBudget.ComputeTiming(w, h, hz, timingModel, pclk);
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or OverflowException)
        {
            error = ex.Message;
            cfg = null;
            timing = null;
        }

        _config = cfg;
        _timing = timing;
        _inputError = error;
        _budget = cfg != null && timing != null
            ? LinkBudget.Evaluate(cfg, SelectedLink, timing, allowDsc: AllowDsc, dscRatio: SelectedRatio)
            : null;

        UpdateBudgetUi();
        UpdateTimingHint();
        UpdateResultUi();
        UpdateActionButtons();
        SyncModeListSelection();
    }

    private void UpdateModeUi()
    {
        var link = SelectedLink;
        if (_linkOptions.Count == 0)
        {
            _linkInfo.Text = "";
            return;
        }

        string info = $"{link.RawGbps:0.00} Gbps raw → {link.EffectiveGbps:0.00} Gbps payload · {link.Encoding}";
        info += link.SupportsDsc
            ? (_userNoDsc ? " · DSC off" : $" · DSC {RatioText(SelectedRatio)}:1 assumed")
            : " · link has no DSC";
        _linkInfo.Text = info;
        _tip.SetToolTip(_linkInfo, link.SupportsDsc
            ? "The link can carry DSC, but DisplayBudget cannot detect whether this monitor supports it. No DSC is on by default; uncheck No DSC only if you know the monitor supports Display Stream Compression."
            : $"{link.Name} does not support DSC at all.");

        WithSuppress(() =>
        {
            _noDsc.Enabled = link.SupportsDsc;
            _noDsc.Checked = !link.SupportsDsc || _userNoDsc;
        });
        _dscSelect.Enabled = link.SupportsDsc && !_userNoDsc;
        _customPclk.Enabled = SelectedTiming == TimingModel.Custom;
        _refreshSelect.Enabled = _refreshOptions.Count > 0;
    }

    private void UpdateTimingHint()
    {
        Color color = Theme.TextMuted;
        string hint;

        if (_inputError != null)
        {
            hint = _inputError;
            color = Theme.Amber;
        }
        else if (_config != null && _timing != null)
        {
            bool customHz = Optimizer.NeedsCustomTiming(_config, _config.RefreshHz, _monitor?.Modes);
            if (customHz)
            {
                hint = $"{_config.RefreshHz} Hz is not in the detected mode list — custom timing needed in the GPU panel · " +
                       (_config.Timing == TimingModel.Custom
                           ? $"pixel clock {_config.CustomPixelClockMhz:0.###} MHz"
                           : $"{_timing.PixelClockMhz:0.000} MHz pixel clock · actual {_timing.ActualRefreshHz:0.00} Hz");
                color = Theme.Amber;
            }
            else if (_config.Timing == TimingModel.Custom)
            {
                hint = $"Custom pixel clock {_config.CustomPixelClockMhz:0.###} MHz · implied overhead {_timing.ImpliedOverheadPct:0.0}% over active pixels · {_config.RefreshHz} Hz";
            }
            else
            {
                hint = $"{_config.Timing.TimingName()} · {_timing.PixelClockMhz:0.000} MHz pixel clock · totals {_timing.HTotal} × {_timing.VTotal} · actual {_timing.ActualRefreshHz:0.00} Hz · blanking {_timing.HorizontalBlankPct:0.0}% H / {_timing.VerticalBlankPct:0.0}% V";
            }
        }
        else
        {
            hint = "";
        }

        _timingHint.Text = hint;
        _timingHint.ForeColor = color;
        _tip.SetToolTip(_timingHint, hint);
    }

    // ============================================================================================
    // Budget card rendering
    // ============================================================================================

    private static string BudgetPillText(BudgetResult b) => b.Status switch
    {
        BudgetStatus.FitsUncompressed => "FITS UNCOMPRESSED",
        BudgetStatus.FitsWithDsc => $"FITS WITH DSC {RatioText(b.DscRatioSelected)}:1 (ASSUMED)",
        _ => "OVER BUDGET",
    };

    private static string BudgetSummary(BudgetResult b) => b.UsesDsc
        ? $"DSC {RatioText(b.DscRatioSelected)}:1 assumed · {b.UsedGbps:0.00} of {b.EffectiveGbps:0.00} Gbps ({b.UtilizationPct:0.#}%)"
        : $"Uncompressed · {b.UsedGbps:0.00} of {b.EffectiveGbps:0.00} Gbps ({b.UtilizationPct:0.#}%)";

    private static string BudgetNoteText(BudgetResult b)
    {
        if (b.Status == BudgetStatus.FitsUncompressed)
        {
            string s = $"Fits uncompressed with {b.HeadroomGbps:0.00} Gbps to spare on {b.Link.ShortName}.";
            if (!b.Link.SupportsDsc) s += " This link has no DSC, so lowering the refresh, colour depth or chroma is the only way to fit more.";
            return s;
        }

        if (b.Status == BudgetStatus.FitsWithDsc)
        {
            double overUncompressed = b.UncompressedRequiredGbps - b.EffectiveGbps;
            return $"Assumes this monitor supports DSC at {RatioText(b.DscRatioSelected)}:1 — {b.DscRatioNeeded:0.00}× compression required, leaving {b.HeadroomGbps:0.00} Gbps to spare. Uncompressed it would be {overUncompressed:0.00} Gbps over the link.";
        }

        if (!b.Link.SupportsDsc)
            return $"Over budget by {b.OverByGbps:0.00} Gbps. {b.Link.ShortName} does not support DSC, so lower the refresh, reduce colour depth or chroma (4:2:2 / 4:2:0), or pick a faster link.";

        if (!b.AllowDsc)
            return $"Over budget by {b.OverByGbps:0.00} Gbps with No DSC on. Lower the refresh, colour depth or chroma — or uncheck No DSC only if this monitor supports DSC.";

        return $"Over budget by {b.OverByGbps:0.00} Gbps even at {RatioText(b.DscRatioSelected)}:1 (assuming the monitor supports DSC). This mode needs {b.DscRatioNeeded:0.00}× compression — lower the refresh, reduce colour depth or chroma, or pick a faster link.";
    }

    private void UpdateBudgetUi()
    {
        var b = _budget;
        var t = _timing;
        float cardScale = _budgetCard.Width / (float)RightW;
        int Bc(float logical) => (int)Math.Round(logical * cardScale);

        if (b == null || t == null)
        {
            _budgetPill.Set("CHECK INPUT", Theme.AmberBg, Theme.Amber);
            _budgetPill.Location = new Point(_budgetCard.Width - Bc(16) - _budgetPill.Width, Bc(11));

            _budgetBig.Text = "—";
            _budgetBig.ForeColor = Theme.TextMuted;
            _budgetUnit.Text = "Fix the highlighted field to calculate the link budget";
            _budgetUnit.ForeColor = Theme.TextSecondary;
            _budgetPct.Text = "—";
            _budgetPct.ForeColor = Theme.TextMuted;
            _budgetBar.Set(0, 1, BudgetStatus.FitsUncompressed);

            string[] names = ["PIXEL CLOCK", "RAW VIDEO", "AFTER DSC", "HEADROOM"];
            for (int i = 0; i < 4; i++)
            {
                _statLabels[i].Text = names[i];
                _statValues[i].Text = "—";
                _statValues[i].ForeColor = Theme.TextMuted;
            }

            _budgetNote.Text = _inputError ?? "Check the mode settings.";
            _budgetNote.ForeColor = Theme.Amber;
            return;
        }

        Color statusColor = Theme.StatusColor(b.Status);
        _budgetPill.Set(BudgetPillText(b), Theme.StatusBg(b.Status), statusColor);
        _budgetPill.Location = new Point(_budgetCard.Width - Bc(16) - _budgetPill.Width, Bc(11));

        _budgetBig.Text = $"{b.UsedGbps:0.00}";
        _budgetBig.ForeColor = statusColor;
        _budgetUnit.Text = b.Status switch
        {
            BudgetStatus.FitsUncompressed => $"Gbps required · {b.EffectiveGbps:0.00} Gbps payload available",
            BudgetStatus.FitsWithDsc => $"Gbps with assumed DSC · {b.EffectiveGbps:0.00} Gbps payload available",
            _ => b.DscPossibleOnLink
                ? $"Gbps even with DSC · only {b.EffectiveGbps:0.00} Gbps payload"
                : $"Gbps uncompressed · only {b.EffectiveGbps:0.00} Gbps payload",
        };
        _budgetUnit.ForeColor = Theme.TextSecondary;
        _budgetPct.Text = $"{b.UtilizationPct:0.0}%";
        _budgetPct.ForeColor = statusColor;
        _budgetPctCaption.Text = b.Status == BudgetStatus.OverBudget ? "of link payload needed" : "of link payload used";

        _budgetBar.Set(b.UsedGbps, b.EffectiveGbps, b.Status);

        // ---- Stat cells ---------------------------------------------------------------------------
        _statValues[0].Text = $"{t.PixelClockMhz:0.000} MHz";
        _statValues[0].ForeColor = Theme.Text;

        double rawPlusAudio = b.VideoGbps + b.AudioMbps / 1000.0;
        _statLabels[1].Text = b.AudioMbps > 0 ? "VIDEO + AUDIO" : "RAW VIDEO";
        _statValues[1].Text = $"{rawPlusAudio:0.00} Gbps · {b.BitsPerPixel:0.#} bpp";
        _statValues[1].ForeColor = Theme.Text;

        if (b.UsesDsc)
        {
            _statLabels[2].Text = $"DSC {RatioText(b.DscRatioSelected)}:1 (ASSUMED)";
            _statValues[2].Text = $"{b.UsedGbps:0.00} Gbps";
            _statValues[2].ForeColor = Theme.Blue;
        }
        else if (b.Status == BudgetStatus.FitsUncompressed)
        {
            _statLabels[2].Text = "AFTER DSC";
            _statValues[2].Text = "Not needed";
            _statValues[2].ForeColor = Theme.TextMuted;
        }
        else if (b.DscPossibleOnLink)
        {
            _statLabels[2].Text = $"AFTER DSC {RatioText(b.DscRatioSelected)}:1";
            _statValues[2].Text = $"{b.CompressedRequiredGbps:0.00} Gbps";
            _statValues[2].ForeColor = Theme.Red;
        }
        else
        {
            _statLabels[2].Text = "AFTER DSC";
            _statValues[2].Text = b.Link.SupportsDsc ? "Off (No DSC)" : "Not available";
            _statValues[2].ForeColor = Theme.TextMuted;
        }

        if (b.Fits)
        {
            _statLabels[3].Text = "HEADROOM";
            _statValues[3].Text = $"{b.HeadroomGbps:0.00} Gbps";
            _statValues[3].ForeColor = Theme.Green;
        }
        else
        {
            _statLabels[3].Text = "OVER BUDGET";
            _statValues[3].Text = $"−{b.OverByGbps:0.00} Gbps";
            _statValues[3].ForeColor = Theme.Red;
        }

        _budgetNote.Text = BudgetNoteText(b);
        _budgetNote.ForeColor = Theme.TextSecondary;
    }

    // ============================================================================================
    // Optimizer result rendering
    // ============================================================================================

    private (ModeConfig Config, BudgetResult Budget)? ActivePick()
    {
        if (_optimizer == null) return null;
        if (_selectedAlt >= 0 && _selectedAlt < _optimizer.Alternatives.Count)
        {
            var alt = _optimizer.Alternatives[_selectedAlt];
            return (alt.Config, alt.Budget);
        }
        return (_optimizer.Config, _optimizer.Budget);
    }

    private void SetPlaceholder(string headline, string body)
    {
        _phHeadline = headline;
        _phBody = body;
        if (_optimizer == null)
        {
            _placeholder.Set(headline, body);
        }
    }

    private void UpdateResultUi()
    {
        if (_optimizer == null)
        {
            _resultPanel.Visible = false;
            _placeholder.Visible = true;
            _placeholder.Set(_phHeadline, _phBody);
            return;
        }

        _placeholder.Visible = false;
        _resultPanel.Visible = true;

        var r = _optimizer;
        var cfg = r.Config;
        var b = r.Budget;

        _resPill.Set(BudgetPillText(b), Theme.StatusBg(b.Status), Theme.StatusColor(b.Status));
        _resPill.Location = new Point(0, 0);

        _resFlagPill.Visible = false;
        int flagX = _resPill.Right + S(8);
        if (r.NeedsCustomTiming)
        {
            _resFlagPill.Set("CUSTOM TIMING · GPU PANEL NEEDED", Theme.AmberBg, Theme.Amber);
            _resFlagPill.Location = new Point(flagX, 0);
            _resFlagPill.Visible = true;
        }
        else if (r.FellBackFromColorTarget)
        {
            _resFlagPill.Set("COLOUR FALLBACK", Theme.AmberBg, Theme.Amber);
            _resFlagPill.Location = new Point(flagX, 0);
            _resFlagPill.Visible = true;
        }

        _resTitle.Text = $"{cfg.Width} × {cfg.Height} @ {cfg.RefreshHz} Hz · {cfg.ColorLabel}";
        _resSub.Text = $"{BudgetSummary(b)} · {cfg.Timing.TimingName()} at {b.Timing.PixelClockMhz:0.000} MHz";
        _resNote.Text = r.Note;
        _tip.SetToolTip(_resNote, r.Note);

        bool anyAlt = r.Alternatives.Count > 0;
        _altLabel.Visible = anyAlt;
        _altEmpty.Visible = !anyAlt;
        if (!anyAlt) _altEmpty.Text = "No distinct trade-off fits on the other tested refresh rates for this resolution.";

        for (int i = 0; i < _altRows.Length; i++)
        {
            var row = _altRows[i];
            if (i < r.Alternatives.Count)
            {
                var alt = r.Alternatives[i];
                var ac = alt.Config;
                var ab = alt.Budget;
                bool custom = Optimizer.NeedsCustomTiming(ac, ac.RefreshHz, _monitor?.Modes);
                row.TagText = alt.Tag + (custom ? " · CUSTOM TIMING" : "");
                row.TitleText = $"{ac.RefreshHz} Hz · {ac.ColorLabel}";
                row.SubtitleText = $"{(ab.UsesDsc ? $"DSC {RatioText(ab.DscRatioSelected)}:1 (assumed)" : "Uncompressed")} · {ab.UsedGbps:0.00}/{ab.EffectiveGbps:0.00} Gbps ({ab.UtilizationPct:0.#}%)";
                row.Selected = _selectedAlt == i;
                row.Visible = true;
            }
            else
            {
                row.Visible = false;
                row.Selected = false;
            }
        }
    }

    private void UpdateActionButtons()
    {
        var pick = ActivePick();
        bool canUsePick = pick != null && pick.Value.Budget.Fits;
        _applyBtn.Enabled = canUsePick;
        _copyBtn.Enabled = canUsePick;
        _findBtn.Enabled = _monitor != null && _config != null && _inputError == null;
    }

    private void SetToast(string text, Color? color = null)
    {
        _actionStatus.Text = text;
        _actionStatus.ForeColor = color ?? Theme.TextSecondary;
        _tip.SetToolTip(_actionStatus, text);
    }

    private void SyncModeListSelection()
    {
        if (_monitor == null) return;
        int idx = -1;
        if (_config != null)
        {
            idx = _modeListItems.FindIndex(x => x.Width == _config.Width && x.Height == _config.Height && x.RefreshHz == _config.RefreshHz);
        }

        bool prev = _suppress;
        _suppress = true;
        try
        {
            if (idx >= 0)
            {
                if (_modeList.SelectedIndex != idx) _modeList.SelectedIndex = idx;
            }
            else if (_modeList.SelectedIndices.Count > 0)
            {
                _modeList.ClearSelected();
            }
        }
        finally
        {
            _suppress = prev;
        }
    }

    // ============================================================================================
    // No-monitor state
    // ============================================================================================

    private void SetupNoMonitor()
    {
        _monitor = null;
        _hdrMsg.Text = "";
        _monitorSelect.SetItems(["No display detected"], 0);
        _monitorSelect.Enabled = false;
        _primaryPill.Visible = false;
        _monName.Text = "No active display found";
        _monName.ForeColor = Theme.TextSecondary;
        _monId.Text = "Connect a monitor, then press Rescan.";
        foreach (var p in _pills) p.Visible = false;
        _curMode.Text = "—";
        _curClock.Text = "";
        _curColor.Text = "";
        _hdrState.Text = "HDR unavailable";
        _hdrState.ForeColor = Theme.TextMuted;
        _hdrBtn.Text = "Turn on";
        _hdrBtn.Enabled = false;
        foreach (var v in _detailValues)
        {
            v.Text = "—";
            v.ForeColor = Theme.TextMuted;
        }
        _modesCount.Text = "";
        _modeList.Items.Clear();
        _modeList.HighlightText = null;
        _modeList.HideNativeScrollBar();
        _scrollIndicator.Invalidate();
        _modeListItems.Clear();
        _linkOptions.Clear();
        _resOptions.Clear();
        _refreshOptions.Clear();

        WithSuppress(() =>
        {
            SetSelect(_linkSelect, [], -1);
            SetSelect(_resSelect, [], -1);
            SetSelect(_refreshSelect, [], -1);
            SetSelect(_depthSelect, DepthItems, 0);
            SetSelect(_chromaSelect, ChromaItems, 0);
            SetSelect(_timingSelect, TimingItems, 0);
            SetSelect(_dscSelect, DscItems, 0);
            SetSelect(_audioSelect, AudioItems, 0);
            _customHz.Text = "";
            _customPclk.Text = "";
            _customPclk.Enabled = false;
            _noDsc.Checked = false;
            _noDsc.Enabled = false;
            _dscSelect.Enabled = false;
            _linkSelect.Enabled = false;
            _resSelect.Enabled = false;
            _refreshSelect.Enabled = false;
            _depthSelect.Enabled = false;
            _chromaSelect.Enabled = false;
            _timingSelect.Enabled = false;
            _audioSelect.Enabled = false;
            _customHz.Enabled = false;
            _resetBtn.Enabled = false;
        });

        _config = null;
        _budget = null;
        _timing = null;
        _inputError = "No display detected — connect a monitor and press Rescan.";
        _optimizer = null;
        _selectedAlt = -1;
        _linkInfo.Text = "";
        UpdateBudgetUi();
        UpdateTimingHint();
        UpdateResultUi();
        UpdateActionButtons();
        SetPlaceholder("No display detected", "Windows did not report an active display. Connect a monitor, then press Rescan.");
        SetToast("");
    }
}
