using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Lighter.Services;

namespace Lighter;

public partial class App : Application
{
    private Mutex? _mutex;
    private bool _ownsMutex;

    protected override void OnStartup(StartupEventArgs e)
    {
        KpiTracker.MarkStartup();
        var command = CommandParser.Parse(e.Args);
        LocalizationService.Initialize(SettingsStore.Load().Language);
        CrashLogger.Initialize();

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
            if (string.Equals(command, "smoke-test", StringComparison.Ordinal))
            {
                Shutdown(2);
                return;
            }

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

        if (string.Equals(command, "smoke-test", StringComparison.Ordinal))
        {
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                CrashLogger.Log("Smoke", new TimeoutException("The UI smoke test timed out."));
                Shutdown(1);
            };
            timer.Start();
        }
    }

    private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        CrashLogger.Log("Dispatcher", e.Exception);
        GammaService.RecoverFromPreviousSession();
    }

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


