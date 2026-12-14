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
