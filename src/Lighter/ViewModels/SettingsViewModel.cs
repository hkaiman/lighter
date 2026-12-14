using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Lighter.Infrastructure;
using Lighter.Models;
using Lighter.Services;

namespace Lighter.ViewModels;

public enum HotkeyTarget
{
    MasterUp,
    MasterDown,
    ToggleWindow
}

public sealed class SettingsViewModel : INotifyPropertyChanged
{
    private readonly MainViewModel _main;
    private HotkeyGesture _masterUp;
    private HotkeyGesture _masterDown;
    private HotkeyGesture _toggleWindow;
    private bool _gammaDimming;
    private double _warmth;
    private bool _startMinimized;
    private bool _startWithWindows;
    private bool _closeToTray;
    private bool _minimizeToTray;
    private bool _uriLinksRegistered;
    private string _sunLatitudeText = "0";
    private string _sunLongitudeText = "0";
    private bool _batteryDimEnabled;
    private double _batteryDimPercent;
    private bool _idleDimEnabled;
    private double _idleDimMinutes;
    private double _idleDimPercent;
    private string _validationMessage = string.Empty;
    private string _updateStatus = string.Empty;
    private bool _isChecking;
    private bool _isDownloading;
    private bool _updateReady;
    private UpdateInfo? _update;

    public SettingsViewModel(MainViewModel main)
    {
        _main = main;
        Presets = new ObservableCollection<BrightnessPreset>(main.Presets.Select(p => p.Clone()));
        _masterUp = main.MasterUpHotkey.Clone();
        _masterDown = main.MasterDownHotkey.Clone();
        _toggleWindow = main.ToggleWindowHotkey.Clone();
        Schedules = new ObservableCollection<BrightnessSchedule>(main.Schedules.Select(s => s.Clone()));
        _gammaDimming = main.GammaDimming;
        _warmth = main.Warmth;
        _startMinimized = main.StartMinimized;
        _startWithWindows = main.StartWithWindows;
        _closeToTray = main.CloseToTray;
        _minimizeToTray = main.MinimizeToTray;
        _uriLinksRegistered = UriRegistration.IsRegistered;
        _sunLatitudeText = main.SunLatitude.ToString("0.###", CultureInfo.InvariantCulture);
        _sunLongitudeText = main.SunLongitude.ToString("0.###", CultureInfo.InvariantCulture);
        _batteryDimEnabled = main.BatteryDimEnabled;
        _batteryDimPercent = main.BatteryDimPercent;
        _idleDimEnabled = main.IdleDimEnabled;
        _idleDimMinutes = main.IdleDimMinutes;
        _idleDimPercent = main.IdleDimPercent;

        AddPresetCommand = new RelayCommand(() =>
        {
            var index = 1;
            string name;
            do
            {
                name = $"Preset {index}";
                index++;
            }
            while (Presets.Any(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)));

            Presets.Add(new BrightnessPreset { Name = name, Percent = 50 });
        });

        RemovePresetCommand = new RelayCommand<BrightnessPreset>(preset =>
        {
            if (preset is not null)
            {
                Presets.Remove(preset);
            }
        });

        CyclePresetTargetCommand = new RelayCommand<BrightnessPreset>(preset =>
        {
            if (preset is null)
            {
                return;
            }

            var options = new List<(string Key, string Name)>
            {
                (string.Empty, "All displays")
            };

            foreach (var monitor in _main.Monitors)
            {
                options.Add((monitor.SettingsKey, monitor.Title));
            }

            var index = options.FindIndex(o => string.Equals(o.Key, preset.TargetKey, StringComparison.OrdinalIgnoreCase));
            if (index < 0)
            {
                index = 0;
            }

            var next = options[(index + 1) % options.Count];
            preset.TargetKey = next.Key;
            preset.TargetName = next.Name;
        });

        AddScheduleCommand = new RelayCommand(() =>
        {
            Schedules.Add(BrightnessSchedule.CreateDefault());
        });

        RemoveScheduleCommand = new RelayCommand<BrightnessSchedule>(schedule =>
        {
            if (schedule is not null)
            {
                Schedules.Remove(schedule);
            }
        });

        CycleScheduleTargetCommand = new RelayCommand<BrightnessSchedule>(schedule =>
        {
            if (schedule is null)
            {
                return;
            }

            var options = new List<(string Key, string Name)>
            {
                (string.Empty, "All displays")
            };

            foreach (var monitor in _main.Monitors)
            {
                options.Add((monitor.SettingsKey, monitor.Title));
            }

            var index = options.FindIndex(o => string.Equals(o.Key, schedule.TargetKey, StringComparison.OrdinalIgnoreCase));
            if (index < 0)
            {
                index = 0;
            }

            var next = options[(index + 1) % options.Count];
            schedule.TargetKey = next.Key;
            schedule.TargetName = next.Name;
        });
        _update = main.LastUpdateInfo;
        if (_update is not null)
        {
            _updateReady = true;
            _updateStatus = $"Version {_update.Version.ToString(3)} is available.";
        }
    }

    public ObservableCollection<BrightnessPreset> Presets { get; }

    public RelayCommand AddPresetCommand { get; }

    public RelayCommand<BrightnessPreset> RemovePresetCommand { get; }

    public RelayCommand<BrightnessPreset> CyclePresetTargetCommand { get; }

    public ObservableCollection<BrightnessSchedule> Schedules { get; }

    public bool StartMinimized
    {
        get => _startMinimized;
        set
        {
            if (_startMinimized == value)
            {
                return;
            }

            _startMinimized = value;
            OnPropertyChanged();
        }
    }

    public bool StartWithWindows
    {
        get => _startWithWindows;
        set
        {
            if (_startWithWindows == value)
            {
                return;
            }

            _startWithWindows = value;
            OnPropertyChanged();
        }
    }

    public bool CloseToTray
    {
        get => _closeToTray;
        set
        {
            if (_closeToTray == value)
            {
                return;
            }

            _closeToTray = value;
            OnPropertyChanged();
        }
    }

    public bool MinimizeToTray
    {
        get => _minimizeToTray;
        set
        {
            if (_minimizeToTray == value)
            {
                return;
            }

            _minimizeToTray = value;
            OnPropertyChanged();
        }
    }

    public bool UriLinksRegistered
    {
        get => _uriLinksRegistered;
        set
        {
            if (_uriLinksRegistered == value)
            {
                return;
            }

            _uriLinksRegistered = value;
            OnPropertyChanged();
        }
    }

    public RelayCommand AddScheduleCommand { get; }

    public RelayCommand<BrightnessSchedule> RemoveScheduleCommand { get; }

    public RelayCommand<BrightnessSchedule> CycleScheduleTargetCommand { get; }

    public string CurrentVersionText => $"Version {UpdateService.CurrentVersion.ToString(3)}";

    public string SettingsPath => SettingsStore.Location;

    public string SunLatitudeText
    {
        get => _sunLatitudeText;
        set
        {
            if (_sunLatitudeText == value)
            {
                return;
            }

            _sunLatitudeText = value;
            OnPropertyChanged();
        }
    }

    public bool BatteryDimEnabled
    {
        get => _batteryDimEnabled;
        set
        {
            if (_batteryDimEnabled == value)
            {
                return;
            }

            _batteryDimEnabled = value;
            OnPropertyChanged();
        }
    }

    public double BatteryDimPercent
    {
        get => _batteryDimPercent;
        set
        {
            var clamped = Math.Clamp(value, 0, 100);
            if (Math.Abs(_batteryDimPercent - clamped) < 0.01)
            {
                return;
            }

            _batteryDimPercent = clamped;
            OnPropertyChanged();
            OnPropertyChanged(nameof(BatteryDimPercentLabel));
        }
    }

    public string BatteryDimPercentLabel => $"{Math.Round(_batteryDimPercent):0}%";

    public bool IdleDimEnabled
    {
        get => _idleDimEnabled;
        set
        {
            if (_idleDimEnabled == value)
            {
                return;
            }

            _idleDimEnabled = value;
            OnPropertyChanged();
        }
    }

    public double IdleDimMinutes
    {
        get => _idleDimMinutes;
        set
        {
            var clamped = Math.Clamp(value, 1, 120);
            if (Math.Abs(_idleDimMinutes - clamped) < 0.01)
            {
                return;
            }

            _idleDimMinutes = clamped;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IdleMinutesLabel));
        }
    }

    public string IdleMinutesLabel => $"{Math.Round(_idleDimMinutes):0} min";

    public double IdleDimPercent
    {
        get => _idleDimPercent;
        set
        {
            var clamped = Math.Clamp(value, 0, 100);
            if (Math.Abs(_idleDimPercent - clamped) < 0.01)
            {
                return;
            }

            _idleDimPercent = clamped;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IdleDimPercentLabel));
        }
    }

    public string IdleDimPercentLabel => $"{Math.Round(_idleDimPercent):0}%";

    public string SunLongitudeText
    {
        get => _sunLongitudeText;
        set
        {
            if (_sunLongitudeText == value)
            {
                return;
            }

            _sunLongitudeText = value;
            OnPropertyChanged();
        }
    }

    public void SaveNow() => _main.SaveNow();

    public void ImportAndRestart(string sourcePath)
    {
        File.Copy(sourcePath, SettingsStore.Location, overwrite: true);
        _main.RestartWithImportedSettings();
    }

    public string MasterUpText => _masterUp.Display;

    public string MasterDownText => _masterDown.Display;

    public string ToggleWindowText => _toggleWindow.Display;

    public bool GammaDimming
    {
        get => _gammaDimming;
        set
        {
            if (_gammaDimming == value)
            {
                return;
            }

            _gammaDimming = value;
            OnPropertyChanged();
        }
    }

    public double Warmth
    {
        get => _warmth;
        set
        {
            var clamped = Math.Clamp(value, 0, 100);
            if (Math.Abs(_warmth - clamped) < 0.01)
            {
                return;
            }

            _warmth = clamped;
            OnPropertyChanged();
            OnPropertyChanged(nameof(WarmthLabel));
        }
    }

    public string WarmthLabel => $"{Math.Round(_warmth):0}%";

    public string ValidationMessage
    {
        get => _validationMessage;
        set
        {
            if (_validationMessage == value)
            {
                return;
            }

            _validationMessage = value;
            OnPropertyChanged();
        }
    }

    public string UpdateStatus
    {
        get => _updateStatus;
        private set
        {
            if (_updateStatus == value)
            {
                return;
            }

            _updateStatus = value;
            OnPropertyChanged();
        }
    }

    public bool IsChecking
    {
        get => _isChecking;
        private set
        {
            if (_isChecking == value)
            {
                return;
            }

            _isChecking = value;
            OnPropertyChanged();
        }
    }

    public bool IsDownloading
    {
        get => _isDownloading;
        private set
        {
            if (_isDownloading == value)
            {
                return;
            }

            _isDownloading = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CanInstall));
        }
    }

    public bool UpdateReady
    {
        get => _updateReady;
        private set
        {
            if (_updateReady == value)
            {
                return;
            }

            _updateReady = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CanInstall));
        }
    }

    public bool CanInstall => _updateReady && !_isDownloading && _update?.DownloadUrl is not null;

    public bool TryAssignHotkey(HotkeyTarget target, HotkeyGesture gesture, out string error)
    {
        error = string.Empty;

        if (!gesture.IsValid)
        {
            error = "Include Ctrl, Alt, or Win in the shortcut.";
            return false;
        }

        var others = new Dictionary<HotkeyTarget, HotkeyGesture>
        {
            [HotkeyTarget.MasterUp] = _masterUp,
            [HotkeyTarget.MasterDown] = _masterDown,
            [HotkeyTarget.ToggleWindow] = _toggleWindow
        };

        foreach (var pair in others)
        {
            if (pair.Key != target && pair.Value.SameAs(gesture))
            {
                error = $"That shortcut is already used for {Describe(pair.Key)}.";
                return false;
            }
        }

        switch (target)
        {
            case HotkeyTarget.MasterUp:
                _masterUp = gesture.Clone();
                OnPropertyChanged(nameof(MasterUpText));
                break;
            case HotkeyTarget.MasterDown:
                _masterDown = gesture.Clone();
                OnPropertyChanged(nameof(MasterDownText));
                break;
            case HotkeyTarget.ToggleWindow:
                _toggleWindow = gesture.Clone();
                OnPropertyChanged(nameof(ToggleWindowText));
                break;
        }

        return true;
    }

    public bool TrySave(out string error)
    {
        error = string.Empty;

        if (Presets.Count == 0)
        {
            error = "Add at least one preset.";
            return false;
        }

        if (Presets.Any(p => string.IsNullOrWhiteSpace(p.Name)))
        {
            error = "Every preset needs a name.";
            return false;
        }

        var duplicate = Presets
            .GroupBy(p => p.Name.Trim(), StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(g => g.Count() > 1);

        if (duplicate is not null)
        {
            error = $"Preset name \"{duplicate.Key}\" is used more than once.";
            return false;
        }

        foreach (var schedule in Schedules.Where(s => s.Enabled && !s.Solar))
        {
            if (!IsValidTime(schedule.Start) || !IsValidTime(schedule.End))
            {
                error = "Schedule times must use 24-hour HH:mm.";
                return false;
            }
        }

        if (!double.TryParse(SunLatitudeText, NumberStyles.Float, CultureInfo.InvariantCulture, out var latitude)
            || !double.TryParse(SunLongitudeText, NumberStyles.Float, CultureInfo.InvariantCulture, out var longitude)
            || latitude < -90 || latitude > 90
            || longitude < -180 || longitude > 180)
        {
            error = "Latitude and longitude must be decimal degrees (lat -90..90, lon -180..180).";
            return false;
        }

        if (Schedules.Any(s => s.Enabled && s.Solar) && latitude == 0 && longitude == 0)
        {
            error = "Set latitude and longitude for sunset/sunrise schedules.";
            return false;
        }

        _main.StartWithWindows = StartWithWindows;
        _main.CloseToTray = CloseToTray;
        _main.MinimizeToTray = MinimizeToTray;

        if (UriLinksRegistered)
        {
            UriRegistration.Register();
        }
        else
        {
            UriRegistration.Unregister();
        }

        _main.ApplySettings(
            Presets,
            _masterUp,
            _masterDown,
            _toggleWindow,
            Schedules,
            latitude,
            longitude,
            GammaDimming,
            (int)Math.Round(Warmth),
            StartMinimized,
            BatteryDimEnabled,
            (int)Math.Round(BatteryDimPercent),
            IdleDimEnabled,
            (int)Math.Round(IdleDimMinutes),
            (int)Math.Round(IdleDimPercent));

        return true;
    }

    public async Task CheckUpdatesAsync()
    {
        if (IsChecking)
        {
            return;
        }

        IsChecking = true;
        UpdateStatus = "Checking for updates…";

        try
        {
            var succeeded = await _main.CheckForUpdatesAsync(manual: true);
            if (!succeeded)
            {
                UpdateStatus = "Could not check for updates.";
                return;
            }

            _update = _main.LastUpdateInfo;
            UpdateReady = _update is not null;
            UpdateStatus = _update is null
                ? $"Lighter {UpdateService.CurrentVersion.ToString(3)} is up to date."
                : $"Version {_update.Version.ToString(3)} is available.";
        }
        finally
        {
            IsChecking = false;
        }
    }

    public async Task InstallUpdateAsync()
    {
        if (_update is null || IsDownloading || _update.DownloadUrl is null)
        {
            return;
        }

        IsDownloading = true;
        UpdateStatus = $"Downloading v{_update.Version.ToString(3)}…";

        try
        {
            var path = await UpdateService.DownloadAsync(_update);
            UpdateStatus = "Installing and restarting…";
            UpdateService.ApplyAndRestart(path);
        }
        catch (Exception ex)
        {
            UpdateStatus = "Update failed: " + ex.Message;
            IsDownloading = false;
        }
    }

    public void OpenReleasePage()
    {
        var url = _update?.ReleaseUrl ?? "https://github.com/hkaiman/lighter/releases";
        try
        {
            Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
        }
        catch
        {
            // opening the browser is best-effort
        }
    }

    private static bool IsValidTime(string? text) => ScheduleTime.TryParse(text, out _);

    private static string Describe(HotkeyTarget target) => target switch
    {
        HotkeyTarget.MasterUp => "master up",
        HotkeyTarget.MasterDown => "master down",
        _ => "show/hide"
    };

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}











