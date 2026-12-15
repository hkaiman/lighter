using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Lighter.Models;

namespace Lighter.Services;

public sealed class MonitorService : IDisposable
{
    private const byte VcpContrast = 0x12;
    private const byte VcpColorPreset = 0x14;
    private const byte VcpInputSource = 0x60;
    private const byte VcpRgbGainRed = 0x16;
    private const byte VcpRgbGainGreen = 0x18;
    private const byte VcpRgbGainBlue = 0x1A;
    private const byte VcpVolume = 0x62;
    private const byte VcpPowerMode = 0xD6;

    private readonly object _gate = new();
    private readonly WmiBrightnessService _wmi = new();
    private readonly CompatibilityDatabaseService _compatibility = CompatibilityDatabaseService.Load();
    private readonly List<MonitorDevice> _devices = new();
    private bool _disposed;

    public IReadOnlyList<MonitorDevice> Refresh()
    {
        lock (_gate)
        {
            DestroyHandles();

            var found = new List<MonitorDevice>();
            NativeMethods.MonitorEnumProc callback = (IntPtr monitor, IntPtr hdc, ref NativeMethods.Rect rect, IntPtr data) =>
            {
                Collect(monitor, found);
                return true;
            };

            NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, callback, IntPtr.Zero);
            GC.KeepAlive(callback);

            var ordered = found
                .OrderBy(d => d.Left)
                .ThenBy(d => d.Top)
                .ToList();

            for (var i = 0; i < ordered.Count; i++)
            {
                ordered[i].Number = i + 1;
            }

            AttachWmi(ordered);

            foreach (var device in ordered.Where(d => !d.Supported))
            {
                device.Percent = 100;
            }

            _devices.Clear();
            _devices.AddRange(ordered);
            return ordered.ToList();
        }
    }

    public bool SetBrightness(MonitorDevice device, int percent)
    {
        lock (_gate)
        {
            if (_disposed || !device.Supported)
            {
                return false;
            }

            percent = Math.Clamp(percent, Math.Max(0, device.SafeMinPercent), Math.Min(100, device.SafeMaxPercent));

            if (device.Backend == BrightnessBackend.Wmi)
            {
                if (string.IsNullOrEmpty(device.WmiInstance))
                {
                    return false;
                }

                var wmiOk = _wmi.Set(device.WmiInstance, percent);
                if (wmiOk)
                {
                    device.Percent = percent;
                }

                return wmiOk;
            }

            if (device.Handle == IntPtr.Zero)
            {
                return false;
            }

            var value = BrightnessScale.ToNative(
                percent,
                (uint)Math.Max(0, device.Minimum),
                (uint)Math.Max(0, device.Maximum));

            var ok = NativeMethods.SetMonitorBrightness(device.Handle, value);
            if (!ok)
            {
                ok = NativeMethods.SetVCPFeature(device.Handle, NativeMethods.VcpBrightness, value);
            }

            if (ok)
            {
                device.Percent = percent;
            }

            return ok;
        }
    }

    public bool SetContrast(MonitorDevice device, int percent)
    {
        lock (_gate)
        {
            if (_disposed || device.Handle == IntPtr.Zero || !device.SupportsContrast || device.ContrastMaximum <= 0)
            {
                return false;
            }

            var clamped = Math.Clamp(percent, 0, 100);
            var value = (uint)Math.Round(device.ContrastMaximum * (clamped / 100.0));
            var ok = SetVcpWithRetry(device.Handle, VcpContrast, value, device.DdcDelayMs, device.DdcRetries);
            if (ok)
            {
                device.Contrast = (int)value;
            }

            return ok;
        }
    }

    public bool SetColorPreset(MonitorDevice device, int value)
    {
        lock (_gate)
        {
            if (_disposed || device.Handle == IntPtr.Zero || !device.SupportsColorPreset)
            {
                return false;
            }

            var ok = SetVcpWithRetry(device.Handle, VcpColorPreset, (uint)value, device.DdcDelayMs, device.DdcRetries);
            if (ok)
            {
                device.ColorPreset = value;
            }

            return ok;
        }
    }

    public bool SetRgbGain(MonitorDevice device, double red, double green, double blue)
    {
        lock (_gate)
        {
            if (_disposed
                || device.Handle == IntPtr.Zero
                || !device.SupportsRgbGain
                || device.RgbGainMaximum <= 0)
            {
                return false;
            }

            var maximum = (uint)device.RgbGainMaximum;
            var redValue = (uint)Math.Round(maximum * Math.Clamp(red, 0, 1));
            var greenValue = (uint)Math.Round(maximum * Math.Clamp(green, 0, 1));
            var blueValue = (uint)Math.Round(maximum * Math.Clamp(blue, 0, 1));

            var ok = SetVcpWithRetry(device.Handle, VcpRgbGainRed, redValue, device.DdcDelayMs, device.DdcRetries);
            ok &= SetVcpWithRetry(device.Handle, VcpRgbGainGreen, greenValue, device.DdcDelayMs, device.DdcRetries);
            ok &= SetVcpWithRetry(device.Handle, VcpRgbGainBlue, blueValue, device.DdcDelayMs, device.DdcRetries);
            return ok;
        }
    }

    public bool SetVolume(MonitorDevice device, int percent)
    {
        lock (_gate)
        {
            if (_disposed || device.Handle == IntPtr.Zero || !device.SupportsVolume || device.VolumeMaximum <= 0)
            {
                return false;
            }

            var clamped = Math.Clamp(percent, 0, 100);
            var value = (uint)Math.Round(device.VolumeMaximum * (clamped / 100.0));
            var ok = SetVcpWithRetry(device.Handle, VcpVolume, value, device.DdcDelayMs, device.DdcRetries);
            if (ok)
            {
                device.Volume = (int)value;
            }

            return ok;
        }
    }

    public bool SetPowerMode(MonitorDevice device, int mode)
    {
        lock (_gate)
        {
            if (_disposed || device.Handle == IntPtr.Zero || !device.SupportsPowerMode)
            {
                return false;
            }

            var ok = SetVcpWithRetry(device.Handle, VcpPowerMode, (uint)mode, device.DdcDelayMs, device.DdcRetries);
            if (ok)
            {
                device.PowerMode = mode;
            }

            return ok;
        }
    }

    public bool SetInputSource(MonitorDevice device, int value)
    {
        lock (_gate)
        {
            if (_disposed || device.Handle == IntPtr.Zero || !device.SupportsInputSource)
            {
                return false;
            }

            var ok = SetVcpWithRetry(device.Handle, VcpInputSource, (uint)value, device.DdcDelayMs, device.DdcRetries);
            if (ok)
            {
                device.InputSource = value;
            }

            return ok;
        }
    }

    private void Collect(IntPtr monitor, List<MonitorDevice> target)
    {
        var info = new NativeMethods.MonitorInfoEx
        {
            Size = Marshal.SizeOf<NativeMethods.MonitorInfoEx>(),
            Device = string.Empty
        };

        if (!NativeMethods.GetMonitorInfo(monitor, ref info))
        {
            return;
        }

        var width = info.Monitor.Right - info.Monitor.Left;
        var height = info.Monitor.Bottom - info.Monitor.Top;
        var isPrimary = (info.Flags & NativeMethods.MonitorInfoPrimary) != 0;
        var hardwareId = GetHardwareId(info.Device);

        if (!NativeMethods.GetNumberOfPhysicalMonitorsFromHMONITOR(monitor, out var count) || count == 0)
        {
            target.Add(new MonitorDevice
            {
                DeviceName = info.Device,
                HardwareId = hardwareId,
                Width = width,
                Height = height,
                Left = info.Monitor.Left,
                Top = info.Monitor.Top,
                IsPrimary = isPrimary,
                Diagnostics = "No physical monitor handle exposed by Windows."
            });
            return;
        }

        var physical = new NativeMethods.PhysicalMonitor[count];
        if (!NativeMethods.GetPhysicalMonitorsFromHMONITOR(monitor, count, physical))
        {
            target.Add(new MonitorDevice
            {
                DeviceName = info.Device,
                HardwareId = hardwareId,
                Width = width,
                Height = height,
                Left = info.Monitor.Left,
                Top = info.Monitor.Top,
                IsPrimary = isPrimary,
                Diagnostics = $"GetPhysicalMonitorsFromHMONITOR failed (error {Marshal.GetLastWin32Error()})."
            });
            return;
        }

        foreach (var monitorHandle in physical)
        {
            var device = new MonitorDevice
            {
                Handle = monitorHandle.Handle,
                DeviceName = info.Device,
                Description = monitorHandle.Description?.Trim() ?? string.Empty,
                HardwareId = hardwareId,
                Width = width,
                Height = height,
                Left = info.Monitor.Left,
                Top = info.Monitor.Top,
                IsPrimary = isPrimary
            };

            var probe = Stopwatch.StartNew();
            ReadBrightness(device);
            probe.Stop();
            device.ProbeMilliseconds = (int)probe.ElapsedMilliseconds;
            ApplyCompatibility(device);
            var colorState = DisplayColorProbe.QueryFor(device.DeviceName);
            if (colorState is not null)
            {
                device.HdrEnabled = colorState.HdrEnabled;
                device.TenBit = colorState.TenBit;
            }

            if (DisplayColorProbe.TryGetSdrWhiteLevel(device.DeviceName, out var whiteLevel))
            {
                device.SupportsSdrWhiteLevel = true;
                device.SdrWhiteLevel = whiteLevel;
            }

            target.Add(device);
        }
    }

    private static void ReadBrightness(MonitorDevice device)
    {
        if (device.Handle == IntPtr.Zero)
        {
            device.Diagnostics = "No physical DDC handle exposed by Windows.";
            return;
        }

        if (NativeMethods.GetMonitorBrightness(device.Handle, out var min, out var current, out var max)
            && max > min)
        {
            device.Minimum = (int)min;
            device.Maximum = (int)max;
            device.Percent = BrightnessScale.ToPercent(current, min, max);
            device.Supported = true;
            device.Diagnostics = $"DDC/CI OK via GetMonitorBrightness (range {min}-{max}).";
        }
        else
        {
            var brightnessError = Marshal.GetLastWin32Error();

            if (NativeMethods.GetVCPFeatureAndVCPFeatureReply(
                    device.Handle,
                    NativeMethods.VcpBrightness,
                    out _,
                    out var vcpCurrent,
                    out var vcpMax)
                && vcpMax > 0)
            {
                device.Minimum = 0;
                device.Maximum = (int)vcpMax;
                device.Percent = BrightnessScale.ToPercent(vcpCurrent, 0, vcpMax);
                device.Supported = true;
                device.Diagnostics = $"DDC/CI OK via VCP 0x10 (max {vcpMax}).";
            }
            else
            {
                var vcpError = Marshal.GetLastWin32Error();
                device.Diagnostics = $"DDC/CI unavailable (GetMonitorBrightness error {brightnessError}, VCP 0x10 error {vcpError}).";
            }
        }

        ReadAdvanced(device);
    }

    private static void ReadAdvanced(MonitorDevice device)
    {
        var notes = new List<string>();

        if (TryGetVcp(device.Handle, VcpContrast, out var contrast, out var contrastMax))
        {
            device.SupportsContrast = true;
            device.Contrast = (int)contrast;
            device.ContrastMaximum = (int)contrastMax;
            notes.Add($"contrast {contrast}/{contrastMax}");
        }

        if (TryGetVcp(device.Handle, VcpColorPreset, out var colorPreset, out var colorPresetMax))
        {
            device.SupportsColorPreset = true;
            device.ColorPreset = (int)colorPreset;
            device.ColorPresetMaximum = (int)colorPresetMax;
            notes.Add($"color preset {colorPreset}");
        }

        if (TryGetVcp(device.Handle, VcpInputSource, out var input, out var inputMax))
        {
            device.SupportsInputSource = true;
            device.InputSource = (int)input;
            device.InputSourceMaximum = (int)inputMax;
            notes.Add($"input source {input}");
        }

        if (TryGetVcp(device.Handle, VcpRgbGainRed, out var red, out var redMax)
            && TryGetVcp(device.Handle, VcpRgbGainGreen, out var green, out var greenMax)
            && TryGetVcp(device.Handle, VcpRgbGainBlue, out var blue, out var blueMax))
        {
            device.SupportsRgbGain = true;
            device.RgbGainMaximum = (int)Math.Max(redMax, Math.Max(greenMax, blueMax));
            notes.Add($"RGB gain {red}/{green}/{blue} max {device.RgbGainMaximum}");
        }

        if (TryGetVcp(device.Handle, VcpVolume, out var volume, out var volumeMax))
        {
            device.SupportsVolume = true;
            device.Volume = (int)volume;
            device.VolumeMaximum = (int)volumeMax;
            notes.Add($"volume {volume}/{volumeMax}");
        }

        if (TryGetVcp(device.Handle, VcpPowerMode, out var powerMode, out _))
        {
            device.SupportsPowerMode = true;
            device.PowerMode = (int)powerMode;
            notes.Add($"power mode {powerMode}");
        }

        if (notes.Count > 0)
        {
            device.Diagnostics += " Advanced: " + string.Join(", ", notes) + ".";
        }
    }

    private static bool SetBrightnessWithRetry(IntPtr handle, uint value)
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            if (NativeMethods.SetMonitorBrightness(handle, value)
                || NativeMethods.SetVCPFeature(handle, NativeMethods.VcpBrightness, value))
            {
                return true;
            }

            Thread.Sleep(40);
        }

        return false;
    }

    private void ApplyCompatibility(MonitorDevice device)
        => CompatibilityDatabaseService.ApplyTo(device, _compatibility.Database.FindEntry(device.HardwareId));

    private static bool SetVcpWithRetry(IntPtr handle, byte code, uint value, int delayMs = 40, int retries = 3)
    {
        var attempts = Math.Clamp(retries, 1, 10);
        var delay = Math.Clamp(delayMs, 0, 2000);

        for (var attempt = 0; attempt < attempts; attempt++)
        {
            if (NativeMethods.SetVCPFeature(handle, code, value))
            {
                return true;
            }

            if (attempt + 1 < attempts)
            {
                Thread.Sleep(delay);
            }
        }

        return false;
    }

    private static bool TryGetVcp(IntPtr handle, byte code, out uint current, out uint maximum)
    {
        if (NativeMethods.GetVCPFeatureAndVCPFeatureReply(handle, code, out _, out current, out maximum)
            && maximum > 0)
        {
            return true;
        }

        current = 0;
        maximum = 0;
        return false;
    }

    private void AttachWmi(List<MonitorDevice> devices)
    {
        if (!_wmi.TryRead(out var state) || state is null)
        {
            return;
        }

        var wmiHardwareId = ExtractHardwareId(state.InstanceName);

        MonitorDevice? target = null;
        if (!string.IsNullOrEmpty(wmiHardwareId))
        {
            target = devices.FirstOrDefault(d =>
                !d.Supported
                && string.Equals(d.HardwareId, wmiHardwareId, StringComparison.OrdinalIgnoreCase));
        }

        target ??= devices.FirstOrDefault(d => !d.Supported && d.Handle == IntPtr.Zero);

        if (target is null)
        {
            return;
        }

        target.Backend = BrightnessBackend.Wmi;
        target.WmiInstance = state.InstanceName;
        target.Minimum = 0;
        target.Maximum = 100;
        target.Percent = state.Percent;
        target.Supported = true;

        var wmiNote = $"WMI OK ({state.InstanceName}).";
        target.Diagnostics = string.IsNullOrWhiteSpace(target.Diagnostics)
            ? wmiNote
            : $"{target.Diagnostics} {wmiNote}";
    }

    private static string GetHardwareId(string deviceName)
    {
        try
        {
            var device = new NativeMethods.DisplayDevice
            {
                Size = Marshal.SizeOf<NativeMethods.DisplayDevice>()
            };

            if (NativeMethods.EnumDisplayDevices(deviceName, 0, ref device, 0))
            {
                return ExtractHardwareId(device.DeviceId) ?? string.Empty;
            }
        }
        catch
        {
            // ignore and fall back to no hardware id
        }

        return string.Empty;
    }

    private static string? ExtractHardwareId(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        var parts = id.Split('\\', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length >= 2 ? parts[1] : null;
    }

    private void DestroyHandles()
    {
        foreach (var device in _devices)
        {
            if (device.Handle != IntPtr.Zero)
            {
                NativeMethods.DestroyPhysicalMonitor(device.Handle);
            }
        }

        _devices.Clear();
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            DestroyHandles();
        }
    }
}





