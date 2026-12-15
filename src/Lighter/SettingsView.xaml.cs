using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Lighter.Models;
using Lighter.ViewModels;
using Microsoft.Win32;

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

    private async void OnUpdateCompatibility(object sender, RoutedEventArgs e)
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
            await viewModel.UpdateCompatibilityAsync();
        }
        finally
        {
            if (button is not null)
            {
                button.IsEnabled = true;
            }
        }
    }

    private void OnExportSettings(object sender, RoutedEventArgs e)
    {
        if (ViewModel is not { } viewModel)
        {
            return;
        }

        if (!viewModel.TrySave(out var error))
        {
            MessageBox.Show(error, "Lighter", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        viewModel.SaveNow();

        var dialog = new SaveFileDialog
        {
            FileName = "lighter-settings.json",
            Filter = "JSON files (*.json)|*.json",
            DefaultExt = ".json"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            File.Copy(viewModel.SettingsPath, dialog.FileName, overwrite: true);
            MessageBox.Show("Settings exported.", "Lighter", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Could not export settings: " + ex.Message, "Lighter", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OnImportSettings(object sender, RoutedEventArgs e)
    {
        if (ViewModel is not { } viewModel)
        {
            return;
        }

        var dialog = new OpenFileDialog
        {
            Filter = "JSON files (*.json)|*.json",
            DefaultExt = ".json"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(dialog.FileName));
            viewModel.ImportAndRestart(dialog.FileName);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Could not import settings: " + ex.Message, "Lighter", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    public void ShowPage(string section)
    {
        PresetsPage.Visibility = section == "Presets" ? Visibility.Visible : Visibility.Collapsed;
        HotkeysPage.Visibility = section == "Hotkeys" ? Visibility.Visible : Visibility.Collapsed;
        SchedulesPage.Visibility = section == "Schedules" ? Visibility.Visible : Visibility.Collapsed;
        ColorPage.Visibility = section == "Color" ? Visibility.Visible : Visibility.Collapsed;
        AutomationPage.Visibility = section == "Automation" ? Visibility.Visible : Visibility.Collapsed;
        AmbientPage.Visibility = section == "Ambient" ? Visibility.Visible : Visibility.Collapsed;
        CalibrationPage.Visibility = section == "Calibration" ? Visibility.Visible : Visibility.Collapsed;
        WorkspacesPage.Visibility = section == "Workspaces" ? Visibility.Visible : Visibility.Collapsed;
        ProfilesPage.Visibility = section == "Profiles" ? Visibility.Visible : Visibility.Collapsed;
        RulesPage.Visibility = section == "Rules" ? Visibility.Visible : Visibility.Collapsed;
        AssistantPage.Visibility = section == "Assistant" ? Visibility.Visible : Visibility.Collapsed;
        IntegrationPage.Visibility = section == "Integration" ? Visibility.Visible : Visibility.Collapsed;
        UpdatesPage.Visibility = section == "Updates" ? Visibility.Visible : Visibility.Collapsed;

        ScrollViewer? page = section switch
        {
            "Presets" => PresetsPage,
            "Hotkeys" => HotkeysPage,
            "Schedules" => SchedulesPage,
            "Color" => ColorPage,
            "Automation" => AutomationPage,
            "Ambient" => AmbientPage,
            "Calibration" => CalibrationPage,
            "Workspaces" => WorkspacesPage,
            "Profiles" => ProfilesPage,
            "Rules" => RulesPage,
            "Assistant" => AssistantPage,
            "Integration" => IntegrationPage,
            "Updates" => UpdatesPage,
            _ => null
        };

        page?.ScrollToTop();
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



