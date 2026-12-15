using System.IO;
using System.Runtime.InteropServices;
using Lighter.Models;

namespace Lighter.Services;

public sealed class GammaService : IDisposable
{
    private static readonly string MarkerPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Lighter",
        "gamma-active.txt");

    private readonly object _gate = new();
    private readonly Dictionary<string, RampState> _states = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _applied = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, CalibrationTarget> _calibrations = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, LastApply> _last = new(StringComparer.OrdinalIgnoreCase);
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

            _last[device.DeviceName] = new LastApply(percent, useGammaForDim, warmth);
            return ApplyCore(device, percent, useGammaForDim, warmth);
        }
    }

    public bool ApplyCalibration(MonitorDevice device, CalibrationTarget? calibration)
    {
        lock (_gate)
        {
            if (_disposed || string.IsNullOrWhiteSpace(device.DeviceName))
            {
                return false;
            }

            var key = device.DeviceName;
            if (calibration is null || IsNeutralRamp(calibration))
            {
                _calibrations.Remove(key);
            }
            else
            {
                _calibrations[key] = calibration.Clone();
            }

            if (_last.TryGetValue(key, out var last))
            {
                return ApplyCore(device, last.Percent, last.UseGammaForDim, last.Warmth);
            }

            return ApplyCore(device, 100, false, 0);
        }
    }

    private static bool IsNeutralRamp(CalibrationTarget calibration)
        => calibration.Kelvin >= CalibrationPlanner.NeutralKelvin && Math.Abs(calibration.Gamma - 1.0) < 0.001;

    private bool ApplyCore(MonitorDevice device, int percent, bool useGammaForDim, int warmth)
    {
        var key = device.DeviceName;
        var gamma = 1.0;
        var redGain = 1.0;
        var greenGain = 1.0;
        var blueGain = 1.0;

        if (_calibrations.TryGetValue(key, out var calibration))
        {
            var gains = CalibrationPlanner.GetRgbGain(calibration.Kelvin);
            gamma = Math.Clamp(calibration.Gamma, CalibrationPlanner.MinGamma, CalibrationPlanner.MaxGamma);
            redGain = gains.Red;
            greenGain = gains.Green;
            blueGain = gains.Blue;
        }

        var dimFactor = useGammaForDim
            ? 0.15 + 0.85 * (Math.Clamp(percent, 0, 100) / 100.0)
            : 1.0;
        var warm = Math.Clamp(warmth, 0, 100);
        var state = new RampState(dimFactor, warm, gamma, redGain, greenGain, blueGain);

        if (_states.TryGetValue(key, out var previous) && previous.Equals(state))
        {
            return true;
        }

        var identity = dimFactor >= 0.999
            && warm == 0
            && Math.Abs(gamma - 1.0) < 0.001
            && Math.Abs(redGain - 1.0) < 0.001
            && Math.Abs(greenGain - 1.0) < 0.001
            && Math.Abs(blueGain - 1.0) < 0.001;

        if (identity && !_applied.Contains(key))
        {
            _states[key] = state;
            return true;
        }

        var ramp = identity
            ? GammaRamp.Build(1.0, 0)
            : GammaRamp.Build(dimFactor, warm, gamma, redGain, greenGain, blueGain);

        if (!SetRamp(key, ramp))
        {
            return false;
        }

        _states[key] = state;

        if (identity)
        {
            if (_applied.Remove(key))
            {
                UpdateMarker();
            }
        }
        else if (_applied.Add(key))
        {
            UpdateMarker();
        }

        return true;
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
            _calibrations.Clear();
            _last.Clear();
            DeleteMarker();
        }
    }

    public static void RecoverFromPreviousSession()
    {
        try
        {
            if (!File.Exists(MarkerPath))
            {
                return;
            }

            foreach (var line in File.ReadAllLines(MarkerPath))
            {
                var deviceName = line.Trim();
                if (!string.IsNullOrWhiteSpace(deviceName))
                {
                    SetRamp(deviceName, GammaRamp.Build(1.0, 0));
                }
            }

            File.Delete(MarkerPath);
        }
        catch
        {
            // recovery is best-effort
        }
    }

    private void UpdateMarker()
    {
        try
        {
            if (_applied.Count == 0)
            {
                DeleteMarker();
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(MarkerPath)!);
            File.WriteAllLines(MarkerPath, _applied);
        }
        catch
        {
            // marker is best-effort
        }
    }

    private static void DeleteMarker()
    {
        try
        {
            if (File.Exists(MarkerPath))
            {
                File.Delete(MarkerPath);
            }
        }
        catch
        {
            // marker is best-effort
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

    private readonly record struct RampState(
        double DimFactor,
        int Warmth,
        double Gamma,
        double RedGain,
        double GreenGain,
        double BlueGain);

    private readonly record struct LastApply(int Percent, bool UseGammaForDim, int Warmth);

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateDC(string? driver, string? device, string? output, IntPtr initData);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern bool DeleteDC(IntPtr hdc);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern bool SetDeviceGammaRamp(IntPtr hdc, ushort[] ramp);
}
