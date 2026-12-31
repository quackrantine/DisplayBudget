using System.Globalization;
using System.Text;

namespace DisplayBudget;

/// <summary>Console front-end: --inspect, --calc, --best, --self-test, --help. Handy for scripting and verification.</summary>
public static class Cli
{
    public static bool IsCommand(string arg) =>
        arg is "--inspect" or "--calc" or "--best" or "--self-test" or "--help" or "-h" or "/?" or "--render-preview" or "--render-help";

    public static int Run(string[] args)
    {
        try
        {
            Console.OutputEncoding = new UTF8Encoding(false);
        }
        catch { /* keep the default encoding if there is no console */ }

        string command = args[0].ToLowerInvariant();
        try
        {
            return command switch
            {
                "--self-test" => SelfTest.Run(Console.Out),
                "--inspect" => Inspect(ParseOptions(args.Skip(1))),
                "--calc" => Calc(ParseOptions(args.Skip(1))),
                "--best" => Best(ParseOptions(args.Skip(1))),
                "--help" or "-h" or "/?" => Help(),
                _ => Unknown(command),
            };
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or OverflowException)
        {
            Console.Error.WriteLine("error: " + ex.Message);
            return 1;
        }
    }

    private static int Unknown(string command)
    {
        Console.Error.WriteLine($"Unknown command '{command}'. Run with --help for usage.");
        return 1;
    }

    private static int Help()
    {
        Console.WriteLine("""
            DisplayBudget — DisplayPort / HDMI link budget calculator and visual quality planner

            USAGE (GUI)
              DisplayBudget.exe                       Open the app.
              (No arguments starts the normal window.)

            USAGE (CLI)
              DisplayBudget.exe --inspect
                  Show detected displays: connector, current mode and colour, HDR state, EDID details,
                  detected refresh rates and the highest refresh each link standard can carry.

              DisplayBudget.exe --calc [options]
                  Evaluate one mode against one link standard.
                  --link <id>       dp14 (default), dp12, dp21-10, dp21-135, dp21-20, hdmi14, hdmi20, hdmi21, hdmi22
                  --res <WxH>       e.g. 2560x1440 (default 2560x1440)
                  --hz <Hz>         refresh rate (default 60)
                  --bpc <8|10|12>   bits per colour channel (default 8)
                  --chroma <rgb|422|420>   default rgb
                  --timing <rbv2|rbv1|custom>   default rbv2
                  --pclk <MHz>      pixel clock when --timing custom
                  --audio <Mbps>    audio overhead (default 0)
                  --dsc <ratio>     allow DSC at this ratio, 1..10 (off by default)
                  --allow-dsc       allow DSC at the default 3.0:1 ratio
                  --no-dsc          keep DSC off (the default)
                  DSC is not assumed: the app cannot detect whether the monitor supports it.
                  Exit code: 0 fits (with or without DSC), 2 over budget.

              DisplayBudget.exe --best [options]
                  Run the "Find Max Quality" optimizer for a detected display (or an offline what-if).
                  --monitor <index>  which detected display (default 0)
                  --link <id>        link standard (default: suggested from the connector)
                  --res <WxH>        resolution to design for (default: current resolution)
                  --hz <Hz>          typed refresh to include as a candidate (default: current refresh)
                  --priority <color|refresh>   default color
                  --dsc <ratio>      allow DSC at this ratio (off by default); --allow-dsc uses 3.0:1
                  --no-dsc           keep DSC off (the default); monitor DSC support is never assumed
                  --timing <rbv2|rbv1>         default rbv2
                  --modes <list>     override the tested refreshes for --res, e.g. --modes 60,120,144,180,240
                  Exit code: 0 recommendation found, 3 nothing fits.

              DisplayBudget.exe --self-test
                  Run the built-in calculation, optimizer, EDID and settings tests.

            NOTES
              • 1 Gbps = 10^9 bit/s. Video Gbps = pixel clock (MHz) × bits per pixel ÷ 1000.
              • The budget check uses the published payload ceilings (DP 1.2 17.28, DP 1.4 HBR3 25.92,
                DP 2.1 UHBR10/13.5/20 38.69/52.22/77.37, HDMI 1.4 8.16, HDMI 2.0 14.40,
                HDMI 2.1 FRL 42.60, HDMI 2.2 Ultra96 85.25 Gbps).
              • Windows APIs can change resolution and refresh. Bits per colour, chroma format and DSC are
                driver-level settings: use the exact values this tool prints in your GPU control panel.
              • DSC is off by default because Windows cannot report whether the monitor supports it. Only pass
                --dsc or --allow-dsc if you know the monitor supports Display Stream Compression; every DSC
                result is labelled as assumed.
            """);
        return 0;
    }

    // ---------------------------------------------------------------------------------------------
    // --inspect
    // ---------------------------------------------------------------------------------------------

    private static int Inspect(Dictionary<string, string?> opt)
    {
        var gpu = DisplaySystem.DetectGpu();
        var monitors = DisplaySystem.GetMonitors();

        Console.WriteLine("DisplayBudget — detected displays");
        Console.WriteLine($"GPU: {N(gpu.Name, "unknown")}{(gpu.Vendor != "Unknown" && gpu.Name.Length > 0 ? $" ({gpu.Vendor})" : "")}");
        Console.WriteLine();

        if (monitors.Count == 0)
        {
            Console.WriteLine("No active displays with an available target were reported by QueryDisplayConfig.");
            return 4;
        }

        for (int i = 0; i < monitors.Count; i++)
        {
            var m = monitors[i];
            Console.WriteLine($"[{i}] {m.FriendlyName} — {m.ConnectorLabel}{(m.IsPrimary ? "  *primary" : "")}");
            Console.WriteLine($"    GDI device: {N(m.GdiDeviceName)}");
            Console.WriteLine($"    Current:    {m.CurrentWidth}×{m.CurrentHeight} @ {m.CurrentRefreshHz:0.00} Hz" +
                              (m.CurrentPixelClockMhz > 0 ? $", {m.CurrentPixelClockMhz:0.00} MHz pixel clock" : ""));
            Console.WriteLine($"    Colour:     {m.CurrentColorText}");
            Console.WriteLine($"    HDR:        {(m.AdvancedColorInfoAvailable ? (m.HdrSupported ? (m.HdrEnabled ? "supported, on" : "supported, off") : "not supported by Windows") : "advanced colour info unavailable")}");
            Console.WriteLine($"    Connector:  {m.OutputTechnology} (family: {m.Family})");

            var e = m.Edid;
            if (e != null)
            {
                string diagonal = e.DiagonalInches is double d ? $"{d:0.0}\"" : "size unknown";
                Console.WriteLine($"    EDID:       {N(e.ManufacturerName, e.ManufacturerCode)} {e.MonitorName} · product 0x{e.ProductCode:X4} · {diagonal}" +
                                  (e.Year > 1990 ? $" · {e.Year}" : ""));
                Console.WriteLine($"                interface {e.InputInterface}" +
                                  (e.SignalBitDepth is int bd ? $", {bd}-bit" : "") +
                                  $"; preferred {e.PreferredTiming?.ToString() ?? "n/a"}" +
                                  (e.PreferredTiming != null ? $" @ {e.PreferredTiming.PixelClockMhz:0.00} MHz" : ""));
                if (e.HasRangeLimits)
                    Console.WriteLine($"                range {e.MinVerticalHz}–{e.MaxVerticalHz} Hz, {e.MinHorizontalKHz}–{e.MaxHorizontalKHz} kHz, max pixel clock {e.MaxPixelClockMhz} MHz");
                Console.WriteLine($"                chroma 4:4:4 {(e.YCbCr444Supported ? "yes" : "no")}, 4:2:2 {(e.YCbCr422Supported ? "yes" : "no")}, 4:2:0 {(e.YCbCr420Supported ? "yes" : "no")}; " +
                                  $"HDR10 {(e.Hdr10Supported ? "yes" : "no")}, HLG {(e.HlgSupported ? "yes" : "no")}; " +
                                  $"HDMI Forum VSDB {(e.HdmiForumVsdbPresent ? "yes" : "no")}" +
                                  (e.MaxTmdsCharRateMhz is int tmds ? $", max TMDS {tmds} MHz" : ""));
                if (e.SerialNumber.Length > 0) Console.WriteLine($"                serial {e.SerialNumber}");
            }
            else
            {
                Console.WriteLine("    EDID:       not available from the registry");
            }

            var byRes = m.Modes.GroupBy(x => (x.Width, x.Height)).OrderByDescending(g => (long)g.Key.Width * g.Key.Height).ToList();
            Console.WriteLine($"    Modes:      {m.Modes.Count} detected across {byRes.Count} resolutions");
            foreach (var grp in byRes.Take(8))
            {
                string rates = string.Join(", ", grp.Select(x => x.RefreshHz).OrderBy(h => h));
                bool current = grp.Key.Width == m.CurrentWidth && grp.Key.Height == m.CurrentHeight;
                Console.WriteLine($"                {grp.Key.Width}×{grp.Key.Height}: {Shorten(rates, 96)}{(current ? "   (current resolution)" : "")}");
            }
            if (byRes.Count > 8) Console.WriteLine($"                … and {byRes.Count - 8} more resolutions");

            if (m.CurrentWidth > 0 && m.CurrentHeight > 0)
            {
                Console.WriteLine($"    Link ceilings for {m.CurrentWidth}×{m.CurrentHeight}, 10-bit RGB 4:4:4, CVT-RBv2 (theoretical, integer Hz):");
                foreach (var link in LinkStandards.ForFamily(m.Family))
                {
                    int? noDsc = Ceiling(m.CurrentWidth, m.CurrentHeight, link, allowDsc: false, 3.0);
                    int? withDsc = link.SupportsDsc ? Ceiling(m.CurrentWidth, m.CurrentHeight, link, allowDsc: true, 3.0) : null;
                    Console.WriteLine($"      {link.Name,-26} {link.EffectiveGbps,6:0.00} Gbps payload   no DSC: {Hz(noDsc),-8} DSC 3.0:1 if supported: {Hz(withDsc)}");
                }
            }
            Console.WriteLine();
        }
        return 0;
    }

    private static int? Ceiling(int width, int height, LinkSpec link, bool allowDsc, double ratio)
    {
        static bool Fits(int w, int h, int hz, LinkSpec l, bool dsc, double r) =>
            LinkBudget.Evaluate(new ModeConfig(w, h, hz, 10, ChromaFormat.Rgb444, TimingModel.CvtRbV2), l, null, dsc, r).Fits;

        if (!Fits(width, height, 1, link, allowDsc, ratio)) return null;
        int lo = 1, hi = 1000;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) / 2;
            if (Fits(width, height, mid, link, allowDsc, ratio)) lo = mid; else hi = mid - 1;
        }
        return lo;
    }

    // ---------------------------------------------------------------------------------------------
    // --calc
    // ---------------------------------------------------------------------------------------------

    private static int Calc(Dictionary<string, string?> opt)
    {
        var link = ParseLink(Get(opt, "link") ?? "dp14");
        var (width, height) = ParseResolution(Get(opt, "res") ?? "2560x1440");
        int hz = ParseInt(Get(opt, "hz") ?? "60", "hz", 1, 1000);
        int bpc = ParseInt(Get(opt, "bpc") ?? "8", "bpc", 6, 12);
        var chroma = ParseChroma(Get(opt, "chroma") ?? "rgb");
        var timing = ParseTiming(Get(opt, "timing") ?? "rbv2");
        double pclk = ParseDouble(Get(opt, "pclk") ?? "0", "pclk");
        double audio = ParseDouble(Get(opt, "audio") ?? "0", "audio");
        // DSC is never assumed: it is only evaluated when the caller passes --dsc or --allow-dsc (and not --no-dsc).
        bool allowDsc = !opt.ContainsKey("no-dsc") && (opt.ContainsKey("dsc") || opt.ContainsKey("allow-dsc"));
        double dsc = ParseDouble(Get(opt, "dsc") ?? "3.0", "dsc");
        if (dsc < 1.0 || dsc > 10.0) throw new ArgumentException("--dsc must be between 1.0 and 10.0.");
        if (audio < 0) throw new ArgumentException("--audio cannot be negative.");
        if (timing == TimingModel.Custom && pclk <= 0) throw new ArgumentException("--timing custom requires --pclk <MHz>.");

        var config = new ModeConfig(width, height, hz, bpc, chroma, timing, pclk, audio);
        TimingInfo ti;
        BudgetResult budget;
        try
        {
            ti = LinkBudget.ComputeTiming(width, height, hz, timing, pclk);
            budget = LinkBudget.Evaluate(config, link, ti, allowDsc: allowDsc, dscRatio: dsc);
        }
        catch (ArgumentOutOfRangeException ex)
        {
            Console.Error.WriteLine("error: " + ex.Message);
            return 1;
        }

        Console.WriteLine("DisplayBudget — link budget");
        Console.WriteLine($"Mode:   {width} × {height} @ {hz} Hz · {bpc}-bit {chroma.DisplayName()} · {timing.TimingName()}" +
                          $" · audio {audio:0.##} Mbps · {(allowDsc && link.SupportsDsc ? $"DSC {R(dsc)}:1 allowed (assumed monitor support)" : link.SupportsDsc ? "No DSC (default)" : "link has no DSC")}");
        if (timing == TimingModel.Custom)
            Console.WriteLine($"Timing: custom pixel clock {pclk:0.000} MHz (implied overhead {ti.ImpliedOverheadPct:0.0}% over active pixels)");
        else
            Console.WriteLine($"Timing: pixel clock {ti.PixelClockMhz:0.000} MHz · totals {ti.HTotal} × {ti.VTotal} · actual {ti.ActualRefreshHz:0.000} Hz · blanking H {ti.HorizontalBlankPct:0.0}% / V {ti.VerticalBlankPct:0.0}%");
        Console.WriteLine($"Link:   {link.Name} · {link.RawGbps:0.00} Gbps raw → {link.EffectiveGbps:0.00} Gbps payload ({link.Encoding}, DSC {(link.SupportsDsc ? "supported" : "not supported")})");
        Console.WriteLine($"Video:  {budget.VideoGbps:0.000} Gbps raw ({bpc}-bit {chroma.DisplayName()} = {budget.BitsPerPixel:0.#} bpp) + audio {audio:0.###} Mbps = {budget.UncompressedRequiredGbps:0.000} Gbps uncompressed");
        if (budget.DscPossibleOnLink)
            Console.WriteLine($"        {budget.CompressedRequiredGbps:0.000} Gbps compressed at {R(budget.DscRatioSelected)}:1");
        Console.WriteLine("Result: " + StatusText(budget));
        Console.WriteLine($"        {budget.UsedGbps:0.000} of {budget.EffectiveGbps:0.00} Gbps used ({budget.UtilizationPct:0.0}%)" +
                          (budget.Fits ? $" · {budget.HeadroomGbps:0.000} Gbps headroom" : $" · over by {budget.OverByGbps:0.000} Gbps"));
        if (budget.Status == BudgetStatus.FitsWithDsc)
            Console.WriteLine($"        DSC needed: uncompressed is {budget.DscRatioNeeded:0.00}× the payload; using {R(budget.DscRatioSelected)}:1 selected. Assumes the monitor supports DSC.");
        else if (budget.Status == BudgetStatus.OverBudget)
        {
            if (!link.SupportsDsc)
                Console.WriteLine("        This link does not support DSC.");
            else if (!budget.AllowDsc)
                Console.WriteLine($"        DSC is off (the default — monitor DSC support is not detected). This mode would need {budget.DscRatioNeeded:0.00}× compression; pass --allow-dsc or --dsc <ratio> only if the monitor supports DSC, or lower the mode.");
            else
                Console.WriteLine($"        Even at {R(budget.DscRatioSelected)}:1 (assuming DSC support) this needs {budget.DscRatioNeeded:0.00}× compression; lower the refresh/colour or pick a faster link.");
        }

        return budget.Fits ? 0 : 2;
    }

    // ---------------------------------------------------------------------------------------------
    // --best
    // ---------------------------------------------------------------------------------------------

    private static int Best(Dictionary<string, string?> opt)
    {
        var monitors = DisplaySystem.GetMonitors();
        DisplayInfo? monitor = null;
        int index = ParseInt(Get(opt, "monitor") ?? "0", "monitor", 0, 99);
        if (monitors.Count > 0)
        {
            if (index >= monitors.Count) throw new ArgumentException($"--monitor {index} does not exist; detected displays: 0..{monitors.Count - 1}.");
            monitor = monitors[index];
        }

        string resText = Get(opt, "res") ?? (monitor is { CurrentWidth: > 0 } ? $"{monitor.CurrentWidth}x{monitor.CurrentHeight}" : "2560x1440");
        var (width, height) = ParseResolution(resText);

        var link = Get(opt, "link") is string linkId
            ? ParseLink(linkId)
            : monitor != null ? LinkStandards.SuggestedFor(monitor.Family) : LinkStandards.Dp14;

        int typedHz = Get(opt, "hz") is string hzText
            ? ParseInt(hzText, "hz", 1, 1000)
            : monitor is { CurrentRefreshHz: > 0 } ? monitor.CurrentRefreshRounded : 60;

        var priority = (Get(opt, "priority") ?? "color").ToLowerInvariant() switch
        {
            "color" or "colour" or "accuracy" => OptimizationPriority.ColorAccuracy,
            "refresh" or "max-refresh" or "maxrefresh" or "hz" => OptimizationPriority.MaxRefresh,
            var p => throw new ArgumentException($"--priority must be 'color' or 'refresh' (got '{p}')."),
        };

        // DSC is off unless explicitly allowed; --no-dsc wins if both are passed.
        bool allowDsc = !opt.ContainsKey("no-dsc") && (opt.ContainsKey("dsc") || opt.ContainsKey("allow-dsc"));
        double dsc = ParseDouble(Get(opt, "dsc") ?? "3.0", "dsc");
        if (dsc < 1.0 || dsc > 10.0) throw new ArgumentException("--dsc must be between 1.0 and 10.0.");
        var timing = ParseTiming(Get(opt, "timing") ?? "rbv2");
        if (timing == TimingModel.Custom) throw new ArgumentException("--timing custom is not searchable; use rbv2 or rbv1.");

        List<MonitorMode> modeList;
        if (Get(opt, "modes") is string modesText)
        {
            modeList = modesText.Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries)
                .Select(t => new MonitorMode(width, height, ParseInt(t.Trim(), "modes", 1, 1000)))
                .Distinct().OrderBy(m => m.RefreshHz).ToList();
            Console.WriteLine($"Offline override: testing refreshes {string.Join(", ", modeList.Select(m => m.RefreshHz))} Hz for {width} × {height}.");
        }
        else if (monitor != null)
        {
            modeList = monitor.Modes.ToList();
        }
        else
        {
            // No detected display: use a plain list with common refresh rates as a what-if.
            modeList = [new(width, height, 60), new(width, height, 120), new(width, height, 144), new(width, height, 240)];
            Console.WriteLine("No display detected — running an offline what-if with refresh rates 60, 120, 144, 240 Hz.");
        }

        var baseConfig = new ModeConfig(width, height, typedHz, 10, ChromaFormat.Rgb444, timing, 0, 0);
        var optimizerModes = modeList.Where(m => m.Width == width && m.Height == height).ToList();
        // The optimizer tests every detected rate for this resolution plus the typed refresh; mirror that in the "Tested" line.
        var tested = optimizerModes.Select(m => m.RefreshHz).Append(typedHz)
            .Where(h => h is >= 1 and <= 1000).Distinct().OrderBy(h => h).ToList();
        // Always include the typed refresh as a candidate (NeedsCustomTiming flags it when it is not in the list).
        var result = Optimizer.Optimize(baseConfig, link, allowDsc: allowDsc, dscRatio: dsc, priority, optimizerModes);

        Console.WriteLine("DisplayBudget — Find Max Quality");
        if (monitor != null)
            Console.WriteLine($"Monitor: {monitor.FriendlyName} ({monitor.ConnectorLabel}) — currently {monitor.CurrentWidth}×{monitor.CurrentHeight} @ {monitor.CurrentRefreshHz:0.00} Hz");
        Console.WriteLine($"Design:  {width} × {height} · {link.Name} ({link.EffectiveGbps:0.00} Gbps payload) · {(allowDsc && link.SupportsDsc ? $"DSC {R(dsc)}:1 allowed (assumed monitor support)" : link.SupportsDsc ? "No DSC (default)" : "DSC not available on this link")} · " +
                          (priority == OptimizationPriority.ColorAccuracy ? "Color accuracy first" : "Max refresh first"));
        Console.WriteLine($"Tested:  {Shorten(string.Join(", ", tested.Select(h => h + " Hz")), 150)}");

        if (result == null)
        {
            Console.WriteLine("Result:  nothing fits — not even the lowest tested refresh at 8-bit 4:2:0 on this link.");
            return 3;
        }

        var cfg = result.Config;
        var b = result.Budget;
        Console.WriteLine($"Recommended: {cfg.Width} × {cfg.Height} @ {cfg.RefreshHz} Hz · {cfg.ColorLabel} · {(b.Status == BudgetStatus.FitsWithDsc ? $"DSC {R(b.DscRatioSelected)}:1 (assumed)" : "uncompressed")}");
        Console.WriteLine($"  Budget:  {StatusText(b)} · {b.UsedGbps:0.000} of {b.EffectiveGbps:0.00} Gbps ({b.UtilizationPct:0.0}%)" +
                          (b.Fits ? $" · {b.HeadroomGbps:0.000} Gbps headroom" : "") +
                          $" · link ceiling for this colour ≈ {(result.LinkCeilingHz is int c ? c + " Hz" : "n/a")}");
        if (result.Note.Length > 0) Console.WriteLine($"  Note:    {result.Note}");
        if (result.NeedsCustomTiming)
            Console.WriteLine($"  Flag:    {cfg.RefreshHz} Hz is NOT in the detected mode list — needs a custom timing in the GPU control panel.");
        else if (optimizerModes.Count > 0)
            Console.WriteLine($"  Flag:    {cfg.RefreshHz} Hz is in the detected mode list — Windows can switch to it (colour/DSC still need the GPU panel).");

        if (result.Alternatives.Count > 0)
        {
            Console.WriteLine("Alternatives:");
            foreach (var alt in result.Alternatives)
            {
                var ac = alt.Config;
                var ab = alt.Budget;
                Console.WriteLine($"  [{alt.Tag}] {ac.Width} × {ac.Height} @ {ac.RefreshHz} Hz · {ac.ColorLabel} · " +
                                  $"{(ab.Status == BudgetStatus.FitsWithDsc ? $"DSC {R(ab.DscRatioSelected)}:1 (assumed)" : "uncompressed")} · " +
                                  $"{ab.UsedGbps:0.000} of {ab.EffectiveGbps:0.00} Gbps ({ab.UtilizationPct:0.0}%)" +
                                  (Optimizer.NeedsCustomTiming(ac, ac.RefreshHz, optimizerModes) ? " · custom timing" : ""));
            }
        }

        return 0;
    }

    // ---------------------------------------------------------------------------------------------
    // Parsing / formatting helpers
    // ---------------------------------------------------------------------------------------------

    private static Dictionary<string, string?> ParseOptions(IEnumerable<string> args)
    {
        var result = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        var list = args.ToList();
        for (int i = 0; i < list.Count; i++)
        {
            string token = list[i];
            if (!token.StartsWith("--", StringComparison.Ordinal)) throw new ArgumentException($"Unexpected argument '{token}'.");
            string key = token[2..];
            string? value = null;
            int eq = key.IndexOf('=');
            if (eq >= 0)
            {
                value = key[(eq + 1)..];
                key = key[..eq];
            }
            else if (i + 1 < list.Count && !list[i + 1].StartsWith("--", StringComparison.Ordinal))
            {
                value = list[++i];
            }
            result[key] = value;
        }
        return result;
    }

    private static string? Get(Dictionary<string, string?> opt, string key) =>
        opt.TryGetValue(key, out string? v) ? v : null;

    private static int ParseInt(string text, string name, int min, int max)
    {
        if (!int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) || v < min || v > max)
            throw new ArgumentException($"--{name} must be an integer between {min} and {max} (got '{text}').");
        return v;
    }

    private static double ParseDouble(string text, string name)
    {
        if (!double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) || double.IsNaN(v) || double.IsInfinity(v))
            throw new ArgumentException($"--{name} must be a number (got '{text}').");
        return v;
    }

    private static (int Width, int Height) ParseResolution(string text)
    {
        string t = text.ToLowerInvariant().Replace("×", "x").Replace(" ", "");
        string[] parts = t.Split('x', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2 || !int.TryParse(parts[0], out int w) || !int.TryParse(parts[1], out int h) || w < 320 || h < 200 || w > 16384 || h > 16384)
            throw new ArgumentException($"--res must look like 2560x1440 (got '{text}').");
        return (w, h);
    }

    private static ChromaFormat ParseChroma(string text) => text.Trim().ToLowerInvariant() switch
    {
        "rgb" or "444" or "rgb444" or "4:4:4" or "ycbcr444" => ChromaFormat.Rgb444,
        "422" or "ycbcr422" or "4:2:2" => ChromaFormat.YCbCr422,
        "420" or "ycbcr420" or "4:2:0" => ChromaFormat.YCbCr420,
        _ => throw new ArgumentException($"--chroma must be rgb, 422 or 420 (got '{text}')."),
    };

    private static TimingModel ParseTiming(string text) => text.Trim().ToLowerInvariant() switch
    {
        "rbv2" or "cvt-rbv2" or "cvt-rb-v2" => TimingModel.CvtRbV2,
        "rbv1" or "cvt-rbv1" or "cvt-rb-v1" or "cvt-rb" => TimingModel.CvtRbV1,
        "custom" => TimingModel.Custom,
        _ => throw new ArgumentException($"--timing must be rbv2, rbv1 or custom (got '{text}')."),
    };

    private static LinkSpec ParseLink(string text)
    {
        string t = text.Trim().ToLowerInvariant().Replace(" ", "");
        string id = t switch
        {
            "dp14" or "dp1.4" or "hbr3" or "displayport1.4" or "displayport" or "dp" => "dp14",
            "dp12" or "dp1.2" or "hbr2" or "displayport1.2" => "dp12",
            "dp21-10" or "uhbr10" or "dp2.1-10" or "dp21uhbr10" => "dp21-10",
            "dp21-135" or "uhbr13.5" or "dp2.1-13.5" or "dp21uhbr13.5" or "uhbr135" => "dp21-135",
            "dp21-20" or "uhbr20" or "dp2.1-20" or "dp21uhbr20" or "dp2.1" or "dp21" => "dp21-20",
            "hdmi14" or "hdmi1.4" => "hdmi14",
            "hdmi20" or "hdmi2.0" or "hdmi2" => "hdmi20",
            "hdmi21" or "hdmi2.1" or "frl" => "hdmi21",
            "hdmi22" or "hdmi2.2" or "ultra96" => "hdmi22",
            _ => t,
        };
        var link = LinkStandards.All.FirstOrDefault(l => string.Equals(l.Id, id, StringComparison.OrdinalIgnoreCase));
        if (link == null)
            throw new ArgumentException($"Unknown --link '{text}'. Valid ids: {string.Join(", ", LinkStandards.All.Select(l => l.Id))}.");
        return link;
    }

    private static string R(double ratio) => $"{ratio:0.0#}";

    private static string N(string? s, string fallback = "n/a") => string.IsNullOrWhiteSpace(s) ? fallback : s.Trim();

    private static string Hz(int? hz) => hz is int v ? $"{v} Hz" : "n/a";

    private static string Shorten(string text, int max) => text.Length <= max ? text : text[..(max - 1)] + "…";

    public static string StatusText(BudgetResult b) => b.Status switch
    {
        BudgetStatus.FitsUncompressed => "FITS UNCOMPRESSED",
        BudgetStatus.FitsWithDsc => $"FITS WITH DSC {R(b.DscRatioSelected)}:1 (ASSUMED)",
        _ => "OVER BUDGET",
    };
}
