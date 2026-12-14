using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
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
    private bool _isOverlayActive;
    private bool _minimizeToTray;
    private bool _closeToTray;
    private bool _startWithWindows;
    private double _globalPercent = 70;
    private string _status = "Ready.";

    public MainViewModel()
    {
        _settings = SettingsStore.Load();
        _minimizeToTray = _settings.MinimizeToTray;
        _closeToTray = _settings.CloseToTray;
        _startWithWindows = StartupService.IsEnabled;

        RefreshCommand = new RelayCommand(() => _ = RefreshAsync(), () => !_busy);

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

    public RelayCommand RefreshCommand { get; }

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

    public void ScheduleRefresh()
    {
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
                        if (saved != device.Percent)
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
