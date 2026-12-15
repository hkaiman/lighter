using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using Lighter.Models;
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
    private const int PbtPowerSettingChange = 0x8013;
    private static readonly Guid ConsoleDisplayStateGuid =
        new("6FE69556-704A-47A0-8F24-C28D936FDA47");
    private IntPtr _displayPowerNotification;

    private const int HotkeyMasterUp = 0x4C01;
    private const int HotkeyMasterDown = 0x4C02;
    private const int HotkeyToggleWindow = 0x4C03;

    private readonly MainViewModel _viewModel;
    private SettingsViewModel _settingsViewModel;
    private readonly TrayIconService _trayIcon;
    private readonly IpcServer _ipcServer;
    private QuickPanelWindow? _quickPanel;
    private string _activeSection = "Displays";
    private bool _navReady;
    private HwndSource? _source;
    private string? _startupCommand;
    private bool _exiting;

    public MainWindow(string? startupCommand = null)
    {
        InitializeComponent();
        _startupCommand = startupCommand;
        _viewModel = new MainViewModel();
        _settingsViewModel = new SettingsViewModel(_viewModel);
        _trayIcon = new TrayIconService(
            this,
            RequestExit,
            _viewModel.Presets,
            _viewModel.ApplyPreset,
            _viewModel.Monitors,
            ApplyTrayDisplayLevel,
            _viewModel.TrayProfiles,
            _viewModel.PinAdaptiveProfile,
            () => _viewModel.PinnedProfileName,
            ShowQuickControls);
        _ipcServer = new IpcServer(HandleIpcCommand);
        _viewModel.HotkeysChanged += OnHotkeysChanged;
        _viewModel.DisplaysLoaded += OnDisplaysLoaded;
        DataContext = _viewModel;
        SettingsPane.DataContext = _settingsViewModel;
        VersionText.Text = "v" + UpdateService.CurrentVersion.ToString(3);
        _navReady = true;
        DisplaysNav.IsChecked = true;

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
        if (_source is not null)
        {
            var displayGuid = ConsoleDisplayStateGuid;
            _displayPowerNotification = RegisterPowerSettingNotification(
                _source.Handle,
                ref displayGuid,
                0);
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        KpiTracker.MarkInteractive();
        _viewModel.RefreshCommand.Execute(null);

        if (_viewModel.StartMinimized && !string.Equals(_startupCommand, "show", StringComparison.OrdinalIgnoreCase))
        {
            Dispatcher.BeginInvoke(new Action(() => HideToTray(notify: false)), DispatcherPriority.ApplicationIdle);
        }
    }

    private void OnDisplaysLoaded(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_startupCommand))
        {
            return;
        }

        var command = _startupCommand;
        _startupCommand = null;
        var result = ExecuteCommand(command);
        if (result.StartsWith("ERR", StringComparison.Ordinal))
        {
            _viewModel.SetStatus(result);
        }

        if (command.StartsWith("lab-report:", StringComparison.OrdinalIgnoreCase))
        {
            Application.Current?.Shutdown(0);
        }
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

    private void HandlePowerSettingChange(IntPtr lParam)
    {
        if (lParam == IntPtr.Zero)
        {
            return;
        }

        try
        {
            var setting = System.Runtime.InteropServices.Marshal.PtrToStructure<PowerBroadcastSetting>(lParam);
            if (setting.PowerSetting != ConsoleDisplayStateGuid || setting.DataLength < 1)
            {
                return;
            }

            DisplayPowerState.SetDisplayOff(setting.Data == 0);
            _viewModel.OnDisplayPowerChanged();
        }
        catch
        {
            // power setting payloads are best-effort
        }
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct PowerBroadcastSetting
    {
        public Guid PowerSetting;
        public uint DataLength;
        public byte Data;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr RegisterPowerSettingNotification(
        IntPtr hRecipient,
        ref Guid powerSettingGuid,
        uint flags);

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterPowerSettingNotification(IntPtr handle);

    private void OnClosed(object? sender, EventArgs e)
    {
        if (_displayPowerNotification != IntPtr.Zero)
        {
            UnregisterPowerSettingNotification(_displayPowerNotification);
            _displayPowerNotification = IntPtr.Zero;
        }

        UnregisterHotkeys();
        _viewModel.HotkeysChanged -= OnHotkeysChanged;
        _viewModel.DisplaysLoaded -= OnDisplaysLoaded;
        _ipcServer.Dispose();
        _quickPanel?.Close();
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
        else if (message == WmPowerBroadcast && wParam.ToInt32() == PbtPowerSettingChange)
        {
            HandlePowerSettingChange(lParam);
            handled = true;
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

        UnregisterHotkeys();

        var handle = _source.Handle;
        var failed = new List<string>();

        if (!TryRegister(handle, HotkeyMasterUp, _viewModel.MasterUpHotkey))
        {
            failed.Add("master up");
        }

        if (!TryRegister(handle, HotkeyMasterDown, _viewModel.MasterDownHotkey))
        {
            failed.Add("master down");
        }

        if (!TryRegister(handle, HotkeyToggleWindow, _viewModel.ToggleWindowHotkey))
        {
            failed.Add("show/hide");
        }

        if (failed.Count > 0)
        {
            _viewModel.SetStatus("Could not register hotkeys: " + string.Join(", ", failed));
        }
    }

    private static bool TryRegister(IntPtr handle, int id, HotkeyGesture gesture)
    {
        if (gesture.IsEmpty)
        {
            return true;
        }

        return NativeMethods.RegisterHotKey(handle, id, gesture.RegisterModifiers, gesture.VirtualKey);
    }

    private void UnregisterHotkeys()
    {
        if (_source is null)
        {
            return;
        }

        var handle = _source.Handle;
        NativeMethods.UnregisterHotKey(handle, HotkeyMasterUp);
        NativeMethods.UnregisterHotKey(handle, HotkeyMasterDown);
        NativeMethods.UnregisterHotKey(handle, HotkeyToggleWindow);
    }

    private void OnHotkeysChanged(object? sender, EventArgs e) => RegisterHotkeys();

    private void OnNavChecked(object sender, RoutedEventArgs e)
    {
        if (!_navReady || sender is not RadioButton { Tag: string section })
        {
            return;
        }

        ShowSection(section);
    }

    private void ShowSection(string section)
    {
        _activeSection = section;
        var isDisplays = section == "Displays";
        var isDiagnostics = section == "Diagnostics";
        var isSettings = !isDisplays && !isDiagnostics;

        DisplaysSection.Visibility = isDisplays ? Visibility.Visible : Visibility.Collapsed;
        SettingsHost.Visibility = isSettings ? Visibility.Visible : Visibility.Collapsed;
        DiagnosticsSection.Visibility = isDiagnostics ? Visibility.Visible : Visibility.Collapsed;

        DisplaysActions.Visibility = isDisplays ? Visibility.Visible : Visibility.Collapsed;
        SettingsActions.Visibility = isSettings ? Visibility.Visible : Visibility.Collapsed;
        DiagnosticsActions.Visibility = isDiagnostics ? Visibility.Visible : Visibility.Collapsed;

        SectionTitle.Text = LocalizationService.SectionTitle(section);
        ValidationText.Text = string.Empty;

        if (isSettings)
        {
            if (section is "Profiles" or "Rules" or "Ambient" or "Workspaces" or "Calibration" or "Integration")
            {
                _settingsViewModel.SyncAdaptiveEditors();
            }

            SettingsPane.ResetState();
            SettingsPane.ShowPage(section);
        }
        else if (isDiagnostics)
        {
            RefreshDiagnostics();
        }
    }

    private void OnQuickClick(object sender, RoutedEventArgs e) => ShowQuickControls();

    private void OnWorkspaceSaveClick(object sender, RoutedEventArgs e) => _viewModel.SaveCurrentWorkspace();

    private void OnWorkspaceDismissClick(object sender, RoutedEventArgs e) => _viewModel.DismissWorkspacePrompt();

    private void OnOnboardingDismissClick(object sender, RoutedEventArgs e) => _viewModel.CompleteOnboarding();

    private void OnSettingsSaveClick(object sender, RoutedEventArgs e)
    {
        if (_settingsViewModel.TrySave(out var error))
        {
            ValidationText.Text = string.Empty;
            _viewModel.SetStatus("Settings saved.");
        }
        else
        {
            ValidationText.Text = error;
        }
    }

    private void OnSettingsDiscardClick(object sender, RoutedEventArgs e)
    {
        _settingsViewModel = new SettingsViewModel(_viewModel);
        SettingsPane.DataContext = _settingsViewModel;
        SettingsPane.ResetState();
        ValidationText.Text = string.Empty;
        _viewModel.SetStatus("Settings changes discarded.");
    }

    private void OnDiagnosticsCompatibilityClick(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(_viewModel.BuildCompatibilityReport());
            _viewModel.SetStatus("Compatibility submission JSON copied. Paste it into a compatibility PR or issue report.");
        }
        catch (Exception ex)
        {
            _viewModel.SetStatus("Could not copy compatibility report: " + ex.Message);
        }
    }

    private void OnDiagnosticsExportClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var path = CrashLogger.ExportBundle(_viewModel.BuildDiagnosticsReport());
            _viewModel.SetStatus($"Diagnostics exported: {path}");

            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"/select,\"{path}\"",
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            ValidationText.Text = "Export failed: " + ex.Message;
        }
    }

    private void OnDiagnosticsCopyClick(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetDataObject(DiagnosticsBox.Text, copy: true);
            _viewModel.SetStatus("Diagnostics copied.");
        }
        catch
        {
            // clipboard is best-effort
        }
    }

    private void OnDiagnosticsRefreshClick(object sender, RoutedEventArgs e) => RefreshDiagnostics();

    private void RefreshDiagnostics() => DiagnosticsBox.Text = _viewModel.BuildDiagnosticsReport();

    private void OnUpdateNavigateClick(object sender, RoutedEventArgs e)
    {
        UpdatesNav.IsChecked = true;
        ShowSection("Updates");
    }

    private void ApplyTrayDisplayLevel(MonitorViewModel monitor, int level)
        => _viewModel.SetDisplayBrightness(monitor.Number, level);

    private void ShowQuickControls()
    {
        if (_quickPanel is null)
        {
            _quickPanel = new QuickPanelWindow(_viewModel);
            _quickPanel.Closed += (_, _) => _quickPanel = null;
        }

        if (!_quickPanel.IsVisible)
        {
            _quickPanel.Show();
        }

        _quickPanel.Activate();
    }

    private string HandleIpcCommand(string command)
    {
        if (!Dispatcher.CheckAccess())
        {
            return Dispatcher.Invoke(() => ExecuteCommand(command));
        }

        return ExecuteCommand(command);
    }

    private string ExecuteCommand(string command)
    {
        if (command.Equals("show", StringComparison.OrdinalIgnoreCase))
        {
            ShowFromTray();
            return "OK";
        }

        if (command.Equals("quick", StringComparison.OrdinalIgnoreCase))
        {
            ShowQuickControls();
            return "OK";
        }

        if (command.Equals("smoke-test", StringComparison.OrdinalIgnoreCase))
        {
            Dispatcher.BeginInvoke(new Action(() => Application.Current?.Shutdown(0)), DispatcherPriority.ApplicationIdle);
            return "OK";
        }

        if (command.StartsWith("lab-report:", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var path = command["lab-report:".Length..].Trim().Trim('"');
                if (string.IsNullOrWhiteSpace(path))
                {
                    return "ERR lab-report path is required";
                }

                var fullPath = Path.GetFullPath(path);
                var directory = Path.GetDirectoryName(fullPath);
                if (!string.IsNullOrWhiteSpace(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.WriteAllText(fullPath, _viewModel.BuildCompatibilityReport());
                return "OK";
            }
            catch (Exception ex)
            {
                return "ERR lab report failed: " + ex.Message;
            }
        }

        if (command.StartsWith("set-all:", StringComparison.OrdinalIgnoreCase))
        {
            if (int.TryParse(command.AsSpan("set-all:".Length), out var allPercent))
            {
                _viewModel.SetAllBrightness(allPercent);
                return "OK";
            }

            return "ERR invalid percent";
        }

        if (command.StartsWith("set-display:", StringComparison.OrdinalIgnoreCase))
        {
            var parts = command.Substring("set-display:".Length).Split(':');
            if (parts.Length == 2
                && int.TryParse(parts[0], out var number)
                && int.TryParse(parts[1], out var percent))
            {
                return _viewModel.SetDisplayBrightness(number, percent)
                    ? "OK"
                    : $"ERR display {number} not found";
            }

            return "ERR invalid display command";
        }

        if (command.StartsWith("preset:", StringComparison.OrdinalIgnoreCase))
        {
            var name = command.Substring("preset:".Length).Trim();
            return _viewModel.ApplyPresetByName(name)
                ? "OK"
                : $"ERR preset \"{name}\" not found";
        }

        return "ERR unknown command";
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

    private void HideToTray(bool notify = true)
    {
        WindowState = WindowState.Normal;
        Hide();

        if (notify)
        {
            _trayIcon.NotifyMinimized();
        }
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

    private void OnAdvancedClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: MonitorViewModel monitor } && monitor.HasAdvancedControls)
        {
            var window = new MonitorAdvancedWindow(_viewModel, monitor)
            {
                Owner = this
            };

            window.ShowDialog();
        }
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




