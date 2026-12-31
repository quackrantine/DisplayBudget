using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DisplayBudget;

public sealed record ApplyModeResult(bool Success, int Code, string Message, bool RestartRequested = false);

public sealed record HdrChangeResult(bool Success, int Code, string Message);

public sealed record GpuInfo(string Vendor, string Name, string Provider);

/// <summary>
/// Windows display discovery: active paths, connector technology, current signal (including current
/// colour depth/chroma via advanced colour info), EDID, and the GDI mode list for each monitor.
/// </summary>
public static class DisplaySystem
{
    public static List<DisplayInfo> GetMonitors()
    {
        var result = new List<DisplayInfo>();

        // QDC_ONLY_ACTIVE_PATHS is the normal choice, but some configurations (seen with virtual display
        // adapters and certain remote/console sessions) return ERROR_INVALID_PARAMETER for it while the
        // current database topology is available through QDC_DATABASE_CURRENT. Fall back to that.
        if (!TryQueryPaths(NativeInterop.QDC_ONLY_ACTIVE_PATHS, out var paths, out var modes, out uint pathCount, out uint modeCount) &&
            !TryQueryPaths(NativeInterop.QDC_DATABASE_CURRENT, out paths, out modes, out pathCount, out modeCount))
            return result;

        string primaryGdi = "";
        try { primaryGdi = Screen.PrimaryScreen?.DeviceName ?? ""; } catch { /* ignore */ }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < pathCount && i < paths.Length; i++)
        {
            var path = paths[i];
            if ((path.sourceInfo.statusFlags & NativeInterop.DISPLAYCONFIG_PATH_ACTIVE) == 0) continue;
            if (!path.targetInfo.targetAvailable) continue;

            var srcReq = new NativeInterop.DISPLAYCONFIG_SOURCE_DEVICE_NAME
            {
                header = new NativeInterop.DISPLAYCONFIG_DEVICE_INFO_HEADER
                {
                    type = NativeInterop.GET_SOURCE_NAME,
                    size = (uint)Marshal.SizeOf<NativeInterop.DISPLAYCONFIG_SOURCE_DEVICE_NAME>(),
                    adapterId = path.sourceInfo.adapterId,
                    id = path.sourceInfo.id,
                },
            };
            if (NativeInterop.DisplayConfigGetDeviceInfo(ref srcReq) != 0) continue;
            string gdiName = Clean(srcReq.viewGdiDeviceName);

            var tgtReq = new NativeInterop.DISPLAYCONFIG_TARGET_DEVICE_NAME
            {
                header = new NativeInterop.DISPLAYCONFIG_DEVICE_INFO_HEADER
                {
                    type = NativeInterop.GET_TARGET_NAME,
                    size = (uint)Marshal.SizeOf<NativeInterop.DISPLAYCONFIG_TARGET_DEVICE_NAME>(),
                    adapterId = path.targetInfo.adapterId,
                    id = path.targetInfo.id,
                },
                monitorFriendlyDeviceName = "",
                monitorDevicePath = "",
            };
            int targetNameErr = NativeInterop.DisplayConfigGetDeviceInfo(ref tgtReq);
            string friendlyRaw = targetNameErr == 0 ? Clean(tgtReq.monitorFriendlyDeviceName) : "";
            string devicePath = targetNameErr == 0 ? Clean(tgtReq.monitorDevicePath) : "";
            uint tech = targetNameErr == 0 && tgtReq.outputTechnology != 0 ? tgtReq.outputTechnology : path.targetInfo.outputTechnology;

            if (!TryFindModeInfo(modes, modeCount, path.sourceInfo.modeInfoIdx, 1, path.sourceInfo.adapterId, path.sourceInfo.id, out var sourceMode))
                sourceMode = default;
            if (!TryFindModeInfo(modes, modeCount, path.targetInfo.modeInfoIdx, 2, path.targetInfo.adapterId, path.targetInfo.id, out var targetMode))
                targetMode = default;

            int width = (int)sourceMode.modeInfo.sourceMode.width;
            int height = (int)sourceMode.modeInfo.sourceMode.height;
            var vsig = targetMode.modeInfo.targetMode.targetVideoSignalInfo;
            if (width <= 0) width = (int)vsig.activeSize.cx;
            if (height <= 0) height = (int)vsig.activeSize.cy;

            double refresh = Ratio(vsig.vSyncFreq);
            if (refresh <= 0) refresh = Ratio(path.targetInfo.refreshRate);
            double pixelClockMhz = vsig.pixelRate / 1_000_000.0;

            // Fall back to GDI for the current mode if QueryDisplayConfig gave an incomplete mode.
            var gdiCurrent = GetCurrentGdiMode(gdiName);
            if (width <= 0 && gdiCurrent != null) { width = gdiCurrent.PelsWidth; height = gdiCurrent.PelsHeight; }
            if (refresh <= 0 && gdiCurrent != null) refresh = gdiCurrent.RefreshHz;

            // Advanced colour info carries the current bits-per-colour and chroma encoding, plus HDR state.
            var acReq = new NativeInterop.DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO
            {
                header = new NativeInterop.DISPLAYCONFIG_DEVICE_INFO_HEADER
                {
                    type = NativeInterop.GET_ADVANCED_COLOR_INFO,
                    size = (uint)Marshal.SizeOf<NativeInterop.DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO>(),
                    adapterId = path.targetInfo.adapterId,
                    id = path.targetInfo.id,
                },
            };
            int acErr = NativeInterop.DisplayConfigGetDeviceInfo(ref acReq);

            byte[]? edidBytes = ReadEdid(devicePath);
            EdidInfo? edid = edidBytes != null ? EdidParser.Parse(edidBytes) : null;

            string friendly = friendlyRaw;
            if (friendly.Length == 0 || friendly.StartsWith("Generic PnP", StringComparison.OrdinalIgnoreCase) || friendly.Equals("Generic Monitor", StringComparison.OrdinalIgnoreCase))
            {
                if (!string.IsNullOrWhiteSpace(edid?.MonitorName)) friendly = edid!.MonitorName;
            }
            if (friendly.Length == 0) friendly = "Generic PnP Monitor";

            var monitor = new DisplayInfo
            {
                GdiDeviceName = gdiName,
                FriendlyName = friendly,
                ConnectorLabel = TechnologyLabel(tech),
                OutputTechnology = TechnologyName(tech),
                Family = FamilyOf(tech),
                IsPrimary = gdiName.Length > 0 && gdiName.Equals(primaryGdi, StringComparison.OrdinalIgnoreCase),
                CurrentWidth = Math.Max(0, width),
                CurrentHeight = Math.Max(0, height),
                CurrentRefreshHz = refresh,
                CurrentPixelClockMhz = pixelClockMhz,
                Edid = edid,
                HdrSupported = acErr == 0 && (acReq.value & 1u) != 0,
                HdrEnabled = acErr == 0 && (acReq.value & 2u) != 0,
                AdvancedColorInfoAvailable = acErr == 0,
                TargetAdapterId = path.targetInfo.adapterId,
                TargetId = path.targetInfo.id,
            };

            if (acErr == 0)
            {
                int bits = (int)acReq.bitsPerColorChannel;
                monitor.CurrentBitsPerColor = bits;
                monitor.CurrentColorIsKnown = bits > 0 || acReq.colorEncoding <= 4;
                string enc = acReq.colorEncoding switch
                {
                    0 => "RGB 4:4:4",
                    1 => "YCbCr 4:4:4",
                    2 => "YCbCr 4:2:2",
                    3 => "YCbCr 4:2:0",
                    4 => "Intensity",
                    _ => "unknown encoding",
                };
                monitor.CurrentChroma = acReq.colorEncoding switch
                {
                    0 or 1 => ChromaFormat.Rgb444,
                    2 => ChromaFormat.YCbCr422,
                    3 => ChromaFormat.YCbCr420,
                    _ => null,
                };
                monitor.CurrentColorText = bits > 0
                    ? $"{bits}-bit · {enc} · HDR {(monitor.HdrEnabled ? "on" : "off")}"
                    : $"{enc} · HDR {(monitor.HdrEnabled ? "on" : "off")}";
            }
            else
            {
                monitor.CurrentColorText = "Signal details unavailable on this Windows build";
            }

            string key = devicePath.Length > 0
                ? devicePath
                : $"{path.targetInfo.adapterId.LowPart:X8}:{path.targetInfo.adapterId.HighPart:X8}:{path.targetInfo.id}:{tech}";
            if (!seen.Add(key)) key += "#" + i;
            monitor.Key = key;

            var gdiModes = EnumerateModes(gdiName);
            if (monitor.CurrentWidth > 0 && monitor.CurrentRefreshHz > 0)
            {
                int hz = monitor.CurrentRefreshRounded;
                if (!gdiModes.Any(m => m.Width == monitor.CurrentWidth && m.Height == monitor.CurrentHeight && m.RefreshHz == hz))
                    gdiModes.Add(new MonitorMode(monitor.CurrentWidth, monitor.CurrentHeight, hz));
            }
            gdiModes = gdiModes.Distinct().OrderBy(m => m.Width).ThenBy(m => m.Height).ThenBy(m => m.RefreshHz).ToList();
            monitor.Modes = gdiModes;

            result.Add(monitor);
        }

        return result
            .OrderByDescending(m => m.IsPrimary)
            .ThenBy(m => m.GdiDeviceName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(m => m.FriendlyName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static bool TryQueryPaths(
        uint flags,
        out NativeInterop.DISPLAYCONFIG_PATH_INFO[] paths,
        out NativeInterop.DISPLAYCONFIG_MODE_INFO[] modes,
        out uint pathCount,
        out uint modeCount)
    {
        paths = [];
        modes = [];
        pathCount = 0;
        modeCount = 0;

        int err = NativeInterop.GetDisplayConfigBufferSizes(flags, out uint requestedPaths, out uint requestedModes);
        if (err != 0) return false;

        for (int attempt = 0; attempt < 6; attempt++)
        {
            var pathBuffer = new NativeInterop.DISPLAYCONFIG_PATH_INFO[Math.Max(1u, requestedPaths)];
            var modeBuffer = new NativeInterop.DISPLAYCONFIG_MODE_INFO[Math.Max(1u, requestedModes)];
            uint pc = requestedPaths, mc = requestedModes;
            err = NativeInterop.QueryDisplayConfig(flags, ref pc, pathBuffer, ref mc, modeBuffer, out _);
            if (err == (int)NativeInterop.ERROR_INSUFFICIENT_BUFFER)
            {
                err = NativeInterop.GetDisplayConfigBufferSizes(flags, out requestedPaths, out requestedModes);
                if (err != 0) return false;
                continue;
            }
            if (err != 0) return false;

            paths = pathBuffer;
            modes = modeBuffer;
            pathCount = Math.Min(pc, (uint)pathBuffer.Length);
            modeCount = Math.Min(mc, (uint)modeBuffer.Length);
            return true;
        }
        return false;
    }

    private static bool TryFindModeInfo(
        NativeInterop.DISPLAYCONFIG_MODE_INFO[] modes, uint count, uint index, uint expectedType,
        NativeInterop.LUID adapterId, uint id, out NativeInterop.DISPLAYCONFIG_MODE_INFO info)
    {
        info = default;
        uint limit = Math.Min(count, (uint)modes.Length);
        if (index < limit && modes[index].infoType == expectedType)
        {
            info = modes[index];
            return true;
        }
        for (uint i = 0; i < limit; i++)
        {
            var m = modes[i];
            if (m.infoType == expectedType && m.id == id && m.adapterId.LowPart == adapterId.LowPart && m.adapterId.HighPart == adapterId.HighPart)
            {
                info = m;
                return true;
            }
        }
        return false;
    }

    private static double Ratio(NativeInterop.DISPLAYCONFIG_RATIONAL r) =>
        r.Denominator == 0 ? 0 : (double)r.Numerator / r.Denominator;

    private static string Clean(string? value) => (value ?? "").Trim('\0', ' ', '\t', '\r', '\n');

    private static string TechnologyName(uint tech) => tech switch
    {
        0 => "VGA",
        1 => "S-Video",
        2 => "Composite video",
        3 => "Component video",
        4 => "DVI",
        5 => "HDMI",
        6 => "LVDS",
        8 => "D-Terminal",
        9 => "SDI",
        10 => "DisplayPort external",
        11 => "DisplayPort embedded",
        12 => "UDI external",
        13 => "UDI embedded",
        14 => "SDTV dongle",
        15 => "Miracast",
        16 => "Indirect wired",
        17 => "Indirect virtual",
        18 => "DisplayPort over USB-C",
        19 => "Internal",
        0xFFFFFFFF => "Other",
        _ => "Unknown",
    };

    private static string TechnologyLabel(uint tech) => tech switch
    {
        0 => "VGA",
        1 => "S-Video",
        2 => "Composite",
        3 => "Component",
        4 => "DVI",
        5 => "HDMI",
        6 => "LVDS",
        8 => "D-Terminal",
        9 => "SDI",
        10 or 11 => "DisplayPort",
        12 or 13 => "UDI",
        14 => "SDTV dongle",
        15 => "Miracast",
        16 => "Indirect wired",
        17 => "Indirect virtual",
        18 => "USB-C DisplayPort",
        19 => "Internal",
        0xFFFFFFFF => "Other",
        _ => "Unknown connector",
    };

    private static LinkFamily FamilyOf(uint tech) => tech switch
    {
        5 => LinkFamily.Hdmi,
        10 or 11 => LinkFamily.DisplayPort,
        18 => LinkFamily.UsbC,
        19 => LinkFamily.Internal,
        4 => LinkFamily.Dvi,
        _ => LinkFamily.Other,
    };

    // ---- EDID from the registry ---------------------------------------------------------------

    private static byte[]? ReadEdid(string monitorDevicePath)
    {
        if (string.IsNullOrWhiteSpace(monitorDevicePath)) return null;
        try
        {
            // \\?\DISPLAY#DEL4098#5&2b3...&0&UID4352#{guid}
            string[] parts = monitorDevicePath.Split('#', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 3)
            {
                string hw = parts[1];
                string inst = parts[2];
                using var key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Enum\DISPLAY\{hw}\{inst}\Device Parameters");
                if (key?.GetValue("EDID") is byte[] { Length: >= 128 } bytes) return bytes;
            }

            // Fallback: search installed display instances for an instance id contained in the device path.
            using var displayKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\DISPLAY");
            if (displayKey != null)
            {
                foreach (string hw in displayKey.GetSubKeyNames())
                {
                    using var hwKey = displayKey.OpenSubKey(hw);
                    if (hwKey == null) continue;
                    foreach (string inst in hwKey.GetSubKeyNames())
                    {
                        if (monitorDevicePath.IndexOf(inst, StringComparison.OrdinalIgnoreCase) < 0) continue;
                        using var k = hwKey.OpenSubKey(inst + @"\Device Parameters");
                        if (k?.GetValue("EDID") is byte[] { Length: >= 128 } b) return b;
                    }
                }
            }
        }
        catch
        {
            // EDID is a nice-to-have; a locked-down registry just means fewer details.
        }
        return null;
    }

    // ---- GDI mode enumeration / apply ---------------------------------------------------------

    private static NativeInterop.DEVMODE NewDevMode(string deviceName = "") => new()
    {
        dmDeviceName = deviceName ?? "",
        dmFormName = "",
        dmSize = (short)Marshal.SizeOf<NativeInterop.DEVMODE>(),
    };

    private sealed record GdiMode(int PelsWidth, int PelsHeight, int RefreshHz);

    private static GdiMode? GetCurrentGdiMode(string gdiDeviceName)
    {
        if (string.IsNullOrWhiteSpace(gdiDeviceName)) return null;
        var dm = NewDevMode(gdiDeviceName);
        if (!NativeInterop.EnumDisplaySettingsEx(gdiDeviceName, NativeInterop.ENUM_CURRENT_SETTINGS, ref dm, 0)) return null;
        return new GdiMode(dm.dmPelsWidth, dm.dmPelsHeight, dm.dmDisplayFrequency);
    }

    public static List<MonitorMode> EnumerateModes(string gdiDeviceName)
    {
        var set = new HashSet<(int W, int H, int Hz)>();
        if (string.IsNullOrWhiteSpace(gdiDeviceName)) return [];

        for (int i = 0; i < 4000; i++)
        {
            var dm = NewDevMode(gdiDeviceName);
            if (!NativeInterop.EnumDisplaySettingsEx(gdiDeviceName, i, ref dm, 0)) break;
            if (dm.dmBitsPerPel != 32) continue;
            if (dm.dmPelsWidth < 320 || dm.dmPelsHeight < 200) continue;
            if (dm.dmDisplayFrequency < 1 || dm.dmDisplayFrequency > 1000) continue;
            set.Add((dm.dmPelsWidth, dm.dmPelsHeight, dm.dmDisplayFrequency));
        }

        var cur = GetCurrentGdiMode(gdiDeviceName);
        if (cur != null && cur.PelsWidth >= 320 && cur.PelsHeight >= 200 && cur.RefreshHz >= 1 && cur.RefreshHz <= 1000)
            set.Add((cur.PelsWidth, cur.PelsHeight, cur.RefreshHz));

        return set.OrderBy(x => x.W).ThenBy(x => x.H).ThenBy(x => x.Hz)
                  .Select(x => new MonitorMode(x.W, x.H, x.Hz))
                  .ToList();
    }

    public static ApplyModeResult ApplyMode(DisplayInfo monitor, int width, int height, int hz)
    {
        if (string.IsNullOrWhiteSpace(monitor.GdiDeviceName))
            return new ApplyModeResult(false, NativeInterop.DISP_CHANGE_FAILED, "Windows did not report a GDI device name for this monitor.");

        NativeInterop.DEVMODE Make()
        {
            var dm = NewDevMode(monitor.GdiDeviceName);
            dm.dmFields = NativeInterop.DM_PELSWIDTH | NativeInterop.DM_PELSHEIGHT | NativeInterop.DM_DISPLAYFREQUENCY | NativeInterop.DM_BITSPERPEL;
            dm.dmBitsPerPel = 32;
            dm.dmPelsWidth = width;
            dm.dmPelsHeight = height;
            dm.dmDisplayFrequency = hz;
            return dm;
        }

        // CDS_TEST validates the mode without touching the desktop.
        var test = Make();
        int testResult = NativeInterop.ChangeDisplaySettingsEx(monitor.GdiDeviceName, ref test, IntPtr.Zero, NativeInterop.CDS_TEST, IntPtr.Zero);
        if (testResult != NativeInterop.DISP_CHANGE_SUCCESSFUL && testResult != NativeInterop.DISP_CHANGE_RESTART)
            return new ApplyModeResult(false, testResult, DescribeChangeResult(testResult, width, height, hz));

        var apply = Make();
        int result = NativeInterop.ChangeDisplaySettingsEx(monitor.GdiDeviceName, ref apply, IntPtr.Zero, NativeInterop.CDS_UPDATEREGISTRY, IntPtr.Zero);
        if (result == NativeInterop.DISP_CHANGE_SUCCESSFUL)
            return new ApplyModeResult(true, result, $"Applied {width}×{height} @ {hz} Hz.");
        if (result == NativeInterop.DISP_CHANGE_RESTART)
            return new ApplyModeResult(true, result, $"Windows accepted {width}×{height} @ {hz} Hz but wants a restart or sign-out to finish.", true);
        return new ApplyModeResult(false, result, DescribeChangeResult(result, width, height, hz));
    }

    private static string DescribeChangeResult(int code, int width, int height, int hz) => code switch
    {
        NativeInterop.DISP_CHANGE_BADMODE =>
            $"Windows rejected {width}×{height} @ {hz} Hz (bad mode). It is not in this monitor's mode list — create a custom resolution/timing in your GPU control panel first, or pick a detected refresh.",
        NativeInterop.DISP_CHANGE_RESTART =>
            $"Windows accepted {width}×{height} @ {hz} Hz but requires a restart or sign-out to finish.",
        NativeInterop.DISP_CHANGE_FAILED =>
            "The graphics driver failed to apply the mode.",
        NativeInterop.DISP_CHANGE_NOTUPDATED =>
            "Windows could not update the registry with the new mode.",
        NativeInterop.DISP_CHANGE_BADFLAGS =>
            "The display change request used invalid flags.",
        NativeInterop.DISP_CHANGE_BADPARAM =>
            "The display mode parameters are invalid.",
        NativeInterop.DISP_CHANGE_BADDUALVIEW =>
            "The mode cannot be applied while displays are in dual-view mode.",
        _ => $"Windows could not apply the mode (code {code}).",
    };

    // ---- HDR / advanced colour toggle ---------------------------------------------------------

    public static HdrChangeResult SetHdr(DisplayInfo monitor, bool enable)
    {
        if (!monitor.AdvancedColorInfoAvailable)
            return new HdrChangeResult(false, -1, "This Windows build did not report advanced colour info for this display.");
        if (!monitor.HdrSupported)
            return new HdrChangeResult(false, -1, "Windows reports that this display does not support HDR.");

        var req = new NativeInterop.DISPLAYCONFIG_SET_ADVANCED_COLOR_STATE
        {
            header = new NativeInterop.DISPLAYCONFIG_DEVICE_INFO_HEADER
            {
                type = NativeInterop.SET_ADVANCED_COLOR_STATE,
                size = (uint)Marshal.SizeOf<NativeInterop.DISPLAYCONFIG_SET_ADVANCED_COLOR_STATE>(),
                adapterId = monitor.TargetAdapterId,
                id = monitor.TargetId,
            },
            value = enable ? 1u : 0u,
        };

        int rc = NativeInterop.DisplayConfigSetDeviceInfo(ref req);
        if (rc != 0)
            return new HdrChangeResult(false, rc, $"Windows rejected the HDR request (error {rc}). Toggle HDR in Settings → System → Display, or press Win+Alt+B.");

        // Win11 24H2+ can accept the call and silently ignore an enable request, so verify the state.
        Thread.Sleep(450);
        var after = GetMonitors().FirstOrDefault(m => m.Key.Equals(monitor.Key, StringComparison.OrdinalIgnoreCase));
        if (after == null)
            return new HdrChangeResult(true, 0, "HDR change sent; the display layout changed while applying it.");
        if (after.HdrEnabled == enable)
            return new HdrChangeResult(true, 0, enable ? "HDR is now on." : "HDR is now off.");
        return new HdrChangeResult(false, 0,
            $"Windows accepted the request but HDR is still {(after.HdrEnabled ? "on" : "off")}. On newer Windows 11 builds the API can silently fail — toggle HDR in Settings → System → Display (or press Win+Alt+B).");
    }

    // ---- GPU control panel / Windows settings --------------------------------------------------

    public static GpuInfo DetectGpu()
    {
        var found = new List<GpuInfo>();
        try
        {
            using var cls = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
            if (cls != null)
            {
                foreach (string sub in cls.GetSubKeyNames().Where(s => s.Length == 4 && s.All(char.IsDigit)).OrderBy(s => s))
                {
                    using var k = cls.OpenSubKey(sub);
                    if (k == null) continue;
                    string desc = (k.GetValue("DriverDesc") as string ?? "").Trim();
                    string prov = (k.GetValue("ProviderName") as string ?? "").Trim();
                    if (desc.Length == 0) continue;
                    found.Add(new GpuInfo(VendorOf(desc + " " + prov), desc, prov));
                }
            }
        }
        catch { /* registry fallback below */ }

        return found.FirstOrDefault(g => g.Vendor == "NVIDIA")
            ?? found.FirstOrDefault(g => g.Vendor == "AMD")
            ?? found.FirstOrDefault(g => g.Vendor == "Intel")
            ?? found.FirstOrDefault(g => g.Vendor != "Unknown")
            ?? found.FirstOrDefault()
            ?? new GpuInfo("Unknown", "", "");
    }

    private static string VendorOf(string text)
    {
        if (text.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase)) return "NVIDIA";
        if (text.Contains("Advanced Micro Devices", StringComparison.OrdinalIgnoreCase) || text.Contains("AMD", StringComparison.OrdinalIgnoreCase) || text.Contains("Radeon", StringComparison.OrdinalIgnoreCase)) return "AMD";
        if (text.Contains("Intel", StringComparison.OrdinalIgnoreCase)) return "Intel";
        return "Unknown";
    }

    /// <summary>Opens the vendor's control panel when it can be found, otherwise Windows advanced display settings.</summary>
    public static string OpenGpuControlPanel()
    {
        var gpu = DetectGpu();
        string[] candidates = gpu.Vendor switch
        {
            "NVIDIA" =>
            [
                @"C:\Program Files\NVIDIA Corporation\NVIDIA App\CEF\NVIDIA App.exe",
                @"C:\Program Files\NVIDIA Corporation\NVIDIA App\NVIDIA App.exe",
                @"C:\Program Files\NVIDIA Corporation\Control Panel Client\nvcplui.exe",
                "nvcplui.exe",
            ],
            "AMD" =>
            [
                @"C:\Program Files\AMD\CNext\CNext\RadeonSoftware.exe",
                @"C:\Program Files\AMD\CNext\CNext\RadeonSoftware.exe",
                "RadeonSoftware.exe",
            ],
            "Intel" =>
            [
                @"C:\Windows\System32\igfxCPL.cpl",
                "igfxEM.exe",
                "IntelGraphicsCommandCenter.exe",
            ],
            _ => [],
        };

        foreach (string candidate in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                if (Path.IsPathRooted(candidate) && !File.Exists(candidate)) continue;
                Process.Start(new ProcessStartInfo(candidate) { UseShellExecute = true });
                return gpu.Vendor switch
                {
                    "NVIDIA" => "NVIDIA App / Control Panel",
                    "AMD" => "AMD Software: Adrenalin Edition",
                    "Intel" => "Intel Graphics Command Center",
                    _ => "GPU control panel",
                };
            }
            catch { /* try the next candidate */ }
        }

        OpenWindowsDisplaySettings();
        return "Windows advanced display settings";
    }

    public static void OpenWindowsDisplaySettings()
    {
        try
        {
            Process.Start(new ProcessStartInfo("ms-settings:display-advanced") { UseShellExecute = true });
        }
        catch
        {
            try { Process.Start(new ProcessStartInfo("ms-settings:display") { UseShellExecute = true }); } catch { /* ignore */ }
        }
    }
}
