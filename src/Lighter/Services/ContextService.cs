using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Lighter.Models;
using Lighter.ViewModels;

namespace Lighter.Services;

public static class ContextService
{
    public static ContextSnapshot Capture(IReadOnlyList<MonitorViewModel> monitors)
    {
        var locked = IsSessionLocked();
        var foreground = GetForegroundWindow();
        var processName = GetProcessName(foreground);
        var fullscreen = !locked && IsFullscreen(foreground, monitors);
        var power = SystemInformation.PowerStatus;
        var onBattery = power.PowerLineStatus == PowerLineStatus.Offline;
        var batteryPercent = power.BatteryLifePercent is >= 0 and <= 1
            ? (int)Math.Round(power.BatteryLifePercent * 100)
            : (int?)null;

        return new ContextSnapshot(
            DateTime.Now,
            processName,
            fullscreen,
            onBattery,
            batteryPercent,
            GetIdleTime(),
            DateTime.Now.TimeOfDay,
            BuildTopology(monitors),
            locked);
    }

    public static bool IsSessionLocked()
    {
        var desktop = OpenInputDesktop(0, false, 0x0001);
        if (desktop == IntPtr.Zero)
        {
            return true;
        }

        CloseDesktop(desktop);

        var foreground = GetForegroundWindow();
        var process = GetProcessName(foreground);
        return string.Equals(process, "LockApp", StringComparison.OrdinalIgnoreCase)
            || string.Equals(process, "LogonUI", StringComparison.OrdinalIgnoreCase);
    }

    public static string? GetProcessName(IntPtr window)
    {
        if (window == IntPtr.Zero)
        {
            return null;
        }

        GetWindowThreadProcessId(window, out var processId);
        if (processId == 0)
        {
            return null;
        }

        try
        {
            using var process = Process.GetProcessById((int)processId);
            return process.ProcessName;
        }
        catch
        {
            return null;
        }
    }

    public static TimeSpan GetIdleTime()
    {
        var info = new NativeMethods.LastInputInfo
        {
            Size = (uint)Marshal.SizeOf<NativeMethods.LastInputInfo>()
        };

        if (!NativeMethods.GetLastInputInfo(ref info))
        {
            return TimeSpan.Zero;
        }

        var elapsed = unchecked((uint)Environment.TickCount - info.Time);
        return TimeSpan.FromMilliseconds(elapsed);
    }

    public static string BuildTopology(IReadOnlyList<MonitorViewModel> monitors)
    {
        if (monitors.Count == 0)
        {
            return "none";
        }

        return string.Join("|", monitors
            .OrderBy(monitor => monitor.Device.Left)
            .ThenBy(monitor => monitor.Device.Top)
            .Select(monitor =>
                $"{(monitor.IsPrimary ? "*" : string.Empty)}{monitor.Device.HardwareId}" +
                $"@{monitor.Device.Left},{monitor.Device.Top},{monitor.Device.Width}x{monitor.Device.Height}"));
    }

    private static bool IsFullscreen(IntPtr window, IReadOnlyList<MonitorViewModel> monitors)
    {
        if (window == IntPtr.Zero || monitors.Count == 0)
        {
            return false;
        }

        if (!GetWindowRect(window, out var rect))
        {
            return false;
        }

        foreach (var monitor in monitors)
        {
            var left = Math.Max(rect.Left, monitor.Device.Left);
            var top = Math.Max(rect.Top, monitor.Device.Top);
            var right = Math.Min(rect.Right, monitor.Device.Left + monitor.Device.Width);
            var bottom = Math.Min(rect.Bottom, monitor.Device.Top + monitor.Device.Height);

            if (right <= left || bottom <= top)
            {
                continue;
            }

            var intersection = (right - left) * (double)(bottom - top);
            var area = monitor.Device.Width * (double)monitor.Device.Height;
            if (area > 0 && intersection / area >= 0.95)
            {
                return true;
            }
        }

        return false;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr window, out WindowRect rect);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr OpenInputDesktop(uint flags, bool inherit, uint desiredAccess);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool CloseDesktop(IntPtr desktop);
}

