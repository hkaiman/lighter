<p align="center">
  <img src="src/Lighter/Assets/app.png" width="96" alt="Lighter app icon" />
</p>

<h1 align="center">Lighter</h1>

<p align="center"><em>Set the brightness of every monitor separately on Windows.</em></p>

![Lighter](docs/screenshot.png)

Lighter is a small Windows desktop app that lists every connected display and gives each
one its own brightness slider. There is also a master slider for when you want to dim or
brighten everything at once.

## Features

- One independent brightness slider per detected display.
- External monitors are controlled over **DDC/CI**.
- Laptop internal panels are controlled through **WMI** when DDC/CI is unavailable.
- Displays with no hardware brightness control get **software dimming** via a click-through overlay, so every screen stays adjustable.
- A master **All displays** slider that follows all monitors.
- **Presets** (Work, Evening, Night) in the window and the tray menu, editable in Settings, each optionally limited to one display.
- **Smooth fades** when applying presets and schedule activation.
- **Warmth / blue-light reduction** using per-display gamma ramps, plus optional gamma-based dimming for displays without hardware brightness.
- **Remembers** each display's level and restores it on launch.
- **Layout map** showing how Windows has arranged the displays.
- **Link display sliders** so per-display changes stay in sync.
- **Battery-aware dimming** that applies while the laptop runs on battery and restores on AC.
- **Idle auto-dim** after a configurable period without input, restoring on activity.
- **App profiles** that apply per-display brightness, warmth, gamma and contrast targets when a chosen application is in the foreground, with manual override, lock-screen pause, and tray pinning.
- **Ambient-light adaptation** that adjusts each display from a Windows light sensor, or a manual room-brightness fallback, with per-monitor curves, hysteresis and smoothing.
- **Workspaces** that detect a saved display arrangement (home, office, laptop-only), apply base brightness/warmth/gamma/contrast and link groups, and offer to save unknown arrangements.
- **Color calibration** per display (Kelvin, gamma, contrast) with DDC RGB-gain where supported, gamma-ramp fallback, and a Match-to-reference helper for mixed-brand monitors.
- **Advanced monitor controls** for supported DDC displays: brightness, contrast, color preset, input source, volume, RGB gain and confirmed power modes (Standby/Suspend/Power off).
- **HDR/SDR brightness management**: prefers DDC/WMI hardware brightness; uses Windows SDR white-level control on HDR displays without hardware brightness; never silently applies ineffective overlay/gamma dimming on HDR; Advanced window exposes HDR SDR brightness when supported, with baseline restore.
- **Bundled compatibility database** keyed by hardware ID with model/firmware/connection notes, supported VCPs, color controls, safe brightness ranges, DDC delay/retries, input-source maps, quirks, test results and source/verified provenance; bundled offline, hash-verified optional updates, and a community submission issue template.
- **Compatibility probe/submission runner**: Diagnostics → Compatibility copies a redacted, schema-valid database JSON entry generated from the live probe with per-test PASS/SKIP results; no automatic upload.
- **Local REST API** (disabled by default, loopback-only, token-authenticated) for GET status/displays, setting brightness, applying profiles, blackout and SSE events, with PowerShell/curl/Home Assistant/Stream Deck examples in [docs/integrations.md](docs/integrations.md).
- **Optional secure LAN / phone control** (off by default, explicit opt-in): HTTPS with a local self-signed certificate, one-time pairing code, per-device tokens with revocation, failed-attempt rate limiting, built-in mobile web app, audit log and a visible banner while LAN access is enabled.
- **Reliability KPI diagnostics and release gate**: startup-to-interactive time, working set and idle CPU appear in Diagnostics against targets; `scripts/release-gate.ps1` checks version/README consistency, compatibility checksum, build, tests, publish and smoke.
- **Automated hardware validation harness**: deterministic simulated DDC/WMI failure-injection/restore/soak tests run in CI; `scripts/hardware-lab.ps1` runs an opt-in probe on real monitors and writes timestamped JSON + Markdown matrix reports (`Lighter.exe --lab-report <path>`) without destructive power actions.
- **Optional AI rule assistant** with offline natural-language templates, JSON preview, strict validation and explicit Apply/Save; optional OpenAI-compatible provider is disabled by default and nothing is sent unless opted in.
- **Separate settings pages** for Presets, Hotkeys, Schedules, Color, Automation, Ambient, Calibration, Workspaces, Profiles, Rules, Assistant, Integration and Updates, with a scrollable sidebar and Diagnostics.
- **Reliability safeguards**: session-lock and display-off automation pause, HDR/10-bit mode reporting, compatibility/quirks reporting, sleep/wake and hot-plug refresh, crash/crash-recovery handling and update rollback.
- **Settings export/import** for backup or moving to another PC.
- **Reapplies after sleep/wake, hot-plug, and display-mode changes.**
- **Configurable global hotkeys** for master up/down and show/hide.
- **Start with Windows**, and optional **close/minimize to tray**.
- **Single instance** — launching again brings the existing window forward.
- **Command line and `lighter://` automation** for scripts and Stream Deck.
- **Quick controls panel** (Fluent-style borderless rounded flyout with system backdrop fallback, keyboard access and screen-reader labels) and a per-display tray menu with preset levels.
- **First-run onboarding** explaining per-display/master sliders, presets, close-to-tray behavior, the hidden-icons/taskbar icon and the show/hide hotkey; dismissible and remembered.
- **Multi-language support** with runtime language selector (System default, English, Bahasa Melayu), localized shell/sidebar/quick panel/tray menu/onboarding/settings headings, and English fallback.
- **Start minimized** to the tray, with a matching installer option.
- **Per-display schedules** — multiple time windows, each targeting all displays or a single display, with optional **sunset → sunrise** timing based on your latitude/longitude.
- **Diagnostics** report with per-display backend, DDC/CI errors, probe timing, compatibility entry/quirks, HDR/10-bit mode, calibration state and automation reasoning, plus an exportable diagnostics zip and redacted compatibility report copy for the GitHub issue template.
- **DDC/CI retries** driven by compatibility timing, safe brightness ranges, and **update rollback** if a new build fails to start.
- **Built-in updater** with SHA-256 checksum verification and Authenticode publisher checks.
- **Automated tests** covering rule matching, precedence/merging, overrides, ambient hysteresis, workspace signatures, calibration, API/auth/validation, compatibility parsing/fallback, AI schema validation and update trust.
- Automatic re-scan when a display is connected or disconnected.
- A notification-area icon: double-click to show the window, right-click to exit.
- Clean, dark WPF interface with no background services or separate processes.

## Requirements

- Windows 10 or newer (64-bit).
- [.NET 9 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/9.0) for the
  framework-dependent build, or use a self-contained publish (see below).
- For external monitors, DDC/CI must be enabled in the monitor's on-screen menu. It is
  enabled by default on most displays.

## Build and run

```powershell
git clone https://github.com/hkaiman/lighter.git
cd lighter
dotnet build Lighter.sln -c Release
dotnet run --project src/Lighter/Lighter.csproj -c Release
```

## Publish a standalone executable

The app can be published as a single self-contained executable so the target machine does
not need the .NET runtime installed:

```powershell
.\scripts\publish.ps1
```

The output is written to `dist\Lighter.exe`.

## Download

Download the latest Windows installer or portable `Lighter.exe` from
[GitHub Releases](https://github.com/hkaiman/lighter/releases).

Lighter's Windows releases are signed with a PFX code-signing certificate.

## Install

Download the installer or the portable `Lighter.exe` from
[GitHub Releases](https://github.com/hkaiman/lighter/releases). The installer is per-user and
does not require administrator rights; it installs to `%LOCALAPPDATA%\Programs\Lighter`. It
offers an optional "Start Lighter when Windows starts" task and registers `lighter://` links.

## Settings

Open **Settings** from the sidebar to edit presets (including which display a preset targets),
record new hotkeys, add per-display and sunrise/sunset schedules, adjust warmth or gamma dimming,
choose start-minimized and URI registration, configure battery dimming, export or import settings,
and check for updates. The sidebar keeps Displays,
settings categories, and Diagnostics on one page; settings are staged until you press **Save**,
with **Discard** to revert. Settings are applied immediately after saving and stored alongside
the brightness levels.

## Command line and URI

Lighter accepts commands directly or through the `lighter://` protocol. If Lighter is already
running, the command is forwarded over a local named pipe; if not, Lighter starts and applies
it once displays are loaded.

```powershell
Lighter.exe --set all 40          # all displays to 40%
Lighter.exe --set 2 35            # display 2 to 35%
Lighter.exe --preset Night        # apply a preset
Lighter.exe --show                # reveal the main window
Lighter.exe --quick               # open the quick controls panel
```

```text
lighter://set?display=2&value=40
lighter://set?value=70
lighter://preset?name=Night
lighter://show
lighter://quick
```

The installer registers the protocol automatically. For a portable copy, run
`Lighter.exe --register-uri` once (or use Settings → Integration), and
`Lighter.exe --unregister-uri` to remove it.

## Updates

Lighter checks GitHub Releases on launch. When a newer version is available, an **Update**
button appears in the header; the Settings window can also check manually. Before installing,
the download is checked against the release's SHA-256 checksum, and if the running build is
signed the update must be signed by the same publisher. The portable exe and per-user install
update in place and restart automatically.

## Tests

```powershell
dotnet test Lighter.sln -c Release
```

The tests cover hotkeys, schedules, brightness mapping, gamma ramps, CLI/URI parsing, and update
trust. They run in CI on every push.

A UI smoke test starts the published app, loads the window, and exits:

```powershell
.\scripts\smoke-test.ps1
```

## Hardening

- Crash logs live in `%LOCALAPPDATA%\Lighter\logs`; the Diagnostics page can export a zip with
  the report, settings, and logs.
- DDC/CI writes retry automatically before falling back.
- The updater rolls back to the previous executable if the new build does not stay running.
- The manual hardware validation checklist is in
  [docs/hardware-testing.md](docs/hardware-testing.md).

## Code signing

The release workflow signs releases with a PFX code-signing certificate using `signtool` and the
DigiCert RFC 3161 timestamp service. Configure these repository secrets:

- `SIGNING_PFX_BASE64` - base64 of a code-signing `.pfx` file.
- `SIGNING_PFX_PASSWORD` - its password.

Both secrets are required; the release job fails before publishing if either is missing. Signing
happens before the checksums are generated, and the portable exe is signed before the installer is
built so the embedded executable is signed too.

## How it works

- **DDC/CI** — Display monitors are enumerated with `EnumDisplayMonitors`, and their
  physical handles are opened through `dxva2.dll`. Brightness is read and written with the
  VCP `0x10` feature (`GetMonitorBrightness` / `SetMonitorBrightness`, with
  `GetVCPFeatureAndVCPFeatureReply` / `SetVCPFeature` as a fallback).
- **Advanced controls** — Where the monitor supports them, contrast (`0x12`), color preset
  (`0x14`), and input source (`0x60`) are read and written with the same VCP API. The
  Advanced button appears on each DDC-capable display.
- **Color** — Warmth and optional software gamma dimming use `SetDeviceGammaRamp` per display.
  Ramps are restored when the app exits. If it is force-killed, a marker file lets the next
  launch reset the ramp before applying the saved settings.
- **Schedules** — Each schedule captures the current level of its target displays, applies the
  scheduled level during its window, and restores the captured levels when it ends. Schedule
  changes are not written back as the user's saved brightness.
- **Updates** — The release workflow publishes `Lighter.exe.sha256`. The updater verifies that
  checksum and validates Authenticode signatures: signed builds only accept updates signed by
  the same publisher.
- **WMI** — Built-in laptop panels generally do not expose DDC/CI. When a panel is detected
  without a physical DDC handle, Lighter matches it by hardware ID and controls it through
  `root\wmi` (`WmiMonitorBrightness` / `WmiMonitorBrightnessMethods`).
- **Software dimming** — When neither backend is available (virtual displays, DDC/CI disabled,
  docks or capture paths that drop DDC), Lighter places a click-through black overlay exactly
  over that monitor and scales its opacity with the slider. This darkens the image but cannot
  change a physical backlight.
- **Settings** — Brightness levels are saved to `%LOCALAPPDATA%\Lighter\settings.json` and
  keyed by monitor hardware ID. "Start with Windows" registers the app under the current
  user's `Run` key in the registry.
- **Resilience** — A single-instance mutex prevents duplicate copies. On wake from sleep the
  app re-enumerates displays and force-reapplies the saved levels. The Diagnostics window
  shows the active backend and DDC/CI error codes for each display.

## Notes and limitations

- Some monitors ignore DDC/CI commands while they are asleep or during input switching; try
  moving the slider again after the display wakes.
- Virtual displays, remote-session displays, and some TV inputs do not support a hardware
  backlight. They use software dimming instead; secure desktop screens (UAC/login), some
  protected content, and HDR surfaces may not be dimmed, and the overlay appears in screenshots.
- Brightness is a hardware setting, so it applies to the monitor itself regardless of the
  active source or HDR mode. Software dimming only affects what is currently drawn on screen.
- Gamma-based warmth/dimming is restored on normal exit, and recovered on the next launch if
  the process was force-killed. If it is never relaunched, the tint may remain until Windows
  resets the ramp (sign-out or driver restart).

## Roadmap

Phase 15 of the Adaptive Engine (simulated DDC/WMI harness, opt-in hardware lab report and matrix generation) shipped in v1.29.1, completing Phases 0–15. The v2.0 release gate remains: real-hardware matrix validation, HDR/10-bit/ACM/GPU checks, measured KPIs, UX/full-localization polish and signed distribution/release notes. Details are in
[docs/adaptive-engine-roadmap.md](docs/adaptive-engine-roadmap.md).

## License

[MIT](LICENSE)






