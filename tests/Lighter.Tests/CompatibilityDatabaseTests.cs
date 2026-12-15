using System.IO;
using Lighter.Models;
using Lighter.Services;

namespace Lighter.Tests;

public sealed class CompatibilityDatabaseTests
{
    private const string SampleJson = """
        {
          "version": 1,
          "monitors": [
            {
              "hardwareId": "*",
              "name": "Default",
              "ddcDelayMs": 40,
              "retries": 3
            },
            {
              "hardwareId": "MON-A",
              "name": "Test Monitor",
              "brand": "Test",
              "model": "Monitor",
              "firmware": "1.2",
              "connection": "DisplayPort",
              "supportedVcps": ["0x10", "0x12", "0x62"],
              "safeMinBrightness": 10,
              "safeMaxBrightness": 90,
              "ddcDelayMs": 75,
              "retries": 5,
              "inputSources": { "HDMI1": 17 },
              "quirks": ["Needs a longer delay after wake."]
            }
          ]
        }
        """;

    [Fact]
    public void ParsesDatabaseAndMatchesExactThenWildcardFallback()
    {
        var database = CompatibilityDatabase.Parse(SampleJson);

        Assert.NotNull(database);
        Assert.Equal("Test Monitor", database!.FindEntry("mon-a")!.Name);
        Assert.Equal("Default", database.FindEntry("UNKNOWN")!.Name);
        Assert.Null(CompatibilityDatabase.Parse("not json"));
        Assert.Empty(CompatibilityDatabase.ParseOrDefault("{ broken").Monitors);
    }

    [Fact]
    public void UnknownEntryReturnsNullWithoutWildcard()
    {
        var database = CompatibilityDatabase.Parse("""
            { "version": 1, "monitors": [ { "hardwareId": "MON-A", "name": "A" } ] }
            """);

        Assert.NotNull(database);
        Assert.Null(database!.FindEntry("MON-B"));
        Assert.Null(database.FindEntry(""));
    }

    [Fact]
    public void ApplyEntryAppliesAllowlistTimingRangesInputsAndQuirks()
    {
        var database = CompatibilityDatabase.Parse(SampleJson)!;
        var device = new MonitorDevice
        {
            HardwareId = "MON-A",
            Supported = true,
            SupportsContrast = true,
            SupportsColorPreset = true,
            SupportsInputSource = true,
            SupportsVolume = true,
            SupportsPowerMode = true,
            SupportsRgbGain = true
        };

        CompatibilityDatabaseService.ApplyTo(device, database.FindEntry(device.HardwareId));

        Assert.Equal("Test Monitor", device.CompatibilityName);
        Assert.Equal("Test Monitor", device.CompatibilityModel);
        Assert.Equal(75, device.DdcDelayMs);
        Assert.Equal(5, device.DdcRetries);
        Assert.Equal(10, device.SafeMinPercent);
        Assert.Equal(90, device.SafeMaxPercent);
        Assert.True(device.Supported);
        Assert.True(device.SupportsContrast);
        Assert.True(device.SupportsVolume);
        Assert.False(device.SupportsColorPreset);
        Assert.False(device.SupportsInputSource);
        Assert.False(device.SupportsPowerMode);
        Assert.False(device.SupportsRgbGain);
        Assert.Equal(17, device.InputSourceMap["HDMI1"]);
        Assert.Contains("Needs a longer delay after wake.", device.Diagnostics);
    }

    [Fact]
    public void ApplyNullEntryLeavesDefaults()
    {
        var device = new MonitorDevice { Supported = true, SupportsContrast = true };

        CompatibilityDatabaseService.ApplyTo(device, null);

        Assert.Equal(40, device.DdcDelayMs);
        Assert.Equal(3, device.DdcRetries);
        Assert.Equal(0, device.SafeMinPercent);
        Assert.Equal(100, device.SafeMaxPercent);
        Assert.True(device.SupportsContrast);
    }

    [Fact]
    public void HashVerificationRejectsMismatchAndAcceptsMatch()
    {
        var content = "{\"version\":1,\"monitors\":[]}";
        var hash = CompatibilityDatabaseService.ComputeSha256(content);

        Assert.True(CompatibilityDatabaseService.VerifyHash(content, hash));
        Assert.True(CompatibilityDatabaseService.VerifyHash(content, hash.ToUpperInvariant()));
        Assert.False(CompatibilityDatabaseService.VerifyHash(content + " ", hash));
        Assert.False(CompatibilityDatabaseService.VerifyHash(content, string.Empty));
    }

    [Fact]
    public void BundledDatabaseLoadsOffline()
    {
        var database = CompatibilityDatabaseService.LoadBundled();

        Assert.NotEmpty(database.Monitors);
        Assert.NotNull(database.FindEntry("LEN40A9"));
        Assert.Empty(CompatibilityDatabaseService.Validate(database));
    }

    [Fact]
    public void SchemaValidationRejectsMalformedEntriesAndUpdates()
    {
        var badDatabase = CompatibilityDatabase.Parse("""
            {
              "version": 2,
              "monitors": [
                { "hardwareId": "", "name": "", "ddcDelayMs": 5000, "retries": 99, "safeMinBrightness": 80, "safeMaxBrightness": 20, "supportedVcps": ["ZZZ"] },
                { "hardwareId": "A", "name": "A", "inputSources": { "HDMI": -1 } },
                { "hardwareId": "A", "name": "Duplicate" }
              ]
            }
            """);

        Assert.NotNull(badDatabase);
        var errors = CompatibilityDatabaseService.Validate(badDatabase!);
        Assert.NotEmpty(errors);
        Assert.Contains(errors, error => error.Contains("hardwareId", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(errors, error => error.Contains("duplicate", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(errors, error => error.Contains("delay", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(errors, error => error.Contains("VCP", StringComparison.OrdinalIgnoreCase));

        var invalidJson = "{}";
        var badHashInstall = CompatibilityDatabaseService.TryInstallUpdate(
            invalidJson,
            CompatibilityDatabaseService.ComputeSha256(invalidJson));
        Assert.False(badHashInstall);

        var goodShape = """{"version":2,"monitors":[{"hardwareId":"MON-X","name":"X"}]}""";
        Assert.False(CompatibilityDatabaseService.TryInstallUpdate(goodShape, "wrong-hash"));
    }

    [Fact]
    public void BundledDatabaseFileMatchesPublishedChecksum()
    {
        var root = FindRepositoryRoot();
        var jsonPath = Path.Combine(root, "src", "Lighter", "Assets", "compatibility.json");
        var hashPath = jsonPath + ".sha256";
        var json = File.ReadAllText(jsonPath);
        var expected = File.ReadAllText(hashPath).Trim();

        Assert.True(CompatibilityDatabaseService.VerifyHash(json, expected));
        var database = CompatibilityDatabase.Parse(json);
        Assert.NotNull(database);
        Assert.Empty(CompatibilityDatabaseService.Validate(database!));
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Lighter.sln")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("Could not locate the repository root.");
    }
}
