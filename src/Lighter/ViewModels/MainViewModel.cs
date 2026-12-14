using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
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
    private readonly DispatcherTimer _displayChangeDebounce;
    private readonly DispatcherTimer _saveDebounce;
    private readonly AppSettings _settings;
    private bool _busy;
    private bool _loading = true;
    private bool _applyingGlobal;
    private bool _forceReapplySaved;
    private bool _isOverlayActive;
    private bool _minimizeToTray;
    private bool _closeToTray;
    private bool _startWithWindows;
    private double _globalPercent = 70;
    private string _status = "Ready.";

    public MainViewModel()
    {
        _settings = SettingsStore.Load();
        if (_settings.Presets.Count == 0)
        {
            _settings.Presets = BrightnessPreset.CreateDefaults();
        }

        _minimizeToTray = _settings.MinimizeToTray;
        _closeToTray = _settings.CloseToTray;
        _startWithWindows = StartupService.IsEnabled;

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
    }

    public ObservableCollection<MonitorViewModel> Monitors { get; } = new();

    public IReadOnlyList<BrightnessPreset> Presets => _settings.Presets;

    public RelayCommand RefreshCommand { get; }

    public RelayCommand<BrightnessPreset> ApplyPresetCommand { get; }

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

        void Apply() => GlobalPercent = preset.Percent;

        if (dispatcher is null || dispatcher.CheckAccess())
        {
            Apply();
        }
        else
        {
            dispatcher.BeginInvoke(Apply);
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

                Monitors.Clear();
                foreach (var device in devices)
                {
                    var monitor = new MonitorViewModel(device, keys[device], ApplyBrightness, ReportFailure);
                    monitor.PropertyChanged += OnMonitorPropertyChanged;
                    Monitors.Add(monitor);
                }

                if (devices.Count > 0)
                {
                    _globalPercent = Math.Round(devices.Average(d => d.Percent));
                    OnPropertyChanged(nameof(GlobalPercent));
                    OnPropertyChanged(nameof(GlobalPercentLabel));
                }

                OnPropertyChanged(nameof(HasDisplays));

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
        if (!monitor.Device.Supported)
        {
            var dispatcher = Application.Current?.Dispatcher;

            void Apply()
            {
                _softwareDim.SetDim(monitor.Device, percent);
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
        IsOverlayActive = Monitors.Any(m => m.UsesSoftwareDim && m.Percent < 99.5);
    }

    private void OnMonitorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MonitorViewModel.Percent) || sender is not MonitorViewModel monitor)
        {
            return;
        }

        _settings.MonitorBrightness[monitor.SettingsKey] = (int)Math.Round(monitor.Percent);
        ScheduleSave();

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

    public string BuildDiagnosticsReport()
    {
        var report = new StringBuilder();
        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "unknown";

        report.AppendLine($"Lighter {version}");
        report.AppendLine($"OS: {RuntimeInformation.OSDescription}");
        report.AppendLine($"Runtime: {RuntimeInformation.FrameworkDescription}");
        report.AppendLine($"Process: {Environment.ProcessPath}");
        report.AppendLine($"Settings: {SettingsStore.Location}");
        report.AppendLine($"Start with Windows: {StartWithWindows}");
        report.AppendLine($"Tray: close={CloseToTray}, minimize={MinimizeToTray}");
        report.AppendLine("Hotkeys: Ctrl+Alt+Up/Down (master), Ctrl+Alt+L (show/hide)");
        report.AppendLine($"Presets: {string.Join(", ", Presets.Select(p => $"{p.Name} {p.Percent}%"))}");
        report.AppendLine($"Software dim overlay active: {IsOverlayActive}");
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
            report.AppendLine();
        }

        return report.ToString();
    }

    public void Dispose()
    {
        _displayChangeDebounce.Stop();
        _saveDebounce.Stop();
        SaveNow();
        _softwareDim.Dispose();
        _service.Dispose();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

