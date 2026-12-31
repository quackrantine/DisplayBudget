using System.Text;

namespace DisplayBudget;

public sealed partial class MainForm
{
    // ============================================================================================
    // Monitor selection / rescanning
    // ============================================================================================

    private void MonitorSelect_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (_suppress) return;
        int idx = _monitorSelect.SelectedIndex;
        if (idx < 0 || idx >= _monitors.Count) return;
        if (ReferenceEquals(_monitors[idx], _monitor)) return;
        SwitchMonitor(_monitors[idx]);
    }

    private void RescanClicked(object? sender, EventArgs e)
    {
        var snapshot = _monitor != null ? CaptureDesign() : null;
        string? key = _monitor?.Key;
        ReloadMonitors(snapshot, key, null, null);

        if (_monitor == null)
            SetToast("Rescan finished: no active display found.", Theme.Amber);
        else
            SetToast($"Rescanned: {_monitors.Count} display{(_monitors.Count == 1 ? "" : "s")}, {_monitor.Modes.Count} detected mode{(_monitor.Modes.Count == 1 ? "" : "s")} on {_monitor.DisplayTitle}.", Theme.TextSecondary);
    }

    /// <summary>
    /// Re-reads displays and applies the new layout. Caller-supplied design inputs are restored where the
    /// monitor still reports them; otherwise the design falls back to the detected current mode.
    /// </summary>
    private void ReloadMonitors(DesignSnapshot? snapshot, string? preferKey, string? toast, Color? toastColor)
    {
        var refreshed = DisplaySystem.GetMonitors();
        _monitors.Clear();
        _monitors.AddRange(refreshed);

        DisplayInfo? picked = null;
        if (!string.IsNullOrEmpty(preferKey))
            picked = _monitors.FirstOrDefault(x => x.Key.Equals(preferKey, StringComparison.OrdinalIgnoreCase));
        picked ??= _monitors.FirstOrDefault(x => x.IsPrimary) ?? _monitors.FirstOrDefault();
        _monitor = picked;

        _hdrBusy = false;
        _optimizer = null;
        _selectedAlt = -1;

        bool prev = _suppress;
        _suppress = true;
        try
        {
            RebuildMonitorSelect();
            if (_monitor == null)
            {
                SetupNoMonitor();
            }
            else
            {
                _hdrMsg.Text = "";
                ApplyInspector();
                if (snapshot != null) RestoreDesign(snapshot);
                else InitDesignFromDetected();
            }
        }
        finally
        {
            _suppress = prev;
        }

        if (_monitor == null)
        {
            if (!string.IsNullOrEmpty(toast)) SetToast(toast, toastColor);
            return;
        }

        SetPlaceholder(DefaultPlaceholderHeadline, DefaultPlaceholderBody);
        Recalculate(clearResult: true);
        if (!string.IsNullOrEmpty(toast)) SetToast(toast, toastColor);
    }

    // ============================================================================================
    // Design controls
    // ============================================================================================

    private void LinkSelect_Changed(object? sender, EventArgs e)
    {
        if (_suppress || _monitor == null) return;
        _settings.LinkByMonitor[_monitor.Key] = SelectedLink.Id;
        _settings.Save();
        Recalculate(clearResult: true);
    }

    private void ResSelect_Changed(object? sender, EventArgs e)
    {
        if (_suppress) return;
        var m = _monitor;
        if (m == null) return;

        int idx = _resSelect.SelectedIndex;
        if (idx < 0 || idx >= _resOptions.Count) return;

        var res = _resOptions[idx];
        int preferred = res.W == m.CurrentWidth && res.H == m.CurrentHeight
            ? m.CurrentRefreshRounded
            : m.RefreshRatesFor(res.W, res.H).DefaultIfEmpty(0).Max();
        bool prev = _suppress;
        _suppress = true;
        try
        {
            SelectResolutionIndex(idx, preferred, clearCustom: true);
        }
        finally
        {
            _suppress = prev;
        }
        Recalculate(clearResult: true);
    }

    private void RefreshSelect_Changed(object? sender, EventArgs e)
    {
        if (_suppress) return;
        // Choosing a detected rate from the list cancels any typed Custom Hz.
        if (_customHz.Text.Length > 0)
        {
            bool prev = _suppress;
            _suppress = true;
            try { _customHz.Text = ""; }
            finally { _suppress = prev; }
        }
        Recalculate(clearResult: true);
    }

    private void CustomText_Changed(object? sender, EventArgs e)
    {
        if (_suppress) return;
        Recalculate(clearResult: true);
    }

    private void TimingSelect_Changed(object? sender, EventArgs e)
    {
        if (_suppress) return;
        Recalculate(clearResult: true);
    }

    private void DesignSelect_Changed(object? sender, EventArgs e)
    {
        if (_suppress) return;
        if (ReferenceEquals(sender, _audioSelect)) _settings.AudioMbps = SelectedAudio;
        Recalculate(clearResult: true);
    }

    private void DscSelect_Changed(object? sender, EventArgs e)
    {
        if (_suppress) return;
        _settings.DscRatio = SelectedRatio;
        Recalculate(clearResult: true);
    }

    private void NoDsc_CheckedChanged(object? sender, EventArgs e)
    {
        if (_suppress) return;
        _userNoDsc = _noDsc.Checked;
        // Remember an explicit opt-in per monitor. Checking No DSC removes the monitor from the allowed set.
        if (_monitor != null)
        {
            _settings.SetDscAllowed(_monitor.Key, !_userNoDsc);
            _settings.Save();
        }
        Recalculate(clearResult: true);
    }

    private void ModeList_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (_suppress) return;
        int idx = _modeList.SelectedIndex;
        if (idx < 0 || idx >= _modeListItems.Count) return;

        var mode = _modeListItems[idx];
        int resIdx = _resOptions.IndexOf((mode.Width, mode.Height));
        if (resIdx < 0)
        {
            Recalculate(clearResult: true);
            return;
        }

        bool prev = _suppress;
        _suppress = true;
        try
        {
            SelectResolutionIndex(resIdx, mode.RefreshHz, clearCustom: true);
        }
        finally
        {
            _suppress = prev;
        }
        Recalculate(clearResult: true);
    }

    private void ResetClicked(object? sender, EventArgs e)
    {
        var m = _monitor;
        if (m == null) return;

        bool prev = _suppress;
        _suppress = true;
        try
        {
            InitDesignFromDetected();
        }
        finally
        {
            _suppress = prev;
        }

        SetPlaceholder(DefaultPlaceholderHeadline, DefaultPlaceholderBody);
        Recalculate(clearResult: true);
        SetToast($"Loaded the detected mode: {m.CurrentWidth} × {m.CurrentHeight} @ {m.CurrentRefreshRounded} Hz, {m.CurrentColorText}.", Theme.TextSecondary);
    }

    // ============================================================================================
    // Priority / optimizer
    // ============================================================================================

    private void Priority_Changed(object? sender, EventArgs e)
    {
        if (_suppress) return;
        _settings.SetPriority(SelectedPriority);
        _settings.Save();
        Recalculate(clearResult: true);
    }

    private void FindClicked(object? sender, EventArgs e)
    {
        var m = _monitor;
        var cfg = _config;
        if (m == null || cfg == null || _inputError != null) return;

        var result = Optimizer.Optimize(
            cfg,
            SelectedLink,
            allowDsc: AllowDsc,
            dscRatio: SelectedRatio,
            SelectedPriority,
            m.Modes);

        _selectedAlt = -1;
        _optimizer = result;

        if (result == null)
        {
            _optimizer = null;
            string headline = "Nothing fits on this link";
            string body = $"Not even the lowest tested refresh for {cfg.Width} × {cfg.Height} fits at 8-bit 4:2:0{(AllowDsc ? " with DSC" : "")} on {SelectedLink.Name}. " +
                          "Lower the resolution, pick a faster link, allow DSC, or reduce the audio overhead.";
            SetPlaceholder(headline, body);
            UpdateResultUi();
            UpdateActionButtons();
            SetToast($"No tested refresh for {cfg.Width} × {cfg.Height} fits at 8-bit 4:2:0 on {SelectedLink.Name}.", Theme.Red);
            return;
        }

        UpdateResultUi();
        UpdateActionButtons();

        var pick = result.Config;
        string dsc = result.Budget.UsesDsc ? $"DSC {RatioText(result.Budget.DscRatioSelected)}:1 (assumed)" : "uncompressed";
        SetToast($"Best fit: {pick.Width} × {pick.Height} @ {pick.RefreshHz} Hz · {pick.ColorLabel} · {dsc}." +
                 (result.NeedsCustomTiming ? " Needs a custom timing in the GPU panel." : ""),
            result.NeedsCustomTiming ? Theme.Amber : Theme.Green);
    }

    private void AltRow_Clicked(int index)
    {
        if (_optimizer == null || index < 0 || index >= _optimizer.Alternatives.Count) return;
        _selectedAlt = _selectedAlt == index ? -1 : index;
        UpdateResultUi();
        UpdateActionButtons();

        if (_selectedAlt >= 0)
        {
            var alt = _optimizer.Alternatives[_selectedAlt];
            var cfg = alt.Config;
            string dsc = alt.Budget.UsesDsc ? $"DSC {RatioText(alt.Budget.DscRatioSelected)}:1 (assumed)" : "uncompressed";
            SetToast($"Using trade-off {alt.Tag}: {cfg.RefreshHz} Hz · {cfg.ColorLabel} · {dsc}. Apply and Copy will use this pick.", Theme.Blue);
        }
        else
        {
            SetToast("Using the recommended mode again.", Theme.TextSecondary);
        }
    }

    // ============================================================================================
    // Apply / copy / open panels
    // ============================================================================================

    private void ApplyClicked(object? sender, EventArgs e)
    {
        var m = _monitor;
        var pick = ActivePick();
        if (m == null || pick == null) return;

        var cfg = pick.Value.Config;
        var budget = pick.Value.Budget;
        if (!budget.Fits) return;

        bool custom = Optimizer.NeedsCustomTiming(cfg, cfg.RefreshHz, m.Modes);
        if (custom)
        {
            string msg =
                $"{cfg.RefreshHz} Hz at {cfg.Width} × {cfg.Height} is not in this monitor's detected mode list, so Windows' standard display API cannot switch to it directly.\n\n" +
                "It needs a custom timing or custom resolution created in the GPU control panel first.\n\n" +
                "Open the GPU control panel now?\n\n" +
                "After creating the timing there, set the colour and DSC values listed under Copy GPU settings.";
            var answer = MessageBox.Show(this, msg, "Custom timing needed", MessageBoxButtons.YesNo, MessageBoxIcon.Information, MessageBoxDefaultButton.Button1);
            if (answer == DialogResult.Yes)
            {
                string opened = DisplaySystem.OpenGpuControlPanel();
                SetToast($"Opened {opened}. Create {cfg.Width} × {cfg.Height} @ {cfg.RefreshHz} Hz there, then Rescan.", Theme.Amber);
            }
            else
            {
                SetToast($"{cfg.RefreshHz} Hz needs a custom timing in the GPU control panel before Windows can apply it.", Theme.Amber);
            }
            return;
        }

        string key = m.Key;
        Cursor = Cursors.WaitCursor;
        ApplyModeResult result;
        try
        {
            result = DisplaySystem.ApplyMode(m, cfg.Width, cfg.Height, cfg.RefreshHz);
        }
        finally
        {
            Cursor = Cursors.Default;
        }

        if (!result.Success)
        {
            SetToast(result.Message, Theme.Red);
            MessageBox.Show(this, result.Message, "Display mode not applied", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        string gpuValues = GpuValuesLine(cfg, budget);
        string toast = $"Applied {cfg.Width} × {cfg.Height} @ {cfg.RefreshHz} Hz. Still set {gpuValues} in the GPU panel (Copy GPU settings).";
        // ChangeDisplaySettingsEx has already switched the mode by the time it returns. Load the applied pick
        // into the design controls (not the old design) so the budget card afterwards describes what was applied.
        var snapshot = SnapshotForPick(cfg, budget);
        ReloadMonitors(snapshot, key, toast, result.RestartRequested ? Theme.Amber : Theme.Green);

        if (result.RestartRequested)
            MessageBox.Show(this, result.Message, "Restart needed", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    /// <summary>Builds a design snapshot for a recommended or trade-off pick so Apply leaves the card matching the applied refresh.</summary>
    private DesignSnapshot SnapshotForPick(ModeConfig cfg, BudgetResult budget)
    {
        var timing = cfg.Timing;
        string customPclk = timing == TimingModel.Custom ? cfg.CustomPixelClockMhz.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) : "";
        return new DesignSnapshot(
            budget.Link.Id, cfg.Width, cfg.Height, cfg.RefreshHz,
            "", cfg.BitsPerColor, cfg.Chroma, timing, customPclk,
            RatioToIndex(SelectedRatio), _userNoDsc, AudioToIndex(SelectedAudio));
    }

    private static string GpuValuesLine(ModeConfig cfg, BudgetResult budget)
    {
        string dsc = budget.UsesDsc
            ? $"DSC {RatioText(budget.DscRatioSelected)}:1 (assumed)"
            : "DSC off";
        return $"{cfg.BitsPerColor}-bit {cfg.Chroma.DisplayName()} · {dsc}";
    }

    private void CopyClicked(object? sender, EventArgs e)
    {
        var m = _monitor;
        var pick = ActivePick();
        if (m == null || pick == null) return;

        var cfg = pick.Value.Config;
        var budget = pick.Value.Budget;
        if (!budget.Fits) return;

        string text = BuildGpuChecklist(m, cfg, budget);
        bool copied = false;
        for (int attempt = 0; attempt < 3 && !copied; attempt++)
        {
            try
            {
                Clipboard.SetText(text);
                copied = true;
            }
            catch
            {
                Thread.Sleep(60);
            }
        }

        if (copied)
            SetToast($"Copied GPU settings: {cfg.Width} × {cfg.Height} @ {cfg.RefreshHz} Hz · {GpuValuesLine(cfg, budget)}.", Theme.Green);
        else
            SetToast("Windows clipboard is busy — press Copy GPU settings again.", Theme.Red);
    }

    private string BuildGpuChecklist(DisplayInfo m, ModeConfig cfg, BudgetResult budget)
    {
        var sb = new StringBuilder();
        sb.AppendLine("DisplayBudget — GPU control panel checklist");
        sb.AppendLine("===========================================");
        sb.AppendLine($"Monitor:      {m.FriendlyName} ({m.ConnectorLabel})");
        sb.AppendLine($"Resolution:   {cfg.Width} × {cfg.Height}");
        sb.AppendLine($"Refresh:      {cfg.RefreshHz} Hz{(Optimizer.NeedsCustomTiming(cfg, cfg.RefreshHz, m.Modes) ? "  (custom timing — not in the detected mode list)" : "  (detected mode)")}");
        sb.AppendLine($"Colour depth: {cfg.BitsPerColor}-bit per channel");
        sb.AppendLine($"Chroma:       {cfg.Chroma.DisplayName()}");
        if (budget.UsesDsc)
            sb.AppendLine($"DSC:          ON (ASSUMED) — {RatioText(budget.DscRatioSelected)}:1 target ({budget.DscRatioNeeded:0.00}× actually needed; compressed video {budget.UsedGbps - budget.AudioMbps / 1000.0:0.00} Gbps). Only enable if this monitor supports DSC.");
        else if (!budget.Link.SupportsDsc)
            sb.AppendLine($"DSC:          OFF — {budget.Link.Name} does not support DSC");
        else
            sb.AppendLine("DSC:          OFF — No DSC selected; keep the signal uncompressed (monitor DSC support was not assumed)");
        sb.AppendLine();
        sb.AppendLine($"Link budget:  {budget.Link.Name} · {budget.EffectiveGbps:0.00} Gbps payload");
        sb.AppendLine($"Timing:       {cfg.Timing.TimingName()} · pixel clock {budget.Timing.PixelClockMhz:0.000} MHz" +
                      (budget.Timing.IsCustomPixelClock ? $" · implied overhead {budget.Timing.ImpliedOverheadPct:0.0}%" : ""));
        sb.AppendLine($"Video:        {budget.VideoGbps:0.000} Gbps at {budget.BitsPerPixel:0.#} bpp" +
                      (budget.AudioMbps > 0 ? $" + audio {budget.AudioMbps:0.##} Mbps" : ""));
        sb.AppendLine($"Result:       {(budget.Status == BudgetStatus.FitsUncompressed ? "FITS UNCOMPRESSED" : budget.Status == BudgetStatus.FitsWithDsc ? "FITS WITH DSC" : "OVER BUDGET")} — " +
                      $"{budget.UsedGbps:0.000} of {budget.EffectiveGbps:0.00} Gbps used ({budget.UtilizationPct:0.0}%), {budget.HeadroomGbps:0.00} Gbps headroom");
        sb.AppendLine();
        sb.AppendLine("Set these in the GPU control panel");
        sb.AppendLine("----------------------------------");
        sb.AppendLine("1. Open the vendor panel (NVIDIA App / NVIDIA Control Panel, AMD Software, or Intel Graphics Command Center).");
        sb.AppendLine($"2. Resolution: {cfg.Width} × {cfg.Height}{(Optimizer.NeedsCustomTiming(cfg, cfg.RefreshHz, m.Modes) ? " — create this as a custom resolution/timing first" : "")}.");
        sb.AppendLine($"3. Refresh rate: {cfg.RefreshHz} Hz." + (Optimizer.NeedsCustomTiming(cfg, cfg.RefreshHz, m.Modes) ? " Create a custom timing if the rate is not offered." : ""));
        sb.AppendLine($"4. Output colour depth / Color Depth: {cfg.BitsPerColor} bpc.");
        sb.AppendLine($"5. Output colour format / Pixel Format: {cfg.Chroma.DisplayName()}.");
        sb.AppendLine("   • RGB 4:4:4 = full colour resolution (use Full / PC dynamic range).");
        sb.AppendLine("   • YCbCr 4:2:2 or 4:2:0 = subsampled colour, used only when the budget needs it.");
        if (budget.UsesDsc)
            sb.AppendLine($"6. Display Stream Compression (DSC): On / enabled, ratio {RatioText(budget.DscRatioSelected)}:1 if the driver offers a choice. Only do this if your monitor supports DSC; otherwise leave DSC off and pick an uncompressed option.");
        else if (budget.Link.SupportsDsc)
            sb.AppendLine("6. Display Stream Compression (DSC): Off / disabled (keep the signal uncompressed).");
        else
            sb.AppendLine("6. DSC: not available on this link — nothing to set.");
        sb.AppendLine("7. HDR: optional. HDR10 needs 10-bit; after enabling HDR, re-check the active depth/format.");
        sb.AppendLine();
        sb.AppendLine("Notes");
        sb.AppendLine("-----");
        sb.AppendLine("• Windows' standard display APIs change resolution and refresh only; they cannot force bpc, chroma or DSC.");
        sb.AppendLine("• After changing the panel, press Rescan in DisplayBudget: the Monitor Inspector reads back the live colour format.");
        if (budget.UsesDsc)
            sb.AppendLine("• DSC support is NOT detected by Windows or this app: enabling DSC is an assumption you chose. DSC is modelled as compressing video only, with audio added on top; real drivers may cap the ratio or active rate.");
        sb.AppendLine("• Budget uses published payload ceilings and a CVT-RB timing estimate, not the monitor's exact firmware timing.");
        return sb.ToString();
    }

    private void GpuClicked(object? sender, EventArgs e)
    {
        string opened = DisplaySystem.OpenGpuControlPanel();
        SetToast($"Opened {opened}. Change resolution, colour and DSC there, then press Rescan.", Theme.TextSecondary);
    }

    private void WinSettingsClicked(object? sender, EventArgs e)
    {
        DisplaySystem.OpenWindowsDisplaySettings();
        SetToast("Opened Windows advanced display settings (HDR, refresh rate, colour).", Theme.TextSecondary);
    }

    // ============================================================================================
    // HDR toggle
    // ============================================================================================

    private void HdrButton_Click(object? sender, EventArgs e)
    {
        var m = _monitor;
        if (m == null || _hdrBusy || !m.AdvancedColorInfoAvailable || !m.HdrSupported) return;

        var snapshot = CaptureDesign();
        string key = m.Key;
        bool target = !m.HdrEnabled;

        _hdrBusy = true;
        _hdrBtn.Enabled = false;
        _hdrBtn.Text = "Working…";
        _hdrState.Text = target ? "Turning HDR on…" : "Turning HDR off…";
        _hdrState.ForeColor = Theme.TextSecondary;
        _hdrMsg.ForeColor = Theme.TextSecondary;
        _hdrMsg.Text = "Requesting the change from Windows…";
        Cursor = Cursors.WaitCursor;
        Application.DoEvents();

        HdrChangeResult result;
        try
        {
            result = DisplaySystem.SetHdr(m, target);
        }
        catch (Exception ex)
        {
            result = new HdrChangeResult(false, -1, "HDR toggle failed: " + ex.Message);
        }
        finally
        {
            Cursor = Cursors.Default;
            _hdrBusy = false;
        }

        ReloadMonitors(snapshot, key, null, null);

        _hdrMsg.Text = result.Message;
        _hdrMsg.ForeColor = result.Success ? Theme.Green : Theme.Amber;
        _tip.SetToolTip(_hdrMsg, result.Message);

        if (result.Success)
        {
            SetToast(result.Message + " Colour depth may have changed — check the Monitor Inspector.", Theme.Green);
            return;
        }

        SetToast(result.Message, Theme.Amber);
        string msg = result.Message +
                     "\n\nWindows' advanced colour API is best-effort and can silently fail on newer Windows 11 builds.\n\n" +
                     "Open Windows display settings to toggle HDR manually?";
        var answer = MessageBox.Show(this, msg, "HDR was not changed", MessageBoxButtons.YesNo, MessageBoxIcon.Information, MessageBoxDefaultButton.Button1);
        if (answer == DialogResult.Yes)
        {
            DisplaySystem.OpenWindowsDisplaySettings();
            SetToast("Opened Windows display settings — turn HDR on or off there, then press Rescan.", Theme.TextSecondary);
        }
    }

    // ============================================================================================
    // Help
    // ============================================================================================

    private void HelpClicked(object? sender, EventArgs e)
    {
        using var dialog = new HelpDialog();
        dialog.ShowDialog(this);
    }

    private void DscHelpClicked(object? sender, EventArgs e)
    {
        using var dialog = new HelpDialog(startAtDsc: true);
        dialog.ShowDialog(this);
    }

    // ============================================================================================
    // Preview hooks (used by --render-preview; they never touch display settings)
    // ============================================================================================

    internal void PreviewSetPriority(OptimizationPriority priority)
    {
        bool prev = _suppress;
        _suppress = true;
        try { _prioritySeg.SelectedIndex = priority == OptimizationPriority.MaxRefresh ? 1 : 0; }
        finally { _suppress = prev; }
        Recalculate(clearResult: true);
    }

    internal void PreviewSetNoDsc()
    {
        _userNoDsc = true;
        Recalculate(clearResult: true);
    }

    internal void PreviewSetAllowDsc()
    {
        _userNoDsc = false;
        Recalculate(clearResult: true);
    }

    internal void PreviewSelectLink(string linkId)
    {
        int idx = _linkOptions.FindIndex(l => l.Id.Equals(linkId, StringComparison.OrdinalIgnoreCase));
        if (idx < 0) return;
        _linkSelect.SelectSilently(idx);
        Recalculate(clearResult: true);
    }

    internal void PreviewSetCustomHz(string text)
    {
        _customHz.Text = text;
        Application.DoEvents();
    }

    internal void PreviewFocus(string name)
    {
        UiButton? button = name.Trim().ToLowerInvariant() switch
        {
            "reset" => _resetBtn,
            "rescan" => _rescanBtn,
            "help" => _helpBtn,
            "find" => _findBtn,
            "dsc" => _dscHelpBtn,
            "gpu" => _gpuBtn,
            "win" => _winBtn,
            _ => null,
        };
        button?.PreviewSetFocusCues(true);
        Application.DoEvents();
    }

    internal void PreviewFind() => FindClicked(this, EventArgs.Empty);
}
