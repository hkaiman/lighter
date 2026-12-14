using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;

namespace Lighter.Services;

public static class CrashLogger
{
    private static readonly object Gate = new();
    private static bool _initialized;

    public static string LogDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Lighter",
        "logs");

    public static string ExportDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Lighter",
        "exports");

    public static void Initialize()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Log("AppDomain", e.ExceptionObject as Exception);

        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Log("Task", e.Exception);
            e.SetObserved();
        };
    }

    public static void Log(string source, Exception? exception)
    {
        try
        {
            var now = DateTime.Now;
            var file = Path.Combine(LogDirectory, $"crash-{now:yyyyMMdd-HHmmss-fff}.log");
            var report = new StringBuilder();

            report.AppendLine($"Lighter {Assembly.GetExecutingAssembly().GetName().Version}");
            report.AppendLine($"Time: {now:O}");
            report.AppendLine($"Source: {source}");
            report.AppendLine($"OS: {Environment.OSVersion}");
            report.AppendLine($"Runtime: {Environment.Version}");
            report.AppendLine($"Process: {Environment.ProcessPath}");
            report.AppendLine();
            report.AppendLine(exception?.ToString() ?? "Unknown exception");

            lock (Gate)
            {
                Directory.CreateDirectory(LogDirectory);
                File.WriteAllText(file, report.ToString());
                Prune();
            }
        }
        catch
        {
            // logging must never throw
        }
    }

    public static string ExportBundle(string diagnosticsReport)
    {
        Directory.CreateDirectory(ExportDirectory);
        var path = Path.Combine(ExportDirectory, $"lighter-diagnostics-{DateTime.Now:yyyyMMdd-HHmmss}.zip");

        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
        AddText(archive, "diagnostics.txt", diagnosticsReport);

        try
        {
            if (File.Exists(SettingsStore.Location))
            {
                archive.CreateEntryFromFile(SettingsStore.Location, "settings.json");
            }
        }
        catch
        {
            // settings export is best-effort
        }

        try
        {
            if (Directory.Exists(LogDirectory))
            {
                foreach (var log in Directory.GetFiles(LogDirectory, "*.log").Take(20))
                {
                    archive.CreateEntryFromFile(log, "logs/" + Path.GetFileName(log));
                }
            }
        }
        catch
        {
            // logs export is best-effort
        }

        return path;
    }

    private static void AddText(ZipArchive archive, string name, string content)
    {
        var entry = archive.CreateEntry(name);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        writer.Write(content);
    }

    private static void Prune()
    {
        try
        {
            foreach (var file in Directory.GetFiles(LogDirectory, "*.log")
                         .OrderByDescending(File.GetLastWriteTimeUtc)
                         .Skip(20))
            {
                File.Delete(file);
            }
        }
        catch
        {
            // pruning is best-effort
        }
    }
}
