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
- A master **All displays** slider that follows the supported monitors.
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

## How it works

- **DDC/CI** — Display monitors are enumerated with `EnumDisplayMonitors`, and their
  physical handles are opened through `dxva2.dll`. Brightness is read and written with the
  VCP `0x10` feature (`GetMonitorBrightness` / `SetMonitorBrightness`, with
  `GetVCPFeatureAndVCPFeatureReply` / `SetVCPFeature` as a fallback).
- **WMI** — Built-in laptop panels generally do not expose DDC/CI. When a panel is detected
  without a physical DDC handle, Lighter matches it by hardware ID and controls it through
  `root\wmi` (`WmiMonitorBrightness` / `WmiMonitorBrightnessMethods`).
- Displays that expose neither backend are still listed, but marked as unavailable instead
  of being silently hidden.

## Notes and limitations

- Some monitors ignore DDC/CI commands while they are asleep or during input switching; try
  moving the slider again after the display wakes.
- Virtual displays, remote-session displays, and some TV inputs do not support brightness
  control. They will appear with "Brightness control is not available".
- Brightness is a hardware setting, so it applies to the monitor itself regardless of the
  active source or HDR mode.

## License

[MIT](LICENSE)
