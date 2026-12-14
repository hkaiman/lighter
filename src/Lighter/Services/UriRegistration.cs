using System.IO;
using Microsoft.Win32;

namespace Lighter.Services;

public static class UriRegistration
{
    private const string KeyPath = @"Software\Classes\lighter";

    public static bool IsRegistered
    {
        get
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(KeyPath);
                using var command = key?.OpenSubKey(@"shell\open\command");
                var value = command?.GetValue(string.Empty) as string;
                return !string.IsNullOrWhiteSpace(value)
                    && value.Contains("Lighter.exe", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }
    }

    public static void Register()
    {
        try
        {
            var executable = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(executable)
                || !Path.GetFileName(executable).Equals("Lighter.exe", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            using var key = Registry.CurrentUser.CreateSubKey(KeyPath);
            key.SetValue(string.Empty, "URL:Lighter Protocol");
            key.SetValue("URL Protocol", string.Empty);

            using var icon = key.CreateSubKey("DefaultIcon");
            icon.SetValue(string.Empty, $"\"{executable}\",0");

            using var command = key.CreateSubKey(@"shell\open\command");
            command.SetValue(string.Empty, $"\"{executable}\" \"%1\"");
        }
        catch
        {
            // registration is best-effort
        }
    }

    public static void Unregister()
    {
        try
        {
            Registry.CurrentUser.DeleteSubKeyTree(KeyPath, throwOnMissingSubKey: false);
        }
        catch
        {
            // unregistration is best-effort
        }
    }
}
