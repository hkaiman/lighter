namespace Lighter.Models;

public static class BrightnessScale
{
    public static int ToPercent(uint value, uint minimum, uint maximum)
    {
        if (maximum <= minimum)
        {
            return 0;
        }

        var ratio = (value - minimum) / (double)(maximum - minimum);
        return (int)Math.Round(Math.Clamp(ratio, 0.0, 1.0) * 100.0);
    }

    public static uint ToNative(int percent, uint minimum, uint maximum)
    {
        if (maximum <= minimum)
        {
            return minimum;
        }

        var clamped = Math.Clamp(percent, 0, 100);
        return (uint)Math.Round(minimum + (maximum - minimum) * (clamped / 100.0));
    }
}
