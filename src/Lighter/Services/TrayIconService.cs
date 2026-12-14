using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Windows;
using Lighter.Models;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace Lighter.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly Window _window;
    private readonly Forms.NotifyIcon _icon;
    private readonly Forms.ContextMenuStrip _menu;
    private readonly Forms.ToolStripMenuItem _presetMenu;
    private readonly ObservableCollection<BrightnessPreset> _presets;
    private readonly Action _exit;
    private readonly Action<BrightnessPreset> _applyPreset;
    private bool _balloonShown;
    private bool _disposed;

    public TrayIconService(
        Window window,
        Action exit,
        ObservableCollection<BrightnessPreset> presets,
        Action<BrightnessPreset> applyPreset)
    {
        _window = window;
        _exit = exit;
        _presets = presets;
        _applyPreset = applyPreset;
        _presets.CollectionChanged += OnPresetsChanged;

        var showItem = new Forms.ToolStripMenuItem("Show Lighter");
        showItem.Click += (_, _) => ShowWindow();

        _presetMenu = new Forms.ToolStripMenuItem("Presets");
        RebuildPresetMenu();

        var exitItem = new Forms.ToolStripMenuItem("Exit");
        exitItem.Click += (_, _) => _exit();

        _menu = new Forms.ContextMenuStrip();
        _menu.Items.Add(showItem);
        _menu.Items.Add(_presetMenu);
        _menu.Items.Add(new Forms.ToolStripSeparator());
        _menu.Items.Add(exitItem);

        _icon = new Forms.NotifyIcon
        {
            Icon = LoadIcon(),
            Text = "Lighter - per-display brightness",
            Visible = true,
            ContextMenuStrip = _menu
        };
        _icon.DoubleClick += (_, _) => ShowWindow();
    }

    private void OnPresetsChanged(object? sender, NotifyCollectionChangedEventArgs e) => RebuildPresetMenu();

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
            _presetMenu.DropDownItems.Add(new Forms.ToolStripMenuItem("(no presets)") { Enabled = false });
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
        _icon.Visible = false;
        _icon.Dispose();
        _menu.Dispose();
    }
}

