# Changes

## Unreleased

- Local AI tools can now check and compare saved hardware reports or run the fictional simulation without opening ApexSys, asking for administrator access, or putting the computer under load.
- Paged selectors move keyboard focus to the first entry only after the popup's entries have loaded. Previously a focus request issued too early was silently dropped, which could leave F4 or Page Up/Down without a focused entry on a busy machine.
- Native keyboard self-tests (paged picker F4/Tab/Space and Temperature History Range F4/Space) wait for each keystroke's effect instead of fixed 15–150 ms delays, confirm the test window holds the foreground before sending input, and report the foreground window and the step reached when they fail. This addresses the unexplained installed-run F4 failure from the 0.6.3 audit; its original cause was never recorded, so the fix targets the timing and foreground assumptions that could produce it.

## 0.6.0 Alpha

- Replace the sidebar in both live and simulation modes with a compact shared black console, integrated hardware columns, full-width 16-meter topology, status cells and thermal/profile areas.
- Use fixed 1240 × 720 normal geometry, maximized Grid reflow, native manual-resize blocking and an explicit minimum logical work-area policy; retain minimize/restore/keyboard maximization.
- Replace scrolling lists with complete sensor/component/property/form/history/warning pagination and measured full-text detail pages.
- Add keyboard-operable eight-item result selectors; preserve actual CPU/memory Usage history, real provider readings, privacy, simulation isolation and AS Monogram.
- Apply deeper crimson, white text and subtle inset controls. Alpha development artifacts only; no tag or release.

## 0.5.0 Alpha

- Adapt the supplied telemetry-suite design into seven native WPF simulation pages with charcoal, deep red and white styling; retain AS Monogram and real monitoring.
- Expand fictional hardware inspectors and structured CPU/GPU/RAM/power/cooling metrics.
- Add schema/model 2 with immutable timestamped 30-second telemetry, four native charts, deterministic component/composite indices and functional comparison filters.
- Add phase progress/checklist, summary/peaks/duration, dedicated mutually exclusive stress, 85 °C warning, private clipboard diagnostics and bounded status notices.
- Preserve old simulation history, live data isolation, privacy, native audio cleanup and installer upgrade identity. Development artifacts only; no tag or release.

## 0.4.0

- Rename application, executable, packages and private GitHub repository to ApexSys; apply selected AS Monogram icon.
- Add isolated deterministic Simulation Lab with 16 SMT gauges, fictional CPU/GPU/DIMM/NVMe inspector, five modeled phases, native Canvas visualization and capped console.
- Add cancellable simulated stress with latched 93.5 °C cutoff, reduced motion, Obsidian/OLED and optional generated PCM event/fan audio.
- Add separately labeled CPU/GPU model comparisons, disclosed synthetic percentile method and vendor reference links.
- Add privacy-safe simulation JSON/diagnostics and separate bounded simulation history; preserve real monitoring, old snapshots and existing profiles.
- Copy missing legacy installed settings/history to ApexSys without overwriting or deleting either profile; retain MSI upgrade identity.

## 0.3.0

- Add Sensor Setup Wizard, GPU selection, CPU/GPU temperature history, configurable thermal notifications and logical-processor activity charts.
- Add configurable/reorderable overview cards including VRAM, network and system-volume usage.
- Add provider-aware drive health, exposed ATA S.M.A.R.T. attributes, and battery capacity/cycle reporting.
- Add default privacy-safe report/clipboard exports and inventory snapshot comparison.
- Add repeated benchmark trials with median/variation reporting, Quick/Standard/Extended profiles, thermal/clock traces and side-by-side run comparisons.
- Add adaptive polling, incremental sensor-row updates and per-device failure isolation.
- Add portable profiles beside the executable; keep user Data folders out of packages.
- Apply the selected red-and-silver HL Monogram icon to the app, title bar, notification area, installer and shortcut.
- Publish one installer and one portable ZIP. Code signing remains excluded.

## 0.2.3

- Normalize overview panel gaps to eight pixels and align the search-to-content spacing.
- Remove the redundant GPU status badge; monitoring status remains in the main toolbar.
- Add a visible CPU/Memory legend with a solid crimson CPU swatch and a dashed gray memory swatch; chart lines use the same colors and dash styles.
- Darken red buttons, branding, selection highlights, focus rings and the CPU series to a deeper crimson palette.
- Preserve Proper Case labels and the no-scroll overview at 800 × 600.

## 0.2.2

- Apply the selected Subtle Layers design: gently differentiated panel tones, soft downward shadows, inset search, raised tooltips, and restrained focus lighting.
- Select CPU, GPU or Memory cards with mouse or keyboard to lift the active card and dim peer cards; select again to clear focus.
- Keep the overlap badge accurate for live, paused and saved readings.
- Add translucent CPU and memory areas to activity history without changing the measured data.
- Use Proper Case for navigation, screen titles, section headers and dialog titles while preserving acronyms and device names.
- Retain the complete no-scroll overview at the 800 × 600 minimum.

## 0.2.1

- Fit the complete overview at both 900 × 680 and the 800 × 600 minimum without scrolling.
- Combine CPU and GPU usage/temperature into compact cards beside memory usage.
- Replace duplicate inventory sections with a six-row hardware summary and direct detail links.
- Keep activity history, network throughput and a benchmark shortcut visible.
- Verify the actual scroll extent and summary bounds at both window sizes.

## 0.2.0

- Add live GPU core temperature and GPU usage to the overview, with the selected adapter's name.
- Keep GPU core metrics separate from memory-junction temperatures and memory/power utilization.
- Add a CPU + memory benchmark page: single-thread and multi-thread SHA-256 plus verified 32 MiB memory copy throughput.
- Show progress, support cancellation, retain the last 50 successful runs locally, compare matching runs, and export result JSON.
- Keep hardware monitoring responsive during benchmarks and preserve the compact 900 × 680 window.

## 0.1.2

- Request administrator access at launch, which is required for privileged CPU temperature readings.
- Detect the missing PawnIO sensor driver and explain the prerequisite in the temperature card, Collection notes and exported warnings.
- Document the official signed PawnIO driver and restart requirement.
- Wait for completed CPU readings in the self-test instead of assuming privileged sensor initialization always completes within two seconds.
- Add optional real-hardware verification of CPU temperature and its exact overview display.

## 0.1.1

- Replace the Windows title bar with a matching dark caption and minimize, maximize/restore and close controls.
- Support title-bar dragging, double-click maximize/restore, edge resizing and standard Windows window commands.
- Reduce the default window from 1380 × 930 to 900 × 680, with an 800 × 600 minimum.
- Tighten navigation, cards, charts and report controls for the compact layout.
- Verify caption controls and minimum-size layout in the Windows self-test.
