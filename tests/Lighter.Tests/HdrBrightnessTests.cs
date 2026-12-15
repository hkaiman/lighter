using Lighter.Models;
using Lighter.Services;

namespace Lighter.Tests;

public sealed class HdrBrightnessTests
{
    [Fact]
    public void ChoosesHdrAwareBrightnessPath()
    {
        Assert.Equal(HdrBrightnessPath.Hardware, HdrBrightnessPolicy.ChoosePath(new MonitorDevice
        {
            Supported = true,
            HdrEnabled = true,
            SupportsSdrWhiteLevel = true
        }));
        Assert.Equal(HdrBrightnessPath.Hardware, HdrBrightnessPolicy.ChoosePath(new MonitorDevice
        {
            Supported = true,
            Backend = BrightnessBackend.Wmi
        }));
        Assert.Equal(HdrBrightnessPath.HdrSdrWhiteLevel, HdrBrightnessPolicy.ChoosePath(new MonitorDevice
        {
            Supported = false,
            HdrEnabled = true,
            SupportsSdrWhiteLevel = true
        }));
        Assert.Equal(HdrBrightnessPath.UnsupportedHdr, HdrBrightnessPolicy.ChoosePath(new MonitorDevice
        {
            Supported = false,
            HdrEnabled = true,
            SupportsSdrWhiteLevel = false
        }));
        Assert.Equal(HdrBrightnessPath.SoftwareOverlay, HdrBrightnessPolicy.ChoosePath(new MonitorDevice
        {
            Supported = false,
            HdrEnabled = false
        }));
    }

    [Fact]
    public void MapsPercentToSdrWhiteLevelAndBack()
    {
        Assert.Equal(80000u, HdrBrightnessPolicy.WhiteLevelForPercent(0));
        Assert.Equal(280000u, HdrBrightnessPolicy.WhiteLevelForPercent(50));
        Assert.Equal(480000u, HdrBrightnessPolicy.WhiteLevelForPercent(100));
        Assert.Equal(480000u, HdrBrightnessPolicy.WhiteLevelForPercent(150));
        Assert.Equal(80000u, HdrBrightnessPolicy.WhiteLevelForPercent(-20));

        Assert.Equal(0, HdrBrightnessPolicy.PercentForWhiteLevel(80000));
        Assert.Equal(50, HdrBrightnessPolicy.PercentForWhiteLevel(280000));
        Assert.Equal(100, HdrBrightnessPolicy.PercentForWhiteLevel(999999));
        Assert.Equal(0, HdrBrightnessPolicy.PercentForWhiteLevel(1000));
    }

    [Fact]
    public void ReportsHdrWarningsAndUnsupportedFallback()
    {
        var hardwareHdr = new MonitorDevice { Supported = true, HdrEnabled = true };
        var hdrNoHardware = new MonitorDevice { HdrEnabled = true, SupportsSdrWhiteLevel = true };
        var hdrUnsupported = new MonitorDevice { HdrEnabled = true, SupportsSdrWhiteLevel = false };
        var sdr = new MonitorDevice();

        Assert.Contains(HdrBrightnessPolicy.Warnings(hardwareHdr), warning => warning.Contains("preferred", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(HdrBrightnessPolicy.Warnings(hdrNoHardware), warning => warning.Contains("SDR white level", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(HdrBrightnessPolicy.Warnings(hdrUnsupported), warning => warning.Contains("disabled", StringComparison.OrdinalIgnoreCase));
        Assert.Empty(HdrBrightnessPolicy.Warnings(sdr));
    }

    [Fact]
    public void ServiceRejectsUnsupportedHdrDevicesWithoutNativeCalls()
    {
        var service = new HdrBrightnessService();
        var device = new MonitorDevice { HdrEnabled = false, SupportsSdrWhiteLevel = true };

        Assert.False(service.SetPercent(device, "monitor", 50));
        service.RestoreAll();
    }
}
