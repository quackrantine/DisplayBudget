namespace DisplayBudget;

// ---------------------------------------------------------------------------------------------
// Timing generation
// ---------------------------------------------------------------------------------------------

public sealed record TimingInfo(
    int Width,
    int Height,
    int RefreshHz,
    TimingModel Model,
    double PixelClockMhz,
    int HTotal,
    int VTotal,
    double ActualRefreshHz,
    double HorizontalBlankPct,
    double VerticalBlankPct,
    int HSync,
    int HFrontPorch,
    int VSync,
    int VFrontPorch,
    int VBackPorch,
    double ImpliedOverheadPct,
    bool IsCustomPixelClock)
{
    public double HBlankPixels => HTotal - Width;
    public double VBlankLines => VTotal - Height;
    public double HActivePct => HTotal > 0 ? Width * 100.0 / HTotal : double.NaN;
}

/// <summary>
/// Timing generation (VESA CVT-RBv2 / CVT-RB v1) and the link budget calculation.
/// One Gbps here is 10^9 bits per second, matching how monitor and cable bandwidth is marketed.
/// </summary>
public static class LinkBudget
{
    public const double MinDscRatio = 1.0;
    public const double MaxDscRatio = 10.0;
    private const double FitEpsilon = 1e-9;

    public static TimingInfo ComputeTiming(int width, int height, int refreshHz, TimingModel model, double customPixelClockMhz = 0)
    {
        if (width < 320 || width > 16384) throw new ArgumentOutOfRangeException(nameof(width), "Width must be between 320 and 16384 pixels.");
        if (height < 200 || height > 16384) throw new ArgumentOutOfRangeException(nameof(height), "Height must be between 200 and 16384 pixels.");
        if (refreshHz < 1 || refreshHz > 1000) throw new ArgumentOutOfRangeException(nameof(refreshHz), "Refresh must be between 1 and 1000 Hz.");

        switch (model)
        {
            case TimingModel.Custom:
            {
                if (customPixelClockMhz <= 0 || double.IsNaN(customPixelClockMhz) || double.IsInfinity(customPixelClockMhz))
                    throw new ArgumentOutOfRangeException(nameof(customPixelClockMhz), "Custom pixel clock must be greater than zero.");
                double active = (double)width * height * refreshHz;
                double overhead = (customPixelClockMhz * 1_000_000.0 / active - 1.0) * 100.0;
                return new TimingInfo(width, height, refreshHz, model, customPixelClockMhz, 0, 0, refreshHz, 0, 0, 0, 0, 0, 0, 0, overhead, true);
            }

            case TimingModel.CvtRbV1:
            {
                // VESA CVT v1.2, Reduced Blanking v1: fixed 160 px horizontal blank, at least 460 us vertical blank.
                double vLines = height;
                double hPeriodUs = (1_000_000.0 / refreshHz - 460.0) / vLines;
                if (hPeriodUs <= 0) throw new ArgumentOutOfRangeException(nameof(refreshHz), "Refresh is too high for CVT-RB v1.");
                int vbi = (int)Math.Floor(460.0 / hPeriodUs) + 1;
                int vSync = VsyncLinesForAspect(width, height);
                int minVbi = 3 + vSync + 6;
                if (vbi < minVbi) vbi = minVbi;

                int totalPixels = width + 160;
                int totalLines = height + vbi;
                const double step = 0.25;
                // Multiply in double: int arithmetic overflows above ~560 Hz at 1440p and would report negative clocks as fitting.
                double rawMhz = (double)refreshHz * totalLines * totalPixels / 1_000_000.0;
                double pclkMhz = step * Math.Floor(rawMhz / step + 1e-9);
                double actual = pclkMhz * 1_000_000.0 / ((double)totalPixels * totalLines);
                return new TimingInfo(
                    width, height, refreshHz, model, pclkMhz, totalPixels, totalLines, actual,
                    160.0 / totalPixels * 100.0, vbi * 100.0 / totalLines,
                    32, 48, vSync, 3, vbi - vSync - 3, 0, false);
            }

            default:
            {
                // VESA CVT v1.2, Reduced Blanking v2: fixed 80 px horizontal blank, vertical blank >= 460 us,
                // 8-line sync, 6-line back porch, 0.001 MHz pixel clock steps.
                double vLines = height;
                double hPeriodUs = (1_000_000.0 / refreshHz - 460.0) / vLines;
                if (hPeriodUs <= 0) throw new ArgumentOutOfRangeException(nameof(refreshHz), "Refresh is too high for CVT-RBv2.");
                int vbi = (int)Math.Floor(460.0 / hPeriodUs) + 1;
                if (vbi < 9) vbi = 9;

                int totalPixels = width + 80;
                int totalLines = height + vbi;
                double rawMhz = (double)refreshHz * totalLines * totalPixels / 1_000_000.0;
                const double step = 0.001;
                double pclkMhz = step * Math.Floor(rawMhz / step + 1e-9);
                double actual = pclkMhz * 1_000_000.0 / ((double)totalPixels * totalLines);
                return new TimingInfo(
                    width, height, refreshHz, model, pclkMhz, totalPixels, totalLines, actual,
                    80.0 / totalPixels * 100.0, vbi * 100.0 / totalLines,
                    32, 8, 8, vbi - 8 - 6, 6, 0, false);
            }
        }
    }

    private static int VsyncLinesForAspect(int width, int height)
    {
        if (height * 4 == width * 3) return 4;                     // 4:3
        if (height * 16 == width * 9) return 5;                    // 16:9
        if (height * 16 == width * 10) return 6;                   // 16:10
        if (height * 5 == width * 4 || height * 15 == width * 9) return 7; // 5:4 or 15:9
        return 10;
    }

    public static string DscRatioText(double ratio) => ratio >= 10 ? $"{ratio:0.#}" : $"{ratio:0.0##}";

    public static BudgetResult Evaluate(ModeConfig config, LinkSpec link, TimingInfo? timing = null, bool allowDsc = true, double dscRatio = 3.0)
    {
        timing ??= ComputeTiming(config.Width, config.Height, config.RefreshHz, config.Timing, config.CustomPixelClockMhz);
        double ratio = Math.Clamp(dscRatio, MinDscRatio, MaxDscRatio);
        double audioGbps = Math.Max(0, config.AudioMbps) / 1000.0;
        double bpp = config.Chroma.BitsPerPixel(config.BitsPerColor);

        // Data on the wire for video: pixel clock * bits per pixel. Blanking is already part of pixel clock.
        double videoGbps = timing.PixelClockMhz * bpp / 1000.0;
        double activeVideoGbps = (double)config.Width * config.Height * config.RefreshHz * bpp / 1_000_000_000.0;
        double uncompressedRequired = videoGbps + audioGbps;

        bool dscPossible = allowDsc && link.SupportsDsc && ratio > 1.0 + 1e-9;
        double compressedVideoGbps = dscPossible ? videoGbps / ratio : videoGbps;
        double compressedRequired = compressedVideoGbps + audioGbps;

        double eff = link.EffectiveGbps;
        bool uncompressedFits = uncompressedRequired <= eff + FitEpsilon;
        bool compressedFits = dscPossible && compressedRequired <= eff + FitEpsilon;

        double used;
        BudgetStatus status;
        if (uncompressedFits)
        {
            status = BudgetStatus.FitsUncompressed;
            used = uncompressedRequired;
        }
        else if (compressedFits)
        {
            status = BudgetStatus.FitsWithDsc;
            used = compressedRequired;
        }
        else
        {
            status = BudgetStatus.OverBudget;
            used = dscPossible ? compressedRequired : uncompressedRequired;
        }

        return new BudgetResult
        {
            Config = config,
            Link = link,
            Timing = timing,
            AllowDsc = allowDsc,
            DscPossibleOnLink = dscPossible,
            DscRatioSelected = ratio,
            AudioMbps = Math.Max(0, config.AudioMbps),
            BitsPerPixel = bpp,
            VideoGbps = videoGbps,
            ActiveVideoGbps = activeVideoGbps,
            UncompressedRequiredGbps = uncompressedRequired,
            CompressedRequiredGbps = compressedRequired,
            UsedGbps = used,
            DscRatioNeeded = uncompressedRequired / eff,
            UncompressedFits = uncompressedFits,
            FitsWithDsc = !uncompressedFits && compressedFits,
            Status = status,
        };
    }
}

public sealed class BudgetResult
{
    public required ModeConfig Config { get; init; }
    public required LinkSpec Link { get; init; }
    public required TimingInfo Timing { get; init; }
    public required bool AllowDsc { get; init; }
    public required bool DscPossibleOnLink { get; init; }
    public required double DscRatioSelected { get; init; }
    public required double AudioMbps { get; init; }
    public required double BitsPerPixel { get; init; }
    public required double VideoGbps { get; init; }
    public required double ActiveVideoGbps { get; init; }
    public required double UncompressedRequiredGbps { get; init; }
    public required double CompressedRequiredGbps { get; init; }
    public required double UsedGbps { get; init; }
    public required double DscRatioNeeded { get; init; }
    public required bool UncompressedFits { get; init; }
    public required bool FitsWithDsc { get; init; }
    public required BudgetStatus Status { get; init; }

    public bool Fits => Status != BudgetStatus.OverBudget;
    public bool UsesDsc => Status == BudgetStatus.FitsWithDsc;
    public double EffectiveGbps => Link.EffectiveGbps;
    public double UtilizationPct => UsedGbps / EffectiveGbps * 100.0;
    public double HeadroomGbps => EffectiveGbps - UsedGbps;
    public double OverByGbps => Math.Max(0, UsedGbps - EffectiveGbps);
}

// ---------------------------------------------------------------------------------------------
// Optimizer
// ---------------------------------------------------------------------------------------------

public sealed class OptimizerAlternative
{
    public string Tag { get; init; } = "";
    public required ModeConfig Config { get; init; }
    public required BudgetResult Budget { get; init; }
    public required OptimizationPriority Priority { get; init; }
    public required bool AllowDsc { get; init; }
}

public sealed class OptimizerResult
{
    public OptimizationPriority Priority { get; init; }
    public bool RequestedAllowDsc { get; init; }
    public required ModeConfig Config { get; init; }
    public required BudgetResult Budget { get; init; }
    public bool FellBackFromColorTarget { get; init; }
    public bool NeedsCustomTiming { get; init; }
    public int? LinkCeilingHz { get; init; }
    public string Note { get; init; } = "";
    public List<OptimizerAlternative> Alternatives { get; init; } = [];
}

/// <summary>
/// Finds the best mode that fits the selected link. The optimizer only varies refresh rate, colour depth
/// (8 or 10 bit) and chroma; resolution, timing model (unless custom) and audio overhead stay fixed.
/// It only tests refresh rates in the monitor's mode list for this resolution, plus the refresh currently
/// typed by the user (so a custom target can be evaluated). It never invents a refresh above the list.
/// </summary>
public static class Optimizer
{
    private static readonly (int Bpc, ChromaFormat Chroma)[] ColorTiers =
    [
        (10, ChromaFormat.Rgb444),
        (10, ChromaFormat.YCbCr422),
        (10, ChromaFormat.YCbCr420),
        (8, ChromaFormat.Rgb444),
        (8, ChromaFormat.YCbCr422),
        (8, ChromaFormat.YCbCr420),
    ];

    private sealed record Solve(ModeConfig Config, BudgetResult Budget, int Tier);

    public static IReadOnlyList<int> RefreshCandidates(ModeConfig current, IReadOnlyList<MonitorMode>? detectedModes)
    {
        var set = new SortedSet<int>();
        if (detectedModes != null)
        {
            foreach (var m in detectedModes)
                if (m.Width == current.Width && m.Height == current.Height && m.RefreshHz is >= 1 and <= 1000)
                    set.Add(m.RefreshHz);
        }
        if (current.RefreshHz is >= 1 and <= 1000) set.Add(current.RefreshHz);
        if (set.Count == 0) set.Add(60);
        return set.ToList();
    }

    public static bool NeedsCustomTiming(ModeConfig baseConfig, int hz, IReadOnlyList<MonitorMode>? detectedModes)
    {
        if (detectedModes == null || detectedModes.Count == 0) return false;
        return !detectedModes.Any(m => m.Width == baseConfig.Width && m.Height == baseConfig.Height && m.RefreshHz == hz);
    }

    public static OptimizerResult? Optimize(
        ModeConfig current,
        LinkSpec link,
        bool allowDsc,
        double dscRatio,
        OptimizationPriority priority,
        IReadOnlyList<MonitorMode>? detectedModes)
    {
        // The optimizer works with CVT-RBv2 or CVT-RB v1; a hand-tuned custom pixel clock is not searchable.
        var baseConfig = current with
        {
            Timing = current.Timing == TimingModel.Custom ? TimingModel.CvtRbV2 : current.Timing,
            CustomPixelClockMhz = 0,
        };
        var candidates = RefreshCandidates(baseConfig, detectedModes);
        var best = SolveCore(baseConfig, link, allowDsc, dscRatio, priority, candidates);
        if (best == null) return null;

        bool needsCustom = NeedsCustomTiming(baseConfig, best.Config.RefreshHz, detectedModes);
        int? ceiling = ComputeCeiling(baseConfig, link, allowDsc, dscRatio, best.Config.BitsPerColor, best.Config.Chroma);
        bool fellBack = priority == OptimizationPriority.ColorAccuracy && best.Tier > 0;

        var result = new OptimizerResult
        {
            Priority = priority,
            RequestedAllowDsc = allowDsc,
            Config = best.Config,
            Budget = best.Budget,
            FellBackFromColorTarget = fellBack,
            NeedsCustomTiming = needsCustom,
            LinkCeilingHz = ceiling,
            Note = BuildNote(priority, best, candidates, link, allowDsc, needsCustom, ceiling),
        };

        string bestKey = KeyOf(best);
        var seen = new HashSet<string>(StringComparer.Ordinal) { bestKey };
        bool dscUsable = allowDsc && link.SupportsDsc;

        void AddAlternative(OptimizationPriority altPriority, bool altAllowDsc, string tag)
        {
            if (result.Alternatives.Count >= 3) return;
            if (altAllowDsc && !dscUsable) return;
            var s = SolveCore(baseConfig, link, altAllowDsc && dscUsable, dscRatio, altPriority, candidates);
            if (s == null) return;
            string key = KeyOf(s);
            if (!seen.Add(key)) return;
            result.Alternatives.Add(new OptimizerAlternative
            {
                Tag = tag,
                Config = s.Config,
                Budget = s.Budget,
                Priority = altPriority,
                AllowDsc = altAllowDsc && dscUsable,
            });
        }

        if (priority == OptimizationPriority.ColorAccuracy)
        {
            if (dscUsable) AddAlternative(OptimizationPriority.ColorAccuracy, false, "NO DSC");
            AddAlternative(OptimizationPriority.MaxRefresh, dscUsable, "REFRESH PICK");
            if (dscUsable) AddAlternative(OptimizationPriority.MaxRefresh, false, "REFRESH PICK · NO DSC");
        }
        else
        {
            if (dscUsable) AddAlternative(OptimizationPriority.MaxRefresh, false, "NO DSC");
            AddAlternative(OptimizationPriority.ColorAccuracy, dscUsable, "COLOR PICK");
            if (dscUsable) AddAlternative(OptimizationPriority.ColorAccuracy, false, "COLOR PICK · NO DSC");
        }

        return result;
    }

    private static Solve? SolveCore(ModeConfig baseConfig, LinkSpec link, bool allowDsc, double dscRatio, OptimizationPriority priority, IReadOnlyList<int> candidates)
    {
        if (priority == OptimizationPriority.ColorAccuracy)
        {
            // The accuracy target (10-bit, 4:4:4) is protected first: pick the best tier, then the highest refresh in it.
            for (int tier = 0; tier < ColorTiers.Length; tier++)
            {
                var (bpc, chroma) = ColorTiers[tier];
                for (int i = candidates.Count - 1; i >= 0; i--)
                {
                    int hz = candidates[i];
                    var cfg = baseConfig with { RefreshHz = hz, BitsPerColor = bpc, Chroma = chroma };
                    var budget = LinkBudget.Evaluate(cfg, link, null, allowDsc, dscRatio);
                    if (budget.Fits) return new Solve(cfg, budget, tier);
                }
            }
            return null;
        }
        else
        {
            // Refresh first: take the highest refresh with any fit, then the best colour at that refresh.
            for (int i = candidates.Count - 1; i >= 0; i--)
            {
                int hz = candidates[i];
                Solve? bestAtHz = null;
                int bestRank = -1;
                foreach (int bpc in new[] { 10, 8 })
                {
                    foreach (var chroma in new[] { ChromaFormat.Rgb444, ChromaFormat.YCbCr422, ChromaFormat.YCbCr420 })
                    {
                        var cfg = baseConfig with { RefreshHz = hz, BitsPerColor = bpc, Chroma = chroma };
                        var budget = LinkBudget.Evaluate(cfg, link, null, allowDsc, dscRatio);
                        if (!budget.Fits) continue;
                        int rank = QualityRank(bpc, chroma);
                        if (rank > bestRank)
                        {
                            bestRank = rank;
                            bestAtHz = new Solve(cfg, budget, 0);
                        }
                    }
                }
                if (bestAtHz != null) return bestAtHz;
            }
            return null;
        }
    }

    /// <summary>
    /// Colour preference when two formats fit the same refresh: bit depth first, then chroma quality
    /// (4:4:4 → 4:2:2 → 4:2:0). This mirrors the tier order used by "Color accuracy first".
    /// </summary>
    public static int QualityRank(int bpc, ChromaFormat chroma)
    {
        int depthScore = bpc >= 10 ? 300 : 0;
        int chromaScore = chroma switch
        {
            ChromaFormat.Rgb444 => 300,
            ChromaFormat.YCbCr422 => 200,
            _ => 100,
        };
        return depthScore + chromaScore;
    }

    private static string KeyOf(Solve s) =>
        $"{s.Config.RefreshHz}|{s.Config.BitsPerColor}|{(int)s.Config.Chroma}|{(s.Budget.UsesDsc ? 1 : 0)}";

    private static int? ComputeCeiling(ModeConfig baseConfig, LinkSpec link, bool allowDsc, double dscRatio, int bpc, ChromaFormat chroma)
    {
        bool FitsAt(int hz)
        {
            var cfg = baseConfig with { RefreshHz = hz, BitsPerColor = bpc, Chroma = chroma };
            return LinkBudget.Evaluate(cfg, link, null, allowDsc, dscRatio).Fits;
        }

        if (!FitsAt(1)) return null;
        int lo = 1, hi = 1000;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) / 2;
            if (FitsAt(mid)) lo = mid; else hi = mid - 1;
        }
        return lo;
    }

    private static string BuildNote(
        OptimizationPriority priority, Solve best, IReadOnlyList<int> candidates, LinkSpec link,
        bool allowDsc, bool needsCustom, int? ceiling)
    {
        var cfg = best.Config;
        bool dsc = best.Budget.UsesDsc;
        string note;

        if (priority == OptimizationPriority.ColorAccuracy)
        {
            if (best.Tier == 0)
            {
                note = dsc
                    ? $"{cfg.RefreshHz} Hz at 10-bit RGB 4:4:4 needs DSC, assuming the monitor supports it. The same colour fits uncompressed at a lower refresh — see trade-offs."
                    : "Uncompressed 10-bit RGB 4:4:4, the accuracy target, at the highest refresh that fits.";
            }
            else
            {
                note = $"10-bit RGB 4:4:4 does not fit on this link at any tested refresh; fell back to {cfg.ColorLabel}.";
            }
        }
        else
        {
            int top = candidates[^1];
            if (cfg.RefreshHz < top)
                note = $"{top} Hz does not fit even with 8-bit 4:2:0{(allowDsc && link.SupportsDsc ? " and DSC" : "")}; using the highest refresh that does.";
            else if (cfg.BitsPerColor == 10 && cfg.Chroma == ChromaFormat.Rgb444)
                note = dsc ? $"Reached {cfg.RefreshHz} Hz at full 10-bit RGB 4:4:4 by using DSC, assuming the monitor supports it." : $"Reached {cfg.RefreshHz} Hz at full 10-bit RGB 4:4:4, uncompressed.";
            else
                note = dsc
                    ? $"Reached {cfg.RefreshHz} Hz by trading colour down to {cfg.ColorLabel} and assuming DSC support."
                    : $"Reached {cfg.RefreshHz} Hz by trading colour down to {cfg.ColorLabel}.";
        }

        if (needsCustom)
            note = $"Not in the detected mode list — needs a custom timing. {note}";
        if (ceiling is int c && (c < cfg.RefreshHz || needsCustom))
            note += $" Link ceiling at {cfg.ColorLabel}: about {c} Hz (CVT-RBv2).";
        return note;
    }
}
