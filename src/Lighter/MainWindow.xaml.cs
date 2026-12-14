using System.ComponentModel;
using System.Windows;
using System.Windows.Interop;
using Lighter.Services;
using Lighter.ViewModels;

namespace Lighter;

public partial class MainWindow : Window
{
    private const int WmDisplayChange = 0x007E;
    private const int WmPowerBroadcast = 0x0218;
    private const int WmHotkey = 0x0312;
    private const int PbtApmResumeAutomatic = 0x0012;
    private const int PbtApmResumeSuspend = 0x0007;

    private const int HotkeyMasterUp = 0x4C01;
    private const int HotkeyMasterDown = 0x4C02;
    private const int HotkeyToggleWindow = 0x4C03;

    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint ModNoRepeat = 0x4000;
    private const uint VkUp = 0x26;
    private const uint VkDown = 0x28;
    private const uint VkL = 0x4C;

    private readonly MainViewModel _viewModel;
    private readonly TrayIconService _trayIcon;
    private HwndSource? _source;
    private bool _exiting;
    private bool _hotkeysRegistered;

    public MainWindow()
    {
        InitializeComponent();
        _viewModel = new MainViewModel();
        _trayIcon = new TrayIconService(this, RequestExit, _viewModel.Presets, _viewModel.ApplyPreset);
        DataContext = _viewModel;

        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
        Closing += OnClosing;
        StateChanged += OnStateChanged;
        Closed += OnClosed;

        if (Application.Current is not null)
        {
            Application.Current.SessionEnding += OnSessionEnding;
        }
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        _source = PresentationSource.FromVisual(this) as HwndSource;
        _source?.AddHook(WndProc);
        RegisterHotkeys();
        ApplyDarkTitleBar();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _viewModel.RefreshCommand.Execute(null);
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        _viewModel.SaveNow();

        if (!_exiting && _viewModel.CloseToTray)
        {
            e.Cancel = true;
            HideToTray();
        }
    }

    private void OnStateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized && _viewModel.MinimizeToTray)
        {
            HideToTray();
        }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        UnregisterHotkeys();
        _source?.RemoveHook(WndProc);
        _trayIcon.Dispose();
        _viewModel.Dispose();

        if (Application.Current is not null)
        {
            Application.Current.SessionEnding -= OnSessionEnding;
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == WmDisplayChange)
        {
            _viewModel.ScheduleRefresh();
        }
        else if (message == WmPowerBroadcast
                 && (wParam.ToInt32() == PbtApmResumeAutomatic || wParam.ToInt32() == PbtApmResumeSuspend))
        {
            _viewModel.ScheduleRefresh(delayMs: 1500, forceReapplySaved: true);
            handled = true;
        }
        else if (message == WmHotkey)
        {
            switch (wParam.ToInt32())
            {
                case HotkeyMasterUp:
                    _viewModel.NudgeMaster(5);
                    handled = true;
                    break;
                case HotkeyMasterDown:
                    _viewModel.NudgeMaster(-5);
                    handled = true;
                    break;
                case HotkeyToggleWindow:
                    ToggleWindow();
                    handled = true;
                    break;
            }
        }

        return IntPtr.Zero;
    }

    private void RegisterHotkeys()
    {
        if (_source is null)
        {
            return;
        }

        var modifiers = ModControl | ModAlt | ModNoRepeat;
        var handle = _source.Handle;

        NativeMethods.RegisterHotKey(handle, HotkeyMasterUp, modifiers, VkUp);
        NativeMethods.RegisterHotKey(handle, HotkeyMasterDown, modifiers, VkDown);
        NativeMethods.RegisterHotKey(handle, HotkeyToggleWindow, modifiers, VkL);
        _hotkeysRegistered = true;
    }

    private void UnregisterHotkeys()
    {
        if (_source is null || !_hotkeysRegistered)
        {
            return;
        }

        var handle = _source.Handle;
        NativeMethods.UnregisterHotKey(handle, HotkeyMasterUp);
        NativeMethods.UnregisterHotKey(handle, HotkeyMasterDown);
        NativeMethods.UnregisterHotKey(handle, HotkeyToggleWindow);
        _hotkeysRegistered = false;
    }

    private void ToggleWindow()
    {
        if (IsVisible)
        {
            HideToTray();
        }
        else
        {
            ShowFromTray();
        }
    }

    private void HideToTray()
    {
        WindowState = WindowState.Normal;
        Hide();
        _trayIcon.NotifyMinimized();
    }

    private void ShowFromTray()
    {
        Show();

        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
        Focus();
    }

    private void RequestExit()
    {
        _exiting = true;
        Close();
    }

    private void OnSessionEnding(object sender, SessionEndingCancelEventArgs e)
    {
        _exiting = true;
    }

    private void OnDiagnosticsClick(object sender, RoutedEventArgs e)
    {
        var window = new DiagnosticsWindow(_viewModel.BuildDiagnosticsReport())
        {
            Owner = this
        };

        window.ShowDialog();
    }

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
