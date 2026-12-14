using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Threading;
using Lighter.Models;

namespace Lighter.ViewModels;

public sealed class MonitorViewModel : INotifyPropertyChanged
{
    private readonly DispatcherTimer _debounce;
    private readonly Func<MonitorViewModel, int, bool> _apply;
    private readonly Action<MonitorViewModel> _onFailure;
    private double _percent;
    private bool _ready;

    public MonitorViewModel(
        MonitorDevice device,
        string settingsKey,
        Func<MonitorViewModel, int, bool> apply,
        Action<MonitorViewModel> onFailure)
    {
        Device = device;
        SettingsKey = settingsKey;
        _apply = apply;
        _onFailure = onFailure;
        _percent = device.Percent;

        _debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(140) };
        _debounce.Tick += OnDebounceTick;

        _ready = true;
    }

    public MonitorDevice Device { get; }
    public string SettingsKey { get; }
    public int Number => Device.Number;
    public bool IsSupported => Device.Supported;
    public bool IsPrimary => Device.IsPrimary;
    public bool UsesSoftwareDim => !Device.Supported;

    public bool HasAdvancedControls => Device.Supported
        && Device.Backend == BrightnessBackend.Ddc
        && (Device.SupportsContrast || Device.SupportsColorPreset || Device.SupportsInputSource);

    public string Title => $"Display {Number}";

    public string Subtitle
    {
        get
        {
            var resolution = $"{Device.Width} × {Device.Height}";
            var description = Device.Description?.Trim() ?? string.Empty;
            if (description.Length > 34)
            {
                description = description[..34].TrimEnd() + "…";
            }

            return description.Length == 0 ? resolution : $"{description}  ·  {resolution}";
        }
    }

    public string UnsupportedNote => "Software dimming — this display has no hardware brightness control.";

    public double Percent
    {
        get => _percent;
        set
        {
            var clamped = Math.Clamp(value, 0, 100);
            if (Math.Abs(clamped - _percent) < 0.01)
            {
                return;
            }

            _percent = clamped;
            OnPropertyChanged();
            OnPropertyChanged(nameof(PercentLabel));
            OnPropertyChanged(nameof(IconOpacity));

            if (_ready)
            {
                _debounce.Stop();
                _debounce.Start();
                UserPercentChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    public string PercentLabel => $"{Math.Round(Percent):0}%";

    public double IconOpacity => 0.12 + (Percent / 100.0) * 0.88;

    private void OnDebounceTick(object? sender, EventArgs e)
    {
        _debounce.Stop();
        var value = (int)Math.Round(_percent);

        _ = Task.Run(() =>
        {
            var ok = _apply(this, value);
            if (!ok)
            {
                _onFailure(this);
            }
        });
    }

    public void Stop() => _debounce.Stop();

    public event EventHandler? UserPercentChanged;

    public void ApplyFadeStep(int percent)
    {
        var clamped = Math.Clamp(percent, 0, 100);
        if (Math.Abs(clamped - _percent) < 0.01)
        {
            return;
        }

        _percent = clamped;
        OnPropertyChanged(nameof(Percent));
        OnPropertyChanged(nameof(PercentLabel));
        OnPropertyChanged(nameof(IconOpacity));

        _debounce.Stop();
        _ = Task.Run(() => _apply(this, clamped));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}



