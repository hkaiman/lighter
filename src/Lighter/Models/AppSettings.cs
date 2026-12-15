namespace Lighter.Models;

public sealed class AppSettings
{
    public Dictionary<string, int> MonitorBrightness { get; set; } = new();
    public List<BrightnessPreset> Presets { get; set; } = new();
    public List<BrightnessSchedule> Schedules { get; set; } = new();
    public bool MinimizeToTray { get; set; }
    public bool CloseToTray { get; set; } = true;
    public bool StartMinimized { get; set; }
    public bool LinkDisplays { get; set; }
    public bool BatteryDimEnabled { get; set; }
    public int BatteryDimPercent { get; set; } = 40;
    public bool IdleDimEnabled { get; set; }
    public int IdleDimMinutes { get; set; } = 5;
    public int IdleDimPercent { get; set; } = 20;
    public List<AdaptiveRule> AdaptiveRules { get; set; } = new();
    public Dictionary<string, AdaptiveProfile> AdaptiveProfiles { get; set; } = new();
    public bool AdaptiveSeedApplied { get; set; }
    public int AdaptiveOverrideSeconds { get; set; } = 60;
    public bool AmbientEnabled { get; set; }
    public int AmbientRoomBrightness { get; set; } = 50;
    public Dictionary<string, AmbientCurve> AmbientCurves { get; set; } = new();
    public List<Workspace> Workspaces { get; set; } = new();
    public bool CalibrationEnabled { get; set; }
    public CalibrationProfile Calibration { get; set; } = new();
    public bool ApiEnabled { get; set; }
    public int ApiPort { get; set; } = Services.LocalApiService.DefaultPort;
    public string ApiToken { get; set; } = string.Empty;
    public bool AiProviderEnabled { get; set; }
    public string AiProviderEndpoint { get; set; } = string.Empty;
    public string AiProviderModel { get; set; } = string.Empty;
    public string AiProviderApiKey { get; set; } = string.Empty;
    public bool LanEnabled { get; set; }
    public int LanPort { get; set; } = 47821;
    public List<LanPairedDevice> LanDevices { get; set; } = new();
    public bool OnboardingCompleted { get; set; }
    public string Language { get; set; } = "system";
    public string HotkeyMasterUp { get; set; } = "Ctrl+Alt+Up";
    public string HotkeyMasterDown { get; set; } = "Ctrl+Alt+Down";
    public string HotkeyToggleWindow { get; set; } = "Ctrl+Alt+L";
    public bool ScheduleEnabled { get; set; }
    public string ScheduleStart { get; set; } = "22:00";
    public string ScheduleEnd { get; set; } = "07:00";
    public int SchedulePercent { get; set; } = 25;
    public bool GammaDimming { get; set; }
    public int Warmth { get; set; }
    public double SunLatitude { get; set; }
    public double SunLongitude { get; set; }
}







