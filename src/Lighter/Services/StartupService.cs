using System.Diagnostics;
using System.IO;
using System.Reflection;
using Microsoft.Win32;

namespace Lighter.Services;

public static class StartupService
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Lighter";

    public static bool IsEnabled
    {
        get
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
                return key?.GetValue(ValueName) is string value && !string.IsNullOrWhiteSpace(value);
            }
            catch
            {
                return false;
            }
        }
    }

    public static void SetEnabled(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true)
                ?? Registry.CurrentUser.CreateSubKey(RunKeyPath);

            if (key is null)
            {
                return;
            }

            if (enabled)
            {
                var executable = GetExecutableCommand();
                if (!string.IsNullOrWhiteSpace(executable))
                {
                    key.SetValue(ValueName, executable);
                }
            }
            else
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
            }
        }
        catch
        {
            // registry access is best-effort
        }
    }

    private static string? GetExecutableCommand()
    {
        var path = Environment.ProcessPath;
        if (!string.IsNullOrWhiteSpace(path)
            && !Path.GetFileName(path).Equals("dotnet.exe", StringComparison.OrdinalIgnoreCase))
        {
            return $"\"{path}\"";
        }

        var assembly = Assembly.GetEntryAssembly()?.Location;
        if (!string.IsNullOrWhiteSpace(assembly))
        {
            var executable = Path.ChangeExtension(assembly, ".exe");
            if (File.Exists(executable))
            {
                return $"\"{executable}\"";
            }

            return $"\"{path}\" \"{assembly}\"";
        }

        var current = Process.GetCurrentProcess().MainModule?.FileName;
        return string.IsNullOrWhiteSpace(current) ? null : $"\"{current}\"";
    }
}
