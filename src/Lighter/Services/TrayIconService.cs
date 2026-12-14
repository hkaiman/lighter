using System.Windows;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace Lighter.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly Window _window;
    private readonly Forms.NotifyIcon _icon;
    private readonly Forms.ContextMenuStrip _menu;
    private readonly Action _exit;
    private bool _balloonShown;
    private bool _disposed;

    public TrayIconService(Window window, Action exit)
    {
        _window = window;
        _exit = exit;

        var showItem = new Forms.ToolStripMenuItem("Show Lighter");
        showItem.Click += (_, _) => ShowWindow();

        var exitItem = new Forms.ToolStripMenuItem("Exit");
        exitItem.Click += (_, _) => _exit();

        _menu = new Forms.ContextMenuStrip();
        _menu.Items.Add(showItem);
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
