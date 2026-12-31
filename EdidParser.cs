using System.Text;

namespace DisplayBudget;

/// <summary>
/// Small, defensive EDID 1.x parser: identity, preferred detailed timing, range limits, panel size,
/// interface type and the CTA-861 capabilities that matter for the calculator (HDR10 / HLG, chroma, HDMI VSDB).
/// </summary>
public static class EdidParser
{
    private static readonly Dictionary<string, string> KnownManufacturers = new(StringComparer.OrdinalIgnoreCase)
    {
        ["DEL"] = "Dell",
        ["GSM"] = "LG",
        ["SAM"] = "Samsung",
        ["AUS"] = "ASUS",
        ["ACR"] = "Acer",
        ["BNQ"] = "BenQ",
        ["HWP"] = "HP",
        ["MSI"] = "MSI",
        ["GBT"] = "Gigabyte",
        ["AOC"] = "AOC",
        ["PHC"] = "Philips",
        ["ENC"] = "Eizo",
        ["IVM"] = "iiyama",
        ["LEN"] = "Lenovo",
        ["VSC"] = "ViewSonic",
        ["GIG"] = "Gigabyte",
        ["INP"] = "InnoLux",
        ["CMN"] = "Chi Mei / Innolux",
        ["BOE"] = "BOE",
        ["LGD"] = "LG Display",
        ["AUO"] = "AU Optronics",
        ["SHP"] = "Sharp",
        ["PAN"] = "Panasonic",
        ["SNY"] = "Sony",
        ["TCL"] = "TCL",
        ["HKC"] = "HKC",
        ["KTC"] = "KTC",
        ["TXN"] = "Tianma",
        ["CSO"] = "CSOT",
    };

    public static EdidInfo? Parse(byte[] data)
    {
        if (data.Length < 128) return null;
        if (data[0] != 0x00 || data[1] != 0xFF || data[2] != 0xFF || data[3] != 0xFF || data[4] != 0xFF || data[5] != 0xFF || data[6] != 0xFF || data[7] != 0x00)
            return null;

        var info = new EdidInfo();

        int mfg = (data[8] << 8) | data[9];
        info.ManufacturerCode = DecodeMfg(mfg);
        info.ManufacturerName = KnownManufacturers.TryGetValue(info.ManufacturerCode, out var known) ? known : info.ManufacturerCode;
        info.ProductCode = data[10] | (data[11] << 8);
        info.Week = data[16];
        info.Year = 1990 + data[17];
        info.SerialNumber = "";

        bool digital = (data[20] & 0x80) != 0;
        info.IsDigital = digital;
        if (digital)
        {
            int depth = (data[20] >> 4) & 0x07;
            info.SignalBitDepth = depth switch
            {
                1 => 6,
                2 => 8,
                3 => 10,
                4 => 12,
                5 => 14,
                6 => 16,
                _ => null,
            };
            int iface = data[20] & 0x0F;
            info.InputInterface = iface switch
            {
                1 => "DVI",
                2 => "HDMI-a",
                3 => "HDMI-b",
                4 => "MDDI",
                5 => "DisplayPort",
                _ => "Digital",
            };
        }
        else
        {
            info.InputInterface = "Analog";
        }

        int wcm = data[21], hcm = data[22];
        if (wcm > 0) info.WidthCm = wcm;
        if (hcm > 0) info.HeightCm = hcm;
        if (wcm > 0 && hcm > 0) info.DiagonalInches = Math.Sqrt(wcm * wcm + hcm * hcm) / 2.54;

        for (int i = 0; i < 4; i++)
            ParseDescriptor(data, 54 + i * 18, info);

        int extensions = data[126];
        for (int e = 1; e <= extensions; e++)
        {
            int off = e * 128;
            if (off + 128 > data.Length) break;
            if (data[off] != 0x02) continue; // CTA-861 extension
            info.CtaPresent = true;
            ParseCta861(data, off, info);
        }

        return info;
    }

    private static string DecodeMfg(int value)
    {
        var chars = new char[3];
        chars[0] = (char)('A' + ((value >> 10) & 0x1F) - 1);
        chars[1] = (char)('A' + ((value >> 5) & 0x1F) - 1);
        chars[2] = (char)('A' + (value & 0x1F) - 1);
        return new string(chars);
    }

    private static void ParseDescriptor(byte[] d, int o, EdidInfo info)
    {
        if (o + 18 > d.Length) return;

        if (d[o] == 0 && d[o + 1] == 0)
        {
            // Monitor descriptor (18 bytes), tag in byte 3.
            int tag = d[o + 3];
            switch (tag)
            {
                case 0xFC:
                {
                    string name = ReadAscii(d, o + 5, 13);
                    if (name.Length > 0) info.MonitorName = name;
                    break;
                }
                case 0xFF:
                {
                    string serial = ReadAscii(d, o + 5, 13);
                    if (serial.Length > 0) info.SerialNumber = serial;
                    break;
                }
                case 0xFD:
                {
                    // Display range limits, tag 0xFD; byte 4 == 0 means the classic vertical/horizontal/pclk form.
                    if (d[o + 4] == 0)
                    {
                        int minV = d[o + 5], maxV = d[o + 6], minH = d[o + 7], maxH = d[o + 8], maxPclk = d[o + 9] * 10;
                        if (minV > 0 && maxV >= minV && minH > 0 && maxH >= minH)
                        {
                            info.HasRangeLimits = true;
                            info.MinVerticalHz = minV;
                            info.MaxVerticalHz = maxV;
                            info.MinHorizontalKHz = minH;
                            info.MaxHorizontalKHz = maxH;
                            info.MaxPixelClockMhz = maxPclk;
                        }
                    }
                    break;
                }
            }
            return;
        }

        var timing = ParseDetailedTiming(d, o);
        if (timing != null && info.PreferredTiming == null)
            info.PreferredTiming = timing;
    }

    private static EdidTiming? ParseDetailedTiming(byte[] d, int o)
    {
        if (o + 18 > d.Length) return null;
        int pclkRaw = d[o] | (d[o + 1] << 8); // 10 kHz units
        if (pclkRaw == 0) return null;
        double pclkMhz = pclkRaw / 100.0;

        int hActive = d[o + 2] | ((d[o + 4] & 0xF0) << 4);
        int hBlank = d[o + 3] | ((d[o + 4] & 0x0F) << 8);
        int vActive = d[o + 5] | ((d[o + 7] & 0xF0) << 4);
        int vBlank = d[o + 6] | ((d[o + 7] & 0x0F) << 8);
        int hTotal = hActive + hBlank;
        int vTotal = vActive + vBlank;
        if (hActive <= 0 || vActive <= 0 || hTotal <= 0 || vTotal <= 0) return null;

        bool interlaced = (d[o + 17] & 0x80) != 0;
        double refresh = pclkMhz * 1_000_000.0 / ((double)hTotal * vTotal);
        return new EdidTiming
        {
            Width = hActive,
            Height = vActive,
            RefreshHz = Math.Max(1, (int)Math.Round(refresh)),
            PixelClockMhz = pclkMhz,
            Interlaced = interlaced,
        };
    }

    private static string ReadAscii(byte[] d, int off, int len)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < len && off + i < d.Length; i++)
        {
            byte b = d[off + i];
            if (b == 0x0A || b == 0x00) break;
            if (b >= 0x20 && b <= 0x7E) sb.Append((char)b);
        }
        return sb.ToString().Trim();
    }

    private static void ParseCta861(byte[] d, int off, EdidInfo info)
    {
        int dtdOffset = d[off + 2];
        int flags = d[off + 3];
        info.YCbCr444Supported = (flags & 0x20) != 0;
        info.YCbCr422Supported = (flags & 0x10) != 0;

        int end = dtdOffset >= 4 && dtdOffset <= 127 ? off + dtdOffset : off + 128;
        if (end > off + 128) end = off + 128;

        int p = off + 4;
        while (p < end)
        {
            int header = d[p++];
            int tag = header >> 5;
            int len = header & 0x1F;
            if (len == 0 || p + len > end) { if (len == 0) continue; break; }

            if (tag == 3 && len >= 5) // vendor-specific data block
            {
                int oui = d[p] | (d[p + 1] << 8) | (d[p + 2] << 16);
                if (oui == 0x000C03) // HDMI Licensing VSDB
                {
                    if (len >= 7)
                    {
                        int maxTmds = d[p + 5] * 5; // 5 MHz units -> max TMDS character rate
                        if (maxTmds > 0) info.MaxTmdsCharRateMhz = maxTmds;
                    }
                }
                else if (oui == 0xC45DD8) // HDMI Forum VSDB
                {
                    info.HdmiForumVsdbPresent = true;
                }
            }
            else if (tag == 7 && len >= 2) // extended tag
            {
                int ext = d[p];
                if (ext == 0x06 && len >= 2) // HDR Static Metadata Data Block
                {
                    int eotf = d[p + 1];
                    info.Hdr10Supported = (eotf & 0x04) != 0; // SMPTE ST 2084 (PQ)
                    info.HlgSupported = (eotf & 0x08) != 0;  // Hybrid Log-Gamma
                }
                else if (ext == 0x0E || ext == 0x0F) // YCbCr 4:2:0 Video / Capability Map
                {
                    info.YCbCr420Supported = true;
                }
            }
            p += len;
        }
    }
}
