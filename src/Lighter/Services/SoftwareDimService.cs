using System.Runtime.InteropServices;
using Lighter.Models;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace Lighter.Services;

public sealed class SoftwareDimService : IDisposable
{
    private readonly Dictionary<MonitorDevice, SoftwareDimOverlay> _overlays = new();

    public void SetDim(MonitorDevice device, int percent)
    {
        if (!_overlays.TryGetValue(device, out var overlay))
        {
            overlay = new SoftwareDimOverlay(device);
            _overlays[device] = overlay;
        }

        overlay.SetPercent(percent);
    }

    public void Reset()
    {
        foreach (var overlay in _overlays.Values)
        {
            overlay.Dispose();
        }

        _overlays.Clear();
    }

    public void Dispose() => Reset();
}

internal sealed class SoftwareDimOverlay : IDisposable
{
    private const double MaxDarkness = 0.88;

    private readonly MonitorDevice _device;
    private readonly OverlayForm _form;
    private bool _disposed;

    public SoftwareDimOverlay(MonitorDevice device)
    {
        _device = device;
        _form = new OverlayForm();
        _ = _form.Handle;
        Reposition();
    }

    public void SetPercent(int percent)
    {
        if (_disposed)
        {
            return;
        }

        percent = Math.Clamp(percent, 0, 100);
        var darkness = (100 - percent) / 100.0 * MaxDarkness;

        if (darkness <= 0.001)
        {
            _form.Hide();
            return;
        }

        Reposition();
        _form.Opacity = darkness;

        if (!_form.Visible)
        {
            _form.Show();
        }
    }

    private void Reposition()
    {
        NativeOverlay.SetWindowPos(
            _form.Handle,
            NativeOverlay.HwndTopmost,
            _device.Left,
            _device.Top,
            _device.Width,
            _device.Height,
            NativeOverlay.SwpNoActivate | NativeOverlay.SwpNoOwnerZOrder);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _form.Hide();
        _form.Close();
        _form.Dispose();
    }

    private sealed class OverlayForm : Forms.Form
    {
        private const int WsExTransparent = 0x00000020;
        private const int WsExToolWindow = 0x00000080;
        private const int WsExLayered = 0x00080000;
        private const int WsExNoActivate = 0x08000000;

        public OverlayForm()
        {
            FormBorderStyle = Forms.FormBorderStyle.None;
            StartPosition = Forms.FormStartPosition.Manual;
            AutoScaleMode = Forms.AutoScaleMode.None;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = Drawing.Color.Black;
            Opacity = 0;
            AccessibleName = "Lighter software dim overlay";
        }

        protected override bool ShowWithoutActivation => true;

        protected override Forms.CreateParams CreateParams
        {
            get
            {
                var parameters = base.CreateParams;
                parameters.ExStyle |= WsExTransparent | WsExToolWindow | WsExLayered | WsExNoActivate;
                return parameters;
            }
        }
    }
}

internal static class NativeOverlay
{
    internal static readonly IntPtr HwndTopmost = new(-1);
    internal const uint SwpNoActivate = 0x0010;
    internal const uint SwpNoOwnerZOrder = 0x0200;

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern bool SetWindowPos(
        IntPtr hWnd,
        IntPtr hWndInsertAfter,
        int x,
        int y,
        int cx,
        int cy,
        uint flags);
}
