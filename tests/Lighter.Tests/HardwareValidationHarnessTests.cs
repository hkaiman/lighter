using Lighter.Models;
using Lighter.Services;

namespace Lighter.Tests;

public sealed class HardwareValidationHarnessTests
{
    [Fact]
    public void SimulatorInjectsFailuresAndRetriesRestoreCorrectly()
    {
        var display = new SimulatedDisplay
        {
            HardwareId = "SIM-HDR",
            Name = "Simulated HDR monitor",
            FailNextWrites = 1,
            HdrEnabled = true,
            SupportsSdrWhiteLevel = true,
            TenBit = true
        };
        var options = new HardwareValidationOptions { RetryAttempts = 3, SoakIterations = 4 };

        var report = HardwareValidationRunner.Run(new[] { display }, options);

        var target = Assert.Single(report.Targets);
        Assert.Equal("SIM-HDR", target.HardwareId);
        Assert.True(target.HdrEnabled);
        Assert.True(target.TenBit);
        Assert.Contains(target.Tests, test => test.Test == "brightness" && test.Result == "PASS");
        Assert.Contains(target.Tests, test => test.Test == "restore" && test.Result == "PASS");
        Assert.Contains(target.Tests, test => test.Test == "soak" && test.Result == "PASS");
        Assert.True(target.RetriesUsed >= 1);
        Assert.NotNull(target.Compatibility);
        Assert.Empty(CompatibilityDatabaseService.Validate(new CompatibilityDatabase
        {
            Monitors = new List<MonitorCompatibilityEntry> { target.Compatibility! }
        }));

        var json = report.ToJson();
        var parsed = HardwareValidationReport.Parse(json);
        Assert.NotNull(parsed);
        Assert.Equal(target.HardwareId, parsed!.Targets.Single().HardwareId);
        Assert.Contains("SIM-HDR", report.ToMarkdown());
        Assert.Contains("Timestamp", report.ToMarkdown());
    }

    [Fact]
    public void SimulatorDisconnectAndFailureExhaustionAreReported()
    {
        var display = new SimulatedDisplay { FailNextWrites = 10 };
        display.Disconnect();
        Assert.False(display.SetBrightness(40));
        display.Reconnect();

        var report = HardwareValidationRunner.Run(
            new[] { display },
            new HardwareValidationOptions { RetryAttempts = 2, SoakIterations = 2 });

        var target = Assert.Single(report.Targets);
        Assert.Contains(target.Tests, test => test.Test == "brightness" && test.Result == "FAIL");
        Assert.True(report.Failed > 0);
    }

    [Fact]
    public void SoftwareSimulatorSkipsHardwareTests()
    {
        var display = new SimulatedDisplay
        {
            HardwareId = "SIM-SOFT",
            Supported = false,
            SupportsContrast = false,
            SupportsVolume = false
        };

        var report = HardwareValidationRunner.Run(new[] { display });
        var target = Assert.Single(report.Targets);
        var test = Assert.Single(target.Tests);
        Assert.Equal("brightness", test.Test);
        Assert.Equal("SKIP", test.Result);
        Assert.Equal(0, display.WriteCount);
    }

    [Fact]
    public void InvalidReportJsonReturnsNull()
    {
        Assert.Null(HardwareValidationReport.Parse("not json"));
    }
}
