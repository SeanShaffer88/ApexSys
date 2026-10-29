# Hardware Lens

A Windows desktop hardware inspector inspired by the useful parts of Piriform Speccy, with a charcoal and red interface. Independent project; not affiliated with Piriform, CCleaner or Speccy.

Version 0.1.1 adds a compact 900 × 680 default window and a custom dark title bar with minimize, maximize/restore and close. Drag the title bar to move the window, double-click it to maximize/restore, and drag window edges to resize. Windows keyboard shortcuts and snapping remain available. The minimum window size is 800 × 600.

## Run

Extract the **entire** Windows portable ZIP and run `HardwareLens.exe`. The self-contained x64 distribution includes .NET; no app installer or account is required. Supports Windows 10/11 x64. Windows requests administrator access at launch so CPU, motherboard and other privileged sensors can be read.

CPU temperatures also require the **official signed PawnIO driver**, available from [pawnio.eu](https://pawnio.eu/) ([official release](https://github.com/namazso/PawnIO.Setup/releases/tag/2.2.0)). Install it once and then restart Hardware Lens. Running as administrator alone is insufficient when this driver is missing. The app detects a missing driver and explains it in the temperature card and Collection notes. Unsupported sensors remain unavailable.

Version 0.1.2 was verified on a Ryzen 7 8700F with PawnIO 2.2.0 and an elevated app: live CPU temperature readings were received and displayed correctly. The driver is installed separately; it is not bundled or silently installed by the app.

## Features

- Overview with live CPU utilization, memory use, CPU temperature when available, network throughput and a 60-sample activity chart.
- Operating system, CPU, RAM modules/slots, motherboard/BIOS, graphics, physical disks and volumes, optical drives, audio, peripherals and network adapters.
- Sensor page powered by LibreHardwareMonitor: exposed temperatures, clocks, fans, voltages, power, loads and storage readings.
- Search within each category; search all inventory from Overview. Copy complete device details.
- Pause/resume live readings, rescan inventory, and Celsius/Fahrenheit display.
- Export JSON snapshots, text reports and XML reports. Reopen Hardware Lens JSON snapshots in an explicitly frozen view and return to live data.
- Local data collection only: no accounts, telemetry, analytics, remote reporting or app network requests. Network readings are local interface counters.

Reports **include serial numbers, MAC addresses and IP addresses**. Review them before sharing. Hardware Lens JSON snapshots are its own format; proprietary `.speccy` files are not supported.

## Accuracy and limitations

Inventory comes from Windows WMI and networking APIs; sensor readings come from LibreHardwareMonitor. Readings depend on hardware, firmware and permissions. Null sensor values are omitted; readings are never simulated. CPU is measured from system-wide kernel counters, memory from `GlobalMemoryStatusEx`, and network throughput from deltas in active, non-loopback adapter counters (virtual adapters can count traffic too). The first CPU sample requires a second reading. A rescan updates static inventory; device changes otherwise require a rescan. The activity chart keeps 60 samples in memory (normally two minutes), and does not persist historical data in snapshots.

Windows disk `Status` is a device status, **not a comprehensive S.M.A.R.T. health test**. WMI graphics memory is intentionally not displayed because its legacy 32-bit field misreports large modern VRAM capacities; compatible GPU sensors may expose dedicated memory instead. Full S.M.A.R.T. attribute tables, `.speccy` import, public snapshot hosting, update services and proprietary Speccy internals are not implemented.

## Build and verify

Requires the .NET 8 SDK on Windows.

```powershell
dotnet restore src/HardwareLens/HardwareLens.csproj
dotnet build src/HardwareLens/HardwareLens.csproj -c Release
dotnet run --project src/HardwareLens/HardwareLens.csproj -c Release -- --self-test artifacts/test-output
dotnet publish src/HardwareLens/HardwareLens.csproj -c Release -r win-x64 --self-contained true -o artifacts/portable
```

The self-test runs real hardware collection, validates memory/CPU readings, renders all twelve views, exercises search, pause, units, snapshot freezing and return to live, and verifies report roundtrips and malformed-file rejection. It also operates the custom minimize, maximize, restore and close buttons and checks control bounds at the minimum window size. Add `--require-cpu-temperature` to require a real CPU temperature and verify its exact display on hardware with PawnIO installed. The warmup waits for a completed CPU sample because privileged sensor initialization may take longer than the two-second polling interval. It writes JSON results, reports and UI PNGs to the specified folder. These include local hardware information; do not commit them.

## Dependencies and license

App source: MIT. LibreHardwareMonitorLib: MPL 2.0 and its bundled third-party notices. System.Management: MIT. See `THIRD-PARTY-NOTICES.md` and the package licenses. This release is unsigned.
