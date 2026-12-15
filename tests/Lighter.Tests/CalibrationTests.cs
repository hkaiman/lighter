using System.Text.Json;
using Lighter.Models;
using Lighter.Services;

namespace Lighter.Tests;

public sealed class CalibrationTests
{
    [Fact]
    public void RgbGainMovesFromNeutralToWarm()
    {
        var neutral = CalibrationPlanner.GetRgbGain(6500);
        Assert.Equal(1.0, neutral.Red, 3);
        Assert.Equal(1.0, neutral.Green, 3);
        Assert.Equal(1.0, neutral.Blue, 3);

        var warm = CalibrationPlanner.GetRgbGain(2500);
        Assert.Equal(1.0, warm.Red, 3);
        Assert.True(warm.Green < 0.75);
        Assert.True(warm.Blue < 0.5);
    }

    [Fact]
    public void ChoosesDdcGainOnlyWhenSupportedAndNonNeutral()
    {
        var supported = new MonitorDevice
        {
            Supported = true,
            Backend = BrightnessBackend.Ddc,
            SupportsRgbGain = true,
            RgbGainMaximum = 100
        };
        var noGain = new MonitorDevice { Supported = true, Backend = BrightnessBackend.Ddc };
        var software = new MonitorDevice { Supported = false };
        var warm = new CalibrationTarget { Kelvin = 4000 };
        var neutral = new CalibrationTarget();

        Assert.Equal(CalibrationApplyMode.DdcGain, CalibrationPlanner.ChooseMode(supported, warm));
        Assert.Equal(CalibrationApplyMode.GammaRamp, CalibrationPlanner.ChooseMode(noGain, warm));
        Assert.Equal(CalibrationApplyMode.GammaRamp, CalibrationPlanner.ChooseMode(software, warm));
        Assert.Equal(CalibrationApplyMode.None, CalibrationPlanner.ChooseMode(supported, neutral));
        Assert.Equal(CalibrationApplyMode.None, CalibrationPlanner.ChooseMode(supported, null));
    }

    [Fact]
    public void WarningsReportFallbackAndHdrLimits()
    {
        var noGain = new MonitorDevice { Supported = true, Backend = BrightnessBackend.Ddc };
        var target = new CalibrationTarget { Kelvin = 4000 };

        var warnings = CalibrationPlanner.GetWarnings(noGain, target);

        Assert.Contains(warnings, warning => warning.Contains("gamma ramp fallback", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(warnings, warning => warning.Contains("HDR", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(warnings, warning => warning.Contains("10-bit", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void CalibrationProfileRoundTripsJson()
    {
        var profile = new CalibrationProfile
        {
            Targets = new Dictionary<string, CalibrationTarget>
            {
                ["MON-A"] = new() { Kelvin = 4200, Gamma = 1.25, Contrast = 60, Brightness = 72 },
                ["MON-B"] = new() { Kelvin = 6500, Gamma = 0.9 }
            }
        };

        var json = JsonSerializer.Serialize(profile);
        var restored = JsonSerializer.Deserialize<CalibrationProfile>(json);

        Assert.NotNull(restored);
        Assert.Equal(4200, restored!.Targets["MON-A"].Kelvin);
        Assert.Equal(1.25, restored.Targets["MON-A"].Gamma, 3);
        Assert.Equal(60, restored.Targets["MON-A"].Contrast);
        Assert.Equal(72, restored.Targets["MON-A"].Brightness);
        Assert.Equal(6500, restored.Targets["MON-B"].Kelvin);
    }

    [Fact]
    public void GammaRampAppliesColorAndGammaAdjustments()
    {
        var neutral = GammaRamp.Build(1.0, 0, 1.0, 1.0, 1.0, 1.0);
        var darkerMid = GammaRamp.Build(1.0, 0, 1.5, 1.0, 1.0, 1.0);
        var warm = GammaRamp.Build(1.0, 0, 1.0, 1.0, 0.8, 0.5);

        Assert.True(darkerMid[128] < neutral[128]);
        Assert.Equal(neutral[255], darkerMid[255]);
        Assert.True(warm[256 + 128] < neutral[256 + 128]);
        Assert.True(warm[512 + 128] < neutral[512 + 128]);
        Assert.Equal(neutral[128], warm[128]);
    }
}
