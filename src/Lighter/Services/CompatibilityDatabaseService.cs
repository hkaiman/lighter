using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Lighter.Models;

namespace Lighter.Services;

public sealed class CompatibilityDatabaseService
{
    private static readonly string UserDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Lighter");
    private static readonly string UserPath = Path.Combine(UserDirectory, "compatibility.json");
    private static readonly string UserHashPath = Path.Combine(UserDirectory, "compatibility.json.sha256");

    public CompatibilityDatabase Database { get; }

    public bool LoadedUserUpdate { get; }

    private CompatibilityDatabaseService(CompatibilityDatabase database, bool loadedUserUpdate)
    {
        Database = database;
        LoadedUserUpdate = loadedUserUpdate;
    }

    public static CompatibilityDatabaseService Load()
    {
        var bundled = LoadBundled();

        try
        {
            if (File.Exists(UserPath) && File.Exists(UserHashPath))
            {
                var bytes = File.ReadAllBytes(UserPath);
                var expectedHash = File.ReadAllText(UserHashPath).Trim();
                if (VerifyBytes(bytes, expectedHash))
                {
                    var parsed = CompatibilityDatabase.Parse(Encoding.UTF8.GetString(bytes));
                    if (parsed is not null)
                    {
                        return new CompatibilityDatabaseService(parsed, loadedUserUpdate: true);
                    }
                }
            }
        }
        catch
        {
            // offline-first: fall back to bundled data
        }

        return new CompatibilityDatabaseService(bundled, loadedUserUpdate: false);
    }

    public static void ApplyTo(MonitorDevice device, MonitorCompatibilityEntry? entry)
    {
        if (entry is null)
        {
            return;
        }

        device.CompatibilityName = entry.Name ?? string.Empty;
        device.DdcDelayMs = Math.Clamp(entry.DdcDelayMs, 0, 2000);
        device.DdcRetries = Math.Clamp(entry.Retries, 1, 10);
        device.SafeMinPercent = Math.Clamp(entry.SafeMinBrightness ?? 0, 0, 100);
        device.SafeMaxPercent = Math.Clamp(entry.SafeMaxBrightness ?? 100, device.SafeMinPercent, 100);
        device.CompatibilityQuirks = (entry.Quirks ?? new List<string>())
            .Where(quirk => !string.IsNullOrWhiteSpace(quirk))
            .Select(quirk => quirk.Trim())
            .ToList();

        device.InputSourceMap.Clear();
        if (entry.InputSources is not null)
        {
            foreach (var pair in entry.InputSources)
            {
                if (!string.IsNullOrWhiteSpace(pair.Key))
                {
                    device.InputSourceMap[pair.Key.Trim()] = pair.Value;
                }
            }
        }

        var allowedVcps = entry.SupportedVcps?
            .Where(code => !string.IsNullOrWhiteSpace(code))
            .Select(NormalizeVcp)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (allowedVcps is { Count: > 0 })
        {
            var allows = (string code) => allowedVcps.Contains(code);
            device.Supported &= allows("0x10");
            if (!allows("0x12")) device.SupportsContrast = false;
            if (!allows("0x14")) device.SupportsColorPreset = false;
            if (!allows("0x60")) device.SupportsInputSource = false;
            if (!allows("0x62")) device.SupportsVolume = false;
            if (!allows("0xD6")) device.SupportsPowerMode = false;
            if (!(allows("0x16") && allows("0x18") && allows("0x1A"))) device.SupportsRgbGain = false;
        }

        if (device.CompatibilityQuirks.Count > 0)
        {
            device.Diagnostics += " Compatibility: " + string.Join(" ", device.CompatibilityQuirks);
        }
    }

    private static string NormalizeVcp(string code)
    {
        var trimmed = code.Trim();
        return trimmed.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            ? "0x" + trimmed[2..].ToUpperInvariant()
            : "0x" + trimmed.ToUpperInvariant();
    }

    public static CompatibilityDatabase LoadBundled()
    {
        try
        {
            var assembly = Assembly.GetExecutingAssembly();
            var resourceName = assembly.GetManifestResourceNames()
                .FirstOrDefault(name => name.EndsWith("compatibility.json", StringComparison.OrdinalIgnoreCase));
            if (resourceName is not null)
            {
                using var stream = assembly.GetManifestResourceStream(resourceName);
                if (stream is not null)
                {
                    using var reader = new StreamReader(stream, Encoding.UTF8);
                    var parsed = CompatibilityDatabase.Parse(reader.ReadToEnd());
                    if (parsed is not null)
                    {
                        return parsed;
                    }
                }
            }
        }
        catch
        {
            // fall back to an empty database below
        }

        return new CompatibilityDatabase();
    }

    public static string ComputeSha256(string content)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content))).ToLowerInvariant();

    public static bool VerifyHash(string content, string expectedSha256)
        => VerifyBytes(Encoding.UTF8.GetBytes(content), expectedSha256);

    public static bool VerifyBytes(byte[] bytes, string expectedSha256)
    {
        if (string.IsNullOrWhiteSpace(expectedSha256))
        {
            return false;
        }

        var actual = Convert.ToHexString(SHA256.HashData(bytes));
        return string.Equals(actual, expectedSha256.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    public static bool TryInstallUpdate(string json, string expectedSha256)
    {
        if (!VerifyHash(json, expectedSha256))
        {
            return false;
        }

        var parsed = CompatibilityDatabase.Parse(json);
        if (parsed is null)
        {
            return false;
        }

        try
        {
            Directory.CreateDirectory(UserDirectory);
            var tempPath = UserPath + ".tmp";
            File.WriteAllText(tempPath, json, new UTF8Encoding(false));
            File.Move(tempPath, UserPath, overwrite: true);
            File.WriteAllText(UserHashPath, expectedSha256.Trim().ToLowerInvariant(), new UTF8Encoding(false));
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static async Task<bool> TryDownloadAndUpdateAsync(
        string url,
        string checksumUrl,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            var json = await client.GetStringAsync(url, cancellationToken);
            var checksum = (await client.GetStringAsync(checksumUrl, cancellationToken)).Trim();
            return TryInstallUpdate(json, checksum);
        }
        catch
        {
            return false;
        }
    }
}
