# DisplayBudget

**DisplayPort / HDMI link-budget calculator and picture-quality planner for Windows.**

DisplayBudget inspects the displays Windows reports, shows the live signal and connector, models whether a resolution / refresh / colour combination fits a DisplayPort or HDMI link, and searches your monitor's detected refresh rates for the best picture that fits. It can switch resolution and refresh through Windows without administrator rights, toggle HDR on a best-effort basis, and produce the exact checklist for the bits-per-colour, chroma and DSC settings that only the GPU control panel can change.

**DSC is never assumed.** Windows and EDID cannot tell the app whether your monitor supports Display Stream Compression, so every budget starts uncompressed (`No DSC` checked). DSC is only used if you explicitly uncheck `No DSC` for that monitor, and every DSC result is then labelled **ASSUMED**.

![DisplayBudget main window](docs/screenshot-main.png)

## Run it

Run **`dist\DisplayBudget.exe`** once you have built it. It is a self-contained win-x64 single file: no installer, no .NET runtime install and no admin prompt. Windows 10 (2004 or later) or Windows 11 is recommended.

Compiled binaries are intentionally not committed to this repository (`bin/`, `obj/` and `dist/` are ignored). Build the single file with the `dotnet publish` command under [Build from source](#build-from-source); it lands at `dist\DisplayBudget.exe`.

Settings are stored in `%LOCALAPPDATA%\DisplayBudget\settings.json` (last link per monitor, explicit DSC opt-in per monitor, optimizer priority, DSC ratio and audio overhead). Delete that file to reset preferences; monitors not listed in the DSC opt-in set are always budgeted uncompressed.

## What is in the window

| Area | What it does |
| --- | --- |
| **Monitor Inspector** (left) | Detected monitor name, connector and link family, live resolution / refresh / pixel clock, live bpc and chroma, HDR state with an on/off button, EDID details (panel size, input, max pixel clock, refresh range, chroma and HDR support, preferred timing), and the driver's detected mode list. Click a mode in the list to load it into the calculator. |
| **Design a mode** | Pick a link standard, resolution, refresh (or type a **Custom Hz**), colour depth (8 / 10 / 12-bit), chroma (RGB 4:4:4, YCbCr 4:2:2, 4:2:0), timing model (CVT-RBv2, CVT-RB v1, custom pixel clock), audio overhead (0–10 Mbps) and the **No DSC** toggle (checked by default). The DSC ratio (3.0 down to 2.0:1) is enabled only if you uncheck No DSC on a link that can carry DSC. |
| **Link budget** | Live budget bar showing the percentage of the selected link's payload used, plus pixel clock, raw video (+ audio), payload after DSC and headroom / overage. Status is **FITS UNCOMPRESSED**, **OVER BUDGET**, or **FITS WITH DSC 3.0:1 (ASSUMED)** when you opted into DSC. |
| **Find Max Quality** | Optimizer with a **Color accuracy first / Max refresh first** switch. It tests every detected refresh rate for the chosen resolution plus any Custom Hz you typed, keeps the best fit (uncompressed unless you opted into DSC), flags custom timings and lists up to three other trade-offs. Click a trade-off to make it the active pick for Apply / Copy; click it again to return to the recommendation. |

Buttons along the bottom of the optimizer card:

- **Apply this mode** – switches Windows to the chosen resolution and refresh with `ChangeDisplaySettingsEx` (validated first with `CDS_TEST`). A refresh that is not in the detected mode list is flagged **CUSTOM TIMING · GPU PANEL NEEDED**; Apply explains this and offers to open the GPU panel instead.
- **Copy GPU settings** – copies a checklist with the exact bpc, chroma format, DSC state/ratio, timing and budget numbers to select in NVIDIA App / AMD Software / Intel Graphics Command Center.
- **GPU control panel** – opens the vendor panel when it can be found, otherwise Windows advanced display settings.
- **Windows display settings** – opens Settings → System → Display → Advanced display.
- **HDR button** (in the inspector) – calls `DisplayConfigSetDeviceInfo(SET_ADVANCED_COLOR_STATE)` and reads the state back. If Windows ignores the request, DisplayBudget says so and offers the Settings fallback.

Keyboard: **F5** rescans, **F1** opens the built-in explanation, **Esc / Enter** closes it. The **How it works** button opens [this page](docs/help.png) with the formulas and limitations.

![Find Max Quality result with No DSC, the default](docs/screenshot-found.png)

## Link standards

| Standard | Raw Gbps | Payload Gbps used for the budget | Encoding | Link can carry DSC |
| --- | ---: | ---: | --- | --- |
| HDMI 1.4 | 10.20 | 8.16 | TMDS 8b/10b | No |
| HDMI 2.0 | 18.00 | 14.40 | TMDS 8b/10b | No |
| HDMI 2.1 (FRL) | 48.00 | 42.60 | FRL 16b/18b | Yes |
| HDMI 2.2 (Ultra96) | 96.00 | 85.25 | FRL 16b/18b | Yes |
| DisplayPort 1.2 (HBR2) | 21.60 | 17.28 | 8b/10b | No |
| DisplayPort 1.4 (HBR3) | 32.40 | 25.92 | 8b/10b | Yes |
| DisplayPort 2.1 (UHBR10) | 40.00 | 38.69 | 128b/132b | Yes |
| DisplayPort 2.1 (UHBR13.5) | 54.00 | 52.22 | 128b/132b | Yes |
| DisplayPort 2.1 (UHBR20) | 80.00 | 77.37 | 128b/132b | Yes |

The connector family only filters the list: HDMI connectors offer the HDMI rates, DisplayPort / USB-C / internal connectors offer the DisplayPort rates. Windows does **not** report the trained link rate, so the default is a starting point (DisplayPort 1.4 for DP-family, HDMI 2.0 for HDMI-family). Confirm the actual mode in the GPU panel or monitor OSD.

The DSC column is a capability of the **link standard**, not of your monitor. A DisplayPort 1.4 link can carry DSC, but plenty of monitors on the end of it cannot decode it. DisplayBudget therefore leaves DSC off unless you explicitly allow it for that monitor; when allowed, every DSC budget and recommendation is marked **ASSUMED** and the GPU checklist warns you to enable DSC only if the monitor supports it.

## The calculation

- **1 Gbps = 10^9 bit/s.** Blanking is already part of the pixel clock.
- **Bits per pixel:** RGB / YCbCr 4:4:4 = 3 × bpc; YCbCr 4:2:2 = 2 × bpc; YCbCr 4:2:0 = 1.5 × bpc.
- **Video Gbps** = pixel clock (MHz) × bits per pixel ÷ 1000.
- **Uncompressed required** = video + audio. Audio is added after DSC, never compressed.
- **With DSC allowed (opt-in):** compressed video = video ÷ chosen ratio; compressed required = compressed video + audio.
- DSC is only used when the uncompressed signal does **not** fit. A mode that fits uncompressed reports `FitsUncompressed` even when DSC is allowed. With the default `No DSC` on, compressed numbers are never used for a fit.

### Timing models

- **CVT-RBv2** (default) – horizontal total = width + 80; vertical blanking is at least 460 µs and at least 9 lines; pixel clock rounded down to the nearest 0.001 MHz.
  - `hPeriod = (1,000,000 ÷ Hz − 460) ÷ height` (µs)
  - `vBlank = max(floor(460 ÷ hPeriod) + 1, 9)`, `vTotal = height + vBlank`, `hTotal = width + 80`
  - `pixel clock = Hz × vTotal × hTotal` (MHz, rounded down to 0.001)
- **CVT-RB v1** – horizontal total = width + 160, larger aspect-dependent vertical blank, pixel clock rounded down to the nearest 0.25 MHz. Heavier than RBv2; meant for older sinks.
- **Custom pixel clock** – the pixel clock you enter is used verbatim. The implied overhead over active pixels is reported. The optimizer always searches with CVT-RBv2 because an arbitrary clock cannot be searched.

Examples produced by the model (CVT-RBv2): 2560 × 1440 @ 240 Hz = 1025.798 MHz pixel clock, 2640 × 1619 totals, 30.774 Gbps at 10-bit RGB; 3840 × 2160 @ 60 Hz = 522.614 MHz, 3920 × 2222 totals, 15.678 Gbps at 10-bit RGB.

## Find Max Quality rules

- Resolution, timing model (RBv2 when the design uses a custom pixel clock), audio, link and DSC settings stay fixed.
- **No DSC is on by default**, because monitor DSC support cannot be detected. In that state the optimizer only accepts modes that fit uncompressed. If you uncheck No DSC, DSC results are labelled **ASSUMED** and should be verified in the GPU panel.
- Refresh candidates are every refresh detected for the chosen resolution **plus** any Custom Hz you typed. The optimizer never invents a refresh above the list.
- **Color accuracy first:** protect 10-bit RGB 4:4:4 above everything. Pick the highest fitting refresh in the best tier that fits; only if nothing fits drop through:
  `10-bit 4:4:4 → 10-bit 4:2:2 → 10-bit 4:2:0 → 8-bit 4:4:4 → 8-bit 4:2:2 → 8-bit 4:2:0`.
  With **No DSC** on (the default), this is the highest *uncompressed* refresh that keeps 10-bit RGB intact.
- **Max refresh first:** pick the highest refresh that fits in any format, then the best colour at that refresh (bit depth first, then 4:4:4 > 4:2:2 > 4:2:0). For example, 10-bit 4:2:2 beats 8-bit RGB 4:4:4 at the same refresh when both fit.
- **Other trade-offs:** up to three distinct alternatives are generated from the opposite priority and/or with DSC disabled. Each is a full pick that fits.
- **Custom timing flag:** if the winning refresh is not in the detected mode list, the result is flagged and its note starts with “Not in the detected mode list — needs a custom timing.” Windows cannot apply such a refresh directly.
- **Link ceiling:** a theoretical integer refresh ceiling for the winning format (binary search 1–1000 Hz with CVT-RBv2 and no mode-list limit). It is context, not a mode you can necessarily select.

![Custom timing example](docs/screenshot-custom.png)

Only if you explicitly uncheck `No DSC` for a monitor that supports DSC will the optimizer use compression. Every DSC budget, result and alternative is then marked **ASSUMED**:

![Opt-in DSC result, labelled ASSUMED](docs/screenshot-dsc.png)

## How to check whether your monitor supports DSC

Neither Windows nor EDID reliably reports monitor DSC support, so DisplayBudget cannot detect it. Use the **Check DSC** button next to the `No DSC` toggle (it opens the built-in guide at this section), or work through these checks:

1. **Monitor specification / manual.** Search for “Display Stream Compression”, “DSC” or “DSC 1.2a”. Read the footnotes for the exact resolution, refresh and colour depth: many monitors list the same input twice, for example 144 Hz without DSC and 240 Hz with DSC (DisplayPort only). Support can differ between DisplayPort and HDMI, between inputs, and between firmware versions.
2. **Monitor OSD.** Look under System, DisplayPort/HDMI or Display settings for DSC, Display Stream Compression, DP version, or an information page showing the current link rate. Some monitors show `DSC: On/Off`; many do not expose it at all, so a missing menu item is not proof of anything.
3. **GPU control panel.** In the NVIDIA App / NVIDIA Control Panel, AMD Software or Intel Graphics Command Center, look in the display information / change-resolution pages (labels vary by vendor and driver). Look for a DSC / Display Stream Compression entry, or try to select your target resolution, refresh and 10-bit RGB. If the panel only offers 8-bit RGB or 4:2:2 at that refresh, DSC is not active.
4. **Cross-check against the uncompressed link ceiling.** Leave `No DSC` checked (the default) and read the budget. Example: 2560 × 1440 at 240 Hz with 10-bit RGB needs about **30.77 Gbps**, while DisplayPort 1.4 HBR3 carries **25.92 Gbps** — impossible uncompressed. If the GPU panel still offers 240 Hz at 10-bit RGB over DisplayPort 1.4, compression must be active. If it only offers 240 Hz at 8-bit RGB (about 24.6 Gbps) or 10-bit 4:2:2 (about 20.5 Gbps), that is consistent with a non-DSC monitor.
5. **Read back the live signal.** After changing the GPU panel, press **Rescan**. The Monitor Inspector's live colour line shows the bit depth and chroma Windows actually negotiated. A stable 10-bit RGB signal above the uncompressed ceiling strongly suggests DSC is active. Windows Settings → Display → Advanced display shows bit depth / colour format, but never DSC itself.
6. **Check the path.** Use a native DisplayPort or HDMI port where possible; docks, adapters and KVM switches can block DSC. Some monitors need `DP 1.4` or `DSC` enabled in the OSD first.

Unchecking `No DSC` in DisplayBudget only changes what the calculator assumes — it does not enable DSC or make the monitor support it. If you cannot confirm support, leave it checked and use an uncompressed option.

![How to check DSC support in the built-in guide](docs/help-dsc.png)

## What Windows can and cannot apply

- **Apply this mode:** resolution and refresh only, via `ChangeDisplaySettingsEx` with `CDS_TEST` first and `CDS_UPDATEREGISTRY` for the real change. No admin rights. The live signal is re-read afterwards.
- **Bits per colour, chroma format and DSC are driver-level settings.** Standard Windows display APIs do not let an app force them, and they do not report whether the monitor supports DSC. DisplayBudget always shows the exact values and copies a step-by-step checklist for the vendor control panel. Never assume Windows applying a resolution also applied the colour format you designed for — after changing the GPU panel, press **Rescan** and check the Monitor Inspector's live colour line. If Apply lands on a higher refresh at a lower colour depth (for example 240 Hz 8-bit RGB instead of 10-bit RGB), the live signal line shows what Windows actually negotiated.
- **HDR:** best-effort `DisplayConfigSetDeviceInfo` with read-back verification. Windows 11 builds may accept the call but not change the state; the app detects that and offers Settings. Enabling HDR can also change the active bit depth.
- **Custom refresh** (for example 180 Hz on a panel whose driver only reports 144 and 240 Hz): Windows can only switch to modes the driver reports. Create a custom timing/resolution in the GPU control panel first, then Rescan.

## Command line

The same executable doubles as a console tool. It attaches to the parent console, so output appears in the terminal you launched it from. If your shell returns before output finishes (common for GUI-subsystem binaries), pipe the command to `Out-Host` or use `Start-Process -Wait -RedirectStandardOutput`.

```text
DisplayBudget.exe --inspect
    Detected displays, connectors, live mode/colour/HDR, EDID details, mode counts and
    the highest uncompressed / DSC-refresh each link can carry for the current resolution.

DisplayBudget.exe --calc --link dp14 --res 2560x1440 --hz 240 --bpc 10 --chroma rgb
    DSC is off by default: 30.774 Gbps vs 25.92 Gbps payload -> OVER BUDGET (exit code 2).
    Add --allow-dsc (or --dsc 3.0) to test 10.258 Gbps at DSC 3.0:1:
    FITS WITH DSC 3.0:1 (ASSUMED) (39.6% used, exit code 0). Only pass --allow-dsc / --dsc
    if you know the monitor supports Display Stream Compression.
    Options: --link, --res, --hz, --bpc, --chroma rgb|422|420,
             --timing rbv2|rbv1|custom, --pclk <MHz>, --audio <Mbps>,
             --dsc <ratio 1..10>, --allow-dsc, --no-dsc (default).

DisplayBudget.exe --best --priority color
    Runs the optimizer against display 0 with No DSC (the default). On a 2560x1440 panel that
    lists 60/120/144/180/240 Hz this picks 180 Hz 10-bit RGB 4:4:4 uncompressed on DisplayPort 1.4.
    Adding --allow-dsc opts into an assumed-DSC budget (240 Hz 10-bit RGB, DSC 3.0:1 ASSUMED).
    Options: --monitor <index>, --link, --res, --hz, --priority color|refresh,
             --dsc <ratio>, --allow-dsc, --no-dsc, --timing rbv2|rbv1, --modes 60,120,144,180,240.

DisplayBudget.exe --self-test
    101 deterministic checks of link standards, timing, budgets, optimizer rules, EDID and settings.

DisplayBudget.exe --help
```

Exit codes: `0` success / fits / recommendation found; `1` bad arguments; `2` `--calc` mode over budget; `3` `--best` found nothing that fits; `4` `--inspect` found no active display.

Developer verification commands (used to produce the images in `docs/` and to test rendering without touching display settings):

```text
DisplayBudget.exe --render-preview out.png [--find] [--priority color|refresh] [--allow-dsc] [--no-dsc] [--hz 200] [--link dp14] [--focus reset]
DisplayBudget.exe --render-help out.png [--dsc] [--lines 45]
```

## Build from source

Requires the .NET 10 SDK on Windows. No NuGet packages are used.

```powershell
dotnet build -c Release
.\bin\Release\net10.0-windows\DisplayBudget.exe                 # GUI
.\bin\Release\net10.0-windows\DisplayBudget.exe --self-test | Out-Host
.\bin\Release\net10.0-windows\DisplayBudget.exe --inspect | Out-Host
```

`DisplayBudget.exe` is a GUI-subsystem binary. In PowerShell, pipe console commands through `Out-Host` (as above) so the shell waits for the process and prints its output; in `cmd.exe`, `start /wait DisplayBudget.exe --calc ...` does the same.

Publish the self-contained single file:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -p:DebugType=none -o dist
```

## Project layout

| File | Purpose |
| --- | --- |
| `Models.cs` | Link standards and defaults, chroma bit-depth maths, mode, EDID and display models. |
| `Calculator.cs` | CVT-RBv2 / CVT-RB v1 / custom timing, link budget evaluation, optimizer, link ceiling, notes. |
| `EdidParser.cs` | Defensive EDID 1.x parser: identity, size, DTD preferred timing, range limits, CTA-861 HDR/chroma/HDMI VSDB data. |
| `NativeInterop.cs` | Win32 structs and P/Invokes for DisplayConfig, GDI modes, advanced colour, console, DWM and scrolling helpers. |
| `MonitorDiscovery.cs` | Active path discovery (with database-topology fallback), connector/colour/HDR read-back, registry EDID lookup, mode enumeration, Apply, HDR toggle, GPU panel detection. |
| `Theme.cs`, `UiControls.cs` | Owner-drawn dark controls: cards, pills, buttons, segmented switch, toggle, budget bar, selects, text fields, slim scrollbars, logo. |
| `MainForm*.cs` | Fixed 1260 × 860 layout, inspector, design controls, budget/optimizer rendering, event handlers, apply/copy/HDR flows. |
| `HelpDialog.cs` | Dark scrollable “How it works” page. |
| `Cli.cs` | `--inspect`, `--calc`, `--best`, `--self-test`, `--help`. |
| `SelfTest.cs` | 101 deterministic assertions (never changes a display mode). |
| `Program.cs` | GUI / console dispatch and off-screen preview rendering. |
| `Settings.cs` | JSON preferences and round-trip-safe storage, including the per-monitor DSC opt-in (empty by default). |

## Assumptions and limitations

- Payload ceilings are published rounded figures; FEC, MST, link-training and framing overhead are not itemised separately.
- **Monitor DSC support is not detected.** DSC is off by default; the app only uses it after an explicit per-monitor opt-in, and labels those results ASSUMED. DSC compresses video only; audio is added on top. Real DSC slice/chunk overhead and per-driver ratio caps are approximated by the selected ratio.
- Windows can silently negotiate a different colour depth or subsampling than the mode you planned (for example applying 240 Hz may land on 8-bit RGB). Always check the Monitor Inspector's live signal line after applying or changing the GPU panel.
- One link is modelled per monitor. DisplayPort MST daisy-chaining, docks with multiple outputs and split links are not modelled.
- EDID comes from the Windows registry. Some drivers, KVMs and adapters hide details or report generic data; the mode list comes from the driver and may include modes the link cannot actually carry — which is what the budget check is for.
- The connector family is inferred from Windows' output technology. Protocol converters (DP→HDMI adapters, etc.) can make the physical link differ from the reported one.
- The optimizer tests only 8- and 10-bit colour and the listed refresh rates. 12-bit and arbitrary custom blanking are available in the calculator.
- This is a planning and estimation tool, not a guarantee of what a particular driver, monitor or cable negotiates. `--render-preview` and `--self-test` never apply display settings.
