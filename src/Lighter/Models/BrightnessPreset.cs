namespace Lighter.Models;

public sealed class BrightnessPreset
{
    public string Name { get; set; } = string.Empty;
    public int Percent { get; set; }

    public static List<BrightnessPreset> CreateDefaults() => new()
    {
        new BrightnessPreset { Name = "Work", Percent = 80 },
        new BrightnessPreset { Name = "Evening", Percent = 50 },
        new BrightnessPreset { Name = "Night", Percent = 25 }
    };
}
