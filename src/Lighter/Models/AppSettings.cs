namespace Lighter.Models;

public sealed class AppSettings
{
    public Dictionary<string, int> MonitorBrightness { get; set; } = new();
    public List<BrightnessPreset> Presets { get; set; } = new();
    public bool MinimizeToTray { get; set; }
    public bool CloseToTray { get; set; } = true;
}
