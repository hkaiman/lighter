using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Lighter.Infrastructure;
using Lighter.Models;
using Lighter.Services;

namespace Lighter.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly MonitorService _service = new();
    private readonly SoftwareDimService _softwareDim = new();
    private readonly GammaService _gamma = new();
    private readonly ForegroundWatcher _foregroundWatcher;
    private readonly DisplayWriteQueue<MonitorViewModel> _writeQueue;
    private ContextSnapshot? _currentContext;
    private readonly DispatcherTimer _displayChangeDebounce;
    private readonly DispatcherTimer _saveDebounce;
    private readonly DispatcherTimer _scheduleTimer;
    private readonly DispatcherTimer _foregroundDebounce;
    private readonly DispatcherTimer _overrideTimer;
    private readonly AutomationOverrideState _manualOverride = new();
    private readonly Dictionary<MonitorViewModel, int> _automationBrightnessRestore = new();
    private readonly Dictionary<MonitorViewModel, int> _automationContrastRestore = new();
    private readonly AmbientLightService _ambientLight = new();
    private readonly AmbientBrightnessModel _ambientModel = new();
    private readonly Dictionary<MonitorViewModel, int> _ambientBrightnessRestore = new();
    private DateTime _lastAmbientUpdateUtc = DateTime.MinValue;
    private bool _ambientActive;
    private bool _ambientEvaluating;
    private readonly string _selfProcessName = Process.GetCurrentProcess().ProcessName;
    private Workspace? _activeWorkspace;
    private readonly Dictionary<string, string> _workspaceLinkGroupByMonitor = new(StringComparer.OrdinalIgnoreCase);
    private string _workspacePromptText = string.Empty;
    private bool _workspacePromptVisible;
    private readonly HashSet<string> _calibrationDdcApplied = new(StringComparer.OrdinalIgnoreCase);
    private LocalApiService? _localApi;
    private LocalApiBackend? _apiBackend;
    private readonly Dictionary<MonitorViewModel, int> _blackoutRestore = new();
    private bool _blackoutActive;
    private string _apiStatusText = "Local API disabled.";
    private readonly HdrBrightnessService _hdrBrightness = new();
    private readonly LanAccessService _lanAccess;
    private LocalApiService? _lanApi;
    private readonly List<string> _lanAudit = new();
    private string _lanStatusText = "LAN access disabled (opt-in only).";
    private string _lanPairingCodeText = string.Empty;
    private string? _activeAutomationRuleId;
    private string? _activeAutomationProfileName;
    private string? _appliedAutomationSignature;
    private string? _pinnedProfileName;
    private string _adaptiveStatusText = string.Empty;
    private readonly AppSettings _settings;
    private bool _busy;
    private bool _loading = true;
    private bool _applyingGlobal;
    private bool _forceReapplySaved;
    private bool _isOverlayActive;
    private bool _minimizeToTray;
    private bool _closeToTray;
    private bool _startWithWindows;
    private bool _startMinimized;
    private bool _linkDisplays;
    private bool _linkingDisplays;
    private bool _tempDimActive;
    private bool _tempDimUserOverride;
    private int? _tempDimAppliedTarget;
    private bool _lastOnBattery;
    private bool _lastIdleActive;
    private readonly Dictionary<MonitorViewModel, int> _tempDimRestore = new();
    private readonly DispatcherTimer _automationTimer;
    private bool _applyingSchedule;
    private bool _suppressSaveOnExit;
    private bool _updateAvailable;
    private readonly Dictionary<BrightnessSchedule, ActiveScheduleState> _activeSchedules = new();
    private readonly Dictionary<MonitorViewModel, CancellationTokenSource> _fades = new();
    private int _suppressSaveFades;
    private double _globalPercent = 70;
    private string _status = "Ready.";
    private string _latestVersion = string.Empty;
    private HotkeyGesture _hotkeyMasterUp = HotkeyGesture.Empty();
    private HotkeyGesture _hotkeyMasterDown = HotkeyGesture.Empty();
    private HotkeyGesture _hotkeyToggleWindow = HotkeyGesture.Empty();

    public MainViewModel()
    {
        _settings = SettingsStore.Load();
        _lanAccess = new LanAccessService(_settings.LanDevices, OnLanPairedDevicesChanged);
        _writeQueue = new DisplayWriteQueue<MonitorViewModel>(WriteBrightness, ReportFailure);
        _foregroundWatcher = new ForegroundWatcher();
        _foregroundWatcher.ForegroundChanged += OnForegroundChanged;
        _ambientLight.LuxChanged += OnAmbientLuxChanged;
        _ambientLight.Start();
        SyncTrayProfiles();

        if (_settings.Presets.Count == 0)
        {
            _settings.Presets = BrightnessPreset.CreateDefaults();
        }

        _minimizeToTray = _settings.MinimizeToTray;
        _closeToTray = _settings.CloseToTray;
        _startWithWindows = StartupService.IsEnabled;
        _startMinimized = _settings.StartMinimized;
        _linkDisplays = _settings.LinkDisplays;

        _hotkeyMasterUp = HotkeyGesture.Parse(_settings.HotkeyMasterUp);
        if (_hotkeyMasterUp.IsEmpty)
        {
            _hotkeyMasterUp = HotkeyGesture.MasterUpDefault();
        }

        _hotkeyMasterDown = HotkeyGesture.Parse(_settings.HotkeyMasterDown);
        if (_hotkeyMasterDown.IsEmpty)
        {
            _hotkeyMasterDown = HotkeyGesture.MasterDownDefault();
        }

        _hotkeyToggleWindow = HotkeyGesture.Parse(_settings.HotkeyToggleWindow);
        if (_hotkeyToggleWindow.IsEmpty)
        {
            _hotkeyToggleWindow = HotkeyGesture.ToggleWindowDefault();
        }

        Presets = new ObservableCollection<BrightnessPreset>(_settings.Presets.Select(p => p.Clone()));

        RefreshCommand = new RelayCommand(() => _ = RefreshAsync(), () => !_busy);
        ApplyPresetCommand = new RelayCommand<BrightnessPreset>(preset =>
        {
            if (preset is not null)
            {
                ApplyPreset(preset);
            }
        });

        _displayChangeDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        _displayChangeDebounce.Tick += (_, _) =>
        {
            _displayChangeDebounce.Stop();
            _ = RefreshAsync();
        };

        _saveDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        _saveDebounce.Tick += (_, _) =>
        {
            _saveDebounce.Stop();
            SaveNow();
        };

        _scheduleTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _scheduleTimer.Tick += (_, _) => EvaluateSchedules();
        _scheduleTimer.Start();

        _automationTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
        _automationTimer.Tick += (_, _) =>
        {
            KpiTracker.SampleCpu();
            EvaluateTemporaryDim();
            EvaluateAdaptiveAutomation();
        };
        _automationTimer.Start();
        KpiTracker.SampleCpu();

        _foregroundDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        _foregroundDebounce.Tick += (_, _) =>
        {
            _foregroundDebounce.Stop();
            EvaluateAdaptiveAutomation();
        };

        _overrideTimer = new DispatcherTimer();
        _overrideTimer.Tick += (_, _) =>
        {
            _overrideTimer.Stop();
            EvaluateAdaptiveAutomation(force: true);
        };

        Microsoft.Win32.SystemEvents.PowerModeChanged += OnPowerModeChanged;
        StartLocalApi();
        StartLanApi();

        _ = CheckForUpdatesAsync();
    }

    public ObservableCollection<MonitorViewModel> Monitors { get; } = new();

    public ObservableCollection<AdaptiveProfile> TrayProfiles { get; } = new();

    public IReadOnlyList<AdaptiveRule> AdaptiveRules => _settings.AdaptiveRules;

    public IReadOnlyDictionary<string, AdaptiveProfile> AdaptiveProfiles => _settings.AdaptiveProfiles;

    public string? PinnedProfileName => _pinnedProfileName;

    public string AdaptiveStatusText => _adaptiveStatusText;

    public Visibility AdaptiveBannerVisibility =>
        string.IsNullOrWhiteSpace(_adaptiveStatusText) ? Visibility.Collapsed : Visibility.Visible;

    public int AdaptiveOverrideSeconds => _settings.AdaptiveOverrideSeconds;

    public bool AmbientEnabled => _settings.AmbientEnabled;

    public int AmbientRoomBrightness => _settings.AmbientRoomBrightness;

    public IReadOnlyDictionary<string, AmbientCurve> AmbientCurves => _settings.AmbientCurves;

    public double? AmbientLastLux => _ambientLight.LastLux;

    public string AmbientSensorStatus => _ambientLight.IsAvailable
        ? _ambientLight.LastLux is double lux
            ? $"Light sensor available - last reading {lux:0.#} lux."
            : "Light sensor available - waiting for a reading."
        : "No ambient-light sensor detected. Using the manual room-brightness fallback.";

    public IReadOnlyList<Workspace> Workspaces => _settings.Workspaces;

    public string? ActiveWorkspaceName => _activeWorkspace?.Name;

    public string WorkspacePromptText => _workspacePromptText;

    public Visibility WorkspaceBannerVisibility =>
        _workspacePromptVisible ? Visibility.Visible : Visibility.Collapsed;

    public bool CalibrationEnabled => _settings.CalibrationEnabled;

    public CalibrationProfile Calibration => _settings.Calibration;

    public string ApiStatusText => _apiStatusText;

    public bool BlackoutActive => _blackoutActive;

    public int ApiPort => _settings.ApiPort;

    public string ApiToken => _settings.ApiToken;

    public bool ApiEnabled => _settings.ApiEnabled;

    public bool LanEnabled => _settings.LanEnabled;

    public int LanPort => _settings.LanPort;

    public IReadOnlyList<LanPairedDevice> PairedLanDevices => _lanAccess.Devices;

    public string LanStatusText => _lanStatusText;

    public string LanPairingCodeText => _lanPairingCodeText;

    public Visibility LanBannerVisibility => _settings.LanEnabled ? Visibility.Visible : Visibility.Collapsed;

    public bool AiProviderEnabled => _settings.AiProviderEnabled;

    public string AiProviderEndpoint => _settings.AiProviderEndpoint;

    public string AiProviderModel => _settings.AiProviderModel;

    public string AiProviderApiKey => _settings.AiProviderApiKey;

    public ObservableCollection<BrightnessPreset> Presets { get; }

    public ObservableCollection<MonitorLayoutItem> LayoutItems { get; } = new();

    public RelayCommand RefreshCommand { get; }

    public RelayCommand<BrightnessPreset> ApplyPresetCommand { get; }

    public HotkeyGesture MasterUpHotkey => _hotkeyMasterUp;

    public HotkeyGesture MasterDownHotkey => _hotkeyMasterDown;

    public HotkeyGesture ToggleWindowHotkey => _hotkeyToggleWindow;

    public string HotkeySummary =>
        $"Global hotkeys: {_hotkeyMasterUp.Display} / {_hotkeyMasterDown.Display} · {_hotkeyToggleWindow.Display} show/hide";

    public IReadOnlyList<BrightnessSchedule> Schedules => _settings.Schedules;

    public bool GammaDimming => _settings.GammaDimming;

    public int Warmth => _settings.Warmth;

    public double SunLatitude => _settings.SunLatitude;

    public double SunLongitude => _settings.SunLongitude;

    public bool UpdateAvailable
    {
        get => _updateAvailable;
        private set
        {
            if (_updateAvailable == value)
            {
                return;
            }

            _updateAvailable = value;
            OnPropertyChanged();
        }
    }

    public string LatestVersionText => _latestVersion;

    public UpdateInfo? LastUpdateInfo { get; private set; }

    public event EventHandler? HotkeysChanged;

    public event EventHandler? DisplaysLoaded;

    public bool HasDisplays => Monitors.Count > 0;

    public bool IsBusy
    {
        get => _busy;
        private set
        {
            if (_busy == value)
            {
                return;
            }

            _busy = value;
            OnPropertyChanged();
        }
    }

    public bool IsOverlayActive
    {
        get => _isOverlayActive;
        private set
        {
            if (_isOverlayActive == value)
            {
                return;
            }

            _isOverlayActive = value;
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
            ScheduleSave();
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
            ScheduleSave();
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

            StartupService.SetEnabled(value);

            var actual = StartupService.IsEnabled;
            if (actual != _startWithWindows)
            {
                _startWithWindows = actual;
                OnPropertyChanged();
            }
        }
    }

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
            _settings.StartMinimized = value;
            OnPropertyChanged();
            ScheduleSave();
        }
    }

    public bool LinkDisplays
    {
        get => _linkDisplays;
        set
        {
            if (_linkDisplays == value)
            {
                return;
            }

            _linkDisplays = value;
            _settings.LinkDisplays = value;
            OnPropertyChanged();
            ScheduleSave();
        }
    }

    public bool BatteryDimEnabled => _settings.BatteryDimEnabled;

    public int BatteryDimPercent => _settings.BatteryDimPercent;

    public bool IdleDimEnabled => _settings.IdleDimEnabled;

    public int IdleDimMinutes => _settings.IdleDimMinutes;

    public int IdleDimPercent => _settings.IdleDimPercent;

    public bool UriLinksRegistered
    {
        get => UriRegistration.IsRegistered;
        set
        {
            if (value)
            {
                UriRegistration.Register();
            }
            else
            {
                UriRegistration.Unregister();
            }

            OnPropertyChanged();
        }
    }

    public double GlobalPercent
    {
        get => _globalPercent;
        set
        {
            var clamped = Math.Clamp(value, 0, 100);
            if (Math.Abs(clamped - _globalPercent) < 0.01)
            {
                return;
            }

            _globalPercent = clamped;
            OnPropertyChanged();
            OnPropertyChanged(nameof(GlobalPercentLabel));

            if (_loading || Monitors.Count == 0)
            {
                return;
            }

            _applyingGlobal = true;
            try
            {
                foreach (var monitor in Monitors)
                {
                    monitor.Percent = clamped;
                }
            }
            finally
            {
                _applyingGlobal = false;
            }
        }
    }

    public string GlobalPercentLabel => $"{Math.Round(_globalPercent):0}%";

    public string Status
    {
        get => _status;
        private set
        {
            if (_status == value)
            {
                return;
            }

            _status = value;
            OnPropertyChanged();
        }
    }

    public void NudgeMaster(double delta)
    {
        GlobalPercent = _globalPercent + delta;
    }

    public void ApplyPreset(BrightnessPreset preset)
    {
        var dispatcher = Application.Current?.Dispatcher;

        void Apply()
        {
            var targets = new Dictionary<MonitorViewModel, int>();

            if (string.IsNullOrWhiteSpace(preset.TargetKey))
            {
                foreach (var monitor in Monitors)
                {
                    targets[monitor] = preset.Percent;
                }
            }
            else
            {
                var monitor = Monitors.FirstOrDefault(m =>
                    string.Equals(m.SettingsKey, preset.TargetKey, StringComparison.OrdinalIgnoreCase));

                if (monitor is null)
                {
                    Status = $"Preset \"{preset.Name}\" targets a display that is not connected.";
                    return;
                }

                targets[monitor] = preset.Percent;
            }

            if (_tempDimActive)
            {
                _tempDimUserOverride = true;
                _tempDimActive = false;
                _tempDimRestore.Clear();
            }

            MarkManualOverride();
            FadeTo(targets, persist: true);
        }

        if (dispatcher is null || dispatcher.CheckAccess())
        {
            Apply();
        }
        else
        {
            dispatcher.BeginInvoke(Apply);
        }
    }

    private void FadeTo(IReadOnlyDictionary<MonitorViewModel, int> targets, bool persist, int durationMs = 350)
    {
        if (targets.Count == 0)
        {
            return;
        }

        var cancellation = new CancellationTokenSource();

        foreach (var monitor in targets.Keys)
        {
            if (_fades.TryGetValue(monitor, out var previous))
            {
                previous.Cancel();
            }

            _fades[monitor] = cancellation;
        }

        _ = FadeAsync(targets, cancellation, persist, durationMs);
    }

    private async Task FadeAsync(
        IReadOnlyDictionary<MonitorViewModel, int> targets,
        CancellationTokenSource cancellation,
        bool persist,
        int durationMs)
    {
        var starts = targets.Keys.ToDictionary(m => m, m => m.Percent);

        if (!persist)
        {
            _suppressSaveFades++;
        }

        try
        {
            var stopwatch = Stopwatch.StartNew();

            while (stopwatch.ElapsedMilliseconds < durationMs)
            {
                if (cancellation.IsCancellationRequested)
                {
                    return;
                }

                var progress = Math.Clamp(stopwatch.ElapsedMilliseconds / (double)durationMs, 0, 1);
                var eased = progress * progress * (3 - 2 * progress);

                foreach (var pair in targets)
                {
                    var from = starts[pair.Key];
                    var value = (int)Math.Round(from + (pair.Value - from) * eased);
                    pair.Key.ApplyFadeStep(value);
                }

                await Task.Delay(45);
            }

            if (cancellation.IsCancellationRequested)
            {
                return;
            }

            foreach (var pair in targets)
            {
                pair.Key.ApplyFadeStep(pair.Value);
            }
        }
        finally
        {
            if (!persist)
            {
                _suppressSaveFades--;
            }

            foreach (var monitor in targets.Keys)
            {
                if (_fades.TryGetValue(monitor, out var current) && ReferenceEquals(current, cancellation))
                {
                    _fades.Remove(monitor);
                }
            }

            cancellation.Dispose();
        }
    }

    private void CancelAllFades()
    {
        foreach (var cancellation in _fades.Values.Distinct())
        {
            cancellation.Cancel();
        }

        _fades.Clear();
    }

    public void SetAllBrightness(int percent) => GlobalPercent = Math.Clamp(percent, 0, 100);

    public bool SetDisplayBrightness(int number, int percent)
    {
        var monitor = Monitors.FirstOrDefault(m => m.Number == number);
        if (monitor is null)
        {
            return false;
        }

        monitor.Percent = Math.Clamp(percent, 0, 100);
        return true;
    }

    public bool ApplyPresetByName(string name)
    {
        var preset = Presets.FirstOrDefault(p =>
            string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

        if (preset is null)
        {
            return false;
        }

        ApplyPreset(preset);
        return true;
    }

    public bool SetContrast(MonitorViewModel monitor, int percent)
    {
        try
        {
            return _service.SetContrast(monitor.Device, percent);
        }
        catch
        {
            return false;
        }
    }

    public bool SetColorPreset(MonitorViewModel monitor, int value)
    {
        try
        {
            return _service.SetColorPreset(monitor.Device, value);
        }
        catch
        {
            return false;
        }
    }

    public int GetHdrWhiteLevelPercent(MonitorViewModel monitor)
        => HdrBrightnessPolicy.PercentForWhiteLevel(monitor.Device.SdrWhiteLevel);

    public bool SetHdrWhiteLevelPercent(MonitorViewModel monitor, int percent)
    {
        try
        {
            return _hdrBrightness.SetPercent(monitor.Device, monitor.SettingsKey, Math.Clamp(percent, 0, 100));
        }
        catch
        {
            return false;
        }
    }

    public bool SetVolume(MonitorViewModel monitor, int percent)
    {
        try
        {
            return _service.SetVolume(monitor.Device, percent);
        }
        catch
        {
            return false;
        }
    }

    public bool SetPowerMode(MonitorViewModel monitor, int mode)
    {
        try
        {
            return _service.SetPowerMode(monitor.Device, mode);
        }
        catch
        {
            return false;
        }
    }

    public bool SetInputSource(MonitorViewModel monitor, int value)
    {
        try
        {
            return _service.SetInputSource(monitor.Device, value);
        }
        catch
        {
            return false;
        }
    }

    public void ScheduleRefresh(int delayMs = 700, bool forceReapplySaved = false)
    {
        if (forceReapplySaved)
        {
            _forceReapplySaved = true;
        }

        _displayChangeDebounce.Interval = TimeSpan.FromMilliseconds(delayMs);
        _displayChangeDebounce.Stop();
        _displayChangeDebounce.Start();
    }

    public void SaveNow()
    {
        _settings.MinimizeToTray = _minimizeToTray;
        _settings.CloseToTray = _closeToTray;
        SettingsStore.Save(_settings);
    }

    public void SetStatus(string message) => Status = message;

    public void RestartWithImportedSettings()
    {
        _suppressSaveOnExit = true;

        try
        {
            var executable = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(executable))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = $"/c timeout /t 3 /nobreak >nul & start \"\" \"{executable}\"",
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    WindowStyle = ProcessWindowStyle.Hidden
                });
            }
        }
        catch
        {
            // restart is best-effort; the imported file is already in place
        }

        Application.Current?.Shutdown();
    }

    public void ApplySettings(
        IReadOnlyList<BrightnessPreset> presets,
        HotkeyGesture masterUp,
        HotkeyGesture masterDown,
        HotkeyGesture toggleWindow,
        IReadOnlyList<BrightnessSchedule> schedules,
        double sunLatitude,
        double sunLongitude,
        bool gammaDimming,
        int warmth,
        bool startMinimized,
        bool batteryDimEnabled,
        int batteryDimPercent,
        bool idleDimEnabled,
        int idleDimMinutes,
        int idleDimPercent)
    {
        var source = presets.Count > 0 ? presets : BrightnessPreset.CreateDefaults();
        var previousGamma = _settings.GammaDimming;

        RestoreAllActiveSchedules();

        Presets.Clear();
        foreach (var preset in source)
        {
            Presets.Add(preset.Clone());
        }

        _settings.Presets = Presets.Select(p => p.Clone()).ToList();
        _settings.Schedules = schedules.Select(s => s.Clone()).ToList();

        _hotkeyMasterUp = masterUp.Clone();
        _hotkeyMasterDown = masterDown.Clone();
        _hotkeyToggleWindow = toggleWindow.Clone();
        _settings.HotkeyMasterUp = _hotkeyMasterUp.IsEmpty ? "None" : _hotkeyMasterUp.Display;
        _settings.HotkeyMasterDown = _hotkeyMasterDown.IsEmpty ? "None" : _hotkeyMasterDown.Display;
        _settings.HotkeyToggleWindow = _hotkeyToggleWindow.IsEmpty ? "None" : _hotkeyToggleWindow.Display;
        OnPropertyChanged(nameof(HotkeySummary));

        _settings.SunLatitude = sunLatitude;
        _settings.SunLongitude = sunLongitude;
        _settings.GammaDimming = gammaDimming;
        _settings.Warmth = Math.Clamp(warmth, 0, 100);
        _settings.StartMinimized = startMinimized;
        _startMinimized = startMinimized;
        OnPropertyChanged(nameof(StartMinimized));
        _settings.BatteryDimEnabled = batteryDimEnabled;
        _settings.BatteryDimPercent = Math.Clamp(batteryDimPercent, 0, 100);
        _settings.IdleDimEnabled = idleDimEnabled;
        _settings.IdleDimMinutes = Math.Clamp(idleDimMinutes, 1, 120);
        _settings.IdleDimPercent = Math.Clamp(idleDimPercent, 0, 100);

        SaveNow();

        if (previousGamma != _settings.GammaDimming)
        {
            if (_settings.GammaDimming)
            {
                _softwareDim.Reset();
                IsOverlayActive = false;
            }
            else
            {
                foreach (var monitor in Monitors.Where(m => m.UsesSoftwareDim && m.Percent < 99.5))
                {
                    _softwareDim.SetDim(monitor.Device, (int)Math.Round(monitor.Percent));
                }

                UpdateOverlayState();
            }
        }

        ApplyGammaForAll();
        EvaluateSchedules();
        EvaluateWorkspace(promptOnUnknown: false);
        EvaluateAdaptiveAutomation(force: true);
        ApplyCalibration();

        HotkeysChanged?.Invoke(this, EventArgs.Empty);
        Status = "Settings saved.";
    }

    private void RebuildLayout()
    {
        LayoutItems.Clear();

        var active = Monitors
            .Where(m => m.Device.Width > 0 && m.Device.Height > 0)
            .ToList();

        if (active.Count == 0)
        {
            return;
        }

        var minX = active.Min(m => m.Device.Left);
        var minY = active.Min(m => m.Device.Top);
        var maxX = active.Max(m => m.Device.Left + m.Device.Width);
        var maxY = active.Max(m => m.Device.Top + m.Device.Height);
        var width = maxX - minX;
        var height = maxY - minY;

        if (width <= 0 || height <= 0)
        {
            return;
        }

        const double canvasWidth = 640;
        const double canvasHeight = 110;
        const double padding = 8;
        var scale = Math.Min((canvasWidth - padding * 2) / width, (canvasHeight - padding * 2) / height);
        var usedWidth = width * scale;
        var usedHeight = height * scale;
        var offsetX = (canvasWidth - usedWidth) / 2;
        var offsetY = (canvasHeight - usedHeight) / 2;

        foreach (var monitor in active)
        {
            var itemWidth = Math.Max(26, monitor.Device.Width * scale);
            var itemHeight = Math.Max(18, monitor.Device.Height * scale);

            LayoutItems.Add(new MonitorLayoutItem
            {
                Label = monitor.Number.ToString(),
                X = offsetX + (monitor.Device.Left - minX) * scale,
                Y = offsetY + (monitor.Device.Top - minY) * scale,
                Width = itemWidth,
                Height = itemHeight,
                IsPrimary = monitor.IsPrimary
            });
        }
    }

    private void ApplyGammaForAll()
    {
        foreach (var monitor in Monitors)
        {
            var useGamma = monitor.UsesSoftwareDim && _settings.GammaDimming && !monitor.Device.HdrEnabled;
            _gamma.Apply(monitor.Device, (int)Math.Round(monitor.Percent), useGamma, _settings.Warmth);
        }
    }

    public void EvaluateSchedules()
    {
        if (_loading)
        {
            return;
        }

        var now = DateTime.Now.TimeOfDay;

        foreach (var pair in _activeSchedules.ToList())
        {
            var schedule = pair.Key;
            if (!_settings.Schedules.Contains(schedule)
                || !schedule.Enabled
                || !IsScheduleActive(schedule, now))
            {
                RestoreSchedule(pair);
                _activeSchedules.Remove(schedule);
            }
        }

        foreach (var schedule in _settings.Schedules.Where(s => s.Enabled))
        {
            if (!IsScheduleActive(schedule, now))
            {
                continue;
            }

            if (!_activeSchedules.TryGetValue(schedule, out var state))
            {
                ActivateSchedule(schedule);
            }
            else if (state.AppliedPercent != schedule.Percent)
            {
                ApplyScheduleTarget(schedule, state);
            }
        }

        EvaluateTemporaryDim();
    }

    private bool IsScheduleActive(BrightnessSchedule schedule, TimeSpan now)
    {
        return TryGetScheduleWindow(schedule, DateTime.Today, out var start, out var end)
            && ScheduleTime.IsActive(now, start, end);
    }

    private bool TryGetScheduleWindow(BrightnessSchedule schedule, DateTime date, out TimeSpan start, out TimeSpan end)
    {
        start = default;
        end = default;

        if (schedule.Solar)
        {
            if (_settings.SunLatitude == 0 && _settings.SunLongitude == 0)
            {
                return false;
            }

            if (!SolarCalculator.TryGetSunTimes(
                    date,
                    _settings.SunLatitude,
                    _settings.SunLongitude,
                    out var sunriseUtc,
                    out var sunsetUtc))
            {
                return false;
            }

            var offset = TimeZoneInfo.Local.GetUtcOffset(date.Date.AddHours(12));
            start = NormalizeLocal(sunsetUtc + offset);
            end = NormalizeLocal(sunriseUtc + offset);
            return true;
        }

        return ScheduleTime.TryParse(schedule.Start, out start)
            && ScheduleTime.TryParse(schedule.End, out end);
    }

    private static TimeSpan NormalizeLocal(TimeSpan time)
    {
        var hours = time.TotalHours % 24;
        if (hours < 0)
        {
            hours += 24;
        }

        return TimeSpan.FromHours(hours);
    }

    private IEnumerable<MonitorViewModel> GetScheduleTargets(BrightnessSchedule schedule)
    {
        if (string.IsNullOrWhiteSpace(schedule.TargetKey))
        {
            return Monitors;
        }

        return Monitors.Where(m => string.Equals(m.SettingsKey, schedule.TargetKey, StringComparison.OrdinalIgnoreCase));
    }

    private void ActivateSchedule(BrightnessSchedule schedule)
    {
        var targets = GetScheduleTargets(schedule).ToList();
        if (targets.Count == 0)
        {
            return;
        }

        if (_tempDimActive)
        {
            _tempDimActive = false;
            _tempDimAppliedTarget = null;
            _tempDimRestore.Clear();
        }

        var state = new ActiveScheduleState(schedule.Percent);
        foreach (var target in targets)
        {
            state.Restore[target] = (int)Math.Round(target.Percent);
        }

        _activeSchedules[schedule] = state;
        ApplyScheduleTarget(schedule, state);
    }

    private void ApplyScheduleTarget(BrightnessSchedule schedule, ActiveScheduleState state)
    {
        var targets = GetScheduleTargets(schedule).ToList();
        if (targets.Count == 0)
        {
            return;
        }

        FadeTo(targets.ToDictionary(m => m, _ => schedule.Percent), persist: false);

        state.AppliedPercent = schedule.Percent;
        Status = $"Scheduled dimming active for {schedule.TargetName} ({schedule.Percent}%).";
    }

    private void RestoreSchedule(KeyValuePair<BrightnessSchedule, ActiveScheduleState> pair)
    {
        foreach (var monitor in pair.Value.Restore.Keys)
        {
            if (_fades.TryGetValue(monitor, out var cancellation))
            {
                cancellation.Cancel();
                _fades.Remove(monitor);
            }
        }

        _applyingSchedule = true;
        try
        {
            foreach (var entry in pair.Value.Restore)
            {
                if (Monitors.Contains(entry.Key))
                {
                    entry.Key.Percent = entry.Value;
                }
            }
        }
        finally
        {
            _applyingSchedule = false;
        }

        Status = $"Scheduled dimming ended for {pair.Key.TargetName}.";
    }

    private void RestoreAllActiveSchedules()
    {
        foreach (var pair in _activeSchedules.ToList())
        {
            RestoreSchedule(pair);
        }

        _activeSchedules.Clear();
    }

    private sealed class ActiveScheduleState
    {
        public ActiveScheduleState(int appliedPercent) => AppliedPercent = appliedPercent;

        public int AppliedPercent { get; set; }

        public Dictionary<MonitorViewModel, int> Restore { get; } = new();
    }

    public async Task<bool> CheckForUpdatesAsync(bool manual = false)
    {
        if (manual)
        {
            Status = "Checking for updates…";
        }

        try
        {
            var update = await UpdateService.CheckAsync();
            if (update is null)
            {
                UpdateAvailable = false;
                if (manual)
                {
                    Status = $"Lighter {UpdateService.CurrentVersion.ToString(3)} is up to date.";
                }

                return true;
            }

            LastUpdateInfo = update;
            _latestVersion = update.Version.ToString(3);
            UpdateAvailable = true;
            OnPropertyChanged(nameof(LatestVersionText));

            if (manual)
            {
                Status = $"Update available: v{_latestVersion}.";
            }

            return true;
        }
        catch
        {
            if (manual)
            {
                Status = "Could not check for updates.";
            }

            return false;
        }
    }

    private async Task RefreshAsync()
    {
        if (_busy)
        {
            return;
        }

        IsBusy = true;
        RefreshCommand.RaiseCanExecuteChanged();
        Status = "Scanning displays…";

        try
        {
            var devices = await Task.Run(_service.Refresh);
            var keys = BuildKeys(devices);
            var forceReapply = _forceReapplySaved;
            _forceReapplySaved = false;
            var pendingApply = new List<MonitorDevice>();

            _loading = true;
            try
            {
                foreach (var existing in Monitors)
                {
                    existing.Stop();
                    existing.PropertyChanged -= OnMonitorPropertyChanged;
                    existing.UserPercentChanged -= OnMonitorUserPercentChanged;
                }

                _softwareDim.Reset();
                IsOverlayActive = false;

                foreach (var device in devices)
                {
                    if (_settings.MonitorBrightness.TryGetValue(keys[device], out var saved))
                    {
                        saved = Math.Clamp(saved, 0, 100);
                        if (forceReapply || saved != device.Percent)
                        {
                            device.Percent = saved;
                            pendingApply.Add(device);
                        }
                    }
                }

                CancelAllFades();
                _writeQueue.Reset();
                _activeSchedules.Clear();
                ResetAdaptiveAutomationState();
                Monitors.Clear();
                foreach (var device in devices)
                {
                    var monitor = new MonitorViewModel(device, keys[device], ApplyBrightness, ReportFailure);
                    monitor.PropertyChanged += OnMonitorPropertyChanged;
                    monitor.UserPercentChanged += OnMonitorUserPercentChanged;
                    Monitors.Add(monitor);
                }

                if (devices.Count > 0)
                {
                    _globalPercent = Math.Round(devices.Average(d => d.Percent));
                    OnPropertyChanged(nameof(GlobalPercent));
                    OnPropertyChanged(nameof(GlobalPercentLabel));
                }

                OnPropertyChanged(nameof(HasDisplays));
                RebuildLayout();
                _currentContext = ContextService.Capture(Monitors);

                var hardware = devices.Count(d => d.Supported);
                var software = devices.Count - hardware;
                var noun = devices.Count == 1 ? "display" : "displays";

                Status = devices.Count == 0
                    ? "No displays were detected."
                    : software == 0
                        ? $"{devices.Count} {noun} detected · {hardware} controllable"
                        : $"{devices.Count} {noun} detected · {hardware} hardware · {software} software dim";
            }
            finally
            {
                _loading = false;
            }

            foreach (var device in pendingApply)
            {
                var monitor = Monitors.FirstOrDefault(m => ReferenceEquals(m.Device, device));
                if (monitor is null)
                {
                    continue;
                }

                var percent = device.Percent;
                _ = Task.Run(() => ApplyBrightness(monitor, percent));
            }

            EvaluateSchedules();
            ApplyGammaForAll();
            EvaluateWorkspace();
            EvaluateAdaptiveAutomation(force: true);
            ApplyCalibration();
            DisplaysLoaded?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            Status = "Could not scan displays: " + ex.Message;
        }
        finally
        {
            IsBusy = false;
            RefreshCommand.RaiseCanExecuteChanged();
        }
    }

    private static Dictionary<MonitorDevice, string> BuildKeys(IReadOnlyList<MonitorDevice> devices)
    {
        var keys = new Dictionary<MonitorDevice, string>();
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var device in devices)
        {
            var stem = string.IsNullOrWhiteSpace(device.HardwareId)
                ? device.DeviceName
                : device.HardwareId;

            if (!string.IsNullOrWhiteSpace(device.Description))
            {
                stem += "|" + device.Description;
            }

            counts.TryGetValue(stem, out var count);
            count++;
            counts[stem] = count;
            keys[device] = count == 1 ? stem : $"{stem}#{count}";
        }

        return keys;
    }

    private bool ApplyBrightness(MonitorViewModel monitor, int percent)
    {
        _writeQueue.Enqueue(monitor, percent);
        return true;
    }

    private void OnForegroundChanged(object? sender, IntPtr window)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            _foregroundDebounce.Stop();
            _foregroundDebounce.Start();
        }
        else
        {
            dispatcher.BeginInvoke(new Action(() =>
            {
                _foregroundDebounce.Stop();
                _foregroundDebounce.Start();
            }));
        }
    }

    private bool WriteBrightness(MonitorViewModel monitor, int percent)
    {
        if (!monitor.Device.Supported)
        {
            var path = HdrBrightnessPolicy.ChoosePath(monitor.Device);
            if (path == HdrBrightnessPath.UnsupportedHdr)
            {
                monitor.Device.Percent = percent;
                return true;
            }

            var dispatcher = Application.Current?.Dispatcher;
            var useGamma = _settings.GammaDimming;

            void Apply()
            {
                if (path == HdrBrightnessPath.HdrSdrWhiteLevel)
                {
                    _hdrBrightness.SetPercent(monitor.Device, monitor.SettingsKey, percent);
                    monitor.Device.Percent = percent;
                    return;
                }

                if (useGamma)
                {
                    _gamma.Apply(monitor.Device, percent, true, _settings.Warmth);
                }
                else
                {
                    _softwareDim.SetDim(monitor.Device, percent);
                }

                monitor.Device.Percent = percent;
                UpdateOverlayState();
            }

            if (dispatcher is null || dispatcher.CheckAccess())
            {
                Apply();
            }
            else
            {
                dispatcher.BeginInvoke(Apply);
            }

            return true;
        }

        try
        {
            return _service.SetBrightness(monitor.Device, percent);
        }
        catch
        {
            return false;
        }
    }

    private void UpdateOverlayState()
    {
        IsOverlayActive = !_settings.GammaDimming
            && Monitors.Any(m => m.UsesSoftwareDim && m.Percent < 99.5);
    }

    private void OnMonitorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MonitorViewModel.Percent) || sender is not MonitorViewModel monitor)
        {
            return;
        }

        if (!_applyingSchedule && _suppressSaveFades == 0)
        {
            _settings.MonitorBrightness[monitor.SettingsKey] = (int)Math.Round(monitor.Percent);
            ScheduleSave();
        }

        if (_applyingGlobal || Monitors.Count == 0)
        {
            return;
        }

        var average = Math.Round(Monitors.Average(m => m.Percent));
        if (Math.Abs(average - _globalPercent) >= 0.5)
        {
            _globalPercent = average;
            OnPropertyChanged(nameof(GlobalPercent));
            OnPropertyChanged(nameof(GlobalPercentLabel));
        }
    }

    private void OnMonitorUserPercentChanged(object? sender, EventArgs e)
    {
        if (_linkingDisplays)
        {
            return;
        }

        if (sender is not MonitorViewModel monitor)
        {
            return;
        }

        if (!_applyingSchedule && _suppressSaveFades == 0)
        {
            MarkManualOverride();
        }

        if (_fades.TryGetValue(monitor, out var cancellation))
        {
            cancellation.Cancel();
            _fades.Remove(monitor);
        }

        if (_tempDimActive && !_applyingSchedule && _suppressSaveFades == 0)
        {
            _tempDimUserOverride = true;
            _tempDimActive = false;
            _tempDimAppliedTarget = null;
            _tempDimRestore.Clear();
        }

        if (!_applyingSchedule && _suppressSaveFades == 0)
        {
            if (_linkDisplays)
            {
                _linkingDisplays = true;
                try
                {
                    foreach (var other in Monitors.Where(m => !ReferenceEquals(m, monitor)))
                    {
                        other.Percent = monitor.Percent;
                    }
                }
                finally
                {
                    _linkingDisplays = false;
                }
            }
            else if (_workspaceLinkGroupByMonitor.TryGetValue(monitor.SettingsKey, out var group)
                     && !string.IsNullOrWhiteSpace(group))
            {
                _linkingDisplays = true;
                try
                {
                    foreach (var other in Monitors.Where(m =>
                                 !ReferenceEquals(m, monitor)
                                 && _workspaceLinkGroupByMonitor.TryGetValue(m.SettingsKey, out var otherGroup)
                                 && string.Equals(otherGroup, group, StringComparison.OrdinalIgnoreCase)))
                    {
                        other.Percent = monitor.Percent;
                    }
                }
                finally
                {
                    _linkingDisplays = false;
                }
            }
        }
    }

    private void OnPowerModeChanged(object sender, Microsoft.Win32.PowerModeChangedEventArgs e)
        => Application.Current?.Dispatcher.BeginInvoke(new Action(EvaluateTemporaryDim));

    private void EvaluateTemporaryDim()
    {
        if (_loading)
        {
            return;
        }

        var onBattery = System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus
            == System.Windows.Forms.PowerLineStatus.Offline;

        if (onBattery != _lastOnBattery)
        {
            _lastOnBattery = onBattery;
            _tempDimUserOverride = false;
        }

        var idleActive = _settings.IdleDimEnabled
            && GetIdleTime() >= TimeSpan.FromMinutes(Math.Max(1, _settings.IdleDimMinutes));

        if (idleActive != _lastIdleActive)
        {
            _lastIdleActive = idleActive;
            _tempDimUserOverride = false;
        }

        int? batteryTarget = _settings.BatteryDimEnabled && onBattery
            ? Math.Clamp(_settings.BatteryDimPercent, 0, 100)
            : null;
        int? idleTarget = idleActive
            ? Math.Clamp(_settings.IdleDimPercent, 0, 100)
            : null;

        int? target = null;
        if (batteryTarget.HasValue || idleTarget.HasValue)
        {
            target = Math.Min(batteryTarget ?? 100, idleTarget ?? 100);
        }

        if (_activeSchedules.Count > 0 || _tempDimUserOverride)
        {
            target = null;
        }

        if (target.HasValue && Monitors.Count > 0)
        {
            if (!_tempDimActive)
            {
                _tempDimRestore.Clear();
                foreach (var monitor in Monitors)
                {
                    _tempDimRestore[monitor] = (int)Math.Round(monitor.Percent);
                }

                _tempDimActive = true;
                _tempDimAppliedTarget = null;
            }

            if (_tempDimAppliedTarget != target)
            {
                FadeTo(Monitors.ToDictionary(m => m, _ => target.Value), persist: false);
                _tempDimAppliedTarget = target;
                Status = $"Automatic dimming active ({target}%).";
            }
        }
        else if (_tempDimActive)
        {
            var restore = _tempDimRestore
                .Where(entry => Monitors.Contains(entry.Key))
                .ToDictionary(entry => entry.Key, entry => entry.Value);

            _tempDimActive = false;
            _tempDimAppliedTarget = null;
            _tempDimRestore.Clear();

            if (restore.Count > 0)
            {
                FadeTo(restore, persist: false);
            }

            Status = "Automatic dimming ended - previous brightness restored.";
        }

        EvaluateAmbient();
    }

    private static TimeSpan GetIdleTime()
    {
        var info = new NativeMethods.LastInputInfo
        {
            Size = (uint)Marshal.SizeOf<NativeMethods.LastInputInfo>()
        };

        if (!NativeMethods.GetLastInputInfo(ref info))
        {
            return TimeSpan.Zero;
        }

        var elapsed = unchecked((uint)Environment.TickCount - info.Time);
        return TimeSpan.FromMilliseconds(elapsed);
    }

    private void ScheduleSave()
    {
        _saveDebounce.Stop();
        _saveDebounce.Start();
    }

    private void ReportFailure(MonitorViewModel monitor)
    {
        var dispatcher = Application.Current?.Dispatcher;
        void Update() => Status = $"Display {monitor.Number}: brightness could not be changed.";

        if (dispatcher is null || dispatcher.CheckAccess())
        {
            Update();
        }
        else
        {
            dispatcher.BeginInvoke(Update);
        }
    }

    public void ApplyLanSettings(bool enabled, int port)
    {
        _settings.LanEnabled = enabled;
        _settings.LanPort = Math.Clamp(port, 1024, 65535);
        SaveNow();
        StartLanApi();
        OnPropertyChanged(nameof(LanEnabled));
        OnPropertyChanged(nameof(LanPort));
        OnPropertyChanged(nameof(LanBannerVisibility));
    }

    public string GenerateLanPairingCode()
    {
        var code = _lanAccess.GeneratePairingCode();
        _lanPairingCodeText = $"Pairing code: {code} (valid 5 minutes, one use)";
        OnPropertyChanged(nameof(LanPairingCodeText));
        return code;
    }

    public void RevokeLanDevice(string deviceId)
    {
        _lanAccess.Revoke(deviceId);
    }

    public void RevokeAllLanDevices()
    {
        _lanAccess.RevokeAll();
    }

    private void OnLanPairedDevicesChanged(IReadOnlyList<LanPairedDevice> devices)
    {
        _settings.LanDevices = devices.Select(device => device.Clone()).ToList();
        SaveNow();
        OnPropertyChanged(nameof(PairedLanDevices));
        UpdateLanStatus();
    }

    private void StartLanApi()
    {
        StopLanApi();

        if (!_settings.LanEnabled)
        {
            _lanStatusText = "LAN access disabled (opt-in only). The loopback API remains separate.";
            OnPropertyChanged(nameof(LanStatusText));
            return;
        }

        try
        {
            var backend = new LocalApiBackend
            {
                GetStatusJson = BuildApiStatusJson,
                GetDisplaysJson = BuildApiDisplaysJson,
                SetBrightness = ApiSetBrightness,
                ApplyProfile = ApiApplyProfile,
                SetBlackout = ApiSetBlackout,
                Audit = AddLanAudit
            };
            var certificate = LanCertificateService.Create();
            var service = LocalApiService.CreateLan(_settings.LanPort, _lanAccess, backend, certificate);
            if (service.Start())
            {
                _lanApi = service;
                UpdateLanStatus();
            }
            else
            {
                service.Dispose();
                _lanStatusText = $"LAN access could not bind port {_settings.LanPort}. Existing app features remain available.";
                OnPropertyChanged(nameof(LanStatusText));
            }
        }
        catch
        {
            _lanStatusText = "LAN access could not start. Existing app features remain available.";
            OnPropertyChanged(nameof(LanStatusText));
        }
    }

    private void StopLanApi()
    {
        _lanApi?.Dispose();
        _lanApi = null;
    }

    private void UpdateLanStatus()
    {
        if (!_settings.LanEnabled)
        {
            _lanStatusText = "LAN access disabled (opt-in only). The loopback API remains separate.";
        }
        else if (_lanApi is null)
        {
            _lanStatusText = $"LAN access could not bind port {_settings.LanPort}. Existing app features remain available.";
        }
        else
        {
            var urls = LanCertificateService.GetUrls(_lanApi.Port);
            _lanStatusText = $"LAN access enabled at {string.Join(", ", urls)} (HTTPS, paired devices only, {PairedLanDevices.Count} paired). "
                + "Accept the local certificate warning once; generate a pairing code in Settings, then open the URL on your phone.";
        }

        OnPropertyChanged(nameof(LanStatusText));
        OnPropertyChanged(nameof(LanBannerVisibility));
        OnPropertyChanged(nameof(PairedLanDevices));
    }

    private void AddLanAudit(string line)
    {
        lock (_lanAudit)
        {
            _lanAudit.Insert(0, $"{DateTime.Now:HH:mm:ss} {line}");
            if (_lanAudit.Count > 50)
            {
                _lanAudit.RemoveAt(_lanAudit.Count - 1);
            }
        }
    }

    public void ApplyAiSettings(bool providerEnabled, string endpoint, string model, string apiKey)
    {
        _settings.AiProviderEnabled = providerEnabled;
        _settings.AiProviderEndpoint = endpoint.Trim();
        _settings.AiProviderModel = model.Trim();
        _settings.AiProviderApiKey = apiKey.Trim();
        SaveNow();
    }

    public void ApplyApiSettings(bool enabled, int port, string token)
    {
        _settings.ApiEnabled = enabled;
        _settings.ApiPort = Math.Clamp(port, 1024, 65535);
        _settings.ApiToken = token.Trim();
        SaveNow();
        StartLocalApi();
        OnPropertyChanged(nameof(ApiStatusText));
    }

    private void StartLocalApi()
    {
        StopLocalApi();

        if (!_settings.ApiEnabled)
        {
            SetApiStatus("Local API disabled.");
            return;
        }

        if (string.IsNullOrWhiteSpace(_settings.ApiToken))
        {
            SetApiStatus("Local API not started: an access token is required.");
            return;
        }

        var backend = new LocalApiBackend
        {
            GetStatusJson = BuildApiStatusJson,
            GetDisplaysJson = BuildApiDisplaysJson,
            SetBrightness = ApiSetBrightness,
            ApplyProfile = ApiApplyProfile,
            SetBlackout = ApiSetBlackout
        };

        var service = new LocalApiService(_settings.ApiPort, _settings.ApiToken, backend);
        if (service.Start())
        {
            _apiBackend = backend;
            _localApi = service;
            SetApiStatus($"Local API listening on http://127.0.0.1:{service.Port}/v1/ (loopback only, token required).");
        }
        else
        {
            service.Dispose();
            SetApiStatus($"Local API could not bind 127.0.0.1:{_settings.ApiPort} (port in use?).");
        }
    }

    private void StopLocalApi()
    {
        _localApi?.Dispose();
        _localApi = null;
        _apiBackend = null;
    }

    private void SetApiStatus(string status)
    {
        _apiStatusText = status;
        OnPropertyChanged(nameof(ApiStatusText));
    }

    private string BuildApiStatusJson()
    {
        var payload = new
        {
            version = UpdateService.CurrentVersion.ToString(3),
            displayCount = Monitors.Count,
            globalPercent = (int)Math.Round(_globalPercent),
            workspace = _activeWorkspace?.Name,
            pinnedProfile = _pinnedProfileName,
            adaptive = string.IsNullOrWhiteSpace(_adaptiveStatusText) ? "idle" : _adaptiveStatusText,
            blackout = _blackoutActive,
            ambientEnabled = _settings.AmbientEnabled,
            calibrationEnabled = _settings.CalibrationEnabled,
            api = "loopback",
            presets = Presets.Select(preset => preset.Name).ToList(),
            displays = Monitors.Select(monitor => new
            {
                number = monitor.Number,
                title = monitor.Title,
                percent = (int)Math.Round(monitor.Percent)
            }).ToList()
        };

        return JsonSerializer.Serialize(payload);
    }

    private string BuildApiDisplaysJson()
    {
        var payload = Monitors.Select(monitor => new
        {
            number = monitor.Number,
            title = monitor.Title,
            key = monitor.SettingsKey,
            percent = (int)Math.Round(monitor.Percent),
            supported = monitor.Device.Supported,
            backend = monitor.Device.Backend.ToString(),
            contrast = monitor.Device.Supported ? monitor.Device.SupportsContrast : false,
            colorPreset = monitor.Device.Supported ? monitor.Device.SupportsColorPreset : false,
            inputSource = monitor.Device.Supported ? monitor.Device.SupportsInputSource : false,
            volume = monitor.Device.Supported ? monitor.Device.SupportsVolume : false,
            powerMode = monitor.Device.Supported ? monitor.Device.SupportsPowerMode : false
        }).ToList();

        return JsonSerializer.Serialize(payload);
    }

    private static ApiCommandResult JsonResult(int statusCode, string json) => new(statusCode, json);

    private static ApiCommandResult OnApiThread(Func<ApiCommandResult> action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is not null && !dispatcher.CheckAccess())
        {
            return dispatcher.Invoke(action);
        }

        return action();
    }

    private ApiCommandResult ApiSetBrightness(string? display, int value)
        => OnApiThread(() =>
        {
            if (value < 0 || value > 100)
            {
                return JsonResult(400, "{\"error\":\"value must be 0-100\"}");
            }

            if (string.IsNullOrWhiteSpace(display) || display.Equals("all", StringComparison.OrdinalIgnoreCase))
            {
                SetAllBrightness(value);
                return JsonResult(200, "{\"ok\":true}");
            }

            if (int.TryParse(display, out var number))
            {
                return SetDisplayBrightness(number, value)
                    ? JsonResult(200, "{\"ok\":true}")
                    : JsonResult(404, "{\"error\":\"display not found\"}");
            }

            return JsonResult(400, "{\"error\":\"display must be a number or all\"}");
        });

    private ApiCommandResult ApiApplyProfile(string name)
        => OnApiThread(() => ApplyPresetByName(name)
            ? JsonResult(200, "{\"ok\":true}")
            : JsonResult(404, "{\"error\":\"profile not found\"}"));

    private ApiCommandResult ApiSetBlackout(bool enabled)
        => OnApiThread(() => SetBlackout(enabled)
            ? JsonResult(200, "{\"ok\":true}")
            : JsonResult(400, "{\"error\":\"blackout failed\"}"));

    public bool SetBlackout(bool enabled)
    {
        if (Monitors.Count == 0)
        {
            return false;
        }

        if (enabled)
        {
            if (!_blackoutActive)
            {
                _blackoutRestore.Clear();
                foreach (var monitor in Monitors)
                {
                    _blackoutRestore[monitor] = (int)Math.Round(monitor.Percent);
                }

                _blackoutActive = true;
                OnPropertyChanged(nameof(BlackoutActive));
            }

            MarkManualOverride();
            FadeTo(Monitors.ToDictionary(monitor => monitor, _ => 0), persist: false, durationMs: 200);
            return true;
        }

        if (!_blackoutActive)
        {
            return true;
        }

        var restore = _blackoutRestore
            .Where(entry => Monitors.Contains(entry.Key))
            .ToDictionary(entry => entry.Key, entry => entry.Value);
        _blackoutRestore.Clear();
        _blackoutActive = false;
        OnPropertyChanged(nameof(BlackoutActive));

        if (restore.Count > 0)
        {
            FadeTo(restore, persist: false, durationMs: 200);
        }

        return true;
    }

    public void ApplyCalibrationSettings(bool enabled, CalibrationProfile profile)
    {
        _settings.CalibrationEnabled = enabled;
        _settings.Calibration = profile.Clone();
        SaveNow();
        ApplyCalibration();
    }

    public void ApplyWorkspaceSettings(IReadOnlyList<Workspace> workspaces)
    {
        _settings.Workspaces = workspaces.Select(workspace => workspace.Clone()).ToList();
        _activeWorkspace = null;
        _workspaceLinkGroupByMonitor.Clear();
        SaveNow();
        EvaluateWorkspace(promptOnUnknown: false);
        EvaluateAdaptiveAutomation(force: true);
    }

    public void SaveCurrentWorkspace()
    {
        if (Monitors.Count == 0)
        {
            return;
        }

        var index = 1;
        string name;
        do
        {
            name = $"Workspace {index}";
            index++;
        }
        while (_settings.Workspaces.Any(workspace =>
            string.Equals(workspace.Name, name, StringComparison.OrdinalIgnoreCase)));

        var workspace = new Workspace
        {
            Name = name,
            TopologySignature = ContextService.BuildTopology(Monitors)
        };

        foreach (var monitor in Monitors)
        {
            var target = new DisplayTarget
            {
                Brightness = (int)Math.Round(monitor.Percent),
                Warmth = _settings.Warmth
            };

            if (monitor.UsesSoftwareDim)
            {
                target.GammaDimming = _settings.GammaDimming;
            }

            if (monitor.Device.Supported
                && monitor.Device.Backend == BrightnessBackend.Ddc
                && monitor.Device.SupportsContrast
                && monitor.Device.ContrastMaximum > 0)
            {
                target.Contrast = (int)Math.Round(monitor.Device.Contrast * 100.0 / monitor.Device.ContrastMaximum);
            }

            workspace.Targets[monitor.SettingsKey] = target;

            if (_workspaceLinkGroupByMonitor.TryGetValue(monitor.SettingsKey, out var group)
                && !string.IsNullOrWhiteSpace(group))
            {
                workspace.LinkGroupByMonitor[monitor.SettingsKey] = group;
            }
        }

        _settings.Workspaces.Add(workspace);
        _activeWorkspace = workspace;
        BuildWorkspaceLinkGroups(workspace);
        HideWorkspacePrompt();
        SaveNow();
        Status = $"Workspace \"{workspace.Name}\" saved for this display arrangement.";
    }

    public void DismissWorkspacePrompt() => HideWorkspacePrompt();

    public void OnDisplayPowerChanged() => EvaluateAdaptiveAutomation();

    public string BuildCompatibilityReport()
    {
        var payload = new
        {
            generatedUtc = DateTime.UtcNow.ToString("O"),
            appVersion = UpdateService.CurrentVersion.ToString(3),
            monitors = Monitors.Select(monitor => new
            {
                hardwareId = monitor.Device.HardwareId,
                name = string.IsNullOrWhiteSpace(monitor.Device.CompatibilityModel)
                    ? monitor.Device.Description
                    : monitor.Device.CompatibilityModel,
                firmware = monitor.Device.CompatibilityFirmware,
                connection = monitor.Device.CompatibilityConnection,
                ddcDelayMs = monitor.Device.DdcDelayMs,
                retries = monitor.Device.DdcRetries,
                safeMinBrightness = monitor.Device.SafeMinPercent,
                safeMaxBrightness = monitor.Device.SafeMaxPercent,
                supportedVcps = string.Join(",", new[]
                {
                    monitor.Device.Supported ? "0x10" : null,
                    monitor.Device.SupportsContrast ? "0x12" : null,
                    monitor.Device.SupportsColorPreset ? "0x14" : null,
                    monitor.Device.SupportsInputSource ? "0x60" : null,
                    monitor.Device.SupportsVolume ? "0x62" : null,
                    monitor.Device.SupportsPowerMode ? "0xD6" : null,
                    monitor.Device.SupportsRgbGain ? "0x16,0x18,0x1A" : null
                }.Where(code => code is not null)),
                inputSources = monitor.Device.InputSourceMap,
                probeMilliseconds = monitor.Device.ProbeMilliseconds,
                hdr = monitor.Device.HdrEnabled,
                tenBit = monitor.Device.TenBit,
                quirks = monitor.Device.CompatibilityQuirks,
                testResults = monitor.Device.CompatibilityTestResults
            }).ToList()
        };

        return JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true });
    }

    private CalibrationTarget? CalibrationTargetFor(MonitorViewModel monitor)
    {
        if (!_settings.CalibrationEnabled)
        {
            return null;
        }

        var key = CalibrationPlanner.KeyFor(monitor.Device, monitor.SettingsKey);
        return _settings.Calibration.Targets.TryGetValue(key, out var target) ? target : null;
    }

    private void ApplyCalibration()
    {
        if (_loading || Monitors.Count == 0)
        {
            return;
        }

        foreach (var monitor in Monitors)
        {
            var key = CalibrationPlanner.KeyFor(monitor.Device, monitor.SettingsKey);
            var target = CalibrationTargetFor(monitor);
            var mode = CalibrationPlanner.ChooseMode(monitor.Device, target);

            if (mode == CalibrationApplyMode.DdcGain && target is not null)
            {
                _gamma.ApplyCalibration(monitor.Device, null);
                var gains = CalibrationPlanner.GetRgbGain(target.Kelvin);
                if (SetRgbGain(monitor, gains.Red, gains.Green, gains.Blue))
                {
                    _calibrationDdcApplied.Add(key);
                }
            }
            else if (mode == CalibrationApplyMode.GammaRamp && target is not null)
            {
                if (_calibrationDdcApplied.Remove(key)
                    && monitor.Device.Supported
                    && monitor.Device.SupportsRgbGain)
                {
                    SetRgbGain(monitor, 1.0, 1.0, 1.0);
                }

                _gamma.ApplyCalibration(monitor.Device, target);
            }
            else
            {
                if (_calibrationDdcApplied.Remove(key)
                    && monitor.Device.Supported
                    && monitor.Device.SupportsRgbGain)
                {
                    SetRgbGain(monitor, 1.0, 1.0, 1.0);
                }

                _gamma.ApplyCalibration(monitor.Device, null);
            }

            if (target?.Contrast is int contrast)
            {
                SetContrast(monitor, Math.Clamp(contrast, 0, 100));
            }
        }
    }

    private bool SetRgbGain(MonitorViewModel monitor, double red, double green, double blue)
    {
        try
        {
            return _service.SetRgbGain(monitor.Device, red, green, blue);
        }
        catch
        {
            return false;
        }
    }

    private void ResetCalibrationDdc()
    {
        foreach (var key in _calibrationDdcApplied.ToList())
        {
            var monitor = Monitors.FirstOrDefault(item =>
                string.Equals(CalibrationPlanner.KeyFor(item.Device, item.SettingsKey), key, StringComparison.OrdinalIgnoreCase));
            if (monitor is not null && monitor.Device.Supported && monitor.Device.SupportsRgbGain)
            {
                SetRgbGain(monitor, 1.0, 1.0, 1.0);
            }
        }

        _calibrationDdcApplied.Clear();
    }

    private void EvaluateWorkspace(bool promptOnUnknown = true)
    {
        if (_loading || Monitors.Count == 0)
        {
            return;
        }

        var signature = ContextService.BuildTopology(Monitors);
        var workspace = WorkspaceMatcher.Match(_settings.Workspaces, signature);
        if (workspace is null)
        {
            _activeWorkspace = null;
            _workspaceLinkGroupByMonitor.Clear();

            if (promptOnUnknown && _settings.Workspaces.Count > 0)
            {
                ShowWorkspacePrompt(
                    "This display arrangement is not saved as a workspace. Existing brightness settings were left unchanged.");
            }
            else
            {
                HideWorkspacePrompt();
            }

            return;
        }

        HideWorkspacePrompt();
        _activeWorkspace = workspace;
        BuildWorkspaceLinkGroups(workspace);
        DeactivateAmbient(updateStatus: false);

        var targets = new Dictionary<string, DisplayTarget>(StringComparer.OrdinalIgnoreCase);
        var fadeTargets = new Dictionary<MonitorViewModel, int>();

        foreach (var monitor in Monitors)
        {
            if (!workspace.Targets.TryGetValue(monitor.SettingsKey, out var target))
            {
                continue;
            }

            targets[monitor.SettingsKey] = target;

            if (target.Brightness.HasValue)
            {
                fadeTargets[monitor] = Math.Clamp(target.Brightness.Value, 0, 100);
            }

            if (target.Contrast.HasValue
                && monitor.Device.Supported
                && monitor.Device.Backend == BrightnessBackend.Ddc
                && monitor.Device.SupportsContrast)
            {
                SetContrast(monitor, Math.Clamp(target.Contrast.Value, 0, 100));
            }
        }

        if (fadeTargets.Count > 0)
        {
            FadeTo(fadeTargets, persist: false, durationMs: 300);
        }

        ApplyGammaForAutomation(targets);
        Status = $"Workspace \"{workspace.Name}\" active.";
    }

    private void BuildWorkspaceLinkGroups(Workspace workspace)
    {
        _workspaceLinkGroupByMonitor.Clear();
        foreach (var pair in workspace.LinkGroupByMonitor)
        {
            if (!string.IsNullOrWhiteSpace(pair.Value))
            {
                _workspaceLinkGroupByMonitor[pair.Key] = pair.Value.Trim();
            }
        }
    }

    private void ShowWorkspacePrompt(string text)
    {
        _workspacePromptText = text;
        _workspacePromptVisible = true;
        OnPropertyChanged(nameof(WorkspacePromptText));
        OnPropertyChanged(nameof(WorkspaceBannerVisibility));
    }

    private void HideWorkspacePrompt()
    {
        if (!_workspacePromptVisible && string.IsNullOrEmpty(_workspacePromptText))
        {
            return;
        }

        _workspacePromptVisible = false;
        _workspacePromptText = string.Empty;
        OnPropertyChanged(nameof(WorkspacePromptText));
        OnPropertyChanged(nameof(WorkspaceBannerVisibility));
    }

    public void ApplyAmbientSettings(bool enabled, int roomBrightness, IReadOnlyDictionary<string, AmbientCurve> curves)
    {
        _settings.AmbientEnabled = enabled;
        _settings.AmbientRoomBrightness = Math.Clamp(roomBrightness, 0, 100);
        _settings.AmbientCurves = curves.ToDictionary(
            pair => pair.Key,
            pair => pair.Value.Clone(),
            StringComparer.OrdinalIgnoreCase);
        if (!_settings.AmbientCurves.ContainsKey("*"))
        {
            _settings.AmbientCurves["*"] = new AmbientCurve();
        }

        SaveNow();
        _ambientModel.Reset();
        if (!enabled)
        {
            DeactivateAmbient();
        }
        else
        {
            EvaluateAdaptiveAutomation(force: true);
        }
    }

    public void ApplyAdaptiveSettings(
        IReadOnlyList<AdaptiveProfile> profiles,
        IReadOnlyList<AdaptiveRule> rules,
        int overrideSeconds)
    {
        _settings.AdaptiveProfiles = profiles.ToDictionary(
            profile => profile.Name.Trim(),
            profile => profile.Clone(),
            StringComparer.OrdinalIgnoreCase);
        _settings.AdaptiveRules = rules.Select(rule => rule.Clone()).ToList();
        _settings.AdaptiveOverrideSeconds = Math.Clamp(overrideSeconds, 5, 3600);

        if (!string.IsNullOrWhiteSpace(_pinnedProfileName)
            && !_settings.AdaptiveProfiles.ContainsKey(_pinnedProfileName))
        {
            _pinnedProfileName = null;
            OnPropertyChanged(nameof(PinnedProfileName));
        }

        SyncTrayProfiles();
        SaveNow();
        EvaluateAdaptiveAutomation(force: true);
    }

    public void PinAdaptiveProfile(string? name)
    {
        if (!string.IsNullOrWhiteSpace(name) && !_settings.AdaptiveProfiles.ContainsKey(name))
        {
            return;
        }

        _pinnedProfileName = string.IsNullOrWhiteSpace(name) ? null : name;
        _manualOverride.Clear();
        _overrideTimer.Stop();
        OnPropertyChanged(nameof(PinnedProfileName));
        EvaluateAdaptiveAutomation(force: true);
    }

    private void SyncTrayProfiles()
    {
        TrayProfiles.Clear();
        foreach (var profile in _settings.AdaptiveProfiles.Values.OrderBy(profile => profile.Name, StringComparer.OrdinalIgnoreCase))
        {
            TrayProfiles.Add(profile.Clone());
        }
    }

    private void EvaluateAdaptiveAutomation(bool force = false)
    {
        if (_loading || Monitors.Count == 0)
        {
            return;
        }

        var context = CaptureAutomationContext();
        _currentContext = context;

        if (context.IsLocked || context.IsDisplayOff)
        {
            DeactivateAdaptiveAutomation();
            DeactivateAmbient(updateStatus: false);
            return;
        }

        var contextKey = BuildAutomationContextKey(context);
        _manualOverride.ClearIfContextChanged(contextKey);
        var now = DateTime.UtcNow;
        if (_manualOverride.Expire(now))
        {
            _overrideTimer.Stop();
        }

        if (_manualOverride.IsActive(now))
        {
            _appliedAutomationSignature = null;
            var remaining = Math.Max(1, (int)Math.Ceiling((_manualOverride.ExpiresAt!.Value - now).TotalSeconds));
            UpdateAdaptiveBanner($"Manual override active - auto resumes when the app changes or in {remaining}s.");
            return;
        }

        var profiles = _settings.AdaptiveProfiles;
        var rules = new List<AdaptiveRule>();

        if (!string.IsNullOrWhiteSpace(_pinnedProfileName) && profiles.ContainsKey(_pinnedProfileName))
        {
            rules.Add(new AdaptiveRule
            {
                Id = "pinned:" + _pinnedProfileName,
                Enabled = true,
                Priority = RulePriority.Application + 50,
                ProfileName = _pinnedProfileName
            });
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(_pinnedProfileName))
            {
                _pinnedProfileName = null;
                OnPropertyChanged(nameof(PinnedProfileName));
            }

            rules.AddRange(RuleEvaluator.Evaluate(_settings.AdaptiveRules, context)
                .Where(rule => profiles.ContainsKey(rule.ProfileName)));
        }

        if (rules.Count == 0)
        {
            DeactivateAdaptiveAutomation();
            EvaluateAmbient();
            return;
        }

        var resolution = StateResolver.Resolve(rules, profiles, Monitors.Select(monitor => monitor.SettingsKey));
        var signature = BuildAutomationSignature(rules, resolution);
        if (!force && string.Equals(signature, _appliedAutomationSignature, StringComparison.Ordinal))
        {
            return;
        }

        ApplyAdaptiveResolution(resolution);
        _appliedAutomationSignature = signature;

        var top = rules[0];
        _activeAutomationRuleId = top.Id;
        _activeAutomationProfileName = top.ProfileName;

        var banner = string.IsNullOrWhiteSpace(_pinnedProfileName)
            ? $"App rule: {top.Conditions.ProcessName} -> {top.ProfileName}. Move any slider to override for {_settings.AdaptiveOverrideSeconds}s."
            : $"Pinned profile: {top.ProfileName}. Choose Auto in the tray menu to resume app rules.";
        UpdateAdaptiveBanner(banner);
    }

    private ContextSnapshot CaptureAutomationContext()
    {
        var context = ContextService.Capture(Monitors);
        if (_currentContext is not null
            && string.Equals(context.ForegroundProcess, _selfProcessName, StringComparison.OrdinalIgnoreCase))
        {
            context = context with
            {
                ForegroundProcess = _currentContext.ForegroundProcess,
                IsFullscreen = _currentContext.IsFullscreen
            };
        }

        return context;
    }

    private static string BuildAutomationContextKey(ContextSnapshot context)
        => $"{context.ForegroundProcess?.ToLowerInvariant()}|{context.IsFullscreen}|{context.TopologySignature}";

    private static string BuildAutomationSignature(IReadOnlyList<AdaptiveRule> rules, StateResolutionResult resolution)
    {
        var builder = new StringBuilder();
        foreach (var rule in rules)
        {
            builder.Append(rule.Id).Append(';');
        }

        foreach (var display in resolution.Displays.OrderBy(display => display.MonitorKey, StringComparer.OrdinalIgnoreCase))
        {
            builder.Append(display.MonitorKey).Append('=')
                .Append(display.Target.Brightness?.ToString() ?? "-").Append(',')
                .Append(display.Target.Warmth?.ToString() ?? "-").Append(',')
                .Append(display.Target.GammaDimming?.ToString() ?? "-").Append(',')
                .Append(display.Target.Contrast?.ToString() ?? "-").Append('|');
        }

        return builder.ToString();
    }

    private void ApplyAdaptiveResolution(StateResolutionResult resolution)
    {
        if (_activeAutomationProfileName is null || _automationBrightnessRestore.Count == 0)
        {
            _automationBrightnessRestore.Clear();
            _automationContrastRestore.Clear();
            foreach (var monitor in Monitors)
            {
                _automationBrightnessRestore[monitor] = (int)Math.Round(monitor.Percent);
                if (monitor.Device.Supported
                    && monitor.Device.Backend == BrightnessBackend.Ddc
                    && monitor.Device.SupportsContrast
                    && monitor.Device.ContrastMaximum > 0)
                {
                    _automationContrastRestore[monitor] = (int)Math.Round(
                        monitor.Device.Contrast * 100.0 / monitor.Device.ContrastMaximum);
                }
            }
        }

        var targets = resolution.Displays.ToDictionary(
            display => display.MonitorKey,
            display => display.Target,
            StringComparer.OrdinalIgnoreCase);
        var fadeTargets = new Dictionary<MonitorViewModel, int>();

        foreach (var monitor in Monitors)
        {
            if (!targets.TryGetValue(monitor.SettingsKey, out var target))
            {
                continue;
            }

            if (target.Brightness.HasValue)
            {
                fadeTargets[monitor] = Math.Clamp(target.Brightness.Value, 0, 100);
            }

            if (target.Contrast.HasValue
                && monitor.Device.Supported
                && monitor.Device.Backend == BrightnessBackend.Ddc
                && monitor.Device.SupportsContrast)
            {
                SetContrast(monitor, Math.Clamp(target.Contrast.Value, 0, 100));
            }
        }

        if (fadeTargets.Count > 0)
        {
            FadeTo(fadeTargets, persist: false, durationMs: 250);
        }

        ApplyGammaForAutomation(targets);
    }

    private void ApplyGammaForAutomation(IReadOnlyDictionary<string, DisplayTarget> targets)
    {
        foreach (var monitor in Monitors)
        {
            targets.TryGetValue(monitor.SettingsKey, out var target);
            var useGamma = monitor.UsesSoftwareDim && (target?.GammaDimming ?? _settings.GammaDimming) && !monitor.Device.HdrEnabled;
            var warmth = target?.Warmth ?? _settings.Warmth;
            var percent = target?.Brightness ?? (int)Math.Round(monitor.Percent);
            _gamma.Apply(monitor.Device, percent, useGamma, warmth);
        }
    }

    private void DeactivateAdaptiveAutomation(bool immediate = false, bool updateStatus = true)
    {
        _overrideTimer.Stop();
        _manualOverride.Clear();

        var wasActive = _activeAutomationProfileName is not null
            || _activeAutomationRuleId is not null
            || _automationBrightnessRestore.Count > 0
            || _automationContrastRestore.Count > 0;

        if (wasActive)
        {
            if (immediate)
            {
                CancelAllFades();
                foreach (var entry in _automationBrightnessRestore)
                {
                    if (!Monitors.Contains(entry.Key))
                    {
                        continue;
                    }

                    WriteBrightness(entry.Key, entry.Value);
                    entry.Key.Device.Percent = entry.Value;
                }
            }
            else
            {
                var restore = _automationBrightnessRestore
                    .Where(entry => Monitors.Contains(entry.Key))
                    .ToDictionary(entry => entry.Key, entry => entry.Value);
                if (restore.Count > 0)
                {
                    FadeTo(restore, persist: false);
                }
            }

            foreach (var entry in _automationContrastRestore)
            {
                if (Monitors.Contains(entry.Key))
                {
                    SetContrast(entry.Key, entry.Value);
                }
            }

            if (!immediate)
            {
                ApplyGammaForAll();
            }
        }

        _automationBrightnessRestore.Clear();
        _automationContrastRestore.Clear();
        _activeAutomationRuleId = null;
        _activeAutomationProfileName = null;
        _appliedAutomationSignature = null;

        if (updateStatus)
        {
            UpdateAdaptiveBanner(string.Empty);
            if (wasActive)
            {
                Status = "Adaptive profile ended - previous brightness restored.";
            }
        }
    }

    private void OnAmbientLuxChanged(object? sender, double lux)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            EvaluateAmbientThrottled();
        }
        else
        {
            dispatcher.BeginInvoke(new Action(EvaluateAmbientThrottled));
        }
    }

    private void EvaluateAmbientThrottled()
    {
        var now = DateTime.UtcNow;
        if ((now - _lastAmbientUpdateUtc).TotalMilliseconds < 700)
        {
            return;
        }

        _lastAmbientUpdateUtc = now;
        EvaluateAmbient();
    }

    private void EvaluateAmbient()
    {
        if (_ambientEvaluating || _loading || Monitors.Count == 0)
        {
            return;
        }

        _ambientEvaluating = true;
        try
        {
            if (!_settings.AmbientEnabled)
            {
                DeactivateAmbient();
                return;
            }

            var context = _currentContext ?? CaptureAutomationContext();
            if (context.IsLocked || context.IsDisplayOff)
            {
                DeactivateAmbient(updateStatus: false);
                return;
            }

            if (_manualOverride.IsActive(DateTime.UtcNow)
                || _activeAutomationProfileName is not null
                || !string.IsNullOrWhiteSpace(_pinnedProfileName)
                || _activeSchedules.Count > 0
                || _tempDimActive)
            {
                return;
            }

            if (_activeWorkspace is not null && _activeWorkspace.Targets.Count > 0)
            {
                return;
            }

            double normalized;
            string reading;

            if (_ambientLight.IsAvailable)
            {
                if (_ambientLight.LastLux is not double lux)
                {
                    return;
                }

                normalized = AmbientLightMapper.NormalizeLux(lux);
                reading = $"{lux:0.#} lux";
            }
            else
            {
                normalized = Math.Clamp(_settings.AmbientRoomBrightness, 0, 100) / 100.0;
                reading = $"room {_settings.AmbientRoomBrightness}%";
            }

            var updates = new Dictionary<MonitorViewModel, int>();
            foreach (var monitor in Monitors)
            {
                var curve = CurveFor(monitor.SettingsKey);
                var next = _ambientModel.Update(monitor.SettingsKey, normalized, curve);
                if (next.HasValue)
                {
                    updates[monitor] = Math.Clamp(next.Value, 0, 100);
                }
            }

            if (!_ambientActive)
            {
                _ambientBrightnessRestore.Clear();
                foreach (var monitor in Monitors)
                {
                    _ambientBrightnessRestore[monitor] = (int)Math.Round(monitor.Percent);
                }

                _ambientActive = true;
            }

            if (updates.Count > 0)
            {
                FadeTo(updates, persist: false, durationMs: 600);
                Status = $"Ambient brightness active ({reading}).";
            }
        }
        finally
        {
            _ambientEvaluating = false;
        }
    }

    private AmbientCurve CurveFor(string monitorKey)
    {
        if (_settings.AmbientCurves.TryGetValue(monitorKey, out var exact))
        {
            return exact;
        }

        return _settings.AmbientCurves.TryGetValue("*", out var wildcard) ? wildcard : new AmbientCurve();
    }

    private void DeactivateAmbient(bool immediate = false, bool updateStatus = true)
    {
        if (!_ambientActive && _ambientBrightnessRestore.Count == 0)
        {
            _ambientModel.Reset();
            return;
        }

        var restore = _ambientBrightnessRestore
            .Where(entry => Monitors.Contains(entry.Key))
            .ToDictionary(entry => entry.Key, entry => entry.Value);

        _ambientBrightnessRestore.Clear();
        _ambientActive = false;
        _ambientModel.Reset();

        if (restore.Count > 0)
        {
            if (immediate)
            {
                CancelAllFades();
                foreach (var entry in restore)
                {
                    WriteBrightness(entry.Key, entry.Value);
                    entry.Key.Device.Percent = entry.Value;
                }
            }
            else
            {
                FadeTo(restore, persist: false, durationMs: 300);
            }
        }

        if (updateStatus)
        {
            Status = "Ambient brightness ended - previous brightness restored.";
        }
    }

    private void ResetAdaptiveAutomationState()
    {
        _overrideTimer.Stop();
        _manualOverride.Clear();
        _automationBrightnessRestore.Clear();
        _automationContrastRestore.Clear();
        _ambientBrightnessRestore.Clear();
        _ambientActive = false;
        _ambientModel.Reset();
        _activeAutomationRuleId = null;
        _activeAutomationProfileName = null;
        _appliedAutomationSignature = null;
        UpdateAdaptiveBanner(string.Empty);
    }

    private void MarkManualOverride()
    {
        if (_activeAutomationProfileName is null
            && string.IsNullOrWhiteSpace(_pinnedProfileName)
            && !_ambientActive)
        {
            return;
        }

        var seconds = Math.Clamp(_settings.AdaptiveOverrideSeconds, 5, 3600);
        if (_ambientActive && _activeAutomationProfileName is null)
        {
            _ambientModel.Reset();
        }

        var contextKey = _currentContext is null ? null : BuildAutomationContextKey(_currentContext);
        _manualOverride.Begin(DateTime.UtcNow, TimeSpan.FromSeconds(seconds), contextKey);
        _appliedAutomationSignature = null;
        _overrideTimer.Stop();
        _overrideTimer.Interval = TimeSpan.FromSeconds(seconds);
        _overrideTimer.Start();
        UpdateAdaptiveBanner($"Manual override active - auto resumes when the app changes or in {seconds}s.");
    }

    private void UpdateAdaptiveBanner(string text)
    {
        if (string.Equals(_adaptiveStatusText, text, StringComparison.Ordinal))
        {
            return;
        }

        _adaptiveStatusText = text;
        OnPropertyChanged(nameof(AdaptiveStatusText));
        OnPropertyChanged(nameof(AdaptiveBannerVisibility));
    }

    public string BuildDiagnosticsReport()
    {
        var report = new StringBuilder();
        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "unknown";

        report.AppendLine($"Lighter {version}");
        report.AppendLine($"OS: {RuntimeInformation.OSDescription}");
        report.AppendLine($"Runtime: {RuntimeInformation.FrameworkDescription}");
        report.AppendLine($"Process: {Environment.ProcessPath}");
        report.AppendLine($"Settings: {SettingsStore.Location}");
        var kpi = KpiTracker.Snapshot();
        report.AppendLine(
            $"KPI: startup={(kpi.Startup.HasValue ? $"{kpi.Startup.Value.TotalMilliseconds:0} ms" : "measuring")}, " +
            $"workingSet={kpi.WorkingSetMb:0.0} MB, idleCpu={kpi.IdleCpuPercent:0.00}% " +
            "(targets: <800 ms, <80 MB, <0.5%)");
        report.AppendLine($"Logs: {CrashLogger.LogDirectory}");
        report.AppendLine($"Start with Windows: {StartWithWindows}");
        report.AppendLine($"Tray: close={CloseToTray}, minimize={MinimizeToTray}");
        report.AppendLine($"Hotkeys: {_hotkeyMasterUp.Display} (up), {_hotkeyMasterDown.Display} (down), {_hotkeyToggleWindow.Display} (show/hide)");
        report.AppendLine($"Presets: {string.Join(", ", Presets.Select(p => $"{p.Name} {p.Percent}%"))}");
        report.AppendLine($"Schedules: {(Schedules.Count == 0 ? "none" : string.Join("; ", Schedules.Select(s => $"{s.TargetName} {s.Start}-{s.End} {s.Percent}%{(s.Enabled ? string.Empty : " (off)")}")))}");
        report.AppendLine($"Software dim overlay active: {IsOverlayActive}");
        report.AppendLine($"Temporary dim override: {_tempDimUserOverride}");

        var context = _currentContext ?? ContextService.Capture(Monitors);
        var activeRules = RuleEvaluator.Evaluate(_settings.AdaptiveRules, context);
        var resolved = StateResolver.Resolve(
            activeRules,
            _settings.AdaptiveProfiles,
            Monitors.Select(monitor => monitor.SettingsKey).ToList());

        report.AppendLine(
            $"Context: foreground={context.ForegroundProcess ?? "?"} fullscreen={context.IsFullscreen} " +
            $"onBattery={context.OnBattery} battery={context.BatteryPercent?.ToString() ?? "?"}% " +
            $"idle={context.IdleTime.TotalSeconds:0}s topology={context.TopologySignature}");
        report.AppendLine($"Adaptive rules: {_settings.AdaptiveRules.Count} configured, {activeRules.Count} active");
        report.AppendLine($"Active rules: {(activeRules.Count == 0 ? "none" : string.Join(", ", activeRules.Select(rule => rule.Id)))}");
        report.AppendLine(
            $"Adaptive automation: {(string.IsNullOrWhiteSpace(_adaptiveStatusText) ? "idle" : _adaptiveStatusText)} " +
            $"(pinned={_pinnedProfileName ?? "none"}, appliedProfile={_activeAutomationProfileName ?? "none"}, " +
            $"manualOverride={_manualOverride.IsActive(DateTime.UtcNow)})");
        report.AppendLine(
            $"Ambient: enabled={_settings.AmbientEnabled}, {AmbientSensorStatus} " +
            $"room={_settings.AmbientRoomBrightness}%, lastLux={AmbientLastLux?.ToString("0.#") ?? "none"}");
        report.AppendLine(
            $"Workspace: active={_activeWorkspace?.Name ?? "none"}, known={_settings.Workspaces.Count}, " +
            $"signature={ContextService.BuildTopology(Monitors)}, prompt={_workspacePromptVisible}");
        report.AppendLine(
            $"LAN access: enabled={_settings.LanEnabled}, port={_settings.LanPort}, paired={PairedLanDevices.Count}, " +
            $"running={_lanApi is not null}; {_lanStatusText}");
        lock (_lanAudit)
        {
            foreach (var entry in _lanAudit.Take(10))
            {
                report.AppendLine($"  LAN audit: {entry}");
            }
        }

        foreach (var display in resolved.Displays)
        {
            report.AppendLine(
                $"  Resolved {display.MonitorKey}: brightness={display.Target.Brightness?.ToString() ?? "-"} " +
                $"warmth={display.Target.Warmth?.ToString() ?? "-"} gamma={display.Target.GammaDimming?.ToString() ?? "-"} " +
                $"contrast={display.Target.Contrast?.ToString() ?? "-"} " +
                $"rules={(display.AppliedRuleIds.Count == 0 ? "none" : string.Join(", ", display.AppliedRuleIds))}");
        }

        report.AppendLine();
        report.AppendLine($"Displays ({Monitors.Count}):");

        foreach (var monitor in Monitors)
        {
            var device = monitor.Device;
            var backend = device.Supported
                ? (device.Backend == BrightnessBackend.Wmi ? "WMI" : "DDC/CI")
                : "Software dim";

            report.AppendLine($"  Display {monitor.Number}{(device.IsPrimary ? " (primary)" : "")}: {device.Description}");
            report.AppendLine($"    Device: {device.DeviceName}");
            report.AppendLine($"    Hardware ID: {device.HardwareId}");
            report.AppendLine($"    Resolution: {device.Width} x {device.Height}");
            report.AppendLine($"    Backend: {backend}");
            report.AppendLine($"    Current: {monitor.Percent}% (range {device.Minimum}-{device.Maximum})");
            if (!string.IsNullOrWhiteSpace(device.WmiInstance))
            {
                report.AppendLine($"    WMI: {device.WmiInstance}");
            }

            report.AppendLine($"    Status: {device.Diagnostics}");
            report.AppendLine(
                $"    Probe: {device.ProbeMilliseconds} ms; DDC delay {device.DdcDelayMs} ms x{device.DdcRetries}; " +
                $"safe brightness {device.SafeMinPercent}-{device.SafeMaxPercent}%");
            report.AppendLine(
                $"    Compatibility: {(string.IsNullOrWhiteSpace(device.CompatibilityName) ? "none" : device.CompatibilityName)}" +
                (string.IsNullOrWhiteSpace(device.CompatibilityModel) ? string.Empty : $" [{device.CompatibilityModel}]") +
                (string.IsNullOrWhiteSpace(device.CompatibilityFirmware) ? string.Empty : $" firmware={device.CompatibilityFirmware}") +
                (string.IsNullOrWhiteSpace(device.CompatibilityConnection) ? string.Empty : $" via {device.CompatibilityConnection}") +
                (device.CompatibilityQuirks.Count == 0 ? string.Empty : $" ({string.Join(" ", device.CompatibilityQuirks)})"));
            report.AppendLine(
                $"    Controls: contrast={device.SupportsContrast}, color={device.SupportsColorPreset}, " +
                $"input={device.SupportsInputSource}, volume={device.SupportsVolume}, power={device.SupportsPowerMode}, " +
                $"rgbGain={device.SupportsRgbGain}");
            report.AppendLine($"    Display mode: HDR={device.HdrEnabled}, 10-bit={device.TenBit}, SDR white level support={device.SupportsSdrWhiteLevel}, value={device.SdrWhiteLevel}");
            report.AppendLine($"    Brightness path: {HdrBrightnessPolicy.ChoosePath(device)}");
            foreach (var hdrWarning in HdrBrightnessPolicy.Warnings(device))
            {
                report.AppendLine($"    HDR warning: {hdrWarning}");
            }
            if (device.HdrEnabled)
            {
                report.AppendLine("    Calibration warning: HDR is enabled; color matching may be limited or unavailable.");
            }

            if (device.TenBit)
            {
                report.AppendLine("    Calibration warning: 10-bit color is active; gamma ramp matching may be limited.");
            }
            var calibrationTarget = CalibrationTargetFor(monitor);
            var calibrationMode = CalibrationPlanner.ChooseMode(device, calibrationTarget);
            report.AppendLine($"    Calibration: enabled={_settings.CalibrationEnabled}, mode={calibrationMode}");
            foreach (var warning in CalibrationPlanner.GetWarnings(device, calibrationTarget))
            {
                report.AppendLine($"    Calibration warning: {warning}");
            }

            report.AppendLine();
        }

        return report.ToString();
    }

    public void Dispose()
    {
        _displayChangeDebounce.Stop();
        _saveDebounce.Stop();
        _scheduleTimer.Stop();
        _automationTimer.Stop();
        _foregroundDebounce.Stop();
        _overrideTimer.Stop();
        StopLanApi();
        StopLocalApi();
        Microsoft.Win32.SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        _foregroundWatcher.ForegroundChanged -= OnForegroundChanged;
        _foregroundWatcher.Dispose();
        _ambientLight.LuxChanged -= OnAmbientLuxChanged;
        _ambientLight.Dispose();
        DeactivateAmbient(immediate: true, updateStatus: false);
        DeactivateAdaptiveAutomation(immediate: true, updateStatus: false);
        ResetCalibrationDdc();
        _hdrBrightness.RestoreAll();
        _writeQueue.Dispose();
        CancelAllFades();
        RestoreAllActiveSchedules();

        if (!_suppressSaveOnExit)
        {
            SaveNow();
        }

        _gamma.Dispose();
        _softwareDim.Dispose();
        _service.Dispose();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

        if (name is null
            or nameof(GlobalPercent)
            or nameof(Status)
            or nameof(AdaptiveStatusText)
            or nameof(PinnedProfileName)
            or nameof(WorkspaceBannerVisibility)
            or nameof(BlackoutActive)
            or nameof(ApiStatusText))
        {
            _apiBackend?.NotifyStateChanged();
        }
    }
}























