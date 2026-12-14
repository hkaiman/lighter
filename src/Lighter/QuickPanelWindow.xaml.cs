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

        Loaded += (_, _) => ApplyDarkTitleBar();
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                Close();
            }
        };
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
