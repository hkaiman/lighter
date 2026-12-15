using Lighter.Models;

namespace Lighter.Services;

public static class AmbientLightMapper
{
    public const double DefaultDeadbandPercent = 2.0;
    public const double DefaultSmoothing = 0.35;

    public static double NormalizeLux(double lux)
    {
        if (double.IsNaN(lux) || double.IsInfinity(lux) || lux <= 0)
        {
            return 0;
        }

        return Math.Clamp(Math.Log10(lux + 1) / Math.Log10(1001), 0, 1);
    }

    public static double MapNormalized(double normalized, AmbientCurve curve)
    {
        var min = Math.Clamp(Math.Min(curve.MinPercent, curve.MaxPercent), 0, 100);
        var max = Math.Clamp(Math.Max(curve.MinPercent, curve.MaxPercent), 0, 100);
        var response = Math.Clamp(curve.Response, 0.25, 4.0);
        return min + Math.Pow(Math.Clamp(normalized, 0, 1), response) * (max - min);
    }
}

public sealed class AmbientBrightnessModel
{
    private readonly Dictionary<string, double> _current = new(StringComparer.OrdinalIgnoreCase);

    public int? Update(
        string monitorKey,
        double normalized,
        AmbientCurve curve,
        double deadbandPercent = AmbientLightMapper.DefaultDeadbandPercent,
        double smoothing = AmbientLightMapper.DefaultSmoothing)
    {
        var target = AmbientLightMapper.MapNormalized(normalized, curve);

        if (!_current.TryGetValue(monitorKey, out var current))
        {
            _current[monitorKey] = target;
            return (int)Math.Round(target);
        }

        if (Math.Abs(target - current) <= deadbandPercent)
        {
            return null;
        }

        var next = current + Math.Clamp(smoothing, 0.05, 1.0) * (target - current);
        var nextRounded = (int)Math.Round(next);
        var currentRounded = (int)Math.Round(current);
        _current[monitorKey] = next;
        return nextRounded == currentRounded ? null : nextRounded;
    }

    public void Reset() => _current.Clear();
}
