using System.IO;
using System.Text.Json;
using Lighter.Models;

namespace Lighter.Services;

public static class SettingsStore
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    private static string DirectoryPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Lighter");

    private static string FilePath { get; } = Path.Combine(DirectoryPath, "settings.json");

    public static string Location => FilePath;

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var json = File.ReadAllText(FilePath);
                var settings = JsonSerializer.Deserialize<AppSettings>(json, Options);
                if (settings is not null)
                {
                    settings.MonitorBrightness ??= new Dictionary<string, int>();
                    settings.Presets ??= new List<BrightnessPreset>();
                    settings.Schedules ??= new List<BrightnessSchedule>();
                    settings.AdaptiveRules ??= new List<AdaptiveRule>();
                    settings.AdaptiveProfiles = new Dictionary<string, AdaptiveProfile>(
                        settings.AdaptiveProfiles ?? new Dictionary<string, AdaptiveProfile>(),
                        StringComparer.OrdinalIgnoreCase);
                    settings.AmbientCurves = new Dictionary<string, AmbientCurve>(
                        settings.AmbientCurves ?? new Dictionary<string, AmbientCurve>(),
                        StringComparer.OrdinalIgnoreCase);
                    settings.Workspaces ??= new List<Workspace>();
                    settings.LanDevices ??= new List<LanPairedDevice>();
                    settings.Calibration ??= new CalibrationProfile();
                    settings.Calibration.Targets = new Dictionary<string, CalibrationTarget>(
                        settings.Calibration.Targets ?? new Dictionary<string, CalibrationTarget>(),
                        StringComparer.OrdinalIgnoreCase);
                    if (!settings.AmbientCurves.ContainsKey("*"))
                    {
                        settings.AmbientCurves["*"] = new AmbientCurve();
                    }

                    AdaptiveStarterPack.EnsureSeeded(settings);

                    if (settings.Schedules.Count == 0 && settings.ScheduleEnabled)
                    {
                        settings.Schedules.Add(new BrightnessSchedule
                        {
                            Enabled = true,
                            Start = settings.ScheduleStart,
                            End = settings.ScheduleEnd,
                            Percent = settings.SchedulePercent,
                            TargetKey = string.Empty,
                            TargetName = "All displays"
                        });

                        settings.ScheduleEnabled = false;
                    }

                    return settings;
                }
            }
        }
        catch
        {
            // fall through to defaults
        }

        var defaults = new AppSettings();
        defaults.AmbientCurves["*"] = new AmbientCurve();
        AdaptiveStarterPack.EnsureSeeded(defaults);
        return defaults;
    }

    public static void Save(AppSettings settings)
    {
        try
        {
            Directory.CreateDirectory(DirectoryPath);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(settings, Options));
        }
        catch
        {
            // settings are best-effort
        }
    }
}

