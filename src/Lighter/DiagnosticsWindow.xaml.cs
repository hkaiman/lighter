using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using Lighter.Services;

namespace Lighter;

public partial class DiagnosticsWindow : Window
{
    private readonly string _report;

    public DiagnosticsWindow(string report)
    {
        InitializeComponent();
        _report = report;
        ReportBox.Text = report;

        Loaded += (_, _) =>
        {
            ApplyDarkTitleBar();
            ReportBox.CaretIndex = 0;
            ReportBox.ScrollToHome();
        };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                Close();
            }
        };
    }

    private void OnCopyClick(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetDataObject(_report, copy: true);
            if (sender is System.Windows.Controls.Button button)
            {
                button.Content = "Copied";
            }
        }
        catch
        {
            // clipboard is best-effort
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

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
