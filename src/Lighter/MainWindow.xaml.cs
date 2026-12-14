using System.Windows;
using System.Windows.Interop;
using Lighter.Services;
using Lighter.ViewModels;

namespace Lighter;

public partial class MainWindow : Window
{
    private const int WmDisplayChange = 0x007E;
    private readonly MainViewModel _viewModel;
    private readonly TrayIconService _trayIcon;
    private HwndSource? _source;

    public MainWindow()
    {
        InitializeComponent();
        _viewModel = new MainViewModel();
        _trayIcon = new TrayIconService(this);
        DataContext = _viewModel;

        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
        Closed += OnClosed;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        _source = PresentationSource.FromVisual(this) as HwndSource;
        _source?.AddHook(WndProc);
        ApplyDarkTitleBar();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _viewModel.RefreshCommand.Execute(null);
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _source?.RemoveHook(WndProc);
        _trayIcon.Dispose();
        _viewModel.Dispose();
    }

    private IntPtr WndProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == WmDisplayChange)
        {
            _viewModel.ScheduleRefresh();
        }

        return IntPtr.Zero;
    }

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
