using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Interop;
using Lighter.Models;
using Lighter.ViewModels;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace Lighter.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly Window _window;
    private readonly Forms.NotifyIcon _icon;
    private readonly Forms.ContextMenuStrip _menu;
    private readonly Forms.ToolStripMenuItem _presetMenu;
    private readonly Forms.ToolStripMenuItem _displaysMenu;
    private readonly ObservableCollection<BrightnessPreset> _presets;
    private readonly ObservableCollection<MonitorViewModel> _monitors;
    private readonly ObservableCollection<AdaptiveProfile> _profiles;
    private readonly Action _exit;
    private readonly Action<BrightnessPreset> _applyPreset;
    private readonly Action<MonitorViewModel, int> _applyDisplayLevel;
    private readonly Action<string?> _pinProfile;
    private readonly Func<string?> _getPinnedProfile;
    private readonly Action _showQuickControls;
    private readonly Forms.ToolStripMenuItem _profilesMenu;
    private readonly Forms.ToolStripMenuItem _showItem;
    private readonly Forms.ToolStripMenuItem _quickItem;
    private readonly Forms.ToolStripMenuItem _exitItem;
    private bool _balloonShown;
    private bool _disposed;

    public TrayIconService(
        Window window,
        Action exit,
        ObservableCollection<BrightnessPreset> presets,
        Action<BrightnessPreset> applyPreset,
        ObservableCollection<MonitorViewModel> monitors,
        Action<MonitorViewModel, int> applyDisplayLevel,
        ObservableCollection<AdaptiveProfile> profiles,
        Action<string?> pinProfile,
        Func<string?> getPinnedProfile,
        Action showQuickControls)
    {
        _window = window;
        _exit = exit;
        _presets = presets;
        _applyPreset = applyPreset;
        _monitors = monitors;
        _applyDisplayLevel = applyDisplayLevel;
        _profiles = profiles;
        _pinProfile = pinProfile;
        _getPinnedProfile = getPinnedProfile;
        _showQuickControls = showQuickControls;
        _presets.CollectionChanged += OnPresetsChanged;
        _monitors.CollectionChanged += OnMonitorsChanged;
        _profiles.CollectionChanged += OnProfilesChanged;

        _showItem = new Forms.ToolStripMenuItem(LocalizationService.T("tray.show"));
        _showItem.Click += (_, _) => ShowWindow();

        _quickItem = new Forms.ToolStripMenuItem(LocalizationService.T("tray.quick"));
        _quickItem.Click += (_, _) => _showQuickControls();

        _presetMenu = new Forms.ToolStripMenuItem(LocalizationService.T("tray.presets"));
        RebuildPresetMenu();

        _displaysMenu = new Forms.ToolStripMenuItem(LocalizationService.T("tray.displays"));
        RebuildDisplaysMenu();

        _profilesMenu = new Forms.ToolStripMenuItem(LocalizationService.T("tray.profiles"));
        _profilesMenu.DropDownOpening += (_, _) => RebuildProfilesMenu();
        RebuildProfilesMenu();

        _exitItem = new Forms.ToolStripMenuItem(LocalizationService.T("tray.exit"));
        _exitItem.Click += (_, _) => _exit();

        _menu = new Forms.ContextMenuStrip();
        _menu.Items.Add(_showItem);
        _menu.Items.Add(_quickItem);
        _menu.Items.Add(_presetMenu);
        _menu.Items.Add(_displaysMenu);
        _menu.Items.Add(_profilesMenu);
        _menu.Items.Add(new Forms.ToolStripSeparator());
        _menu.Items.Add(_exitItem);
        LocalizationService.LanguageChanged += OnLanguageChanged;

        _icon = new Forms.NotifyIcon
        {
            Icon = LoadIcon(),
            Text = "Lighter - per-display brightness",
            Visible = true,
            ContextMenuStrip = _menu
        };
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
            {
                ShowWindow();
            }
        };
    }

    private void OnPresetsChanged(object? sender, NotifyCollectionChangedEventArgs e) => RebuildPresetMenu();

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        _showItem.Text = LocalizationService.T("tray.show");
        _quickItem.Text = LocalizationService.T("tray.quick");
        _presetMenu.Text = LocalizationService.T("tray.presets");
        _displaysMenu.Text = LocalizationService.T("tray.displays");
        _profilesMenu.Text = LocalizationService.T("tray.profiles");
        _exitItem.Text = LocalizationService.T("tray.exit");
        RebuildPresetMenu();
        RebuildDisplaysMenu();
        RebuildProfilesMenu();
    }

    private void OnMonitorsChanged(object? sender, NotifyCollectionChangedEventArgs e) => RebuildDisplaysMenu();

    private void OnProfilesChanged(object? sender, NotifyCollectionChangedEventArgs e) => RebuildProfilesMenu();

    private void RebuildProfilesMenu()
    {
        _profilesMenu.DropDownItems.Clear();
        var pinned = _getPinnedProfile();

        var autoItem = new Forms.ToolStripMenuItem(LocalizationService.T("tray.auto"))
        {
            Checked = string.IsNullOrWhiteSpace(pinned)
        };
        autoItem.Click += (_, _) => _pinProfile(null);
        _profilesMenu.DropDownItems.Add(autoItem);
        _profilesMenu.DropDownItems.Add(new Forms.ToolStripSeparator());

        foreach (var profile in _profiles)
        {
            var captured = profile.Name;
            var item = new Forms.ToolStripMenuItem(captured)
            {
                Checked = string.Equals(pinned, captured, StringComparison.OrdinalIgnoreCase)
            };
            item.Click += (_, _) => _pinProfile(captured);
            _profilesMenu.DropDownItems.Add(item);
        }

        if (_profiles.Count == 0)
        {
            _profilesMenu.DropDownItems.Add(new Forms.ToolStripMenuItem(LocalizationService.T("tray.noProfiles")) { Enabled = false });
        }
    }

    private void RebuildDisplaysMenu()
    {
        _displaysMenu.DropDownItems.Clear();

        foreach (var monitor in _monitors)
        {
            var displayItem = new Forms.ToolStripMenuItem(monitor.Title);
            foreach (var level in new[] { 100, 75, 50, 25 })
            {
                var captured = monitor;
                var item = new Forms.ToolStripMenuItem($"{level}%");
                item.Click += (_, _) => _applyDisplayLevel(captured, level);
                displayItem.DropDownItems.Add(item);
            }

            _displaysMenu.DropDownItems.Add(displayItem);
        }

        if (_displaysMenu.DropDownItems.Count == 0)
        {
            _displaysMenu.DropDownItems.Add(new Forms.ToolStripMenuItem(LocalizationService.T("tray.noDisplays")) { Enabled = false });
        }
    }

    private void RebuildPresetMenu()
    {
        _presetMenu.DropDownItems.Clear();

        foreach (var preset in _presets)
        {
            var captured = preset;
            var label = $"{preset.Name} ({preset.Percent}%)";
            if (!string.IsNullOrWhiteSpace(preset.TargetKey))
            {
                label += $" · {preset.TargetName}";
            }

            var item = new Forms.ToolStripMenuItem(label);
            item.Click += (_, _) => _applyPreset(captured);
            _presetMenu.DropDownItems.Add(item);
        }

        if (_presetMenu.DropDownItems.Count == 0)
        {
            _presetMenu.DropDownItems.Add(new Forms.ToolStripMenuItem(LocalizationService.T("tray.noPresets")) { Enabled = false });
        }
    }

    private void ShowWindow()
    {
        if (!_window.IsVisible)
        {
            _window.Show();
        }

        if (_window.WindowState == WindowState.Minimized)
        {
            _window.WindowState = WindowState.Normal;
        }

        _window.Activate();

        var handle = new WindowInteropHelper(_window).Handle;
        if (handle != IntPtr.Zero)
        {
            NativeMethods.ShowWindow(handle, 9);
            NativeMethods.SetForegroundWindow(handle);
        }

        _window.Focus();
    }

    public void NotifyMinimized()
    {
        if (_balloonShown)
        {
            return;
        }

        _balloonShown = true;

        try
        {
            _icon.ShowBalloonTip(
                2500,
                "Lighter",
                "Lighter is still running in the notification area.",
                Forms.ToolTipIcon.Info);
        }
        catch
        {
            // notifications are best-effort
        }
    }

    private static Drawing.Icon LoadIcon()
    {
        try
        {
            var stream = System.Windows.Application.GetResourceStream(
                new Uri("pack://application:,,,/Assets/app.ico"))?.Stream;

            if (stream is not null)
            {
                using (stream)
                {
                    return new Drawing.Icon(stream);
                }
            }
        }
        catch
        {
            // fall back to the system icon below
        }

        return Drawing.SystemIcons.Application;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _presets.CollectionChanged -= OnPresetsChanged;
        _monitors.CollectionChanged -= OnMonitorsChanged;
        _profiles.CollectionChanged -= OnProfilesChanged;
        LocalizationService.LanguageChanged -= OnLanguageChanged;
        _icon.Visible = false;
        _icon.Dispose();
        _menu.Dispose();
    }
}



