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
        var command = CommandParser.Parse(e.Args);

        if (string.Equals(command, "register-uri", StringComparison.Ordinal))
        {
            UriRegistration.Register();
            Shutdown();
            return;
        }

        if (string.Equals(command, "unregister-uri", StringComparison.Ordinal))
        {
            UriRegistration.Unregister();
            Shutdown();
            return;
        }

        _mutex = new Mutex(initiallyOwned: true, name: @"Local\Lighter.SingleInstance", createdNew: out var createdNew);
        _ownsMutex = createdNew;

        if (!createdNew)
        {
            if (!IpcClient.TrySend(command ?? "show", 3000, out _))
            {
                SingleInstanceActivator.Activate();
            }

            Shutdown();
            return;
        }

        GammaService.RecoverFromPreviousSession();
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;

        base.OnStartup(e);

        var window = new MainWindow(command);
        MainWindow = window;
        window.Show();
    }

    private static void OnDispatcherUnhandledException(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
        => GammaService.RecoverFromPreviousSession();

    private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
        => GammaService.RecoverFromPreviousSession();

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

