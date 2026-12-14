using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using Lighter.Models;
using Lighter.Services;
using Lighter.ViewModels;

namespace Lighter;

public partial class SettingsWindow : Window
{
    private readonly SettingsViewModel _viewModel;
    private HotkeyTarget? _capturing;

    public SettingsWindow(MainViewModel main, bool focusUpdates = false)
    {
        InitializeComponent();
        _viewModel = new SettingsViewModel(main);
        DataContext = _viewModel;

        Loaded += (_, _) =>
        {
            ApplyDarkTitleBar();
            Focus();

            if (focusUpdates)
            {
                UpdatesSection.BringIntoView();
            }
        };
        PreviewKeyDown += OnPreviewKeyDown;
    }

    private void OnRecordHotkey(object sender, RoutedEventArgs e)
    {
        if (sender is Button button
            && button.Tag is string tag
            && Enum.TryParse<HotkeyTarget>(tag, out var target))
        {
            _capturing = target;
            HotkeyStatus.Text = $"Press the new shortcut for {Describe(target)}… (Esc to cancel)";
            Focus();
        }
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (_capturing is not { } target)
        {
            if (e.Key == Key.Escape)
            {
                DialogResult = false;
            }

            return;
        }

        e.Handled = true;

        if (e.Key == Key.Escape)
        {
            _capturing = null;
            HotkeyStatus.Text = "Recording cancelled.";
            return;
        }

        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (HotkeyGesture.IsModifierKey(key) || key == Key.None)
        {
            return;
        }

        var gesture = HotkeyGesture.FromKey(Keyboard.Modifiers, key);
        if (!gesture.IsValid)
        {
            HotkeyStatus.Text = "Include Ctrl, Alt, or Win in the shortcut.";
            return;
        }

        if (!_viewModel.TryAssignHotkey(target, gesture, out var error))
        {
            HotkeyStatus.Text = error;
            return;
        }

        _capturing = null;
        HotkeyStatus.Text = $"Set to {gesture.Display}.";
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        if (_viewModel.TrySave(out var error))
        {
            DialogResult = true;
        }
        else
        {
            _viewModel.ValidationMessage = error;
        }
    }

    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;

    private async void OnCheckUpdates(object sender, RoutedEventArgs e)
    {
        var button = sender as Button;
        if (button is not null)
        {
            button.IsEnabled = false;
        }

        try
        {
            await _viewModel.CheckUpdatesAsync();
        }
        finally
        {
            if (button is not null)
            {
                button.IsEnabled = true;
            }
        }
    }

    private async void OnInstallUpdate(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.CanInstall)
        {
            return;
        }

        var result = MessageBox.Show(
            this,
            "Download and install the update? Lighter will close and restart.",
            "Install update",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (result != MessageBoxResult.Yes)
        {
            return;
        }

        await _viewModel.InstallUpdateAsync();
    }

    private void OnOpenReleasePage(object sender, RoutedEventArgs e) => _viewModel.OpenReleasePage();

    private static string Describe(HotkeyTarget target) => target switch
    {
        HotkeyTarget.MasterUp => "master up",
        HotkeyTarget.MasterDown => "master down",
        _ => "show/hide"
    };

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
