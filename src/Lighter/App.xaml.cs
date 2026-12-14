using System.Threading;
using System.Windows;
using Lighter.Services;

namespace Lighter;

public partial class App : Application
{
    private Mutex? _mutex;
    private bool _ownsMutex;

    protected override void OnStartup(StartupEventArgs e)
    {
        _mutex = new Mutex(initiallyOwned: true, name: @"Local\Lighter.SingleInstance", createdNew: out var createdNew);
        _ownsMutex = createdNew;

        if (!createdNew)
        {
            SingleInstanceActivator.Activate();
            Shutdown();
            return;
        }

        base.OnStartup(e);

        var window = new MainWindow();
        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_mutex is not null)
        {
            if (_ownsMutex)
            {
                try
                {
                    _mutex.ReleaseMutex();
                }
                catch
                {
                    // ignore
                }
            }

            _mutex.Dispose();
        }

        base.OnExit(e);
    }
}
