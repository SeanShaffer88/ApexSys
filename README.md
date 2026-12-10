# ApexSys

See your PC’s hardware and available sensor readings in a Windows dashboard.

**On this page:** [Start here](#start-here) · [Guide](#help-and-reference)

## Start here

The published download is **0.4.0 alpha** for Windows x64. Later 0.6.x notes below describe unreleased work. Some CPU readings need a separate driver.

[Download and release notes](https://github.com/SeanShaffer88/ApexSys/releases/tag/v0.4.0)

## Run

Release downloads contain one **Windows Installer (.msi)** and one **Portable ZIP**. The installer adds ApexSys to the Start Menu and Windows Installed Apps; the portable ZIP runs from its extracted folder. Both contain the same self-contained x64 app and dependency notices.

Extract the **entire** Windows portable ZIP and run `ApexSys.exe`. The self-contained x64 distribution includes .NET; no app installer or account is required. Supports Windows 10/11 x64. Windows requests administrator access at launch so CPU, motherboard and other privileged sensors can be read.

CPU temperatures also require the **official signed PawnIO driver**, available from [pawnio.eu](https://pawnio.eu/) ([official release](https://github.com/namazso/PawnIO.Setup/releases/tag/2.2.0)). Install it once and then restart ApexSys. Running as administrator alone is insufficient when this driver is missing. The app detects a missing driver and explains it in the temperature card and Collection notes. Unsupported sensors remain unavailable.

Version 0.1.2 was verified on a Ryzen 7 8700F with PawnIO 2.2.0 and an elevated app: live CPU temperature readings were received and displayed correctly. The driver is installed separately; it is not bundled or silently installed by the app.

## Help and reference

<details>
<summary>Usage and troubleshooting</summary>

## Simulation Lab · 0.4.0

The app and executable are now **ApexSys**. Real monitoring remains the default. Select **Simulation Lab** for an isolated fictional Zen 5-inspired 8-core/16-thread and Ada-style 24 GB profile. A persistent **Simulation — Modeled Data** banner and **Return To Live** control distinguish it from real hardware readings. Live sensor collection pauses during simulation; simulation never feeds real temperature alerts or measured benchmark history.

The native WPF simulator uses fixed logical ticks and seed 4201. Its five cancellable phases illustrate CPU IPC/physics, ray tracing, memory bandwidth, DX12-style raster and NVMe 4K behavior. These are modeled indices, not real DX12, CPU stress, graphics or disk benchmark workloads. Rendering speed does not change scores. Simulated stress latches at exactly 93.5 °C and requires Reset Cutoff. The inspector's cache sizes, timings, instructions, DIMM/EXPO, voltage and health values are illustrative profile entries, not detected capabilities. CPU and GPU comparisons are separate; all coefficients are invented and their synthetic percentiles describe only five model entries, never a measured population.

Optional native generated PCM event and fan sounds default off. Reduced Motion follows Windows on startup; Obsidian and OLED change the simulation field. Cancel, reset, Return To Live and app shutdown clean up active sound. Save Simulation JSON and Save Diagnostics use native save dialogs and include mode, schema, model, seed, results, cutoff, methodology and vendor source links without machine identifiers. Simulation history is separate in `simulation-history.json` (last 100 runs).

Reference facts: [AMD 9950X](https://www.amd.com/en/products/processors/desktops/ryzen/9000-series/amd-ryzen-9-9950x.html), [Intel 285K](https://www.intel.com/content/www/us/en/products/sku/241060/intel-core-ultra-9-processor-285k-36m-cache-up-to-5-70-ghz/specifications.html), [Apple M4 Max](https://support.apple.com/en-gb/121554), [NVIDIA RTX 4090](https://www.nvidia.com/en-us/geforce/graphics-cards/40-series/rtx-4090/). Vendor specifications support identity facts only; they do not validate simulation scores.

Installed settings/history migrate from `%LOCALAPPDATA%/HardwareLens` to `%LOCALAPPDATA%/ApexSys` by copying only missing known files. Original files and existing ApexSys destinations are preserved. Portable `portable.flag` and `Data/` behavior is unchanged. Internal HardwareLens namespace and legacy snapshot schema identifiers remain for compatibility. The MSI retains its UpgradeCode and uses a new ProductCode for a major upgrade. The selected AS Monogram icon is embedded at ten Windows resolutions.


A Windows desktop hardware inspector inspired by the useful parts of Piriform Speccy, with a charcoal and red interface. Independent project; not affiliated with Piriform, CCleaner or Speccy.

The **Subtle Layers** design uses differentiated panel tones, soft downward shadows, inset search, and restrained red focus highlights. Select a CPU, GPU or Memory card with the mouse or keyboard to focus it and gently dim the others; select it again to restore all cards. Metric lift respects Windows' client-area animation setting. Navigation, screen titles and section headers use Proper Case, preserving acronyms and device names.

Version 0.2.3 uses a deeper crimson accent palette and consistent eight-pixel gaps between overview panels. The redundant GPU status badge is removed. The activity legend identifies **CPU** with a solid crimson line and **Memory** with a dashed gray line, using the same colors and styles as the plot.

Version 0.1.1 adds a compact 900 × 680 default window and a custom dark title bar with minimize, maximize/restore and close. Drag the title bar to move the window, double-click it to maximize/restore, and drag window edges to resize. Windows keyboard shortcuts and snapping remain available. The minimum window size is 800 × 600.

Version 0.2.1 fits CPU usage/temperature, GPU usage/temperature, memory usage, the complete six-row hardware summary, activity history and network throughput in the overview without scrolling, including at 800 × 600. Longer device names keep a single line and expose their full text in a tooltip; detail links open the corresponding category. The activity chart adapts to the available window height. Search results and detail pages retain scrolling.

## Features

- Overview with live CPU utilization, memory use, CPU temperature when available, network throughput and a 60-sample activity chart.
- GPU core temperature and usage in the overview, sourced from the same graphics adapter. Core readings are preferred over memory-junction temperature and memory/power percentages. On systems with multiple GPUs, a discrete NVIDIA/AMD adapter is preferred and its name is displayed.
- Operating system, CPU, RAM modules/slots, motherboard/BIOS, graphics, physical disks and volumes, optical drives, audio, peripherals and network adapters.
- Sensor page powered by LibreHardwareMonitor: exposed temperatures, clocks, fans, voltages, power, loads and storage readings.
- Search within each category; search all inventory from Overview. Copy complete device details.
- Pause/resume live readings, rescan inventory, and Celsius/Fahrenheit display.
- Export JSON snapshots, text reports and XML reports. Reopen ApexSys JSON snapshots in an explicitly frozen view and return to live data.
- Local data collection: no accounts, telemetry, analytics or remote reporting. Network readings are local interface counters. The Sensor Setup Wizard accesses the network only when you explicitly choose to download the official driver; it verifies the pinned SHA-256 before launching installation.
- CPU + memory benchmark with progress, cancellation, local history, comparisons against prior matching runs and JSON result export.

## Benchmark

Open **Benchmark** in the sidebar and choose **Start benchmark**. A Standard trial takes about 15 seconds plus initialization; the default three-trial run takes about 45 seconds plus warmup. It measures single-thread SHA-256 throughput, SHA-256 throughput across all logical processors, and managed memory-copy throughput with a 32 MiB source buffer and a separate 32 MiB destination buffer. Rates use decimal MB/s and GB/s. SHA-256 uses .NET's platform implementation, including hardware acceleration where supported. Initialization and hash warmup are excluded; elapsed time and bytes processed are recorded. Memory copies are verified for correctness after timing.

These are ApexSys version-1 workload measurements; they are not Geekbench/Cinebench scores or raw DRAM bandwidth. Memory-copy throughput includes CPU and cache effects. Close other busy applications and compare similar conditions. The app displays percentage changes only against an earlier run with matching workload version, CPU, usable memory, runtime and worker count. Cancel stops the work without saving a partial result. Live sensor monitoring continues while benchmarking.

The last 50 successful results are stored in the active profile: `Data/benchmarks.json` for portable mode or `%LOCALAPPDATA%\HardwareLens\benchmarks.json` for installed mode. Select a run to view it or export its JSON. Existing malformed history is preserved rather than overwritten. Benchmarking is available in live mode; saved hardware snapshots cannot be benchmarked.

Full reports can include **serial numbers, MAC addresses and IP addresses**; privacy-safe exports redact these by default. Review full reports before sharing. ApexSys JSON snapshots are its own format; proprietary `.speccy` files are not supported.

In v0.4.0, privacy-safe redaction is enabled by default for reports and copied device details. You can choose full reports in Settings. Redaction removes machine names, serials, network addresses and system paths; it marks the report as redacted. Hardware model names and performance readings remain.

## Advanced Tools In v0.4.0

The **Tools** menu contains **Thermal History**, **CPU Activity**, **Drive Health**, **Battery Health**, **Compare Snapshots**, **Compare Benchmarks**, **Settings**, and **Sensor Setup**.

- **Sensor Setup Wizard:** checks administrator access, installed PawnIO version, access to the driver device, available sensors, and CPU temperature. The explicit Install/Repair action downloads the official signed 2.2.0 installer and verifies its pinned hash. Restart after changing the driver. Nothing is installed automatically at app startup.
- **GPU Selection:** choose Automatic or an explicit adapter in Settings. Overview, VRAM readings and GPU thermal history follow the selection.
- **Thermal History:** keeps up to 600 timestamped samples with real-time CPU/GPU plots. Missing sensor values appear as gaps. Values follow Celsius/Fahrenheit display settings.
- **Thermal Alerts:** opt in through Settings; configurable CPU/GPU limits use a 5 °C hysteresis and a one-minute cooldown. Notifications use the Windows notification area; Windows can suppress notifications according to your system settings. The app never changes fan speeds, power limits or clock settings.
- **Configurable Overview:** choose one to three CPU, GPU, Memory, VRAM, Network or Storage cards and reorder them. The three-card limit retains the no-scroll compact layout. Storage shows system-volume usage; VRAM uses compatible dedicated-memory sensors.
- **Per-Core Charts:** CPU Activity shows logical-processor sensor history with fixed 0–100% axes.
- **Drive Health:** reads Windows physical-drive health/reliability counters and exposed ATA S.M.A.R.T. prediction/attribute tables. Temperature, wear, hours and error counters depend on the device and its provider. Raw attributes are vendor-specific. This does not promise every NVMe/USB/RAID controller exposes every metric.
- **Battery Health:** reports charge, design/full-charge capacity, capacity ratio and cycles when exposed by Windows battery firmware. Desktops show that no battery is present; unsupported values stay unavailable. Relative-capacity batteries are labeled with relative units.
- **Snapshot Comparison:** open a baseline and compare another snapshot or current inventory; changed, added and removed fields appear side by side. Devices align by category and ordinal position, so moving or reordering devices can appear as changes.
- **Repeated Benchmarks:** choose 1, 3 or 5 trials. Reported throughput is the median measured trial for each workload; variation is the sample coefficient of variation. Every trial remains in the exported result.
- **Benchmark Thermal Trace:** stores available CPU/GPU temperatures and clocks sampled during the benchmark; displays the trace, peak CPU temperature and average CPU clock. Very short verification runs may not contain a sensor sample.
- **Benchmark Comparison:** select two saved runs for side-by-side throughput and percentage changes; differing hardware/workloads are explicitly labeled.
- **Profiles:** Quick runs two seconds per workload; Standard five seconds; Extended fifteen seconds, multiplied by the repetition count. Warmup is additional. Cancellation saves no partial result.
- **Adaptive Polling:** two-second sampling while active, five seconds while inactive, fifteen seconds while minimized. Benchmarks retain two-second thermal sampling. Disable adaptive polling in Settings if desired.
- **Incremental Sensor Rendering:** unchanged sensor rows are reused; only values change. A topology/filter change rebuilds the rows while preserving scroll position.
- **Failure Isolation:** an individual failing hardware device or sensor does not prevent remaining devices from being sampled. Errors remain visible in diagnostics.
- **Portable Profiles:** the portable ZIP includes `portable.flag`; settings, benchmark history and driver downloads live in `Data/` beside the executable. The MSI omits that marker and uses Local AppData. Settings can switch profiles; existing destination history is preserved. Personal `Data/` folders are excluded from release packages.
- **HL Monogram:** the selected red-and-silver icon is embedded in the app, title bar, installer and Start Menu shortcut, with ten Windows icon sizes from 16 through 256 pixels.

Build signing is excluded as requested; no signing certificate is used.

## Accuracy and limitations

Inventory comes from Windows WMI and networking APIs; sensor readings come from LibreHardwareMonitor. Readings depend on hardware, firmware and permissions. Null sensor values are omitted; readings are never simulated. CPU is measured from system-wide kernel counters, memory from `GlobalMemoryStatusEx`, and network throughput from deltas in active, non-loopback adapter counters (virtual adapters can count traffic too). The first CPU sample requires a second reading. A rescan updates static inventory; device changes otherwise require a rescan. The activity chart keeps 60 samples in memory (normally two minutes), and does not persist historical data in snapshots.

Windows disk `Status` is a device status, **not a comprehensive S.M.A.R.T. health test**. WMI graphics memory is intentionally not displayed because its legacy 32-bit field misreports large modern VRAM capacities; compatible GPU sensors may expose dedicated memory instead. Drive Health adds exposed ATA S.M.A.R.T. tables and Windows reliability counters, subject to provider support. Proprietary `.speccy` import, public snapshot hosting, update services and proprietary Speccy internals are not implemented.

## Dependencies and license

App source: MIT. LibreHardwareMonitorLib: MPL 2.0 and its bundled third-party notices. System.Management: MIT. See `THIRD-PARTY-NOTICES.md` and the package licenses. This release is unsigned.

</details>

<details>
<summary>Versions and roadmap</summary>

## 0.6.3 Alpha · Overview Cleanup And Monitoring Status

Overview starts directly with its four metric cards. The duplicate in-page System Overview title, machine/OS subline, and source badge are removed; the main application header, navigation, and footer remain.

Leaving Simulation immediately restores the actual live, paused, or frozen-snapshot status before the next sensor poll. Returning from a snapshot while paused keeps the paused status and records a paused event. New simulation sessions clear the prior session's temporary notice. These are display/state corrections; sensor samples and simulation physics are unchanged.

## 0.6.2 Alpha · Hardware Health And Frozen Snapshot Corrections

Drive Health and Battery Health now retain separate, latest collection warnings. Refresh replaces and deduplicates warnings, and a rescan rejects stale asynchronous results. Live reports and Notes include the union of current health warnings; frozen snapshots use only the warnings saved in that file. Sensor Setup under a frozen snapshot shows a Return To Live action instead of current-host prerequisites.

A successful battery query with no components says **No Battery Reported By Windows**. A failed empty query says **Battery Information Unavailable** and points to its collection warnings. These labels distinguish a desktop without a reported battery from a provider failure.

The native self-test now covers real drive/battery collection and Sensor Setup content, isolated Settings Save/reload, property search and long Details, exact owned modal cancellation for Open/Export/Compare dialogs, and warning/provenance regressions. `--feature-audit <output-folder>` runs these focused checks with an isolated test profile; `--self-test <output-folder>` includes them in the complete suite. Neither writes the normal user profile. No driver installation/download or real stress workload is part of these checks.

## 0.6.1 Alpha · Temperature Units And Installer Upgrade

The header now exposes a labeled **Fahrenheit (°F)** switch. Checked uses Fahrenheit, unchecked uses Celsius; the current-unit tooltip explains both states. Tab to the switch and press Space to change it. The crimson checked state, check glyph, and Windows accessibility state make the choice visible. The preference persists across restarts. Live, measured benchmark, and modeled simulation temperature displays follow the preference. Raw provider readings, benchmark/model exports, simulation cutoff physics, and thermal-alert thresholds remain in Celsius; only display conversion changes. The simulation console is explicitly labeled as a canonical Celsius model log.

The 0.6.1 MSI uses the established UpgradeCode and a new ProductCode for a Windows Installer major upgrade. Its build locates the existing WiX UI 4.0.6 extension deterministically, including isolated Git worktrees; `WIX_UI_EXTENSION` may specify the existing DLL explicitly. It never installs dependencies automatically. This remains an unsigned alpha development artifact, with no tag or release.

## 0.6.0 Alpha · Monolithic Desktop Console

Both Live Monitoring (the startup default) and Simulation now share a full-width black instrument-console shell: AS Monogram, compact telemetry/header controls, two horizontal navigation rows, integrated hardware columns, one row of up to 16 vertical processor meters, status cells and thermal/system-profile sections. Near-black surfaces, deeper crimson and white text replace the earlier floating-card/sidebar layout. The actual CPU/memory usage history remains available under **Usage**, with its solid crimson CPU / dashed silver memory legend.

The normal outer window is fixed at **1240 × 720 DIPs**. Minimize, maximize, restore, caption double-click and Windows Up remain available; manual edge/corner and system sizing are blocked. Maximization reflows Grid regions without scaling fonts or skewing content. The minimum supported logical work area is 1240 × 720; smaller work areas start maximized with a clear minimum-display notice instead of a clipped dashboard. DPI/display changes re-evaluate this policy. The tested host has a 1920 × 1040 work area at 96 DPI; no broader small-display support is claimed.

Views use complete bounded pagination, component/property selection and measured text pages instead of body scrollbars. Sensor pages contain at most 16 readings; component/property pages show ranges and totals; history/result selectors expose all entries through eight-item popups with F4, Tab, Space/Enter, Escape and Page Up/Down support. Complete health/device warnings are accessible through Warnings and paged Notes. Long values have tooltips and a fixed paged detail viewer. Provider data is shown as reported, or Unavailable; live SMT pairing and PSU capacity are never inferred. Simulation keeps its permanent modeled label and separate state/history/exports.

These are unsigned local development artifacts only. No 0.6.0 tag or release is created; the existing 0.4.0 release remains unchanged. MSI upgrade metadata is verified, but installation over an older version is not tested.

## 0.5.0 Alpha · Native Telemetry Suite

Development artifacts only: no 0.5.0 tag or GitHub release is published. The existing 0.4.0 release is preserved. This version adapts the supplied telemetry-suite reference into native WPF using the selected AS Monogram, Subtle Layers, dark charcoal, deep red accents and white text. It does not embed or execute React/TSX.

Simulation Lab now has seven pages: System Overview, CPU Inspector, GPU & Graphics, Memory & Storage, Telemetry, Benchmarks and Stress. The coherent fictional 8-core/16-thread profile supplies structured usage, thermals, clocks, power, RAM, cooling and illustrative PSU load, plus expanded CPU cache, GPU, DIMM, NVMe, motherboard and OS profile details. Unsupported reference claims and fake host verification are omitted. Live monitoring remains the default and simulation stays isolated.

Model/schema 2 adds timestamped telemetry at a declared 120 ms logical cadence, retaining at most 30 modeled seconds. Four native charts show CPU temperature, GPU temperature, CPU/GPU power and clocks, with units, elapsed-time axes and solid crimson/dashed silver series. Logical time and deterministic indices are independent of frame speed. Stress now heats by 0.12 °C per logical tick, warns at 85 °C and latches at exactly 93.5 °C.

Five phase results produce CPU (60% IPC + 40% memory), GPU (50% rays + 50% raster), memory and storage indices. Composite weights are CPU 35%, GPU 35%, memory 20%, storage 10%. All/CPU/GPU/Memory filters control comparative bars based on explicitly invented coefficients. No measured baseline or population percentile is claimed. Benchmarks show checklist, phase/overall progress, bounded console, illustrative scene and peak/duration summary; the separate Stress page provides start/abort/reset and current/peak metrics.

Copy Diagnostics Text uses the Windows clipboard and includes only modeled mode/profile/telemetry/results/methodology. JSON exports and separate simulation history remain compatible with older schema-one runs; missing new historical fields stay zero rather than being fabricated. No hardware benchmark, driver, DX12 verification, disk workload or network call is introduced by simulation.

</details>

<details>
<summary>Build, tests and automation</summary>

## Development Dashboard Update

The live Overview now uses the charcoal and crimson dashboard concept: four real CPU usage, CPU temperature, usable-memory and selected-GPU cards; timestamped CPU/GPU temperature history; resource usage; memory attention; and the three most recent actual session events. The AS monogram and native WPF implementation remain. Grouped Hardware, Telemetry, Benchmarks, and Reports And Tools menus retain access to every inventory and advanced view. Simulation Lab retains its separate instrument console and permanent modeled-data labeling.

History ranges cover the last 60 seconds, five minutes, or all retained samples (at most 600). CPU temperature peaks come from that selected history. GPU history stays attached to the currently selected adapter and leaves gaps when its sensors are absent. Missing or invalid readings say Unavailable and do not become zero-valued measurements. Frozen snapshots use only their captured reading, never the host's live history. Celsius/Fahrenheit applies to both the cards and chart. Refresh labels reflect the existing active/inactive/minimized 2/5/15-second polling policy and fixed polling settings.

Attention highlights usable memory at or above 80% and links to actual memory details. Missing thermal sensors link to Sensor Setup. This local dashboard message does not imply an OS notification or manufacturer thermal limit. Recent Events records actual monitoring, pause/resume, snapshot actions, successful report saves, and memory threshold transitions; it is session-only and bounded to 30 entries, with three shown. Snapshot views show an explicit frozen-reading entry. No accounts, telemetry, new dependencies, driver installation, or synthetic live readings are added.

The fixed 1240 × 720 normal window and maximize/restore behavior remain. This is an unsigned alpha development build; no tag or release is created.

## Build and verify

Requires the .NET 8 SDK on Windows.

```powershell
dotnet restore src/HardwareLens/HardwareLens.csproj
dotnet build src/HardwareLens/HardwareLens.csproj -c Release
dotnet run --project src/HardwareLens/HardwareLens.csproj -c Release -- --self-test artifacts/test-output
dotnet publish src/HardwareLens/HardwareLens.csproj -c Release -r win-x64 --self-contained true -o artifacts/portable
```

Run verification from an administrator PowerShell. The self-test runs real hardware collection, validates memory/CPU readings, renders all thirteen views, exercises search, pause, units, snapshot freezing and return to live, and verifies report roundtrips and malformed-file rejection. It operates the custom window controls, checks minimum-size layout, verifies GPU sensor selection, and exercises real benchmark workloads, cancellation, history and comparisons. Hosted CI uses short benchmark stages. Add `--require-cpu-temperature` to require a real CPU temperature and use full five-second benchmark stages on compatible hardware. Test histories stay in the specified output folder, separate from your normal run history. The test writes JSON results, reports and UI PNGs; these include local hardware information and should not be committed.

## Command line for local automation

Build the separate console app with the .NET 8 SDK. It shares the desktop app's report, snapshot comparison and simulation code, but does not open the desktop app, read live hardware, require elevation, change settings, or start any actual workload. It does not download vendor references or save simulation history.

```powershell
dotnet build src/ApexSys.Cli/ApexSys.Cli.csproj -c Release
$cli = 'src/ApexSys.Cli/bin/Release/net8.0/ApexSys.Cli.dll'
dotnet $cli snapshot 'C:\Reports\saved.json'
dotnet $cli compare 'C:\Reportsefore.json' 'C:\Reportsfter.json'
dotnet $cli report 'C:\Reports\saved.json'
dotnet $cli simulate 4201
dotnet $cli simulate-cutoff
pwsh -File tests/Test-Cli.ps1 -CliDll $cli
```

- `snapshot` validates a saved ApexSys JSON snapshot and summarizes inventory and sensor counts. `compare` and `report` use the app's built-in privacy filter. These commands do not modify their input files. Inventory can still contain sensitive information the filter does not recognize; review results before sharing.
- `simulate` runs all five modeled phases. The default seed is 4201. `simulate-cutoff` demonstrates the modeled heat cutoff; neither command measures the host's hardware.
- Successful commands produce one JSON object on standard output: `{"schemaVersion":1,"ok":true,"result":...}`. Errors produce JSON on standard error with exit 1 for a failed operation or 2 for invalid arguments. `--help` prints usage text.

</details>
