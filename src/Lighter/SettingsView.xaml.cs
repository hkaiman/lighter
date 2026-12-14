using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Lighter.Models;
using Lighter.ViewModels;

namespace Lighter;

public partial class SettingsView : UserControl
{
    private HotkeyTarget? _capturing;

    public SettingsView()
    {
        InitializeComponent();
        PreviewKeyDown += OnPreviewKeyDown;
    }

    private SettingsViewModel? ViewModel => DataContext as SettingsViewModel;

    private void OnRecordHotkey(object sender, RoutedEventArgs e)
    {
        if (sender is Button button
            && button.Tag is string tag
            && Enum.TryParse<HotkeyTarget>(tag, out var target)
            && ViewModel is not null)
        {
            _capturing = target;
            HotkeyStatus.Text = $"Press the new shortcut for {Describe(target)}… (Esc to cancel)";
            Focus();
        }
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (_capturing is not { } target || ViewModel is not { } viewModel)
        {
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

        if (!viewModel.TryAssignHotkey(target, gesture, out var error))
        {
            HotkeyStatus.Text = error;
            return;
        }

        _capturing = null;
        HotkeyStatus.Text = $"Set to {gesture.Display}.";
    }

    private async void OnCheckUpdates(object sender, RoutedEventArgs e)
    {
        if (ViewModel is not { } viewModel)
        {
            return;
        }

        var button = sender as Button;
        if (button is not null)
        {
            button.IsEnabled = false;
        }

        try
        {
            await viewModel.CheckUpdatesAsync();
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
        if (ViewModel is not { } viewModel || !viewModel.CanInstall)
        {
            return;
        }

        var result = MessageBox.Show(
            "Download and install the update? Lighter will close and restart.",
            "Install update",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (result != MessageBoxResult.Yes)
        {
            return;
        }

        await viewModel.InstallUpdateAsync();
    }

    private void OnOpenReleasePage(object sender, RoutedEventArgs e) => ViewModel?.OpenReleasePage();

    public void BringSectionIntoView(string section)
    {
        FrameworkElement? target = section switch
        {
            "Presets" => PresetsSection,
            "Hotkeys" => HotkeysSection,
            "Schedules" => SchedulesSection,
            "Color" => ColorSection,
            "Integration" => IntegrationSection,
            "Updates" => UpdatesSection,
            _ => null
        };

        target?.BringIntoView(new Rect(0, 0, 1, 1));
    }

    public void ResetState()
    {
        _capturing = null;
        HotkeyStatus.Text = string.Empty;
    }

    private static string Describe(HotkeyTarget target) => target switch
    {
        HotkeyTarget.MasterUp => "master up",
        HotkeyTarget.MasterDown => "master down",
        _ => "show/hide"
    };
}
