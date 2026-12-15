using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using Lighter.Services;
using Lighter.ViewModels;

namespace Lighter;

public partial class QuickPanelWindow : Window
{
    public QuickPanelWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;

        Loaded += (_, _) =>
        {
            PositionNearTray();
            ApplyFluentWindowStyle();
        };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                Close();
            }
        };
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private void PositionNearTray()
    {
        var workArea = SystemParameters.WorkArea;
        Left = Math.Max(workArea.Left, workArea.Right - Width - 12);
        Top = Math.Max(workArea.Top, workArea.Bottom - Height - 12);
    }

    private void ApplyFluentWindowStyle()
    {
        if (SystemParameters.HighContrast)
        {
            RootCard.Background = SystemColors.WindowBrush;
            RootCard.BorderBrush = SystemColors.WindowTextBrush;
            RootCard.SetValue(System.Windows.Documents.TextElement.ForegroundProperty, SystemColors.WindowTextBrush);
            return;
        }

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

        var round = 2;
        NativeMethods.DwmSetWindowAttribute(handle, 33, ref round, sizeof(int));

        var acrylic = 3;
        if (NativeMethods.DwmSetWindowAttribute(handle, 38, ref acrylic, sizeof(int)) != 0)
        {
            // Older Windows 10 builds do not support system backdrops; the solid card remains.
            RootCard.Background = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(0x14, 0x1A, 0x22));
        }
    }
}
