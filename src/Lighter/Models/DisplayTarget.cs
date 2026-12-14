namespace Lighter.Models;

public sealed class DisplayTarget
{
    public int? Brightness { get; set; }
    public int? Warmth { get; set; }
    public bool? GammaDimming { get; set; }
    public int? Contrast { get; set; }

    public DisplayTarget Clone() => new()
    {
        Brightness = Brightness,
        Warmth = Warmth,
        GammaDimming = GammaDimming,
        Contrast = Contrast
    };
}
