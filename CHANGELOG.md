# Changes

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
