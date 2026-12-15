using Lighter.Models;
using Lighter.Services;

namespace Lighter.Tests;

public sealed class CompatibilityProbeRunnerTests
{
    [Fact]
    public void ProbeProducesValidSubmissionEntryAndRedactsDevicePath()
    {
        var device = new MonitorDevice
        {
            DeviceName = @"\\.\DISPLAY7",
            Description = "Generic PnP Monitor",
            HardwareId = "TEST-HW",
            Supported = true,
            Backend = BrightnessBackend.Ddc,
            SupportsContrast = true,
            SupportsColorPreset = true,
            SupportsInputSource = true,
            SupportsVolume = true,
            SupportsPowerMode = true,
            SupportsRgbGain = true,
            RgbGainMaximum = 100,
            HdrEnabled = true,
            SupportsSdrWhiteLevel = true,
            TenBit = true,
            ProbeMilliseconds = 42,
            CompatibilityModel = "Test Model",
            CompatibilityConnection = "DisplayPort",
            InputSourceMap = new Dictionary<string, int> { ["HDMI1"] = 17 }
        };

        var submission = CompatibilityProbeRunner.Run(device);
        var entry = submission.Monitor;

        Assert.Equal("TEST-HW", entry.HardwareId);
        Assert.Equal("community-probe", entry.Source);
        Assert.False(entry.Verified);
        Assert.NotNull(entry.SupportedVcps);
        Assert.NotNull(entry.InputSources);
        Assert.Contains("0x10", entry.SupportedVcps!);
        Assert.Contains("0x62", entry.SupportedVcps!);
        Assert.Contains("0x16", entry.SupportedVcps!);
        Assert.Equal(17, entry.InputSources!["HDMI1"]);
        Assert.Contains(submission.Tests, test => test.Test == "brightness" && test.Result == "PASS");
        Assert.Contains(submission.Tests, test => test.Test == "hdr" && test.Result == "PASS");
        Assert.Contains(submission.Tests, test => test.Test == "ten_bit" && test.Result == "PASS");
        Assert.Contains(submission.Tests, test => test.Test == "rgb_gain" && test.Result == "PASS");
        Assert.Empty(CompatibilityDatabaseService.Validate(new CompatibilityDatabase { Monitors = new List<MonitorCompatibilityEntry> { entry } }));

        var json = CompatibilityProbeRunner.BuildDatabaseJson(new[] { device });
        Assert.DoesNotContain("DISPLAY7", json);
        var parsed = CompatibilityDatabase.Parse(json);
        Assert.NotNull(parsed);
        Assert.Empty(CompatibilityDatabaseService.Validate(parsed!));
        Assert.Single(parsed!.Monitors);
    }

    [Fact]
    public void SoftwareFallbackDeviceSkipsHardwareBrightness()
    {
        var device = new MonitorDevice
        {
            HardwareId = "SOFT-HW",
            Description = "Virtual display",
            Supported = false
        };

        var submission = CompatibilityProbeRunner.Run(device);

        Assert.Contains(submission.Tests, test => test.Test == "brightness" && test.Result == "SKIP");
        Assert.NotNull(submission.Monitor.SupportedVcps);
        Assert.NotNull(submission.Monitor.ColorControls);
        Assert.DoesNotContain("0x10", submission.Monitor.SupportedVcps!);
        Assert.Contains("Gamma/software fallback", submission.Monitor.ColorControls!);
        Assert.Empty(CompatibilityDatabaseService.Validate(new CompatibilityDatabase { Monitors = new List<MonitorCompatibilityEntry> { submission.Monitor } }));
    }

    [Fact]
    public void ProvenanceFieldsApplyToDevice()
    {
        var device = new MonitorDevice { HardwareId = "MON-A" };
        CompatibilityDatabaseService.ApplyTo(device, new MonitorCompatibilityEntry
        {
            HardwareId = "MON-A",
            Name = "Maintained monitor",
            Source = "maintainer",
            Verified = true,
            Brand = "Test",
            Model = "Panel",
            Firmware = "1.2.3",
            Connection = "USB-C dock"
        });

        Assert.Equal("community", new MonitorCompatibilityEntry().Source);
        Assert.Equal("maintainer", device.CompatibilitySource);
        Assert.True(device.CompatibilityVerified);
        Assert.Equal("Test Panel", device.CompatibilityModel);
        Assert.Equal("1.2.3", device.CompatibilityFirmware);
        Assert.Equal("USB-C dock", device.CompatibilityConnection);
    }
}
