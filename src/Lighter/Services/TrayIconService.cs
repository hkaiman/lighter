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
    private readonly Action _exit;
    private readonly Action<BrightnessPreset> _applyPreset;
    private bool _balloonShown;
    private bool _disposed;

    public TrayIconService(
        Window window,
        Action exit,
        IReadOnlyList<BrightnessPreset> presets,
        Action<BrightnessPreset> applyPreset)
    {
        _window = window;
        _exit = exit;
        _applyPreset = applyPreset;

        var showItem = new Forms.ToolStripMenuItem("Show Lighter");
        showItem.Click += (_, _) => ShowWindow();

        var presetMenu = new Forms.ToolStripMenuItem("Presets");
        foreach (var preset in presets)
        {
            var captured = preset;
            var item = new Forms.ToolStripMenuItem($"{preset.Name} ({preset.Percent}%)");
            item.Click += (_, _) => _applyPreset(captured);
            presetMenu.DropDownItems.Add(item);
        }

        var exitItem = new Forms.ToolStripMenuItem("Exit");
        exitItem.Click += (_, _) => _exit();

        _menu = new Forms.ContextMenuStrip();
        _menu.Items.Add(showItem);
        if (presetMenu.DropDownItems.Count > 0)
        {
            _menu.Items.Add(presetMenu);
        }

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
        _icon.Visible = false;
        _icon.Dispose();
        _menu.Dispose();
    }
}
