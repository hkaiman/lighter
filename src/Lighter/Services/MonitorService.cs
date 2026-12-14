using System.Runtime.InteropServices;
using Lighter.Models;

namespace Lighter.Services;

public sealed class MonitorService : IDisposable
{
    private readonly object _gate = new();
    private readonly WmiBrightnessService _wmi = new();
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

            percent = Math.Clamp(percent, 0, 100);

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

            var range = device.Maximum - device.Minimum;
            var value = (uint)Math.Round(device.Minimum + range * (percent / 100.0));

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

    private static void Collect(IntPtr monitor, List<MonitorDevice> target)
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

            ReadBrightness(device);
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
            device.Percent = ToPercent(current, min, max);
            device.Supported = true;
            device.Diagnostics = $"DDC/CI OK via GetMonitorBrightness (range {min}-{max}).";
            return;
        }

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
            device.Percent = ToPercent(vcpCurrent, 0, vcpMax);
            device.Supported = true;
            device.Diagnostics = $"DDC/CI OK via VCP 0x10 (max {vcpMax}).";
            return;
        }

        var vcpError = Marshal.GetLastWin32Error();
        device.Diagnostics = $"DDC/CI unavailable (GetMonitorBrightness error {brightnessError}, VCP 0x10 error {vcpError}).";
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

    private static int ToPercent(uint value, uint min, uint max)
    {
        if (max <= min)
        {
            return 0;
        }

        var ratio = (value - min) / (double)(max - min);
        return (int)Math.Round(Math.Clamp(ratio, 0.0, 1.0) * 100.0);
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




