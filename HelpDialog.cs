namespace DisplayBudget;

/// <summary>Dark, scrollable explanation of the formulas, assumptions and limitations.</summary>
public sealed class HelpDialog : Form
{
    private readonly ScrollTextView _text = new();
    private readonly TextViewScrollIndicator _scroll;
    private readonly bool _startAtDsc;

    public HelpDialog(bool startAtDsc = false)
    {
        _startAtDsc = startAtDsc;
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "How DisplayBudget works";
        Font = Theme.UiFont(9f);
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        ClientSize = new Size(780, 720);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ShowIcon = false;
        StartPosition = FormStartPosition.CenterParent;
        KeyPreview = true;

        var title = new Label
        {
            Text = "How DisplayBudget works",
            AutoSize = false,
            Location = new Point(20, 14),
            Size = new Size(600, 30),
            Font = Theme.UiFont(15f, FontStyle.Bold),
            ForeColor = Theme.Text,
            BackColor = Theme.Bg,
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false,
        };
        Controls.Add(title);

        var subtitle = new Label
        {
            Text = "Formulas, link standards, optimizer rules, how to check DSC support, and the limits of the estimate.",
            AutoSize = false,
            Location = new Point(21, 44),
            Size = new Size(730, 20),
            Font = Theme.UiFont(8.8f),
            ForeColor = Theme.TextSecondary,
            BackColor = Theme.Bg,
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false,
        };
        Controls.Add(subtitle);

        var host = new RoundedPanel
        {
            Location = new Point(20, 72),
            Size = new Size(740, 594),
            FillColor = Theme.Input,
            BorderColor = Theme.Border,
            Radius = 10,
        };
        Controls.Add(host);

        _text.Location = new Point(12, 11);
        _text.Size = new Size(710, 572);
        _text.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        _text.BackColor = Theme.Input;
        _text.ForeColor = Theme.TextSecondary;
        _text.Font = Theme.UiFont(9.2f);
        host.Controls.Add(_text);

        _scroll = new TextViewScrollIndicator(_text)
        {
            Location = new Point(722, 11),
            Size = new Size(10, 572),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Right,
        };
        host.Controls.Add(_scroll);
        host.Resize += (_, _) => _scroll.Invalidate();

        var close = new UiButton
        {
            Kind = UiButtonKind.Primary,
            Text = "Close",
            Font = Theme.UiFont(9.25f, FontStyle.Bold),
            Location = new Point(650, 678),
            Size = new Size(110, 32),
        };
        close.Click += (_, _) => Close();
        Controls.Add(close);

        var tip = new Label
        {
            Text = "Press Esc or Enter to close. F1 opens this page from the main window.",
            AutoSize = false,
            Location = new Point(20, 680),
            Size = new Size(600, 28),
            Font = Theme.UiFont(8.4f),
            ForeColor = Theme.TextMuted,
            BackColor = Theme.Bg,
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false,
        };
        Controls.Add(tip);

        BuildContent();
        AcceptButton = close;
        CancelButton = close;
        ResumeLayout(false);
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
        catch { /* cosmetic */ }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape)
        {
            Close();
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        _text.Focus();
        if (_startAtDsc) ScrollToSection("How to check whether your monitor supports DSC");
    }

    private void ScrollToSection(string heading)
    {
        int idx = _text.Find(heading, RichTextBoxFinds.None);
        if (idx < 0) return;
        int line = _text.GetLineFromCharIndex(idx);
        _text.Select(idx + heading.Length, 0); // collapse Find's selection highlight
        _text.ScrollToLine(Math.Max(0, line - 1));
        _scroll.Invalidate();
    }

    /// <summary>Scrolls to a display line for --render-help verification and documentation previews.</summary>
    internal void PreviewScroll(int lines)
    {
        _text.ScrollToLine(lines);
        _scroll.Invalidate();
        Application.DoEvents();
    }

    // ---- Content helpers ----------------------------------------------------------------------

    private void Heading(string text)
    {
        _text.SelectionFont = Theme.UiFont(10.2f, FontStyle.Bold);
        _text.SelectionColor = Theme.Accent;
        _text.AppendText(text + "\n");
    }

    private void Body(string text)
    {
        _text.SelectionFont = Theme.UiFont(9.2f, FontStyle.Regular);
        _text.SelectionColor = Theme.TextSecondary;
        _text.AppendText(text + "\n");
    }

    private void Point(string text)
    {
        _text.SelectionFont = Theme.UiFont(9.2f, FontStyle.Regular);
        _text.SelectionColor = Theme.TextSecondary;
        _text.AppendText("•  " + text + "\n");
    }

    private void Formula(string text)
    {
        _text.SelectionFont = Theme.UiFont(9.2f, FontStyle.Bold);
        _text.SelectionColor = Theme.Text;
        _text.AppendText("   " + text + "\n");
    }

    private void Gap() => _text.AppendText("\n");

    private void BuildContent()
    {
        Heading("1. What the budget bar shows");
        Body("DisplayBudget estimates the data rate a display mode needs on the wire and compares it with the payload a link standard can carry. Red, amber or green tells you at a glance whether the mode fits, needs DSC, or is over budget.");
        Formula("Required Gbps = video payload + audio overhead");
        Formula("Video Gbps = pixel clock (MHz) × bits per pixel ÷ 1000");
        Body("1 Gbps here means 10^9 bit/s, the way monitor and cable bandwidth is normally quoted. Blanking is already included in the pixel clock. Audio (0–10 Mbps) is never DSC-compressed and is added after compression.");
        Body("Bits per pixel: RGB 4:4:4 and YCbCr 4:4:4 = 3 × bpc; YCbCr 4:2:2 = 2 × bpc; YCbCr 4:2:0 = 1.5 × bpc. So 10-bit RGB is 30 bpp, 8-bit RGB is 24 bpp.");
        Body("DSC is off by default (No DSC is checked) because Windows does not report whether the monitor supports Display Stream Compression. Only if you explicitly uncheck No DSC and the mode does not fit uncompressed is video divided by the DSC ratio (chosen 2.0:1 to 3.0:1); all such results are marked ASSUMED. If the uncompressed signal fits, DSC is never used.");
        Gap();

        Heading("2. Link standards and payload ceilings");
        Body("Raw line rate includes encoding overhead. Budget checks use the published payload ceilings below. Connector detection only filters the list (DisplayPort family versus HDMI family); it cannot read the trained rate, so confirm the real link in the GPU panel or monitor OSD.");
        Formula("HDMI 1.4      10.20 raw →  8.16 Gbps payload   TMDS 8b/10b   no DSC");
        Formula("HDMI 2.0      18.00 raw → 14.40 Gbps payload   TMDS 8b/10b   no DSC");
        Formula("HDMI 2.1      48.00 raw → 42.60 Gbps payload   FRL 16b/18b   DSC up to 3:1+");
        Formula("HDMI 2.2      96.00 raw → 85.25 Gbps payload   FRL 16b/18b   DSC up to 3:1+");
        Formula("DP 1.2 HBR2   21.60 raw → 17.28 Gbps payload   8b/10b        no DSC");
        Formula("DP 1.4 HBR3   32.40 raw → 25.92 Gbps payload   8b/10b        DSC (typically 3:1)");
        Formula("DP 2.1 UHBR10 40.00 raw → 38.69 Gbps payload   128b/132b     DSC");
        Formula("DP 2.1 UHBR13.5 54.00 raw → 52.22 Gbps payload 128b/132b    DSC");
        Formula("DP 2.1 UHBR20 80.00 raw → 77.37 Gbps payload   128b/132b     DSC");
        Body("The DSC column describes what the link standard can carry, not what your monitor supports. Monitor DSC support cannot be read reliably from Windows or EDID, so the budget assumes uncompressed unless you opt in.");
        Gap();

        Heading("3. Timing models");
        Body("Every mode needs a pixel clock. DisplayBudget offers two VESA Reduced Blanking estimates and a custom pixel clock.");
        Body("CVT-RBv2 (default): horizontal total = width + 80; vertical blanking is at least 460 µs and at least 9 lines.");
        Formula("hPeriod = (1,000,000 ÷ Hz − 460) ÷ height   (µs)");
        Formula("vBlank = max(floor(460 ÷ hPeriod) + 1, 9)    vTotal = height + vBlank");
        Formula("hTotal = width + 80    pixel clock = Hz × vTotal × hTotal (rounded down to 0.001 MHz)");
        Body("CVT-RB v1: horizontal total = width + 160, a larger vertical blank (sync width depends on aspect ratio), and the pixel clock is rounded down to a 0.25 MHz step. It is noticeably heavier than RBv2 — use it for older panels or sinks that do not support RBv2.");
        Body("Custom pixel clock: enter the clock in MHz from your GPU panel or monitor manual. Refresh, resolution and that clock are used directly; the unused share of the clock over active pixels is shown as implied overhead. The optimizer always searches with RBv2, since an arbitrary clock cannot be searched.");
        Body("Actual refresh is reported next to the nominal rate. RBv2 rounds the pixel clock down to 1 kHz, so a nominal 60 Hz mode may actually run a hair below 60 Hz; that is normal and matches how drivers pick clocks.");
        Gap();

        Heading("4. Find Max Quality");
        Body("The optimizer keeps your resolution, timing model (RBv2 for Custom pixel clock), audio overhead, link and DSC settings. It varies refresh rate, colour depth (8 or 10 bit) and chroma. Refresh candidates are every rate detected for that resolution plus any Custom Hz you typed — it never invents a rate above the list.");
        Body("Color accuracy first (default): protect 10-bit RGB 4:4:4 above everything. At the best tier that fits, take the highest refresh; only if nothing fits does it drop through 10-bit 4:2:2 → 10-bit 4:2:0 → 8-bit 4:4:4 → 8-bit 4:2:2 → 8-bit 4:2:0. With No DSC on (the default), this finds the highest uncompressed refresh that keeps 10-bit RGB intact.");
        Body("Max refresh first: take the highest refresh that fits in any format, even 8-bit 4:2:0, then choose the best colour at that refresh (bit depth first, then 4:4:4 > 4:2:2 > 4:2:0). With No DSC on, the refresh must fit uncompressed.");
        Body("DSC is never assumed: leave No DSC checked for a budget that is valid on a monitor without Display Stream Compression. Uncheck it only if you know the monitor supports DSC; results that rely on compression are then labelled ASSUMED in the budget, the result and the GPU checklist.");
        Body("Other trade-offs: once a recommendation exists, up to three distinct alternatives are listed — for example the best No DSC pick, the other priority's pick, or the best uncompressed pick. Click one to make it the active choice for Apply and Copy; click it again to return to the recommendation.");
        Body("Custom-rate flag: if the winning refresh is not in the detected mode list (for example 180 Hz on a 144/240 Hz panel, or any typed Custom Hz), it is marked CUSTOM TIMING and Windows cannot switch to it directly. Create it in the GPU control panel first.");
        Body("Link ceiling: a theoretical maximum integer refresh for the winning format, found by binary search over 1–1000 Hz with CVT-RBv2 and no mode-list limit. It is context for how close the pick is to the link limit, not an available mode.");
        Gap();

        Heading("5. What Apply, Copy and the buttons do");
        Point("Apply this mode changes resolution and refresh through ChangeDisplaySettingsEx (user-level, no admin). It validates with CDS_TEST first. It never changes bpc, chroma or DSC because Windows' standard display APIs do not expose those.");
        Point("Custom-timing picks cannot be applied by Windows' API: DisplayBudget explains this and offers to open the GPU control panel.");
        Point("Copy GPU settings puts a checklist on the clipboard with the exact bpc, chroma, DSC state and ratio to select in the vendor panel, plus the budget numbers.");
        Point("GPU control panel opens the NVIDIA App, AMD Software or Intel Graphics Command Center when found, otherwise Windows advanced display settings.");
        Point("Windows display settings opens Settings → System → Display → Advanced display for HDR, refresh rate and colour.");
        Point("The HDR button is best-effort. It calls DisplayConfigSetDeviceInfo(SET_ADVANCED_COLOR_STATE) and reads the state back after a short wait. Newer Windows 11 builds can accept the call but ignore it; if the read-back disagrees, DisplayBudget says so and offers the Settings fallback. HDR can also change the active bit depth.");
        Point("Rescan (F5) re-reads monitors, connectors, EDID and modes. Your design inputs are kept where the monitor still supports them.");
        Point("Reset to detected loads the monitor's current resolution, refresh and live colour into the design controls.");
        Gap();

        Heading("6. How to check whether your monitor supports DSC");
        Body("Windows does not expose monitor DSC support to apps, and EDID does not reliably advertise it, so DisplayBudget cannot detect it for you. Treat everything below as evidence to confirm, not as an automatic test. If you cannot confirm DSC, leave No DSC checked.");
        Body("Step 1 — Check the monitor's specification or manual. Search for “Display Stream Compression”, “DSC” or “DSC 1.2a”. Read the footnotes for the exact resolution, refresh and colour depth you want: many monitors list the same input twice, for example 144 Hz without DSC and 240 Hz with DSC (DisplayPort only). Support can differ between DisplayPort and HDMI, between inputs, and between firmware versions.");
        Body("Step 2 — Check the monitor's on-screen menu. Open the OSD and look under System, DisplayPort/HDMI or Display settings for DSC, Display Stream Compression, DP version, or an information page showing the current link rate. Some monitors show “DSC: On/Off”; many do not expose it at all, so a missing menu item does not prove that DSC is unsupported.");
        Body("Step 3 — Check the GPU control panel. Open the NVIDIA App / NVIDIA Control Panel, AMD Software or Intel Graphics Command Center and look in the display information or change-resolution pages; labels vary by vendor and driver version. Look for a DSC / Display Stream Compression entry, or try to select the resolution, refresh and 10-bit RGB colour format you are planning. If the panel only offers 8-bit RGB or 4:2:2 at that refresh, DSC is not active.");
        Body("Step 4 — Cross-check against an uncompressed link ceiling. In DisplayBudget leave No DSC checked (the default) and look at the budget. For example, 2560 × 1440 at 240 Hz with 10-bit RGB needs about 30.77 Gbps, while DisplayPort 1.4 HBR3 carries 25.92 Gbps — impossible uncompressed. If the GPU panel nevertheless offers 240 Hz at 10-bit RGB over DisplayPort 1.4, compression must be active. If it only offers 240 Hz at 8-bit RGB (about 24.6 Gbps) or 10-bit 4:2:2 (about 20.5 Gbps), that is consistent with a non-DSC monitor. Reverse the logic for whatever mode you are testing.");
        Body("Step 5 — Read back the live signal. After changing the GPU control panel, press Rescan in DisplayBudget. The Monitor Inspector's live colour line shows the bit depth and chroma that Windows actually negotiated. A stable 10-bit RGB signal above the uncompressed ceiling strongly suggests DSC is active. Windows Settings → Display → Advanced display shows the same bit depth / colour format, but never shows DSC itself.");
        Body("Step 6 — Check the path. Use a native DisplayPort or HDMI port where possible; docks, adapters and KVM switches can block DSC. Some monitors need “DP 1.4” or “DSC” enabled in the OSD first. A cable that is too slow for the uncompressed rate cannot make DSC work either.");
        Body("If you confirm that the monitor supports DSC, uncheck No DSC to let DisplayBudget assume compression at the selected ratio. That checkbox only changes the calculator's assumption — it does not enable DSC anywhere. Unchecking it on a monitor without DSC will show modes that fit on paper but cannot be negotiated in practice.");
        Gap();

        Heading("7. Assumptions and limitations");
        Point("Payload ceilings are published rounded values; real links also carry FEC, framing, MST and link-training overhead that this simple model does not itemise.");
        Point("Monitor DSC support is not detected. The app budgets uncompressed unless you uncheck No DSC for that monitor, and it remembers that opt-in per monitor. DSC is modelled as video ÷ ratio plus uncompressed audio; real DSC slices, chunk overhead and driver caps are ignored.");
        Point("The link is treated as one stream to one monitor. DisplayPort MST daisy-chaining and split links are not modelled.");
        Point("EDID is read from the Windows registry; some drivers, KVMs, docks and adapters hide EDID details or report a generic name. The mode list comes from the driver via EnumDisplaySettingsEx, so it may include modes the panel scaler accepts but the link cannot carry — which is exactly what this tool checks.");
        Point("The connector family is inferred from the output technology reported by Windows. USB-C DisplayPort Alt Mode and docks usually appear as DisplayPort; protocol converters (e.g. DP→HDMI) can make the physical link differ from the reported one.");
        Point("The optimizer tests only 8- and 10-bit colour and the refresh rates listed. 12-bit and custom blanking are available in the calculator, not the search.");
        Point("This is a planning and estimation tool, not a guarantee of what a particular driver, monitor or cable will negotiate.");
        Gap();

        Heading("8. Where the data comes from");
        Body("QueryDisplayConfig and DisplayConfigGetDeviceInfo supply the active paths, connector names, output technology, live pixel clock, colour encoding and HDR state. EnumDisplaySettingsEx enumerates modes. The monitor EDID is parsed from the registry for manufacturer, size, interface, chromaticity-free basics such as range limits, preferred timing and CTA-861 HDR/chroma capabilities.");
        Body("DisplayBudget does not modify monitor settings, registry display configuration, or GPU profile files.");

        _text.SelectAll();
        _text.SelectionIndent = 8;
        _text.SelectionRightIndent = 8;
        _text.Select(0, 0);
        _text.ScrollToCaret();
        _scroll.Invalidate();
    }
}
