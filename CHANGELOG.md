# Changes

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
