using Lighter.Models;

namespace Lighter.Services;

public static class HdrBrightnessPolicy
{
    public const int MinNits = 80;
    public const int MaxNits = 480;

    public static HdrBrightnessPath ChoosePath(MonitorDevice device)
    {
        if (device.Supported)
        {
            return HdrBrightnessPath.Hardware;
        }

        if (!device.HdrEnabled)
        {
            return HdrBrightnessPath.SoftwareOverlay;
        }

        return device.SupportsSdrWhiteLevel
            ? HdrBrightnessPath.HdrSdrWhiteLevel
            : HdrBrightnessPath.UnsupportedHdr;
    }

    public static uint WhiteLevelForPercent(int percent)
    {
        var clamped = Math.Clamp(percent, 0, 100);
        var nits = MinNits + (MaxNits - MinNits) * (clamped / 100.0);
        return (uint)Math.Round(nits * 1000.0);
    }

    public static int PercentForWhiteLevel(uint whiteLevel)
    {
        var nits = whiteLevel / 1000.0;
        var percent = (nits - MinNits) / (MaxNits - MinNits) * 100.0;
        return Math.Clamp((int)Math.Round(percent), 0, 100);
    }

    public static IReadOnlyList<string> Warnings(MonitorDevice device)
    {
        var warnings = new List<string>();
        if (!device.HdrEnabled)
        {
            return warnings;
        }

        if (device.Supported)
        {
            warnings.Add("HDR is enabled: hardware DDC/WMI brightness is preferred; gamma/overlay brightness dimming is disabled for this display.");
        }
        else if (device.SupportsSdrWhiteLevel)
        {
            warnings.Add("HDR is enabled without hardware brightness: using Windows SDR white level instead of gamma/overlay dimming.");
        }
        else
        {
            warnings.Add("HDR is enabled and Windows SDR white level is unavailable; brightness control is disabled rather than using an overlay that cannot dim HDR content.");
        }

        return warnings;
    }
}

public sealed class HdrBrightnessService
{
    private readonly object _gate = new();
    private readonly Dictionary<string, (string DeviceName, uint WhiteLevel)> _baselines = new(StringComparer.OrdinalIgnoreCase);

    public bool SetPercent(MonitorDevice device, string settingsKey, int percent)
        => SetWhiteLevel(device, settingsKey, HdrBrightnessPolicy.WhiteLevelForPercent(percent));

    public bool SetWhiteLevel(MonitorDevice device, string settingsKey, uint whiteLevel)
    {
        if (!device.HdrEnabled || !device.SupportsSdrWhiteLevel)
        {
            return false;
        }

        lock (_gate)
        {
            if (!_baselines.ContainsKey(settingsKey)
                && DisplayColorProbe.TryGetSdrWhiteLevel(device.DeviceName, out var baseline))
            {
                _baselines[settingsKey] = (device.DeviceName, baseline);
            }
        }

        if (!DisplayColorProbe.TrySetSdrWhiteLevel(device.DeviceName, whiteLevel))
        {
            return false;
        }

        device.SdrWhiteLevel = whiteLevel;
        return true;
    }

    public void RestoreAll()
    {
        lock (_gate)
        {
            foreach (var entry in _baselines.Values)
            {
                DisplayColorProbe.TrySetSdrWhiteLevel(entry.DeviceName, entry.WhiteLevel);
            }

            _baselines.Clear();
        }
    }
}
