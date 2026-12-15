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
                var text = File.ReadAllText(UserPath);
                var expectedHash = File.ReadAllText(UserHashPath).Trim();
                if (VerifyHash(text, expectedHash))
                {
                    var parsed = CompatibilityDatabase.Parse(text);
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
        device.CompatibilityModel = string.Join(" ", new[] { entry.Brand, entry.Model }
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value.Trim()));
        device.CompatibilityFirmware = entry.Firmware ?? string.Empty;
        device.CompatibilityConnection = entry.Connection ?? string.Empty;
        device.CompatibilitySource = string.IsNullOrWhiteSpace(entry.Source) ? "community" : entry.Source.Trim();
        device.CompatibilityVerified = entry.Verified;
        device.CompatibilityTestResults = (entry.TestResults ?? new List<string>())
            .Where(result => !string.IsNullOrWhiteSpace(result))
            .Select(result => result.Trim())
            .ToList();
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

    public static List<string> Validate(CompatibilityDatabase database)
    {
        var errors = new List<string>();
        if (database.Monitors.Count == 0)
        {
            errors.Add("Database has no monitor entries.");
            return errors;
        }

        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < database.Monitors.Count; index++)
        {
            var entry = database.Monitors[index];
            var prefix = $"Entry {index + 1}";
            if (string.IsNullOrWhiteSpace(entry.HardwareId))
            {
                errors.Add($"{prefix}: hardwareId is required.");
            }
            else if (!ids.Add(entry.HardwareId.Trim()))
            {
                errors.Add($"{prefix}: duplicate hardwareId \"{entry.HardwareId}\".");
            }

            if (string.IsNullOrWhiteSpace(entry.Name))
            {
                errors.Add($"{prefix}: name is required.");
            }

            if (entry.DdcDelayMs is < 0 or > 2000)
            {
                errors.Add($"{prefix}: ddcDelayMs must be 0-2000.");
            }

            if (entry.Retries is < 1 or > 10)
            {
                errors.Add($"{prefix}: retries must be 1-10.");
            }

            var min = entry.SafeMinBrightness ?? 0;
            var max = entry.SafeMaxBrightness ?? 100;
            if (min is < 0 or > 100 || max is < 0 or > 100 || min > max)
            {
                errors.Add($"{prefix}: safe brightness range must be within 0-100 with min <= max.");
            }

            foreach (var vcp in entry.SupportedVcps ?? new List<string>())
            {
                if (!IsValidVcp(vcp))
                {
                    errors.Add($"{prefix}: invalid VCP code \"{vcp}\".");
                }
            }

            foreach (var pair in entry.InputSources ?? new Dictionary<string, int>())
            {
                if (string.IsNullOrWhiteSpace(pair.Key) || pair.Value < 0)
                {
                    errors.Add($"{prefix}: input source \"{pair.Key}\" must have a non-negative value.");
                }
            }
        }

        return errors;
    }

    private static bool IsValidVcp(string code)
    {
        var trimmed = code.Trim();
        if (trimmed.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed[2..];
        }

        return trimmed.Length is > 0 and <= 2
            && int.TryParse(trimmed, System.Globalization.NumberStyles.HexNumber, null, out var value)
            && value is >= 0 and <= 255;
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
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(NormalizeLineEndings(content)))).ToLowerInvariant();

    public static bool VerifyHash(string content, string expectedSha256)
        => string.Equals(ComputeSha256(content), expectedSha256.Trim(), StringComparison.OrdinalIgnoreCase);

    private static string NormalizeLineEndings(string content) => content.Replace("\r\n", "\n");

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
        if (parsed is null || Validate(parsed).Count > 0)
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
