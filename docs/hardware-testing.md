# Hardware testing checklist

Lighter's DDC/CI and gamma paths need validation on real hardware beyond the development machine.
Run this checklist before a release that changes display code.

## Displays and connections

- [ ] Laptop internal panel (WMI brightness, no DDC handle).
- [ ] External monitor over HDMI.
- [ ] External monitor over DisplayPort.
- [ ] External monitor over USB-C / dock / KVM.
- [ ] Monitor with DDC/CI disabled in its OSD (should fall back to software dimming).
- [ ] Virtual or remote display (software dimming only).
- [ ] Two identical monitor models (preset keys and display numbering).
- [ ] Mixed resolutions and scaling (100%, 125%, 150%, 200%).
- [ ] HDR enabled and disabled.

## Controls

- [ ] Per-display slider updates the physical backlight.
- [ ] Master slider moves all selected displays.
- [ ] Presets apply to all displays and to a single targeted display.
- [ ] Scheduled dimming activates, restores, and skips saving the scheduled value.
- [ ] Contrast, color preset, and input source controls on a DDC-capable monitor.
- [ ] Input-source confirmation and rollback when declining.
- [ ] Warmth applies and restores; force-kill then relaunch recovers the gamma ramp.

## Hardware compatibility matrix

Update this section for every release. Record monitor model/firmware, connection or dock, and
pass/fail results; submit new entries through the GitHub monitor compatibility issue template.

| Hardware ID | Brand / model | Firmware | Connection / dock | Brightness | Color/calibration | Advanced VCPs | Notes |
|---|---|---|---|---|---|---|---|
| LEN40A9 | Lenovo internal FlexView | - | Internal eDP | WMI works | Gamma ramp fallback | Not exposed | Development laptop; no DDC handle |
| | | | | | | | |

## Automated harness

- `dotnet test Lighter.sln -c Release` runs simulated DDC/WMI failure-injection, restore, soak, disconnect and report-parsing tests on every build.
- On a real lab machine, run `scripts\hardware-lab.ps1` (or `Lighter.exe --lab-report <path>`): it performs a probe-only compatibility capture (no destructive power actions) and writes timestamped JSON and Markdown reports with hardware ID, model, connection, VCPs and PASS/SKIP tests. Review and copy verified rows into the matrix above.
- Automated reports never replace the visual checks below; HDR/10-bit/ACM, sleep/wake, dock storms and restore behavior still need manual confirmation.

## Phase 4-11 checks

- [ ] HDR-enabled monitor with DDC: brightness uses hardware path; HDR SDR brightness slider is visible in Advanced and restores after exit.
- [ ] HDR-enabled monitor without hardware brightness: SDR white-level path drives brightness; unsupported case shows explicit warning and never uses an overlay.
- [ ] HDR enabled/disabled and 10-bit desktop modes are reported in Diagnostics.
- [ ] Display power-off pauses automation; turning the display on restores the expected state.
- [ ] Session lock pauses app/ambient automation and resumes cleanly.
- [ ] Diagnostic "Compatibility" copy produces a redacted report with hardware ID, VCPs, delays, quirks and probe timing.
- [ ] Compatibility database update failure (bad hash/malformed JSON) leaves bundled entries and controls working.
- [ ] Known compatibility delays/retries/safe ranges/input values apply automatically to a matching monitor.
- [ ] Dock/unplug storm settles on the expected workspace without writing unknown-topology brightness.
- [ ] Precedence: app profile > workspace > ambient; manual override holds until context changes/expiry; schedules restore captured values.
- [ ] Color calibration does not change brightness; HDR/10-bit warnings are visible.
- [ ] Local API remains loopback-only and rejects missing tokens.
- [ ] Compatibility matrix above updated for every tested monitor/dock.

## Reliability

- [ ] Close to tray, then single-click the tray icon (window appears in front).
- [ ] Quick controls panel and tray Displays menu.
- [ ] Sleep/wake restores saved levels.
- [ ] Unplug and replug a monitor; numbering, presets, and overlays recover.
- [ ] Change display mode (resolution/rotation).
- [ ] Restart with Start minimized.
- [ ] Start Lighter while it is already running (single instance).
- [ ] CLI `--set`, `--preset`, `--show`, `--quick`.
- [ ] `lighter://` links from the installer and from `--register-uri`.
- [ ] Update from the previous release, including SHA-256 and signature checks.
- [ ] Simulate a failed update (replace the downloaded exe) and confirm rollback.

## Diagnostics

- [ ] Diagnostics page shows the correct backend and DDC error codes.
- [ ] Export produces a zip with the report, settings, and logs.
- [ ] Crash log is written for an unhandled exception and pruned after 20 files.
