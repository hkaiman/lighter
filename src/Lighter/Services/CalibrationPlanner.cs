using Lighter.Models;

namespace Lighter.Services;

public enum CalibrationApplyMode
{
    None,
    DdcGain,
    GammaRamp
}

public static class CalibrationPlanner
{
    public const int NeutralKelvin = 6500;
    public const int MinKelvin = 2500;
    public const int MaxKelvin = 6500;
    public const double MinGamma = 0.5;
    public const double MaxGamma = 2.0;

    public static (double Red, double Green, double Blue) GetRgbGain(int kelvin)
    {
        var t = Math.Clamp((kelvin - MinKelvin) / (double)(MaxKelvin - MinKelvin), 0, 1);
        return (1.0, 0.70 + 0.30 * t, 0.40 + 0.60 * t);
    }

    public static CalibrationApplyMode ChooseMode(MonitorDevice device, CalibrationTarget? target)
    {
        if (target is null || target.IsNeutral)
        {
            return CalibrationApplyMode.None;
        }

        if (device.Supported
            && device.Backend == BrightnessBackend.Ddc
            && device.SupportsRgbGain
            && device.RgbGainMaximum > 0)
        {
            return CalibrationApplyMode.DdcGain;
        }

        return CalibrationApplyMode.GammaRamp;
    }

    public static IReadOnlyList<string> GetWarnings(MonitorDevice device, CalibrationTarget? target)
    {
        var warnings = new List<string>();

        if (target is null || target.IsNeutral)
        {
            return warnings;
        }

        if (!device.Supported)
        {
            warnings.Add("Software-dim display: DDC RGB gain and contrast are unavailable; using gamma ramp fallback.");
        }
        else if (ChooseMode(device, target) == CalibrationApplyMode.DdcGain)
        {
            warnings.Add("Applying color temperature through DDC RGB gain.");
        }
        else
        {
            warnings.Add("DDC RGB gain is not reported by this display; using gamma ramp fallback.");
        }

        if (target.Contrast.HasValue && !device.SupportsContrast)
        {
            warnings.Add("Contrast is set in the calibration target but this display does not report DDC contrast support.");
        }

        warnings.Add("HDR and 10-bit color modes can limit matching accuracy; compare with HDR off when possible.");
        return warnings;
    }

    public static string KeyFor(MonitorDevice device, string settingsKey)
        => string.IsNullOrWhiteSpace(device.HardwareId) ? settingsKey : device.HardwareId;
}
