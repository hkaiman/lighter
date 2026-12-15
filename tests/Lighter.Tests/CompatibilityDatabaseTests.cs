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
    }
}
