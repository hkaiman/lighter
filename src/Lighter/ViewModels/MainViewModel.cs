using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Threading;
using Lighter.Infrastructure;
using Lighter.Services;

namespace Lighter.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly MonitorService _service = new();
    private readonly SoftwareDimService _softwareDim = new();
    private readonly DispatcherTimer _displayChangeDebounce;
    private bool _busy;
    private bool _loading = true;
    private bool _isOverlayActive;
    private double _globalPercent = 70;
    private string _status = "Ready.";

    public MainViewModel()
    {
        RefreshCommand = new RelayCommand(() => _ = RefreshAsync(), () => !_busy);
        _displayChangeDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        _displayChangeDebounce.Tick += (_, _) =>
        {
            _displayChangeDebounce.Stop();
            _ = RefreshAsync();
        };
    }

    public ObservableCollection<MonitorViewModel> Monitors { get; } = new();

    public RelayCommand RefreshCommand { get; }

    public bool HasDisplays => Monitors.Count > 0;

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

            foreach (var monitor in Monitors)
            {
                monitor.Percent = clamped;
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

    public void ScheduleRefresh()
    {
        _displayChangeDebounce.Stop();
        _displayChangeDebounce.Start();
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

            _loading = true;
            try
            {
                foreach (var existing in Monitors)
                {
                    existing.Stop();
                }

                _softwareDim.Reset();
                IsOverlayActive = false;

                Monitors.Clear();
                foreach (var device in devices)
                {
                    Monitors.Add(new MonitorViewModel(device, ApplyBrightness, ReportFailure));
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
        _softwareDim.Dispose();
        _service.Dispose();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
