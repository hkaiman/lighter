using System.Text.Json;

namespace Lighter.Models;

public sealed class MonitorCompatibilityEntry
{
    public string HardwareId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Brand { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public string Firmware { get; set; } = string.Empty;
    public string Connection { get; set; } = string.Empty;
    public string Source { get; set; } = "community";
    public bool Verified { get; set; }
    public List<string>? SupportedVcps { get; set; }
    public List<string>? ColorControls { get; set; }
    public List<string>? TestResults { get; set; }
    public int? SafeMinBrightness { get; set; }
    public int? SafeMaxBrightness { get; set; }
    public int DdcDelayMs { get; set; } = 40;
    public int Retries { get; set; } = 3;
    public Dictionary<string, int>? InputSources { get; set; }
    public List<string>? Quirks { get; set; }
}

public sealed class CompatibilityDatabase
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public int Version { get; set; } = 1;
    public List<MonitorCompatibilityEntry> Monitors { get; set; } = new();

    public static CompatibilityDatabase? Parse(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            var database = JsonSerializer.Deserialize<CompatibilityDatabase>(json, Options);
            if (database is null)
            {
                return null;
            }

            database.Monitors ??= new List<MonitorCompatibilityEntry>();
            return database;
        }
        catch
        {
            return null;
        }
    }

    public static CompatibilityDatabase ParseOrDefault(string? json)
        => Parse(json ?? string.Empty) ?? new CompatibilityDatabase();

    public MonitorCompatibilityEntry? FindEntry(string? hardwareId)
    {
        if (string.IsNullOrWhiteSpace(hardwareId))
        {
            return null;
        }

        var exact = Monitors.FirstOrDefault(entry =>
            !string.IsNullOrWhiteSpace(entry.HardwareId)
            && entry.HardwareId != "*"
            && string.Equals(entry.HardwareId, hardwareId, StringComparison.OrdinalIgnoreCase));
        if (exact is not null)
        {
            return exact;
        }

        return Monitors.FirstOrDefault(entry => entry.HardwareId == "*");
    }
}
