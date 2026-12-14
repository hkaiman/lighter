using System.Runtime.InteropServices;
using Lighter.Models;

namespace Lighter.Services;

public sealed class GammaService : IDisposable
{
    private readonly object _gate = new();
    private readonly Dictionary<string, RampState> _states = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _applied = new(StringComparer.OrdinalIgnoreCase);
    private bool _disposed;

    public GammaService()
    {
        AppDomain.CurrentDomain.ProcessExit += OnProcessExit;
    }

    public bool Apply(MonitorDevice device, int percent, bool useGammaForDim, int warmth)
    {
        lock (_gate)
        {
            if (_disposed || string.IsNullOrWhiteSpace(device.DeviceName))
            {
                return false;
            }

            var dimFactor = useGammaForDim
                ? 0.15 + 0.85 * (Math.Clamp(percent, 0, 100) / 100.0)
                : 1.0;
            var warm = Math.Clamp(warmth, 0, 100);
            var key = device.DeviceName;
            var state = new RampState(dimFactor, warm);

            if (_states.TryGetValue(key, out var previous) && previous.Equals(state))
            {
                return true;
            }

            var identity = dimFactor >= 0.999 && warm == 0;

            if (identity && !_applied.Contains(key))
            {
                _states[key] = state;
                return true;
            }

            if (!SetRamp(key, identity ? GammaRamp.Build(1.0, 0) : GammaRamp.Build(dimFactor, warm)))
            {
                return false;
            }

            _states[key] = state;

            if (identity)
            {
                _applied.Remove(key);
            }
            else
            {
                _applied.Add(key);
            }

            return true;
        }
    }

    public void RestoreAll()
    {
        lock (_gate)
        {
            foreach (var key in _applied.ToList())
            {
                SetRamp(key, GammaRamp.Build(1.0, 0));
            }

            _applied.Clear();
            _states.Clear();
        }
    }

    private static bool SetRamp(string deviceName, ushort[] ramp)
    {
        var dc = CreateDC("DISPLAY", deviceName, null, IntPtr.Zero);
        if (dc == IntPtr.Zero)
        {
            return false;
        }

        try
        {
            return SetDeviceGammaRamp(dc, ramp);
        }
        finally
        {
            DeleteDC(dc);
        }
    }

    private void OnProcessExit(object? sender, EventArgs e)
    {
        try
        {
            RestoreAll();
        }
        catch
        {
            // process is exiting; best-effort restore
        }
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
        }

        AppDomain.CurrentDomain.ProcessExit -= OnProcessExit;
        RestoreAll();
    }

    private readonly record struct RampState(double DimFactor, int Warmth);

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateDC(string? driver, string? device, string? output, IntPtr initData);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern bool DeleteDC(IntPtr hdc);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern bool SetDeviceGammaRamp(IntPtr hdc, ushort[] ramp);
}

