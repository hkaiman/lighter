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
- **Settings export/import** for backup or moving to another PC.
- **Reapplies after sleep/wake, hot-plug, and display-mode changes.**
- **Configurable global hotkeys** for master up/down and show/hide.
- **Start with Windows**, and optional **close/minimize to tray**.
- **Single instance** â€” launching again brings the existing window forward.
- **Command line and `lighter://` automation** for scripts and Stream Deck.
- **Quick controls panel** and a per-display tray menu with preset levels.
- **Start minimized** to the tray, with a matching installer option.
- **Advanced DDC/CI controls** on supported monitors: contrast, color preset, and input source.
- **Per-display schedules** â€” multiple time windows, each targeting all displays or a single display, with optional **sunset â†’ sunrise** timing based on your latitude/longitude.
- **Diagnostics** report with per-display backend and DDC/CI error details, plus an exportable diagnostics zip with settings and crash logs.
- **DDC/CI retries** for flaky writes, and **update rollback** if a new build fails to start.
- **Built-in updater** with SHA-256 checksum verification and Authenticode publisher checks.
- **Automated tests** for hotkeys, schedules, brightness mapping, gamma ramps, and update trust.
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

Lighter's Windows releases are signed through the
[SignPath Foundation](https://signpath.io/foundation) open-source code signing program.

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
`Lighter.exe --register-uri` once (or use Settings â†’ Integration), and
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

The release workflow supports three signing options. Precedence is **SignPath**, then
**Azure Artifact Signing**, then a **PFX**.

**Option A: SignPath (recommended for open source)**

Apply to [SignPath](https://signpath.io/foundation), install the SignPath GitHub App, and create
a project linked to this repository with a signing policy and artifact configuration. A sample
artifact configuration for the single-exe zip archives is in
[docs/signpath-artifact-config.xml](docs/signpath-artifact-config.xml).

Repository secrets:

- `SIGNPATH_API_TOKEN`
- `SIGNPATH_ORGANIZATION_ID`
- `SIGNPATH_PROJECT_SLUG`
- `SIGNPATH_SIGNING_POLICY_SLUG`
- `SIGNPATH_ARTIFACT_CONFIGURATION_SLUG`

The workflow uploads the unsigned exe, waits for SignPath, restores the signed exe, builds the
installer, and signs the installer the same way.

**Option B: Azure Artifact Signing** (formerly Trusted Signing)

- `AZURE_TENANT_ID`
- `AZURE_CLIENT_ID`
- `AZURE_CLIENT_SECRET`
- `AZURE_SIGNING_ENDPOINT` - for example `https://eus.codesigning.azure.net/`
- `AZURE_SIGNING_ACCOUNT` - the Artifact Signing account name.
- `AZURE_SIGNING_PROFILE` - the certificate profile name.

This uses `azure/artifact-signing-action@v2`. The Azure app registration needs the
**Artifact Signing Certificate Profile Signer** role on the account. OIDC/federated credentials
are preferable to a client secret for production. See the
[Azure Artifact Signing documentation](https://learn.microsoft.com/azure/trusted-signing/).

**Option C: PFX certificate**

- `SIGNING_PFX_BASE64` - base64 of a code-signing `.pfx` file.
- `SIGNING_PFX_PASSWORD` - its password.

Without any option the release is published unsigned, so Windows SmartScreen may warn on first
run. Signing happens before the checksums are generated, and the portable exe is signed before
the installer is built so the embedded executable is signed too.

## How it works

- **DDC/CI** â€” Display monitors are enumerated with `EnumDisplayMonitors`, and their
  physical handles are opened through `dxva2.dll`. Brightness is read and written with the
  VCP `0x10` feature (`GetMonitorBrightness` / `SetMonitorBrightness`, with
  `GetVCPFeatureAndVCPFeatureReply` / `SetVCPFeature` as a fallback).
- **Advanced controls** â€” Where the monitor supports them, contrast (`0x12`), color preset
  (`0x14`), and input source (`0x60`) are read and written with the same VCP API. The
  Advanced button appears on each DDC-capable display.
- **Color** â€” Warmth and optional software gamma dimming use `SetDeviceGammaRamp` per display.
  Ramps are restored when the app exits. If it is force-killed, a marker file lets the next
  launch reset the ramp before applying the saved settings.
- **Schedules** â€” Each schedule captures the current level of its target displays, applies the
  scheduled level during its window, and restores the captured levels when it ends. Schedule
  changes are not written back as the user's saved brightness.
- **Updates** â€” The release workflow publishes `Lighter.exe.sha256`. The updater verifies that
  checksum and validates Authenticode signatures: signed builds only accept updates signed by
  the same publisher.
- **WMI** â€” Built-in laptop panels generally do not expose DDC/CI. When a panel is detected
  without a physical DDC handle, Lighter matches it by hardware ID and controls it through
  `root\wmi` (`WmiMonitorBrightness` / `WmiMonitorBrightnessMethods`).
- **Software dimming** â€” When neither backend is available (virtual displays, DDC/CI disabled,
  docks or capture paths that drop DDC), Lighter places a click-through black overlay exactly
  over that monitor and scales its opacity with the slider. This darkens the image but cannot
  change a physical backlight.
- **Settings** â€” Brightness levels are saved to `%LOCALAPPDATA%\Lighter\settings.json` and
  keyed by monitor hardware ID. "Start with Windows" registers the app under the current
  user's `Run` key in the registry.
- **Resilience** â€” A single-instance mutex prevents duplicate copies. On wake from sleep the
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

Phase 0 of the Adaptive Engine (context capture, priority resolver, coalesced writes) shipped in v1.14.0. The phased plan for the Lighter Adaptive Engine — context-aware app profiles, ambient light,
workspaces, color matching, OSD replacement, remote API and optional AI — is in
[docs/adaptive-engine-roadmap.md](docs/adaptive-engine-roadmap.md).

## License

[MIT](LICENSE)





