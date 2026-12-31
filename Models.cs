namespace DisplayBudget;

// ---------------------------------------------------------------------------------------------
// Link standards
// ---------------------------------------------------------------------------------------------

public enum LinkFamily
{
    Hdmi,
    DisplayPort,
    Dvi,
    UsbC,
    Internal,
    Other,
}

/// <summary>
/// One physical link rate. RawGbps is the headline line rate; EffectiveGbps is the payload ceiling
/// after line coding (and, for DisplayPort UHBR, FEC / link-layer overhead as published by VESA).
/// </summary>
public sealed record LinkSpec(
    string Id,
    string Name,
    string ShortName,
    LinkFamily Family,
    double RawGbps,
    double EffectiveGbps,
    string Encoding,
    bool SupportsDsc,
    int SortOrder)
{
    public override string ToString() => $"{Name} — {EffectiveGbps:0.00} Gbps payload";
}

public static class LinkStandards
{
    public static readonly LinkSpec Hdmi14 = new("hdmi14", "HDMI 1.4", "HDMI 1.4", LinkFamily.Hdmi, 10.2, 8.16, "TMDS 8b/10b", false, 10);
    public static readonly LinkSpec Hdmi20 = new("hdmi20", "HDMI 2.0", "HDMI 2.0", LinkFamily.Hdmi, 18.0, 14.40, "TMDS 8b/10b", false, 20);
    public static readonly LinkSpec Hdmi21 = new("hdmi21", "HDMI 2.1 (FRL)", "HDMI 2.1", LinkFamily.Hdmi, 48.0, 42.60, "FRL 16b/18b", true, 30);
    public static readonly LinkSpec Hdmi22 = new("hdmi22", "HDMI 2.2 (Ultra96)", "HDMI 2.2", LinkFamily.Hdmi, 96.0, 85.25, "FRL 16b/18b", true, 40);

    public static readonly LinkSpec Dp12 = new("dp12", "DisplayPort 1.2 (HBR2)", "DP 1.2 HBR2", LinkFamily.DisplayPort, 21.6, 17.28, "8b/10b", false, 50);
    public static readonly LinkSpec Dp14 = new("dp14", "DisplayPort 1.4 (HBR3)", "DP 1.4 HBR3", LinkFamily.DisplayPort, 32.4, 25.92, "8b/10b", true, 60);
    public static readonly LinkSpec Dp21Uhbr10 = new("dp21-10", "DisplayPort 2.1 (UHBR10)", "DP 2.1 UHBR10", LinkFamily.DisplayPort, 40.0, 38.69, "128b/132b", true, 70);
    public static readonly LinkSpec Dp21Uhbr135 = new("dp21-135", "DisplayPort 2.1 (UHBR13.5)", "DP 2.1 UHBR13.5", LinkFamily.DisplayPort, 54.0, 52.22, "128b/132b", true, 80);
    public static readonly LinkSpec Dp21Uhbr20 = new("dp21-20", "DisplayPort 2.1 (UHBR20)", "DP 2.1 UHBR20", LinkFamily.DisplayPort, 80.0, 77.37, "128b/132b", true, 90);

    public static readonly IReadOnlyList<LinkSpec> All =
    [
        Hdmi14, Hdmi20, Hdmi21, Hdmi22,
        Dp12, Dp14, Dp21Uhbr10, Dp21Uhbr135, Dp21Uhbr20,
    ];

    public static LinkSpec ById(string? id) =>
        All.FirstOrDefault(l => string.Equals(l.Id, id, StringComparison.OrdinalIgnoreCase)) ?? Dp14;

    public static IEnumerable<LinkSpec> ForFamily(LinkFamily family) => family switch
    {
        LinkFamily.Hdmi => All.Where(l => l.Family == LinkFamily.Hdmi),
        LinkFamily.DisplayPort or LinkFamily.UsbC or LinkFamily.Internal => All.Where(l => l.Family == LinkFamily.DisplayPort),
        _ => All,
    };

    /// <summary>
    /// A conservative starting point. The connector alone cannot tell us which link rate the GPU, cable
    /// and monitor will actually train at, so this is only a default for the user to adjust.
    /// </summary>
    public static LinkSpec SuggestedFor(LinkFamily family) => family switch
    {
        LinkFamily.Hdmi => Hdmi20,
        LinkFamily.DisplayPort or LinkFamily.UsbC or LinkFamily.Internal => Dp14,
        _ => Dp14,
    };
}

// ---------------------------------------------------------------------------------------------
// Signal model
// ---------------------------------------------------------------------------------------------

public enum TimingModel
{
    CvtRbV2,
    CvtRbV1,
    Custom,
}

public enum ChromaFormat
{
    Rgb444,
    YCbCr422,
    YCbCr420,
}

public enum OptimizationPriority
{
    ColorAccuracy,
    MaxRefresh,
}

public enum BudgetStatus
{
    FitsUncompressed,
    FitsWithDsc,
    OverBudget,
}

public static class ChromaFormatExtensions
{
    public static double BitsPerPixel(this ChromaFormat chroma, int bitsPerColor) => chroma switch
    {
        ChromaFormat.Rgb444 => 3.0 * bitsPerColor,
        ChromaFormat.YCbCr422 => 2.0 * bitsPerColor,
        ChromaFormat.YCbCr420 => 1.5 * bitsPerColor,
        _ => 3.0 * bitsPerColor,
    };

    public static string DisplayName(this ChromaFormat chroma) => chroma switch
    {
        ChromaFormat.Rgb444 => "RGB 4:4:4",
        ChromaFormat.YCbCr422 => "YCbCr 4:2:2",
        ChromaFormat.YCbCr420 => "YCbCr 4:2:0",
        _ => "RGB 4:4:4",
    };

    public static string TimingName(this TimingModel timing) => timing switch
    {
        TimingModel.CvtRbV2 => "CVT-RBv2",
        TimingModel.CvtRbV1 => "CVT-RB v1",
        TimingModel.Custom => "Custom pixel clock",
        _ => "CVT-RBv2",
    };
}

/// <summary>A grouped, compact way to talk about a colour format, e.g. "10-bit RGB 4:4:4".</summary>
public static class ColorFormat
{
    public static string Label(int bpc, ChromaFormat chroma) => $"{bpc}-bit {chroma.DisplayName()}";
}

/// <summary>The mode the user is designing: resolution, refresh, colour, timing and audio overhead.</summary>
public sealed record ModeConfig(
    int Width,
    int Height,
    int RefreshHz,
    int BitsPerColor,
    ChromaFormat Chroma,
    TimingModel Timing,
    double CustomPixelClockMhz = 0,
    double AudioMbps = 0)
{
    public string ColorLabel => ColorFormat.Label(BitsPerColor, Chroma);

    public string ShortLabel => $"{Width}×{Height} @ {RefreshHz} Hz";
}

// ---------------------------------------------------------------------------------------------
// Monitor discovery data
// ---------------------------------------------------------------------------------------------

public sealed record MonitorMode(int Width, int Height, int RefreshHz);

public sealed class EdidTiming
{
    public int Width { get; set; }
    public int Height { get; set; }
    public int RefreshHz { get; set; }
    public double PixelClockMhz { get; set; }
    public bool Interlaced { get; set; }

    public override string ToString() => $"{Width} × {Height} @ {RefreshHz} Hz";
}

public sealed class EdidInfo
{
    public string ManufacturerCode { get; set; } = "";
    public string ManufacturerName { get; set; } = "";
    public int ProductCode { get; set; }
    public string MonitorName { get; set; } = "";
    public string SerialNumber { get; set; } = "";
    public int Week { get; set; }
    public int Year { get; set; }

    public bool IsDigital { get; set; }
    public string InputInterface { get; set; } = "Unknown";
    public int? SignalBitDepth { get; set; }
    public double? WidthCm { get; set; }
    public double? HeightCm { get; set; }
    public double? DiagonalInches { get; set; }

    public EdidTiming? PreferredTiming { get; set; }

    public bool HasRangeLimits { get; set; }
    public int MinVerticalHz { get; set; }
    public int MaxVerticalHz { get; set; }
    public int MinHorizontalKHz { get; set; }
    public int MaxHorizontalKHz { get; set; }
    public int MaxPixelClockMhz { get; set; }

    public bool CtaPresent { get; set; }
    public bool YCbCr444Supported { get; set; }
    public bool YCbCr422Supported { get; set; }
    public bool YCbCr420Supported { get; set; }
    public bool Hdr10Supported { get; set; }
    public bool HlgSupported { get; set; }
    public bool HdmiForumVsdbPresent { get; set; }
    public int? MaxTmdsCharRateMhz { get; set; }
}

public sealed class DisplayInfo
{
    public string Key { get; set; } = "";
    public string GdiDeviceName { get; set; } = "";
    public string FriendlyName { get; set; } = "";
    public string ConnectorLabel { get; set; } = "";
    public LinkFamily Family { get; set; } = LinkFamily.Other;
    public string OutputTechnology { get; set; } = "";
    public bool IsPrimary { get; set; }

    public int CurrentWidth { get; set; }
    public int CurrentHeight { get; set; }
    public double CurrentRefreshHz { get; set; }
    public double CurrentPixelClockMhz { get; set; }
    public int CurrentBitsPerColor { get; set; }
    public ChromaFormat? CurrentChroma { get; set; }
    public string CurrentColorText { get; set; } = "Unknown";
    public bool CurrentColorIsKnown { get; set; }

    public bool HdrSupported { get; set; }
    public bool HdrEnabled { get; set; }
    public bool AdvancedColorInfoAvailable { get; set; }

    public EdidInfo? Edid { get; set; }
    public IReadOnlyList<MonitorMode> Modes { get; set; } = [];

    internal NativeInterop.LUID TargetAdapterId { get; set; }
    internal uint TargetId { get; set; }

    public int CurrentRefreshRounded => Math.Max(1, (int)Math.Round(CurrentRefreshHz));

    public string DisplayTitle
    {
        get
        {
            string n = FriendlyName.Length > 0 ? FriendlyName : "Display";
            return $"{n} ({ConnectorLabel})";
        }
    }

    public bool SupportsRefresh(int width, int height, int hz) =>
        Modes.Count == 0 || Modes.Any(m => m.Width == width && m.Height == height && m.RefreshHz == hz);

    public IReadOnlyList<int> RefreshRatesFor(int width, int height) =>
        Modes.Where(m => m.Width == width && m.Height == height)
             .Select(m => m.RefreshHz)
             .Distinct()
             .OrderBy(hz => hz)
             .ToList();
}
