using System.Text;

namespace DisplayBudget;

/// <summary>
/// Deterministic, side-effect-free checks for the timing math, budget model, optimizer, EDID parser and
/// settings store. Run with: DisplayBudget.exe --self-test
/// </summary>
public static class SelfTest
{
    public static int Run(TextWriter w)
    {
        int passed = 0, failed = 0;
        var failures = new List<string>();

        void Check(string name, bool condition, string? detail = null)
        {
            if (condition)
            {
                passed++;
                w.WriteLine($"  PASS  {name}");
            }
            else
            {
                failed++;
                failures.Add(name + (detail != null ? $" — {detail}" : ""));
                w.WriteLine($"  FAIL  {name}{(detail != null ? $" — {detail}" : "")}");
            }
        }

        static bool Near(double a, double b, double tol = 0.002) => Math.Abs(a - b) <= tol;

        void Section(string title) => w.WriteLine($"\n{title}");

        // ------------------------------------------------------------------ link table
        Section("Link standards");

        Check("DP 1.4 HBR3: 32.4 raw -> 25.92 payload", LinkStandards.Dp14.RawGbps == 32.4 && LinkStandards.Dp14.EffectiveGbps == 25.92);
        Check("DP 2.1 UHBR10: 40 raw -> 38.69 payload", LinkStandards.Dp21Uhbr10.RawGbps == 40 && LinkStandards.Dp21Uhbr10.EffectiveGbps == 38.69);
        Check("DP 2.1 UHBR13.5: 54 raw -> 52.22 payload", LinkStandards.Dp21Uhbr135.RawGbps == 54 && LinkStandards.Dp21Uhbr135.EffectiveGbps == 52.22);
        Check("DP 2.1 UHBR20: 80 raw -> 77.37 payload", LinkStandards.Dp21Uhbr20.RawGbps == 80 && LinkStandards.Dp21Uhbr20.EffectiveGbps == 77.37);
        Check("HDMI 2.0: 18 raw -> 14.40 payload", LinkStandards.Hdmi20.RawGbps == 18 && LinkStandards.Hdmi20.EffectiveGbps == 14.40);
        Check("HDMI 2.1 FRL: 48 raw -> 42.60 payload", LinkStandards.Hdmi21.RawGbps == 48 && LinkStandards.Hdmi21.EffectiveGbps == 42.60);
        Check("HDMI 2.2 Ultra96: 96 raw -> 85.25 payload", LinkStandards.Hdmi22.RawGbps == 96 && LinkStandards.Hdmi22.EffectiveGbps == 85.25);
        Check("DP 1.2 HBR2: 21.6 raw -> 17.28 payload", LinkStandards.Dp12.RawGbps == 21.6 && LinkStandards.Dp12.EffectiveGbps == 17.28);
        Check("HDMI 1.4: 10.2 raw -> 8.16 payload", LinkStandards.Hdmi14.RawGbps == 10.2 && LinkStandards.Hdmi14.EffectiveGbps == 8.16);
        Check("DSC supported on DP 1.4 / DP 2.1 / HDMI 2.1 / 2.2 only",
            LinkStandards.Dp14.SupportsDsc && LinkStandards.Dp21Uhbr10.SupportsDsc && LinkStandards.Dp21Uhbr20.SupportsDsc &&
            LinkStandards.Hdmi21.SupportsDsc && LinkStandards.Hdmi22.SupportsDsc &&
            !LinkStandards.Dp12.SupportsDsc && !LinkStandards.Hdmi14.SupportsDsc && !LinkStandards.Hdmi20.SupportsDsc);
        Check("Unknown link id falls back to DP 1.4", LinkStandards.ById("nope") == LinkStandards.Dp14);
        Check("HDMI family suggests HDMI 2.0", LinkStandards.SuggestedFor(LinkFamily.Hdmi) == LinkStandards.Hdmi20);
        Check("DisplayPort family suggests DP 1.4", LinkStandards.SuggestedFor(LinkFamily.DisplayPort) == LinkStandards.Dp14);
        Check("DP family lists only DisplayPort rates", LinkStandards.ForFamily(LinkFamily.DisplayPort).All(l => l.Family == LinkFamily.DisplayPort));
        Check("HDMI family lists only HDMI rates", LinkStandards.ForFamily(LinkFamily.Hdmi).All(l => l.Family == LinkFamily.Hdmi));

        // ------------------------------------------------------------------ timing
        Section("Timing generation");

        var t1080 = LinkBudget.ComputeTiming(1920, 1080, 60, TimingModel.CvtRbV2);
        Check("CVT-RBv2 1080p60 pixel clock 133.320 MHz", Near(t1080.PixelClockMhz, 133.320), $"got {t1080.PixelClockMhz:0.000}");
        Check("CVT-RBv2 1080p60 totals 2000 x 1111", t1080.HTotal == 2000 && t1080.VTotal == 1111, $"got {t1080.HTotal} x {t1080.VTotal}");
        Check("CVT-RBv2 1080p60 actual refresh within 0.01 Hz of 60", Near(t1080.ActualRefreshHz, 60, 0.01), $"got {t1080.ActualRefreshHz:0.0000}");

        var t4k = LinkBudget.ComputeTiming(3840, 2160, 60, TimingModel.CvtRbV2);
        Check("CVT-RBv2 4K60 pixel clock 522.614 MHz", Near(t4k.PixelClockMhz, 522.614), $"got {t4k.PixelClockMhz:0.000}");
        Check("CVT-RBv2 4K60 totals 3920 x 2222", t4k.HTotal == 3920 && t4k.VTotal == 2222, $"got {t4k.HTotal} x {t4k.VTotal}");

        var t1440p240 = LinkBudget.ComputeTiming(2560, 1440, 240, TimingModel.CvtRbV2);
        Check("CVT-RBv2 1440p240 pixel clock 1025.798 MHz", Near(t1440p240.PixelClockMhz, 1025.798), $"got {t1440p240.PixelClockMhz:0.000}");
        Check("CVT-RBv2 1440p240 totals 2640 x 1619", t1440p240.HTotal == 2640 && t1440p240.VTotal == 1619, $"got {t1440p240.HTotal} x {t1440p240.VTotal}");
        Check("CVT-RBv2 1440p240 actual refresh within 0.01 Hz of 240", Near(t1440p240.ActualRefreshHz, 240, 0.01), $"got {t1440p240.ActualRefreshHz:0.0000}");
        Check("CVT-RBv2 horizontal blank is 80 px", t1440p240.HBlankPixels == 80);
        Check("CVT-RBv2 blanking percentages are consistent",
            Near(t1440p240.HorizontalBlankPct, 80.0 / 2640 * 100, 0.001) && Near(t1440p240.VerticalBlankPct, 179.0 / 1619 * 100, 0.001));

        var tv1 = LinkBudget.ComputeTiming(1920, 1080, 60, TimingModel.CvtRbV1);
        Check("CVT-RB v1 1080p60 pixel clock 138.50 MHz", Near(tv1.PixelClockMhz, 138.50), $"got {tv1.PixelClockMhz:0.000}");
        Check("CVT-RB v1 1080p60 totals 2080 x 1111", tv1.HTotal == 2080 && tv1.VTotal == 1111, $"got {tv1.HTotal} x {tv1.VTotal}");

        var tv1High = LinkBudget.ComputeTiming(1920, 1080, 120, TimingModel.CvtRbV1);
        Check("CVT-RB v1 1080p120 pixel clock 285.50 MHz", Near(tv1High.PixelClockMhz, 285.50), $"got {tv1High.PixelClockMhz:0.000}");
        Check("CVT-RB v1 1080p120 totals 2080 x 1144", tv1High.HTotal == 2080 && tv1High.VTotal == 1144, $"got {tv1High.HTotal} x {tv1High.VTotal}");

        var custom = LinkBudget.ComputeTiming(3840, 2160, 120, TimingModel.Custom, 1100);
        double expectedOverhead = (1100e6 / (3840.0 * 2160 * 120) - 1.0) * 100.0;
        Check("Custom pixel clock is used verbatim", custom.PixelClockMhz == 1100 && custom.IsCustomPixelClock);
        Check("Custom timing reports implied overhead", Near(custom.ImpliedOverheadPct, expectedOverhead, 0.001), $"got {custom.ImpliedOverheadPct:0.000}%");

        Check("Width below 320 is rejected", Throws<ArgumentOutOfRangeException>(() => LinkBudget.ComputeTiming(100, 1080, 60, TimingModel.CvtRbV2)));
        Check("Refresh 0 is rejected", Throws<ArgumentOutOfRangeException>(() => LinkBudget.ComputeTiming(1920, 1080, 0, TimingModel.CvtRbV2)));
        Check("Custom timing without pixel clock is rejected", Throws<ArgumentOutOfRangeException>(() => LinkBudget.ComputeTiming(1920, 1080, 60, TimingModel.Custom, 0)));
        Check("Refresh above 1000 Hz is rejected", Throws<ArgumentOutOfRangeException>(() => LinkBudget.ComputeTiming(1920, 1080, 1001, TimingModel.CvtRbV2)));

        // ------------------------------------------------------------------ budget maths
        Section("Bandwidth budget");

        static ModeConfig Mode(int w, int h, int hz, int bpc, ChromaFormat chroma, TimingModel timing = TimingModel.CvtRbV2, double audio = 0, double pclk = 0) =>
            new(w, h, hz, bpc, chroma, timing, pclk, audio);

        Check("Bits per pixel: RGB 4:4:4 = 3 x bpc", ChromaFormat.Rgb444.BitsPerPixel(10) == 30 && ChromaFormat.Rgb444.BitsPerPixel(8) == 24);
        Check("Bits per pixel: 4:2:2 = 2 x bpc", ChromaFormat.YCbCr422.BitsPerPixel(10) == 20 && ChromaFormat.YCbCr422.BitsPerPixel(8) == 16);
        Check("Bits per pixel: 4:2:0 = 1.5 x bpc", ChromaFormat.YCbCr420.BitsPerPixel(10) == 15 && ChromaFormat.YCbCr420.BitsPerPixel(8) == 12);

        var m1440p240 = Mode(2560, 1440, 240, 10, ChromaFormat.Rgb444);
        var dp14Dsc3 = LinkBudget.Evaluate(m1440p240, LinkStandards.Dp14, null, allowDsc: true, dscRatio: 3.0);
        Check("1440p240 10-bit RGB: video 30.774 Gbps", Near(dp14Dsc3.VideoGbps, 30.774, 0.001), $"got {dp14Dsc3.VideoGbps:0.0000}");
        Check("1440p240 10-bit RGB on DP 1.4 needs DSC", dp14Dsc3.Status == BudgetStatus.FitsWithDsc && !dp14Dsc3.UncompressedFits && dp14Dsc3.FitsWithDsc);
        Check("DSC 3.0:1 gives 10.258 Gbps", Near(dp14Dsc3.CompressedRequiredGbps, 10.258, 0.001) && Near(dp14Dsc3.UsedGbps, 10.258, 0.001), $"got {dp14Dsc3.UsedGbps:0.0000}");
        Check("DSC ratio needed is 1.187", Near(dp14Dsc3.DscRatioNeeded, 1.1874, 0.001), $"got {dp14Dsc3.DscRatioNeeded:0.0000}");
        Check("Utilization is 39.6% of 25.92 Gbps", Near(dp14Dsc3.UtilizationPct, 39.58, 0.05), $"got {dp14Dsc3.UtilizationPct:0.00}%");

        var dp14NoDsc = LinkBudget.Evaluate(m1440p240, LinkStandards.Dp14, null, allowDsc: false, dscRatio: 3.0);
        Check("No DSC: 1440p240 10-bit RGB is over DP 1.4 by 4.854 Gbps",
            dp14NoDsc.Status == BudgetStatus.OverBudget && !dp14NoDsc.DscPossibleOnLink &&
            Near(dp14NoDsc.UsedGbps, 30.774, 0.001) && Near(dp14NoDsc.OverByGbps, 4.854, 0.001),
            $"status {dp14NoDsc.Status}, used {dp14NoDsc.UsedGbps:0.000}, over {dp14NoDsc.OverByGbps:0.000}");

        var dp21 = LinkBudget.Evaluate(m1440p240, LinkStandards.Dp21Uhbr20, null, allowDsc: true, dscRatio: 3.0);
        Check("1440p240 10-bit RGB fits uncompressed on DP 2.1 UHBR20", dp21.Status == BudgetStatus.FitsUncompressed && !dp21.UsesDsc && Near(dp21.UtilizationPct, 39.77, 0.02),
            $"status {dp21.Status}, util {dp21.UtilizationPct:0.00}%");

        var m4k60 = Mode(3840, 2160, 60, 10, ChromaFormat.Rgb444);
        var hdmi20 = LinkBudget.Evaluate(m4k60, LinkStandards.Hdmi20, null, allowDsc: true, dscRatio: 3.0);
        Check("4K60 10-bit RGB is 15.678 Gbps and does not fit HDMI 2.0",
            Near(hdmi20.VideoGbps, 15.678, 0.001) && hdmi20.Status == BudgetStatus.OverBudget && !hdmi20.DscPossibleOnLink,
            $"video {hdmi20.VideoGbps:0.000}, status {hdmi20.Status}");
        Check("4K60 10-bit RGB over HDMI 2.0 by 1.278 Gbps", Near(hdmi20.OverByGbps, 1.278, 0.001), $"got {hdmi20.OverByGbps:0.000}");

        var hdmi21 = LinkBudget.Evaluate(m4k60, LinkStandards.Hdmi21, null, allowDsc: true, dscRatio: 3.0);
        Check("4K60 10-bit RGB fits uncompressed on HDMI 2.1", hdmi21.Status == BudgetStatus.FitsUncompressed && Near(hdmi21.UtilizationPct, 36.80, 0.02), $"util {hdmi21.UtilizationPct:0.00}%");

        var dp14 = LinkBudget.Evaluate(m4k60, LinkStandards.Dp14, null, allowDsc: true, dscRatio: 3.0);
        Check("4K60 10-bit RGB fits uncompressed on DP 1.4", dp14.Status == BudgetStatus.FitsUncompressed);

        var hdmi20_420 = LinkBudget.Evaluate(Mode(3840, 2160, 60, 10, ChromaFormat.YCbCr420), LinkStandards.Hdmi20, null, allowDsc: true, dscRatio: 3.0);
        Check("4K60 10-bit 4:2:0 (7.839 Gbps) fits uncompressed on HDMI 2.0",
            hdmi20_420.Status == BudgetStatus.FitsUncompressed && Near(hdmi20_420.VideoGbps, 7.839, 0.001), $"video {hdmi20_420.VideoGbps:0.000}");

        var hdmi20_422 = LinkBudget.Evaluate(Mode(3840, 2160, 60, 10, ChromaFormat.YCbCr422), LinkStandards.Hdmi20, null, allowDsc: true, dscRatio: 3.0);
        Check("4K60 10-bit 4:2:2 (10.452 Gbps) fits uncompressed on HDMI 2.0",
            hdmi20_422.Status == BudgetStatus.FitsUncompressed && Near(hdmi20_422.VideoGbps, 10.452, 0.001), $"video {hdmi20_422.VideoGbps:0.000}");

        var hdmi14 = LinkBudget.Evaluate(Mode(1920, 1080, 60, 8, ChromaFormat.Rgb444), LinkStandards.Hdmi14, null, allowDsc: true);
        Check("1080p60 8-bit RGB (3.200 Gbps) fits uncompressed on HDMI 1.4", hdmi14.Status == BudgetStatus.FitsUncompressed && Near(hdmi14.VideoGbps, 3.19968, 0.0001));

        var withAudio = LinkBudget.Evaluate(m1440p240 with { AudioMbps = 10 }, LinkStandards.Dp14, null, allowDsc: true, dscRatio: 3.0);
        Check("Audio overhead is added after DSC (10 Mbps -> +0.010 Gbps)", Near(withAudio.UsedGbps, 10.25798 + 0.01, 0.0005), $"got {withAudio.UsedGbps:0.00000}");

        var boundaryLink = new LinkSpec("test", "Test link", "Test", LinkFamily.DisplayPort, 0, 10.26797, "test", true, 0);
        var arg0 = LinkBudget.Evaluate(m1440p240, boundaryLink, null, allowDsc: false, dscRatio: 1.0);
        var audioFits = LinkBudget.Evaluate(m1440p240, boundaryLink, null, allowDsc: true, dscRatio: 3.0);
        var audioOver = LinkBudget.Evaluate(m1440p240 with { AudioMbps = 10 }, boundaryLink, null, allowDsc: true, dscRatio: 3.0);
        Check("Exact-fit boundary: audio 0 fits, audio 10 Mbps pushes it over", audioFits.Fits && !audioOver.Fits, $"no audio {audioFits.UsedGbps:0.000000}, +audio {audioOver.UsedGbps:0.000000}");
        Check("Ratio 1.0 is treated as no compression", arg0.DscRatioSelected == 1.0 && !arg0.DscPossibleOnLink && arg0.Status == BudgetStatus.OverBudget);
        Check("DSC ratio is clamped to 0.5..10", LinkBudget.Evaluate(m1440p240, LinkStandards.Dp14, null, allowDsc: true, dscRatio: 99).DscRatioSelected == 10.0 &&
            LinkBudget.Evaluate(m1440p240, LinkStandards.Dp14, null, allowDsc: true, dscRatio: 0.5).DscRatioSelected == 1.0);

        var dsc2 = LinkBudget.Evaluate(m1440p240, LinkStandards.Dp14, null, allowDsc: true, dscRatio: 2.0);
        Check("DSC 2.0:1 gives 15.387 Gbps and still fits DP 1.4", Near(dsc2.UsedGbps, 15.38697, 0.001) && dsc2.Status == BudgetStatus.FitsWithDsc, $"used {dsc2.UsedGbps:0.0000}, status {dsc2.Status}");

        var hdmi21_8k = LinkBudget.Evaluate(Mode(7680, 4320, 60, 10, ChromaFormat.Rgb444), LinkStandards.Hdmi21, null, allowDsc: true, dscRatio: 3.0);
        Check("8K60 10-bit RGB (62.1 Gbps) needs DSC on HDMI 2.1", hdmi21_8k.VideoGbps > 42.60 && hdmi21_8k.Status == BudgetStatus.FitsWithDsc, $"video {hdmi21_8k.VideoGbps:0.0}, status {hdmi21_8k.Status}");
        var hdmi22_8k = LinkBudget.Evaluate(Mode(7680, 4320, 60, 10, ChromaFormat.Rgb444), LinkStandards.Hdmi22, null, allowDsc: true, dscRatio: 3.0);
        Check("8K60 10-bit RGB (62.1 Gbps) fits uncompressed on HDMI 2.2", hdmi22_8k.VideoGbps > 42.60 && hdmi22_8k.VideoGbps < 85.25 && hdmi22_8k.Status == BudgetStatus.FitsUncompressed, $"video {hdmi22_8k.VideoGbps:0.0}, status {hdmi22_8k.Status}");

        // ------------------------------------------------------------------ optimizer
        Section("Optimizer");

        var modes1440 = new List<MonitorMode>
        {
            new(2560, 1440, 60), new(2560, 1440, 120), new(2560, 1440, 180), new(2560, 1440, 240),
            new(1920, 1080, 60), new(1920, 1080, 120),
        };
        ModeConfig Base1440(int hz = 60) => new(2560, 1440, hz, 10, ChromaFormat.Rgb444, TimingModel.CvtRbV2, 0, 0);

        var colorDsc = Optimizer.Optimize(Base1440(), LinkStandards.Dp14, allowDsc: true, dscRatio: 3.0, OptimizationPriority.ColorAccuracy, modes1440);
        Check("Color first, DP 1.4, DSC allowed -> 240 Hz 10-bit RGB via DSC",
            colorDsc != null && colorDsc.Config.RefreshHz == 240 && colorDsc.Config.BitsPerColor == 10 && colorDsc.Config.Chroma == ChromaFormat.Rgb444 &&
            colorDsc.Budget.UsesDsc && !colorDsc.FellBackFromColorTarget && !colorDsc.NeedsCustomTiming,
            colorDsc == null ? "null" : $"{colorDsc.Config.RefreshHz} Hz {colorDsc.Config.ColorLabel} dsc={colorDsc.Budget.UsesDsc}");
        Check("Color-first alternative offers the uncompressed NO DSC pick (180 Hz 10-bit RGB)",
            colorDsc != null && colorDsc.Alternatives.Count >= 1 &&
            colorDsc.Alternatives[0].Tag == "NO DSC" && colorDsc.Alternatives[0].Config.RefreshHz == 180 &&
            colorDsc.Alternatives[0].Config.ColorLabel == "10-bit RGB 4:4:4" && !colorDsc.Alternatives[0].Budget.UsesDsc,
            colorDsc == null || colorDsc.Alternatives.Count == 0 ? "none" : $"{colorDsc.Alternatives[0].Config.RefreshHz} Hz {colorDsc.Alternatives[0].Config.ColorLabel}");
        Check("Link ceiling for 10-bit RGB with DSC on DP 1.4 is 518 Hz", colorDsc?.LinkCeilingHz == 518, $"got {colorDsc?.LinkCeilingHz}");

        var colorNoDsc = Optimizer.Optimize(Base1440(), LinkStandards.Dp14, allowDsc: false, dscRatio: 3.0, OptimizationPriority.ColorAccuracy, modes1440);
        Check("No DSC + color first -> 180 Hz 10-bit RGB uncompressed",
            colorNoDsc != null && colorNoDsc.Config.RefreshHz == 180 && colorNoDsc.Config.ColorLabel == "10-bit RGB 4:4:4" &&
            colorNoDsc.Budget.Status == BudgetStatus.FitsUncompressed && !colorNoDsc.FellBackFromColorTarget,
            colorNoDsc == null ? "null" : $"{colorNoDsc.Config.RefreshHz} Hz {colorNoDsc.Config.ColorLabel} {colorNoDsc.Budget.Status}");
        Check("Link ceiling for 10-bit RGB without DSC on DP 1.4 is 205 Hz", colorNoDsc?.LinkCeilingHz == 205, $"got {colorNoDsc?.LinkCeilingHz}");

        var colorHdmi21 = Optimizer.Optimize(Base1440(), LinkStandards.Hdmi21, allowDsc: true, dscRatio: 3.0, OptimizationPriority.ColorAccuracy, modes1440);
        Check("Color first on HDMI 2.1 -> 240 Hz 10-bit RGB uncompressed",
            colorHdmi21 != null && colorHdmi21.Config.RefreshHz == 240 && colorHdmi21.Budget.Status == BudgetStatus.FitsUncompressed);

        var refreshDsc = Optimizer.Optimize(Base1440(), LinkStandards.Dp14, allowDsc: true, dscRatio: 3.0, OptimizationPriority.MaxRefresh, modes1440);
        Check("Max refresh first, DP 1.4, DSC allowed -> 240 Hz keeps 10-bit RGB via DSC",
            refreshDsc != null && refreshDsc.Config.RefreshHz == 240 && refreshDsc.Config.ColorLabel == "10-bit RGB 4:4:4" && refreshDsc.Budget.UsesDsc,
            refreshDsc == null ? "null" : $"{refreshDsc.Config.RefreshHz} Hz {refreshDsc.Config.ColorLabel}");
        Check("Max-refresh alternative without DSC trades colour to keep 240 Hz (10-bit 4:2:2, uncompressed)",
            refreshDsc != null && refreshDsc.Alternatives.Any(a => a.Tag == "NO DSC" && a.Config.RefreshHz == 240 &&
                a.Config.BitsPerColor == 10 && a.Config.Chroma == ChromaFormat.YCbCr422 && a.Budget.Status == BudgetStatus.FitsUncompressed),
            refreshDsc == null ? "null" : string.Join(" | ", refreshDsc.Alternatives.Select(a => $"{a.Tag}: {a.Config.RefreshHz} Hz {a.Config.ColorLabel}")));

        var refreshNoDsc = Optimizer.Optimize(Base1440(), LinkStandards.Dp14, allowDsc: false, dscRatio: 3.0, OptimizationPriority.MaxRefresh, modes1440);
        Check("Max refresh first, No DSC -> 240 Hz 10-bit 4:2:2 uncompressed (beats 8-bit RGB by rank)",
            refreshNoDsc != null && refreshNoDsc.Config.RefreshHz == 240 && refreshNoDsc.Config.ColorLabel == "10-bit YCbCr 4:2:2" &&
            refreshNoDsc.Budget.Status == BudgetStatus.FitsUncompressed,
            refreshNoDsc == null ? "null" : $"{refreshNoDsc.Config.RefreshHz} Hz {refreshNoDsc.Config.ColorLabel}");
        Check("Max-refresh first alternative recommends the colour-first pick (180 Hz 10-bit RGB)",
            refreshNoDsc != null && refreshNoDsc.Alternatives.Any(a => a.Tag == "COLOR PICK" && a.Config.RefreshHz == 180 && a.Config.ColorLabel == "10-bit RGB 4:4:4"));

        var modesDp12 = new List<MonitorMode> { new(2560, 1440, 60), new(2560, 1440, 120), new(2560, 1440, 144), new(2560, 1440, 165), new(2560, 1440, 180) };
        var dp12Color = Optimizer.Optimize(Base1440(), LinkStandards.Dp12, allowDsc: true, dscRatio: 3.0, OptimizationPriority.ColorAccuracy, modesDp12);
        Check("DP 1.2, color first -> 120 Hz 10-bit RGB (144 Hz exceeds 17.28 Gbps)",
            dp12Color != null && dp12Color.Config.RefreshHz == 120 && dp12Color.Config.ColorLabel == "10-bit RGB 4:4:4" &&
            dp12Color.Budget.Status == BudgetStatus.FitsUncompressed && !dp12Color.FellBackFromColorTarget,
            dp12Color == null ? "null" : $"{dp12Color.Config.RefreshHz} Hz {dp12Color.Config.ColorLabel}");
        Check("DP 1.2 color-first alternative: max refresh trades colour (180 Hz 10-bit 4:2:2)",
            dp12Color != null && dp12Color.Alternatives.Any(a => a.Tag == "REFRESH PICK" && a.Config.RefreshHz == 180 && a.Config.ColorLabel == "10-bit YCbCr 4:2:2"),
            dp12Color == null ? "null" : string.Join(" | ", dp12Color.Alternatives.Select(a => $"{a.Tag}: {a.Config.RefreshHz} Hz {a.Config.ColorLabel}")));
        Check("Link ceiling on DP 1.2 at the winning 10-bit RGB 4:4:4 without DSC is 141 Hz", dp12Color?.LinkCeilingHz == 141, $"got {dp12Color?.LinkCeilingHz}");

        var dp12Refresh = Optimizer.Optimize(Base1440(), LinkStandards.Dp12, allowDsc: true, dscRatio: 3.0, OptimizationPriority.MaxRefresh, modesDp12);
        Check("DP 1.2, max refresh first -> 180 Hz 10-bit 4:2:2 uncompressed",
            dp12Refresh != null && dp12Refresh.Config.RefreshHz == 180 && dp12Refresh.Config.ColorLabel == "10-bit YCbCr 4:2:2" &&
            dp12Refresh.Budget.Status == BudgetStatus.FitsUncompressed,
            dp12Refresh == null ? "null" : $"{dp12Refresh.Config.RefreshHz} Hz {dp12Refresh.Config.ColorLabel}");

        // Custom refresh: 180 Hz on a monitor whose mode list only has 60 / 144 / 240 Hz.
        var modesGap = new List<MonitorMode> { new(2560, 1440, 60), new(2560, 1440, 144), new(2560, 1440, 240) };
        // DP 1.4 without DSC cannot do 240 Hz at 10-bit RGB, so the typed 180 Hz wins and is flagged as custom.
        var customHz = Optimizer.Optimize(Base1440(180), LinkStandards.Dp14, allowDsc: false, dscRatio: 3.0, OptimizationPriority.ColorAccuracy, modesGap);
        Check("Typed 180 Hz is tested even when absent from the mode list (240 Hz does not fit, 180 Hz wins)",
            customHz != null && customHz.Config.RefreshHz == 180 && customHz.NeedsCustomTiming && !customHz.FellBackFromColorTarget,
            customHz == null ? "null" : $"{customHz.Config.RefreshHz} Hz custom={customHz.NeedsCustomTiming}");
        Check("Custom-refresh result is flagged in its note", customHz != null && customHz.Note.Contains("custom timing", StringComparison.OrdinalIgnoreCase), customHz?.Note);
        Check("Link ceiling on DP 1.4 at 10-bit RGB without DSC is 205 Hz", customHz?.LinkCeilingHz == 205, $"got {customHz?.LinkCeilingHz}");

        var hdmi21Ceil = Optimizer.Optimize(Base1440(240), LinkStandards.Hdmi21, allowDsc: false, dscRatio: 3.0, OptimizationPriority.ColorAccuracy, modesGap);
        Check("HDMI 2.1 uncompressed 10-bit RGB ceiling is 318 Hz", hdmi21Ceil?.LinkCeilingHz == 318, $"got {hdmi21Ceil?.LinkCeilingHz}");

        var tinyLink = new LinkSpec("tiny", "Tiny", "Tiny", LinkFamily.DisplayPort, 0, 2.0, "test", false, 0);
        var fallback = Optimizer.Optimize(new ModeConfig(1920, 1080, 60, 10, ChromaFormat.Rgb444, TimingModel.CvtRbV2),
            tinyLink, allowDsc: false, dscRatio: 3.0, OptimizationPriority.ColorAccuracy, [new(1920, 1080, 60), new(1920, 1080, 120)]);
        Check("Color-first falls back in tier order when 10-bit does not fit at all (1080p60: 10-bit 4:2:0 at 1.9998 Gbps)",
            fallback != null && fallback.FellBackFromColorTarget && fallback.Config.RefreshHz == 60 &&
            fallback.Config.ColorLabel == "10-bit YCbCr 4:2:0" && fallback.Budget.Status == BudgetStatus.FitsUncompressed,
            fallback == null ? "null" : $"{fallback.Config.RefreshHz} Hz {fallback.Config.ColorLabel} {fallback.Budget.Status}");
        Check("Fallback note explains the missed colour target", fallback != null && fallback.Note.Contains("fell back", StringComparison.OrdinalIgnoreCase), fallback?.Note);

        var tooSmall = new LinkSpec("small", "Small", "Small", LinkFamily.DisplayPort, 0, 0.5, "test", false, 0);
        var none = Optimizer.Optimize(new ModeConfig(1920, 1080, 60, 10, ChromaFormat.Rgb444, TimingModel.CvtRbV2), tooSmall, false, 3.0, OptimizationPriority.MaxRefresh, [new(1920, 1080, 60), new(1920, 1080, 120)]);
        Check("Optimizer returns null when nothing fits", none == null);

        var candidates = Optimizer.RefreshCandidates(new ModeConfig(2560, 1440, 144, 10, ChromaFormat.Rgb444, TimingModel.CvtRbV2), modes1440);
        Check("Refresh candidates = detected rates for the resolution + typed refresh", candidates.SequenceEqual([60, 120, 144, 180, 240]), string.Join(",", candidates));
        var noModes = Optimizer.RefreshCandidates(new ModeConfig(2560, 1440, 165, 10, ChromaFormat.Rgb444, TimingModel.CvtRbV2), []);
        Check("Without a mode list only the typed refresh is tested", noModes.SequenceEqual([165]));
        Check("Timing model is preserved (CVT-RB v1 stays CVT-RB v1)",
            Optimizer.Optimize(new ModeConfig(2560, 1440, 60, 10, ChromaFormat.Rgb444, TimingModel.CvtRbV1), LinkStandards.Dp14, false, 3.0, OptimizationPriority.ColorAccuracy, modes1440) is { Config.Timing: TimingModel.CvtRbV1 });
        Check("Custom pixel clock input is excluded from the search (falls back to CVT-RBv2)",
            Optimizer.Optimize(new ModeConfig(2560, 1440, 60, 10, ChromaFormat.Rgb444, TimingModel.Custom, 700), LinkStandards.Dp14, false, 3.0, OptimizationPriority.ColorAccuracy, modes1440) is { Config.Timing: TimingModel.CvtRbV2, Config.CustomPixelClockMhz: 0 });

        // ------------------------------------------------------------------ EDID
        Section("EDID parsing");

        byte[] edid = BuildSyntheticEdid();
        var info = EdidParser.Parse(edid);
        Check("Synthetic EDID parses", info != null);
        if (info != null)
        {
            Check("Manufacturer DEL -> Dell", info.ManufacturerCode == "DEL" && info.ManufacturerName == "Dell");
            Check("Product code 0x1234", info.ProductCode == 0x1234);
            Check("Monitor name", info.MonitorName == "DELL U2723QE", info.MonitorName);
            Check("Digital input, DisplayPort, 10-bit", info.IsDigital && info.InputInterface == "DisplayPort" && info.SignalBitDepth == 10,
                $"{info.InputInterface}/{info.SignalBitDepth}");
            Check("Panel size 60 x 34 cm -> 27.15 in", info.WidthCm == 60 && info.HeightCm == 34 && info.DiagonalInches is > 27.14 and < 27.16, $"{info.DiagonalInches:0.000}");
            Check("Preferred timing 2560 x 1440 @ 145 Hz, 594 MHz", info.PreferredTiming is { Width: 2560, Height: 1440, RefreshHz: 145 } && Near(info.PreferredTiming.PixelClockMhz, 594, 0.001),
                info.PreferredTiming == null ? "missing" : $"{info.PreferredTiming.Width}x{info.PreferredTiming.Height}@{info.PreferredTiming.RefreshHz} {info.PreferredTiming.PixelClockMhz} MHz");
            Check("Range limits 48-180 Hz, 30-250 kHz, 600 MHz", info.HasRangeLimits && info.MinVerticalHz == 48 && info.MaxVerticalHz == 180 &&
                info.MinHorizontalKHz == 30 && info.MaxHorizontalKHz == 250 && info.MaxPixelClockMhz == 600,
                $"{info.MinVerticalHz}-{info.MaxVerticalHz} Hz, {info.MinHorizontalKHz}-{info.MaxHorizontalKHz} kHz, {info.MaxPixelClockMhz} MHz");
            Check("CTA-861: 4:4:4, 4:2:2 and 4:2:0 supported", info.CtaPresent && info.YCbCr444Supported && info.YCbCr422Supported && info.YCbCr420Supported);
            Check("CTA-861: HDR10 (PQ) + HLG", info.Hdr10Supported && info.HlgSupported);
            Check("HDMI Forum VSDB present; HDMI VSDB max TMDS 600 MHz", info.HdmiForumVsdbPresent && info.MaxTmdsCharRateMhz == 600, $"{info.MaxTmdsCharRateMhz}");
        }
        Check("Short data is rejected", EdidParser.Parse(new byte[64]) == null);
        Check("Bad header is rejected", EdidParser.Parse(new byte[128]) == null);
        var badHeader = (byte[])edid.Clone();
        badHeader[1] = 0x00;
        Check("Corrupt header magic is rejected", EdidParser.Parse(badHeader) == null);

        // ------------------------------------------------------------------ settings
        Section("Settings store");

        string tempPath = Path.Combine(Path.GetTempPath(), "displaybudget_selftest_" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var missing = AppSettings.LoadFrom(tempPath);
            Check("Missing settings file -> defaults, DSC not allowed",
                missing.Priority == "color" && missing.DscRatio == 3.0 && missing.AudioMbps == 0 && missing.LinkByMonitor.Count == 0 &&
                missing.DscAllowedByMonitor.Count == 0 && !missing.IsDscAllowed("MONITOR\\KEY"));

            var saved = new AppSettings { Priority = "refresh", DscRatio = 2.5, AudioMbps = 3.0 };
            saved.LinkByMonitor["MONITOR\\KEY"] = "hdmi21";
            saved.SetDscAllowed("MONITOR\\KEY", true);
            saved.SetDscAllowed("OTHER\\KEY", false);
            saved.SaveTo(tempPath);

            var loaded = AppSettings.LoadFrom(tempPath);
            Check("Settings round-trip (priority, ratio, audio, link, DSC opt-in per monitor)",
                loaded.GetPriority() == OptimizationPriority.MaxRefresh && loaded.DscRatio == 2.5 && loaded.AudioMbps == 3.0 &&
                loaded.LinkByMonitor.TryGetValue("monitor\\key", out string? link) && link == "hdmi21" &&
                loaded.IsDscAllowed("monitor\\key") && !loaded.IsDscAllowed("other\\key") && !loaded.IsDscAllowed("never-saved"));

            File.WriteAllText(tempPath, "{ this is not json");
            var corrupt = AppSettings.LoadFrom(tempPath);
            Check("Corrupt settings file falls back to defaults, DSC not allowed",
                corrupt.Priority == "color" && corrupt.DscRatio == 3.0 && corrupt.LinkByMonitor.Count == 0 &&
                corrupt.DscAllowedByMonitor.Count == 0 && !corrupt.IsDscAllowed("MONITOR\\KEY"));
        }
        finally
        {
            try { File.Delete(tempPath); } catch { /* ignore */ }
        }

        w.WriteLine();
        w.WriteLine($"Self-test: {passed} passed, {failed} failed, {passed + failed} total.");
        if (failures.Count > 0)
        {
            w.WriteLine("Failures:");
            foreach (string f in failures) w.WriteLine("  - " + f);
        }
        w.Flush();
        return failed == 0 ? 0 : 1;
    }

    private static bool Throws<T>(Action action) where T : Exception
    {
        try { action(); return false; }
        catch (T) { return true; }
        catch { return false; }
    }

    /// <summary>Builds a 256-byte EDID 1.4 + CTA-861 block exercising identity, range limits, DTD, HDR, HDMI and 4:2:0 blocks.</summary>
    private static byte[] BuildSyntheticEdid()
    {
        var e = new byte[256];
        e[0] = 0x00; for (int i = 1; i <= 6; i++) e[i] = 0xFF; e[7] = 0x00;
        e[8] = 0x10; e[9] = 0xAC;           // DEL
        e[10] = 0x34; e[11] = 0x12;         // product 0x1234
        e[16] = 10; e[17] = 34;             // week 10, 2024
        e[18] = 1; e[19] = 4;               // EDID 1.4
        e[20] = 0xB5;                       // digital, 10-bit, DisplayPort
        e[21] = 60; e[22] = 34;             // 60 x 34 cm
        e[23] = 0x78;

        // Detailed timing descriptor @54: 594.00 MHz, 2560x1440, hTotal 2640, vTotal 1550 -> 145.16 Hz.
        int o = 54;
        e[o] = 0x08; e[o + 1] = 0xE8;       // 59400 * 10 kHz
        e[o + 2] = 0x00; e[o + 3] = 0x50;   // hActive low, hBlank 80
        e[o + 4] = 0xA0;                    // hActive high nibble A, hBlank high nibble 0
        e[o + 5] = 0xA0; e[o + 6] = 0x6E;   // vActive low, vBlank 110
        e[o + 7] = 0x50;                    // vActive high nibble 5, vBlank high nibble 0
        e[o + 17] = 0x1E;

        // Monitor name descriptor @72.
        o = 72;
        e[o + 3] = 0xFC;
        byte[] name = Encoding.ASCII.GetBytes("DELL U2723QE\n");
        Array.Copy(name, 0, e, o + 5, name.Length);

        // Range limits descriptor @90.
        o = 90;
        e[o + 3] = 0xFD;
        e[o + 5] = 48; e[o + 6] = 180;      // vertical Hz
        e[o + 7] = 30; e[o + 8] = 250;      // horizontal kHz
        e[o + 9] = 60;                      // 600 MHz max pixel clock
        e[o + 10] = 0x01; e[o + 11] = 0x0A;
        for (int i = 12; i < 18; i++) e[o + i] = 0x20;

        // Dummy descriptor @108.
        e[108 + 3] = 0x10;

        e[126] = 1;
        // (Checksum bytes are not validated by this parser.)

        // CTA-861 extension @128.
        int c = 128;
        e[c] = 0x02; e[c + 1] = 0x03; e[c + 2] = 0x00; e[c + 3] = 0x30; // YCbCr 4:4:4 + 4:2:2 flags

        int p = c + 4;
        // HDR Static Metadata Data Block (ext tag 0x06): PQ + HLG.
        e[p++] = 0xE6;
        e[p++] = 0x06; e[p++] = 0x0C; e[p++] = 0x00; e[p++] = 0x00; e[p++] = 0x00; e[p++] = 0x00;

        // HDMI VSDB: OUI 0x000C03, physical address 1.0.0.0, max TMDS 600 MHz, flags.
        e[p++] = 0x67;
        e[p++] = 0x03; e[p++] = 0x0C; e[p++] = 0x00; e[p++] = 0x10; e[p++] = 0x00; e[p++] = 0x78; e[p++] = 0x00;

        // HDMI Forum VSDB: OUI 0xC45DD8, version 1, max TMDS 600 MHz, flags.
        e[p++] = 0x67;
        e[p++] = 0xD8; e[p++] = 0x5D; e[p++] = 0xC4; e[p++] = 0x01; e[p++] = 0x78; e[p++] = 0x00; e[p++] = 0x00;

        // YCbCr 4:2:0 Video Data Block (ext tag 0x0E) with one empty SVD slot.
        e[p++] = 0xE2;
        e[p++] = 0x0E; e[p++] = 0x00;

        return e;
    }
}
