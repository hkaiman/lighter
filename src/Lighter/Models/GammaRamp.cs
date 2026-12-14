namespace Lighter.Models;

public static class GammaRamp
{
    public static ushort[] Build(double dimFactor, int warmth)
    {
        var ramp = new ushort[768];
        var warm = Math.Clamp(warmth, 0, 100) / 100.0;
        var greenScale = 1.0 - warm * 0.25;
        var blueScale = 1.0 - warm * 0.60;

        for (var i = 0; i < 256; i++)
        {
            var baseValue = i * 257.0 * dimFactor;
            ramp[i] = ToRamp(baseValue);
            ramp[256 + i] = ToRamp(baseValue * greenScale);
            ramp[512 + i] = ToRamp(baseValue * blueScale);
        }

        return ramp;
    }

    private static ushort ToRamp(double value)
        => (ushort)Math.Clamp((int)Math.Round(value), 0, 65535);
}
