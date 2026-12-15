namespace Lighter.Models;

public static class GammaRamp
{
    public static ushort[] Build(double dimFactor, int warmth)
        => Build(dimFactor, warmth, 1.0, 1.0, 1.0, 1.0);

    public static ushort[] Build(
        double dimFactor,
        int warmth,
        double gammaAdjustment,
        double redGain,
        double greenGain,
        double blueGain)
    {
        var ramp = new ushort[768];
        var warm = Math.Clamp(warmth, 0, 100) / 100.0;
        var gamma = Math.Clamp(gammaAdjustment, 0.25, 4.0);
        var greenScale = (1.0 - warm * 0.25) * Math.Clamp(greenGain, 0, 2.0);
        var blueScale = (1.0 - warm * 0.60) * Math.Clamp(blueGain, 0, 2.0);
        var redScale = Math.Clamp(redGain, 0, 2.0);

        for (var i = 0; i < 256; i++)
        {
            var normalized = i / 255.0;
            var gammaFactor = normalized <= 0 ? 0 : Math.Pow(normalized, gamma - 1.0);
            var baseValue = i * 257.0 * dimFactor * gammaFactor;
            ramp[i] = ToRamp(baseValue * redScale);
            ramp[256 + i] = ToRamp(baseValue * greenScale);
            ramp[512 + i] = ToRamp(baseValue * blueScale);
        }

        return ramp;
    }

    private static ushort ToRamp(double value)
        => (ushort)Math.Clamp((int)Math.Round(value), 0, 65535);
}
