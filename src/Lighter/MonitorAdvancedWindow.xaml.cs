using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using Lighter.Services;
using Lighter.ViewModels;

namespace Lighter;

public partial class MonitorAdvancedWindow : Window
{
    private readonly MainViewModel _main;
    private readonly MonitorViewModel _monitor;
    private readonly DispatcherTimer _contrastTimer;
    private readonly DispatcherTimer _volumeTimer;
    private readonly DispatcherTimer _hdrTimer;
    private bool _loading;
    private int _currentColorValue;
    private int _currentInputValue;

    public MonitorAdvancedWindow(MainViewModel main, MonitorViewModel monitor)
    {
        InitializeComponent();
        _main = main;
        _monitor = monitor;
        var device = monitor.Device;

        Title = $"Advanced - {monitor.Title}";
        TitleText.Text = monitor.Title;
        SubtitleText.Text = string.IsNullOrWhiteSpace(device.Description)
            ? $"{device.Width} \u00d7 {device.Height}"
            : $"{device.Description}  \u00b7  {device.Width} \u00d7 {device.Height}";

        _contrastTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _contrastTimer.Tick += OnContrastTimerTick;
        _volumeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _volumeTimer.Tick += OnVolumeTimerTick;
        _hdrTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _hdrTimer.Tick += OnHdrTimerTick;

        var any = false;

        if (device.SupportsContrast)
        {
            any = true;
            var start = device.ContrastMaximum > 0
                ? Math.Round(device.Contrast * 100.0 / device.ContrastMaximum)
                : 0;

            _loading = true;
            ContrastSlider.Value = Math.Clamp(start, 0, 100);
            ContrastLabel.Text = $"{Math.Round(ContrastSlider.Value):0}%";
            _loading = false;

            ContrastSlider.ValueChanged += OnContrastChanged;
            ContrastSection.Visibility = Visibility.Visible;
        }
        else
        {
            ContrastSection.Visibility = Visibility.Collapsed;
        }

        if (device.SupportsColorPreset)
        {
            any = true;
            BuildColorOptions(device.ColorPreset);
            ColorSection.Visibility = Visibility.Visible;
        }
        else
        {
            ColorSection.Visibility = Visibility.Collapsed;
        }

        if (device.SupportsInputSource)
        {
            any = true;
            BuildInputOptions(device.InputSource);
            InputSection.Visibility = Visibility.Visible;
        }
        else
        {
            InputSection.Visibility = Visibility.Collapsed;
        }

        if (device.HdrEnabled && device.SupportsSdrWhiteLevel)
        {
            any = true;
            _loading = true;
            HdrSlider.Value = _main.GetHdrWhiteLevelPercent(monitor);
            HdrLabel.Text = $"{Math.Round(HdrSlider.Value):0}%";
            _loading = false;
            HdrSlider.ValueChanged += OnHdrChanged;
            HdrSection.Visibility = Visibility.Visible;
        }
        else
        {
            HdrSection.Visibility = Visibility.Collapsed;
        }

        if (device.SupportsVolume)
        {
            any = true;
            var volumeStart = device.VolumeMaximum > 0
                ? Math.Round(device.Volume * 100.0 / device.VolumeMaximum)
                : 0;

            _loading = true;
            VolumeSlider.Value = Math.Clamp(volumeStart, 0, 100);
            VolumeLabel.Text = $"{Math.Round(VolumeSlider.Value):0}%";
            _loading = false;

            VolumeSlider.ValueChanged += OnVolumeChanged;
            VolumeSection.Visibility = Visibility.Visible;
        }
        else
        {
            VolumeSection.Visibility = Visibility.Collapsed;
        }

        if (device.SupportsPowerMode)
        {
            any = true;
            PowerSection.Visibility = Visibility.Visible;
        }
        else
        {
            PowerSection.Visibility = Visibility.Collapsed;
        }

        if (!any)
        {
            StatusText.Text = "This monitor does not expose any advanced controls.";
        }
        else if (device.CompatibilityQuirks.Count > 0)
        {
            StatusText.Text = "Compatibility: " + string.Join(" ", device.CompatibilityQuirks);
        }

        Loaded += (_, _) => ApplyDarkTitleBar();
        Closed += (_, _) =>
        {
            _contrastTimer.Stop();
            _volumeTimer.Stop();
            _hdrTimer.Stop();
        };
    }

    private void OnHdrChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        HdrLabel.Text = $"{Math.Round(e.NewValue):0}%";
        if (_loading)
        {
            return;
        }

        _hdrTimer.Stop();
        _hdrTimer.Start();
    }

    private void OnHdrTimerTick(object? sender, EventArgs e)
    {
        _hdrTimer.Stop();
        var percent = (int)Math.Round(HdrSlider.Value);
        _ = ApplyAsync(
            () => _main.SetHdrWhiteLevelPercent(_monitor, percent),
            $"HDR SDR brightness set to {percent}%.",
            "Could not set HDR SDR brightness.");
    }

    private void OnVolumeChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        VolumeLabel.Text = $"{Math.Round(e.NewValue):0}%";

        if (_loading)
        {
            return;
        }

        _volumeTimer.Stop();
        _volumeTimer.Start();
    }

    private void OnVolumeTimerTick(object? sender, EventArgs e)
    {
        _volumeTimer.Stop();
        var percent = (int)Math.Round(VolumeSlider.Value);
        _ = ApplyAsync(
            () => _main.SetVolume(_monitor, percent),
            $"Volume set to {percent}%.",
            "Could not set volume on this display.");
    }

    private void OnPowerClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tag } || !int.TryParse(tag, out var mode))
        {
            return;
        }

        var label = mode switch
        {
            2 => "Standby",
            3 => "Suspend",
            _ => "Power off"
        };

        var result = MessageBox.Show(
            this,
            $"Put {_monitor.Title} into {label}? The screen may go dark until it is woken or powered back on.",
            "Change power mode",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (result != MessageBoxResult.Yes)
        {
            StatusText.Text = "Power mode change cancelled.";
            return;
        }

        _ = ApplyAsync(
            () => _main.SetPowerMode(_monitor, mode),
            $"Power mode set to {label}.",
            $"Could not set {label} on this display.");
    }

    private void OnContrastChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        ContrastLabel.Text = $"{Math.Round(e.NewValue):0}%";

        if (_loading)
        {
            return;
        }

        _contrastTimer.Stop();
        _contrastTimer.Start();
    }

    private void OnContrastTimerTick(object? sender, EventArgs e)
    {
        _contrastTimer.Stop();
        var percent = (int)Math.Round(ContrastSlider.Value);
        _ = ApplyAsync(
            () => _main.SetContrast(_monitor, percent),
            $"Contrast set to {percent}%.",
            "Could not set contrast.");
    }

    private void BuildColorOptions(int current)
    {
        var options = new List<(int Value, string Name)>
        {
            (0x01, "sRGB"),
            (0x02, "5000K"),
            (0x03, "6500K"),
            (0x04, "7500K"),
            (0x05, "8200K"),
            (0x06, "9300K"),
            (0x07, "10000K"),
            (0x08, "11500K"),
            (0x09, "User 1"),
            (0x0A, "User 2"),
            (0x0B, "User 3"),
            (0x0C, "User 4")
        };

        if (options.All(o => o.Value != current))
        {
            options.Add((current, $"Current ({current})"));
        }

        _currentColorValue = current;

        foreach (var option in options)
        {
            var radio = new RadioButton
            {
                Content = option.Name,
                Tag = option.Value,
                GroupName = "ColorPreset",
                Style = (Style)FindResource("OptionPill"),
                IsChecked = option.Value == current
            };
            radio.Checked += OnColorChecked;
            ColorPanel.Children.Add(radio);
        }
    }

    private void OnColorChecked(object sender, RoutedEventArgs e)
    {
        if (_loading || sender is not RadioButton radio || radio.Tag is not int value)
        {
            return;
        }

        if (value == _currentColorValue)
        {
            return;
        }

        _currentColorValue = value;
        _ = ApplyAsync(
            () => _main.SetColorPreset(_monitor, value),
            $"Color preset set to {radio.Content}.",
            "Could not set the color preset.");
    }

    private void BuildInputOptions(int current)
    {
        var options = new List<(int Value, string Name)>
        {
            (0x01, "VGA"),
            (0x02, "DVI"),
            (0x03, "HDMI"),
            (0x04, "DisplayPort"),
            (0x05, "Composite"),
            (0x06, "S-Video"),
            (0x07, "Component"),
            (0x1B, "USB-C")
        };

        foreach (var pair in _monitor.Device.InputSourceMap)
        {
            if (options.All(option => option.Value != pair.Value))
            {
                options.Add((pair.Value, pair.Key));
            }
        }

        if (options.All(o => o.Value != current))
        {
            options.Add((current, $"Current ({current})"));
        }

        _currentInputValue = current;

        foreach (var option in options)
        {
            var radio = new RadioButton
            {
                Content = option.Name,
                Tag = option.Value,
                GroupName = "InputSource",
                Style = (Style)FindResource("OptionPill"),
                IsChecked = option.Value == current
            };
            radio.Checked += OnInputChecked;
            InputPanel.Children.Add(radio);
        }
    }

    private void OnInputChecked(object sender, RoutedEventArgs e)
    {
        if (_loading || sender is not RadioButton radio || radio.Tag is not int value)
        {
            return;
        }

        if (value == _currentInputValue)
        {
            return;
        }

        var result = MessageBox.Show(
            this,
            $"Switch {_monitor.Title} to {radio.Content}? The screen can go dark until the monitor is changed back.",
            "Change input",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (result != MessageBoxResult.Yes)
        {
            _loading = true;
            RestoreInputSelection(_currentInputValue);
            _loading = false;
            StatusText.Text = "Input change cancelled.";
            return;
        }

        _currentInputValue = value;
        _ = ApplyAsync(
            () => _main.SetInputSource(_monitor, value),
            $"Input switched to {radio.Content}. The display may go dark.",
            "Could not change the input source.");
    }

    private void RestoreInputSelection(int value)
    {
        foreach (var child in InputPanel.Children)
        {
            if (child is RadioButton radio && radio.Tag is int candidate && candidate == value)
            {
                radio.IsChecked = true;
                return;
            }
        }
    }

    private async Task ApplyAsync(Func<bool> action, string successMessage, string failureMessage)
    {
        var ok = await Task.Run(action);
        StatusText.Text = ok ? successMessage : failureMessage;
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private void ApplyDarkTitleBar()
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }

        var enabled = 1;
        if (NativeMethods.DwmSetWindowAttribute(handle, 20, ref enabled, sizeof(int)) != 0)
        {
            NativeMethods.DwmSetWindowAttribute(handle, 19, ref enabled, sizeof(int));
        }

        var caption = 0x00140F0B;
        NativeMethods.DwmSetWindowAttribute(handle, 35, ref caption, sizeof(int));

        var text = 0x00F8F4F2;
        NativeMethods.DwmSetWindowAttribute(handle, 36, ref text, sizeof(int));
    }
}
