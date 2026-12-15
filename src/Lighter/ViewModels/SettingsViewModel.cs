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
    private string _overrideSecondsText = "60";
    private bool _ambientEnabled;
    private double _ambientRoomBrightness;
    private string _ambientSensorStatus = string.Empty;
    private bool _calibrationEnabled;
    private string _selectedReferenceLabel = string.Empty;
    private string _calibrationMessage = string.Empty;
    private string _compatibilityUpdateStatus = string.Empty;
    private bool _apiEnabled;
    private string _apiPortText = "47820";
    private string _apiToken = string.Empty;
    private string _assistantPrompt = string.Empty;
    private string _assistantPreview = string.Empty;
    private string _assistantStatus = "Offline templates are always available. Optional external providers are opt-in.";
    private AiRuleProposal? _pendingProposal;
    private bool _aiProviderEnabled;
    private string _aiProviderEndpoint = string.Empty;
    private string _aiProviderModel = string.Empty;
    private string _aiProviderApiKey = string.Empty;
    private bool _lanEnabled;
    private string _lanPortText = "47821";
    private string _language = "system";
    private readonly AiAssistantService _aiAssistant = new();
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
        _overrideSecondsText = main.AdaptiveOverrideSeconds.ToString(CultureInfo.InvariantCulture);
        _ambientEnabled = main.AmbientEnabled;
        _ambientRoomBrightness = main.AmbientRoomBrightness;
        _ambientSensorStatus = main.AmbientSensorStatus;
        AdaptiveProfiles = new ObservableCollection<ProfileEditorViewModel>();
        AdaptiveRules = new ObservableCollection<RuleEditorViewModel>();
        ProfileNames = new ObservableCollection<string>();
        AmbientCurves = new ObservableCollection<AmbientCurveEditorViewModel>();
        Workspaces = new ObservableCollection<WorkspaceEditorViewModel>();
        CalibrationTargets = new ObservableCollection<CalibrationTargetEditor>();
        CalibrationReferenceChoices = new ObservableCollection<string>();
        _calibrationEnabled = main.CalibrationEnabled;
        _apiEnabled = main.ApiEnabled;
        _apiPortText = main.ApiPort.ToString(CultureInfo.InvariantCulture);
        _apiToken = main.ApiToken;
        _aiProviderEnabled = main.AiProviderEnabled;
        _aiProviderEndpoint = main.AiProviderEndpoint;
        _aiProviderModel = main.AiProviderModel;
        _aiProviderApiKey = main.AiProviderApiKey;
        _lanEnabled = main.LanEnabled;
        _lanPortText = main.LanPort.ToString(CultureInfo.InvariantCulture);
        _language = main.Language;
        LanDevices = new ObservableCollection<LanPairedDevice>(main.PairedLanDevices);
        GenerateLanPairingCodeCommand = new RelayCommand(() =>
        {
            _main.GenerateLanPairingCode();
            OnPropertyChanged(nameof(LanPairingCodeText));
            OnPropertyChanged(nameof(LanStatusText));
        });
        RevokeLanDeviceCommand = new RelayCommand<LanPairedDevice>(device =>
        {
            if (device is not null)
            {
                _main.RevokeLanDevice(device.Id);
                RefreshLanDevices();
            }
        });
        RevokeAllLanCommand = new RelayCommand(() =>
        {
            _main.RevokeAllLanDevices();
            RefreshLanDevices();
        });
        ProposeCommand = new RelayCommand(() => _ = ProposeAsync());
        ApplyProposalCommand = new RelayCommand(ApplyProposal, () => _pendingProposal is not null);
        DiscardProposalCommand = new RelayCommand(DiscardProposal);
        GenerateApiTokenCommand = new RelayCommand(() =>
        {
            ApiToken = Guid.NewGuid().ToString("N");
        });
        LoadAdaptiveEditors();
        LoadAmbientCurves();
        LoadWorkspaces();
        LoadCalibrationTargets();

        ApplyReferenceCommand = new RelayCommand(() =>
        {
            var reference = CalibrationTargets.FirstOrDefault(target =>
                string.Equals(target.Label, _selectedReferenceLabel, StringComparison.OrdinalIgnoreCase));
            if (reference is null)
            {
                _calibrationMessage = "Select a reference display first.";
                OnPropertyChanged(nameof(CalibrationMessage));
                return;
            }

            foreach (var target in CalibrationTargets.Where(target => !ReferenceEquals(target, reference)))
            {
                target.KelvinText = reference.KelvinText;
                target.GammaText = reference.GammaText;
                target.ContrastText = reference.ContrastText;
                target.BrightnessText = reference.BrightnessText;
            }

            _calibrationMessage = $"Applied {reference.Label} color settings to the other displays. Fine-tune each display and Save.";
            OnPropertyChanged(nameof(CalibrationMessage));
        });

        AddWorkspaceCommand = new RelayCommand(() =>
        {
            var index = 1;
            string name;
            do
            {
                name = $"Workspace {index}";
                index++;
            }
            while (Workspaces.Any(workspace => string.Equals(workspace.Name, name, StringComparison.OrdinalIgnoreCase)));

            Workspaces.Add(new WorkspaceEditorViewModel(
                new Workspace
                {
                    Name = name,
                    TopologySignature = ContextService.BuildTopology(_main.Monitors)
                },
                TargetChoices()));
        });

        CaptureWorkspaceCommand = new RelayCommand(() =>
        {
            var index = 1;
            string name;
            do
            {
                name = $"Workspace {index}";
                index++;
            }
            while (Workspaces.Any(workspace => string.Equals(workspace.Name, name, StringComparison.OrdinalIgnoreCase)));

            var workspace = new Workspace
            {
                Name = name,
                TopologySignature = ContextService.BuildTopology(_main.Monitors)
            };

            foreach (var monitor in _main.Monitors)
            {
                var target = new DisplayTarget
                {
                    Brightness = (int)Math.Round(monitor.Percent),
                    Warmth = _main.Warmth
                };

                if (monitor.UsesSoftwareDim)
                {
                    target.GammaDimming = _main.GammaDimming;
                }

                if (monitor.Device.Supported
                    && monitor.Device.Backend == BrightnessBackend.Ddc
                    && monitor.Device.SupportsContrast
                    && monitor.Device.ContrastMaximum > 0)
                {
                    target.Contrast = (int)Math.Round(monitor.Device.Contrast * 100.0 / monitor.Device.ContrastMaximum);
                }

                workspace.Targets[monitor.SettingsKey] = target;
            }

            Workspaces.Add(new WorkspaceEditorViewModel(workspace, TargetChoices()));
        });

        RemoveWorkspaceCommand = new RelayCommand<WorkspaceEditorViewModel>(workspace =>
        {
            if (workspace is not null)
            {
                Workspaces.Remove(workspace);
            }
        });

        AddProfileCommand = new RelayCommand(() =>
        {
            var index = 1;
            string name;
            do
            {
                name = $"Profile {index}";
                index++;
            }
            while (AdaptiveProfiles.Any(profile => string.Equals(profile.Name, name, StringComparison.OrdinalIgnoreCase)));

            AdaptiveProfiles.Add(new ProfileEditorViewModel(new AdaptiveProfile { Name = name }, TargetChoices()));
            RebuildProfileNames();
        });

        LearnProfileCommand = new RelayCommand(LearnFromCurrentState);

        RemoveProfileCommand = new RelayCommand<ProfileEditorViewModel>(profile =>
        {
            if (profile is not null)
            {
                AdaptiveProfiles.Remove(profile);
                RebuildProfileNames();
            }
        });

        AddRuleCommand = new RelayCommand(() =>
        {
            AdaptiveRules.Add(new RuleEditorViewModel(new AdaptiveRule
            {
                Id = "rule-" + Guid.NewGuid().ToString("N")[..8],
                Enabled = true,
                Priority = RulePriority.Application,
                ProfileName = ProfileNames.FirstOrDefault() ?? string.Empty,
                Conditions = new RuleConditions { ProcessName = "chrome" }
            }));
        });

        RemoveRuleCommand = new RelayCommand<RuleEditorViewModel>(rule =>
        {
            if (rule is not null)
            {
                AdaptiveRules.Remove(rule);
            }
        });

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

    public ObservableCollection<ProfileEditorViewModel> AdaptiveProfiles { get; }

    public ObservableCollection<RuleEditorViewModel> AdaptiveRules { get; }

    public ObservableCollection<string> ProfileNames { get; }

    public ObservableCollection<AmbientCurveEditorViewModel> AmbientCurves { get; }

    public ObservableCollection<WorkspaceEditorViewModel> Workspaces { get; }

    public ObservableCollection<CalibrationTargetEditor> CalibrationTargets { get; }

    public ObservableCollection<string> CalibrationReferenceChoices { get; }

    public RelayCommand ApplyReferenceCommand { get; }

    public bool CalibrationEnabled
    {
        get => _calibrationEnabled;
        set
        {
            if (_calibrationEnabled == value)
            {
                return;
            }

            _calibrationEnabled = value;
            OnPropertyChanged();
        }
    }

    public string SelectedReferenceLabel
    {
        get => _selectedReferenceLabel;
        set
        {
            if (_selectedReferenceLabel == value)
            {
                return;
            }

            _selectedReferenceLabel = value;
            OnPropertyChanged();
        }
    }

    public string CalibrationMessage => _calibrationMessage;

    public string CompatibilityUpdateStatus => _compatibilityUpdateStatus;

    public bool ApiEnabled
    {
        get => _apiEnabled;
        set
        {
            if (_apiEnabled == value)
            {
                return;
            }

            _apiEnabled = value;
            if (value && string.IsNullOrWhiteSpace(_apiToken))
            {
                _apiToken = Guid.NewGuid().ToString("N");
                OnPropertyChanged(nameof(ApiToken));
            }

            OnPropertyChanged();
        }
    }

    public string ApiPortText
    {
        get => _apiPortText;
        set
        {
            if (_apiPortText == value)
            {
                return;
            }

            _apiPortText = value;
            OnPropertyChanged();
        }
    }

    public string ApiToken
    {
        get => _apiToken;
        set
        {
            if (_apiToken == value)
            {
                return;
            }

            _apiToken = value;
            OnPropertyChanged();
        }
    }

    public string ApiStatusText => _main.ApiStatusText;

    public RelayCommand GenerateApiTokenCommand { get; }

    public RelayCommand GenerateLanPairingCodeCommand { get; }

    public RelayCommand<LanPairedDevice> RevokeLanDeviceCommand { get; }

    public RelayCommand RevokeAllLanCommand { get; }

    public ObservableCollection<LanPairedDevice> LanDevices { get; }

    public bool LanEnabled
    {
        get => _lanEnabled;
        set
        {
            if (_lanEnabled == value)
            {
                return;
            }

            _lanEnabled = value;
            OnPropertyChanged();
        }
    }

    public string LanPortText
    {
        get => _lanPortText;
        set
        {
            if (_lanPortText == value)
            {
                return;
            }

            _lanPortText = value;
            OnPropertyChanged();
        }
    }

    public string Language
    {
        get => _language;
        set
        {
            if (_language == value)
            {
                return;
            }

            _language = value;
            OnPropertyChanged();
        }
    }

    public string LanStatusText => _main.LanStatusText;

    public string LanPairingCodeText => _main.LanPairingCodeText;

    private void RefreshLanDevices()
    {
        LanDevices.Clear();
        foreach (var device in _main.PairedLanDevices)
        {
            LanDevices.Add(device);
        }

        OnPropertyChanged(nameof(LanStatusText));
        OnPropertyChanged(nameof(LanPairingCodeText));
    }

    public RelayCommand ProposeCommand { get; }

    public RelayCommand ApplyProposalCommand { get; }

    public RelayCommand DiscardProposalCommand { get; }

    public string AssistantPrompt
    {
        get => _assistantPrompt;
        set
        {
            if (_assistantPrompt == value)
            {
                return;
            }

            _assistantPrompt = value;
            OnPropertyChanged();
        }
    }

    public string AssistantPreview
    {
        get => _assistantPreview;
        private set
        {
            if (_assistantPreview == value)
            {
                return;
            }

            _assistantPreview = value;
            OnPropertyChanged();
        }
    }

    public string AssistantStatus
    {
        get => _assistantStatus;
        private set
        {
            if (_assistantStatus == value)
            {
                return;
            }

            _assistantStatus = value;
            OnPropertyChanged();
        }
    }

    public bool AiProviderEnabled
    {
        get => _aiProviderEnabled;
        set
        {
            if (_aiProviderEnabled == value)
            {
                return;
            }

            _aiProviderEnabled = value;
            OnPropertyChanged();
        }
    }

    public string AiProviderEndpoint
    {
        get => _aiProviderEndpoint;
        set
        {
            if (_aiProviderEndpoint == value)
            {
                return;
            }

            _aiProviderEndpoint = value;
            OnPropertyChanged();
        }
    }

    public string AiProviderModel
    {
        get => _aiProviderModel;
        set
        {
            if (_aiProviderModel == value)
            {
                return;
            }

            _aiProviderModel = value;
            OnPropertyChanged();
        }
    }

    public string AiProviderApiKey
    {
        get => _aiProviderApiKey;
        set
        {
            if (_aiProviderApiKey == value)
            {
                return;
            }

            _aiProviderApiKey = value;
            OnPropertyChanged();
        }
    }

    public RelayCommand AddWorkspaceCommand { get; }

    public RelayCommand CaptureWorkspaceCommand { get; }

    public RelayCommand<WorkspaceEditorViewModel> RemoveWorkspaceCommand { get; }

    public bool AmbientEnabled
    {
        get => _ambientEnabled;
        set
        {
            if (_ambientEnabled == value)
            {
                return;
            }

            _ambientEnabled = value;
            OnPropertyChanged();
        }
    }

    public double AmbientRoomBrightness
    {
        get => _ambientRoomBrightness;
        set
        {
            var clamped = Math.Clamp(value, 0, 100);
            if (Math.Abs(_ambientRoomBrightness - clamped) < 0.01)
            {
                return;
            }

            _ambientRoomBrightness = clamped;
            OnPropertyChanged();
            OnPropertyChanged(nameof(AmbientRoomBrightnessLabel));
        }
    }

    public string AmbientRoomBrightnessLabel => $"{Math.Round(_ambientRoomBrightness):0}%";

    public string AmbientSensorStatus => _ambientSensorStatus;

    public string OverrideSecondsText
    {
        get => _overrideSecondsText;
        set
        {
            if (_overrideSecondsText == value)
            {
                return;
            }

            _overrideSecondsText = value;
            OnPropertyChanged();
        }
    }

    public RelayCommand AddProfileCommand { get; }

    public RelayCommand LearnProfileCommand { get; }

    public RelayCommand<ProfileEditorViewModel> RemoveProfileCommand { get; }

    public RelayCommand AddRuleCommand { get; }

    public RelayCommand<RuleEditorViewModel> RemoveRuleCommand { get; }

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

    public void SyncAdaptiveEditors()
    {
        var choices = TargetChoices();
        foreach (var profile in AdaptiveProfiles)
        {
            profile.EnsureTargets(choices);
        }

        EnsureAmbientCurves();
        foreach (var workspace in Workspaces)
        {
            workspace.EnsureTargets(choices);
        }

        EnsureCalibrationTargets();
        _ambientSensorStatus = _main.AmbientSensorStatus;
        OnPropertyChanged(nameof(AmbientSensorStatus));
        OnPropertyChanged(nameof(ApiStatusText));
        RefreshLanDevices();
        RebuildProfileNames();
    }

    private void LoadAmbientCurves()
    {
        AmbientCurves.Clear();
        var wildcard = _main.AmbientCurves.TryGetValue("*", out var fallback) ? fallback : new AmbientCurve();
        AmbientCurves.Add(new AmbientCurveEditorViewModel("*", "All displays (default)", wildcard));
        EnsureAmbientCurves();
    }

    private void EnsureAmbientCurves()
    {
        var choices = TargetChoices();
        var fallback = _main.AmbientCurves.TryGetValue("*", out var wildcard) ? wildcard : new AmbientCurve();

        foreach (var key in _main.AmbientCurves.Keys)
        {
            if (!choices.Any(choice => string.Equals(choice.Key, key, StringComparison.OrdinalIgnoreCase)))
            {
                choices.Add((key, key));
            }
        }

        foreach (var (key, label) in choices)
        {
            if (AmbientCurves.Any(existing => string.Equals(existing.Key, key, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            _main.AmbientCurves.TryGetValue(key, out var explicitCurve);
            AmbientCurves.Add(new AmbientCurveEditorViewModel(key, label, explicitCurve ?? fallback));
        }
    }

    private void LoadCalibrationTargets()
    {
        CalibrationTargets.Clear();
        CalibrationReferenceChoices.Clear();

        foreach (var monitor in _main.Monitors)
        {
            var key = CalibrationPlanner.KeyFor(monitor.Device, monitor.SettingsKey);
            _main.Calibration.Targets.TryGetValue(key, out var target);
            CalibrationTargets.Add(new CalibrationTargetEditor(key, monitor.Title, target));
            CalibrationReferenceChoices.Add(monitor.Title);
        }

        foreach (var pair in _main.Calibration.Targets)
        {
            if (CalibrationTargets.Any(existing => string.Equals(existing.Key, pair.Key, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            CalibrationTargets.Add(new CalibrationTargetEditor(pair.Key, pair.Key, pair.Value));
        }

        _selectedReferenceLabel = CalibrationReferenceChoices.FirstOrDefault() ?? string.Empty;
    }

    private void EnsureCalibrationTargets()
    {
        foreach (var monitor in _main.Monitors)
        {
            var key = CalibrationPlanner.KeyFor(monitor.Device, monitor.SettingsKey);
            var existing = CalibrationTargets.FirstOrDefault(target =>
                string.Equals(target.Key, key, StringComparison.OrdinalIgnoreCase));
            if (existing is not null)
            {
                existing.Label = monitor.Title;
                continue;
            }

            _main.Calibration.Targets.TryGetValue(key, out var target);
            CalibrationTargets.Add(new CalibrationTargetEditor(key, monitor.Title, target));
        }

        CalibrationReferenceChoices.Clear();
        foreach (var target in CalibrationTargets.Where(target => target.Label.StartsWith("Display ", StringComparison.OrdinalIgnoreCase)))
        {
            CalibrationReferenceChoices.Add(target.Label);
        }

        if (!CalibrationReferenceChoices.Contains(_selectedReferenceLabel))
        {
            _selectedReferenceLabel = CalibrationReferenceChoices.FirstOrDefault() ?? string.Empty;
            OnPropertyChanged(nameof(SelectedReferenceLabel));
        }
    }

    private void LoadWorkspaces()
    {
        Workspaces.Clear();
        foreach (var workspace in _main.Workspaces.OrderBy(workspace => workspace.Name, StringComparer.OrdinalIgnoreCase))
        {
            Workspaces.Add(new WorkspaceEditorViewModel(workspace, TargetChoices()));
        }
    }

    private void LoadAdaptiveEditors()
    {
        var choices = TargetChoices();
        foreach (var profile in _main.AdaptiveProfiles.Values.OrderBy(profile => profile.Name, StringComparer.OrdinalIgnoreCase))
        {
            AdaptiveProfiles.Add(new ProfileEditorViewModel(profile, choices));
        }

        foreach (var rule in _main.AdaptiveRules)
        {
            AdaptiveRules.Add(new RuleEditorViewModel(rule));
        }

        RebuildProfileNames();
    }

    private List<(string Key, string Label)> TargetChoices()
    {
        var choices = new List<(string Key, string Label)>
        {
            ("*", "All other displays")
        };

        foreach (var monitor in _main.Monitors)
        {
            choices.Add((monitor.SettingsKey, monitor.Title));
        }

        return choices;
    }

    private void RebuildProfileNames()
    {
        ProfileNames.Clear();
        foreach (var name in AdaptiveProfiles
                     .Select(profile => profile.Name.Trim())
                     .Where(name => name.Length > 0)
                     .Distinct(StringComparer.OrdinalIgnoreCase)
                     .OrderBy(name => name, StringComparer.OrdinalIgnoreCase))
        {
            ProfileNames.Add(name);
        }
    }

    private void LearnFromCurrentState()
    {
        var index = 1;
        string name;
        do
        {
            name = index == 1 ? "Current state" : $"Current state {index}";
            index++;
        }
        while (AdaptiveProfiles.Any(profile => string.Equals(profile.Name, name, StringComparison.OrdinalIgnoreCase)));

        var profile = new AdaptiveProfile { Name = name };
        foreach (var monitor in _main.Monitors)
        {
            var target = new DisplayTarget
            {
                Brightness = (int)Math.Round(monitor.Percent),
                Warmth = _main.Warmth,
                GammaDimming = _main.GammaDimming
            };

            if (monitor.Device.Supported
                && monitor.Device.Backend == BrightnessBackend.Ddc
                && monitor.Device.SupportsContrast
                && monitor.Device.ContrastMaximum > 0)
            {
                target.Contrast = (int)Math.Round(monitor.Device.Contrast * 100.0 / monitor.Device.ContrastMaximum);
            }

            profile.Targets[monitor.SettingsKey] = target;
        }

        if (profile.Targets.Count == 0)
        {
            profile.Targets["*"] = new DisplayTarget { Warmth = _main.Warmth, GammaDimming = _main.GammaDimming };
        }

        AdaptiveProfiles.Add(new ProfileEditorViewModel(profile, TargetChoices()));
        RebuildProfileNames();
    }

    private bool TryBuildCalibration(out CalibrationProfile profile, out string error)
    {
        profile = new CalibrationProfile();
        error = string.Empty;

        foreach (var row in CalibrationTargets)
        {
            if (!int.TryParse(row.KelvinText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var kelvin)
                || kelvin < CalibrationPlanner.MinKelvin
                || kelvin > CalibrationPlanner.MaxKelvin)
            {
                error = $"Calibration \"{row.Label}\": Kelvin must be between {CalibrationPlanner.MinKelvin} and {CalibrationPlanner.MaxKelvin}.";
                return false;
            }

            if (!double.TryParse(row.GammaText.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var gamma)
                || gamma < CalibrationPlanner.MinGamma
                || gamma > CalibrationPlanner.MaxGamma)
            {
                error = $"Calibration \"{row.Label}\": gamma must be between {CalibrationPlanner.MinGamma:0.0} and {CalibrationPlanner.MaxGamma:0.0}.";
                return false;
            }

            if (!TryParseOptionalPercent(row.ContrastText, out var contrast, out error)
                || !TryParseOptionalPercent(row.BrightnessText, out var brightness, out error))
            {
                error = $"Calibration \"{row.Label}\": {error}";
                return false;
            }

            profile.Targets[row.Key] = new CalibrationTarget
            {
                Kelvin = kelvin,
                Gamma = gamma,
                Contrast = contrast,
                Brightness = brightness
            };
        }

        return true;
    }

    private bool TryBuildWorkspaces(out List<Workspace> workspaces, out string error)
    {
        workspaces = new List<Workspace>();
        error = string.Empty;
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var editor in Workspaces)
        {
            var name = editor.Name.Trim();
            if (name.Length == 0)
            {
                error = "Every workspace needs a name.";
                return false;
            }

            if (!names.Add(name))
            {
                error = $"Workspace name \"{name}\" is used more than once.";
                return false;
            }

            var signature = editor.TopologySignature.Trim();
            if (signature.Length == 0)
            {
                error = $"Workspace \"{name}\" needs a topology signature.";
                return false;
            }

            var workspace = new Workspace
            {
                Id = editor.Id,
                Name = name,
                TopologySignature = signature
            };

            foreach (var targetEditor in editor.Targets)
            {
                if (!TryParseOptionalPercent(targetEditor.BrightnessText, out var brightness, out error)
                    || !TryParseOptionalPercent(targetEditor.WarmthText, out var warmth, out error)
                    || !TryParseOptionalPercent(targetEditor.ContrastText, out var contrast, out error))
                {
                    error = $"Workspace \"{name}\" / {targetEditor.Label}: {error}";
                    return false;
                }

                bool? gamma = targetEditor.GammaMode switch
                {
                    1 => true,
                    2 => false,
                    _ => null
                };

                if (brightness.HasValue || warmth.HasValue || contrast.HasValue || gamma.HasValue)
                {
                    workspace.Targets[targetEditor.Key] = new DisplayTarget
                    {
                        Brightness = brightness,
                        Warmth = warmth,
                        Contrast = contrast,
                        GammaDimming = gamma
                    };
                }

                if (!string.IsNullOrWhiteSpace(targetEditor.LinkGroup))
                {
                    workspace.LinkGroupByMonitor[targetEditor.Key] = targetEditor.LinkGroup.Trim();
                }
            }

            workspaces.Add(workspace);
        }

        return true;
    }

    private bool TryBuildAmbient(out int roomBrightness, out Dictionary<string, AmbientCurve> curves, out string error)
    {
        roomBrightness = (int)Math.Round(Math.Clamp(_ambientRoomBrightness, 0, 100));
        curves = new Dictionary<string, AmbientCurve>(StringComparer.OrdinalIgnoreCase);
        error = string.Empty;

        var parsed = new List<(string Key, AmbientCurve Curve, bool Explicit)>();
        foreach (var row in AmbientCurves)
        {
            if (!int.TryParse(row.MinText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var min)
                || !int.TryParse(row.MaxText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var max)
                || min < 0 || min > 100 || max < 0 || max > 100 || min > max)
            {
                error = $"Ambient curve \"{row.Label}\" needs min/max values from 0 to 100 with min <= max.";
                return false;
            }

            if (!double.TryParse(row.ResponseText.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var response)
                || response < 0.25
                || response > 4.0)
            {
                error = $"Ambient curve \"{row.Label}\" response must be between 0.25 and 4.";
                return false;
            }

            parsed.Add((row.Key, new AmbientCurve { MinPercent = min, MaxPercent = max, Response = response }, row.IsExplicit));
        }

        var wildcard = parsed.FirstOrDefault(item => item.Key == "*").Curve ?? new AmbientCurve();
        curves["*"] = wildcard;

        foreach (var item in parsed.Where(item => item.Key != "*"))
        {
            if (!item.Explicit && SameCurve(item.Curve, wildcard))
            {
                continue;
            }

            curves[item.Key] = item.Curve;
        }

        return true;
    }

    private static bool SameCurve(AmbientCurve left, AmbientCurve right)
        => left.MinPercent == right.MinPercent
           && left.MaxPercent == right.MaxPercent
           && Math.Abs(left.Response - right.Response) < 0.0001;

    private bool TryBuildAdaptive(
        out List<AdaptiveProfile> profiles,
        out List<AdaptiveRule> rules,
        out int overrideSeconds,
        out string error)
    {
        profiles = new List<AdaptiveProfile>();
        rules = new List<AdaptiveRule>();
        overrideSeconds = 60;
        error = string.Empty;

        var profileNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var editor in AdaptiveProfiles)
        {
            var name = editor.Name.Trim();
            if (name.Length == 0)
            {
                error = "Every profile needs a name.";
                return false;
            }

            if (!profileNames.Add(name))
            {
                error = $"Profile name \"{name}\" is used more than once.";
                return false;
            }

            var profile = new AdaptiveProfile { Name = name };

            foreach (var targetEditor in editor.Targets)
            {
                if (!TryParseOptionalPercent(targetEditor.BrightnessText, out var brightness, out error)
                    || !TryParseOptionalPercent(targetEditor.WarmthText, out var warmth, out error)
                    || !TryParseOptionalPercent(targetEditor.ContrastText, out var contrast, out error))
                {
                    error = $"Profile \"{name}\" / {targetEditor.Label}: {error}";
                    return false;
                }

                bool? gamma = targetEditor.GammaMode switch
                {
                    1 => true,
                    2 => false,
                    _ => null
                };

                if (brightness.HasValue || warmth.HasValue || contrast.HasValue || gamma.HasValue)
                {
                    profile.Targets[targetEditor.Key] = new DisplayTarget
                    {
                        Brightness = brightness,
                        Warmth = warmth,
                        Contrast = contrast,
                        GammaDimming = gamma
                    };
                }
            }

            profiles.Add(profile);
        }

        if (!int.TryParse(OverrideSecondsText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out overrideSeconds)
            || overrideSeconds < 5
            || overrideSeconds > 3600)
        {
            error = "Manual override seconds must be between 5 and 3600.";
            return false;
        }

        var ruleIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var editor in AdaptiveRules)
        {
            var id = editor.Id.Trim();
            if (id.Length == 0)
            {
                error = "Every rule needs an id.";
                return false;
            }

            if (!ruleIds.Add(id))
            {
                error = $"Rule id \"{id}\" is used more than once.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(editor.ProcessName))
            {
                error = $"Rule \"{id}\" needs a process name.";
                return false;
            }

            var profileName = editor.ProfileName.Trim();
            if (!profileNames.Contains(profileName))
            {
                error = $"Rule \"{id}\" references unknown profile \"{profileName}\".";
                return false;
            }

            if (!int.TryParse(editor.PriorityText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var priority)
                || priority < 0
                || priority > 1000)
            {
                error = $"Rule \"{id}\" priority must be between 0 and 1000.";
                return false;
            }

            rules.Add(editor.Build(priority));
        }

        return true;
    }

    private static bool TryParseOptionalPercent(string text, out int? value, out string error)
    {
        value = null;
        error = string.Empty;
        var trimmed = text.Trim();

        if (trimmed.Length == 0)
        {
            return true;
        }

        if (!int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
            || parsed < 0
            || parsed > 100)
        {
            error = "values must be empty or 0-100.";
            return false;
        }

        value = parsed;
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

        if (!TryBuildAdaptive(out var adaptiveProfiles, out var adaptiveRules, out var overrideSeconds, out error))
        {
            return false;
        }

        if (!TryBuildAmbient(out var ambientRoomBrightness, out var ambientCurves, out error))
        {
            return false;
        }

        if (!TryBuildWorkspaces(out var workspaces, out error))
        {
            return false;
        }

        if (!TryBuildCalibration(out var calibrationProfile, out error))
        {
            return false;
        }

        if (!int.TryParse(ApiPortText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var apiPort)
            || apiPort < 1024
            || apiPort > 65535)
        {
            error = "API port must be between 1024 and 65535.";
            return false;
        }

        if (ApiEnabled && string.IsNullOrWhiteSpace(ApiToken))
        {
            error = "Enable local API requires an access token.";
            return false;
        }

        if (AiProviderEnabled)
        {
            if (!Uri.TryCreate(AiProviderEndpoint.Trim(), UriKind.Absolute, out var endpointUri)
                || (endpointUri.Scheme != Uri.UriSchemeHttp && endpointUri.Scheme != Uri.UriSchemeHttps))
            {
                error = "AI provider endpoint must be an absolute http(s) URL.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(AiProviderModel))
            {
                error = "AI provider model is required when the optional provider is enabled.";
                return false;
            }
        }

        if (!int.TryParse(LanPortText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var lanPort)
            || lanPort < 1024
            || lanPort > 65535)
        {
            error = "LAN port must be between 1024 and 65535.";
            return false;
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
        _main.ApplyAmbientSettings(AmbientEnabled, ambientRoomBrightness, ambientCurves);
        _main.ApplyAdaptiveSettings(adaptiveProfiles, adaptiveRules, overrideSeconds);
        _main.ApplyWorkspaceSettings(workspaces);
        _main.ApplyCalibrationSettings(CalibrationEnabled, calibrationProfile);
        _main.ApplyApiSettings(ApiEnabled, apiPort, ApiToken);
        _main.ApplyAiSettings(AiProviderEnabled, AiProviderEndpoint, AiProviderModel, AiProviderApiKey);
        _main.ApplyLanSettings(LanEnabled, lanPort);
        _main.ApplyLanguage(Language);
        RefreshLanDevices();

        return true;
    }

    private async Task ProposeAsync()
    {
        if (string.IsNullOrWhiteSpace(AssistantPrompt))
        {
            AssistantStatus = "Describe the setup you want first.";
            return;
        }

        AssistantStatus = "Building a proposal...";
        AssistantPreview = string.Empty;
        _pendingProposal = null;
        ApplyProposalCommand.RaiseCanExecuteChanged();

        var primaryKey = (_main.Monitors.FirstOrDefault(monitor => monitor.IsPrimary) ?? _main.Monitors.FirstOrDefault())?.SettingsKey;
        var config = new AiProviderConfig(AiProviderEnabled, AiProviderEndpoint, AiProviderModel, AiProviderApiKey);
        var result = await _aiAssistant.ProposeAsync(
            AssistantPrompt,
            config,
            AdaptiveProfiles.Select(profile => profile.Name).Where(name => !string.IsNullOrWhiteSpace(name)),
            AdaptiveRules.Select(rule => rule.Id),
            primaryKey);

        if (!result.Success || result.Proposal is null)
        {
            AssistantStatus = result.Error;
            return;
        }

        _pendingProposal = result.Proposal;
        AssistantPreview = result.Proposal.ToJson();
        AssistantStatus = result.Proposal.Explanation + " Review the preview, then Apply to add it to Profiles and Rules; Save is still required.";
        ApplyProposalCommand.RaiseCanExecuteChanged();
    }

    private void ApplyProposal()
    {
        if (_pendingProposal?.Profile is null || _pendingProposal.Rule is null)
        {
            return;
        }

        AdaptiveProfiles.Add(new ProfileEditorViewModel(_pendingProposal.Profile, TargetChoices()));
        AdaptiveRules.Add(new RuleEditorViewModel(_pendingProposal.Rule));
        RebuildProfileNames();
        _pendingProposal = null;
        AssistantPreview = string.Empty;
        AssistantStatus = "Proposal added to Profiles and Rules. Review and press Save to apply.";
        ApplyProposalCommand.RaiseCanExecuteChanged();
    }

    private void DiscardProposal()
    {
        _pendingProposal = null;
        AssistantPreview = string.Empty;
        AssistantStatus = "Proposal discarded. Nothing changed.";
        ApplyProposalCommand.RaiseCanExecuteChanged();
    }

    public async Task UpdateCompatibilityAsync()
    {
        _compatibilityUpdateStatus = "Updating compatibility database...";
        OnPropertyChanged(nameof(CompatibilityUpdateStatus));

        const string baseUrl = "https://raw.githubusercontent.com/hkaiman/lighter/main/src/Lighter/Assets/compatibility.json";
        var updated = await CompatibilityDatabaseService.TryDownloadAndUpdateAsync(baseUrl, baseUrl + ".sha256");
        _compatibilityUpdateStatus = updated
            ? "Compatibility database updated. Restart Lighter to apply it."
            : "Compatibility update failed or checksum did not match; the bundled database remains in use.";
        OnPropertyChanged(nameof(CompatibilityUpdateStatus));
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











