using Lighter.Models;
using Lighter.Services;

namespace Lighter.Tests;

public sealed class AmbientLightMapperTests
{
    private static AmbientCurve Curve(int min = 0, int max = 100, double response = 1) => new()
    {
        MinPercent = min,
        MaxPercent = max,
        Response = response
    };

    [Fact]
    public void NormalizeLuxIsMonotonicAndBounded()
    {
        Assert.Equal(0, AmbientLightMapper.NormalizeLux(0));
        Assert.Equal(1, AmbientLightMapper.NormalizeLux(1000), 6);
        Assert.True(AmbientLightMapper.NormalizeLux(10) < AmbientLightMapper.NormalizeLux(100));
        Assert.Equal(0, AmbientLightMapper.NormalizeLux(-5));
    }

    [Fact]
    public void MapsCurveRangeAndResponse()
    {
        Assert.Equal(20, AmbientLightMapper.MapNormalized(0, Curve(20, 90)));
        Assert.Equal(90, AmbientLightMapper.MapNormalized(1, Curve(20, 90)));
        Assert.True(
            AmbientLightMapper.MapNormalized(0.5, Curve(20, 90, response: 0.5))
            > AmbientLightMapper.MapNormalized(0.5, Curve(20, 90, response: 2)));
    }

    [Fact]
    public void HysteresisPreventsBoundaryOscillation()
    {
        var model = new AmbientBrightnessModel();
        var curve = Curve();

        Assert.Equal(50, model.Update("monitor", 0.50, curve, deadbandPercent: 2));

        for (var i = 0; i < 5; i++)
        {
            Assert.Null(model.Update("monitor", 0.51, curve, deadbandPercent: 2));
            Assert.Null(model.Update("monitor", 0.49, curve, deadbandPercent: 2));
        }
    }

    [Fact]
    public void SmoothingMovesGraduallyTowardNewTarget()
    {
        var model = new AmbientBrightnessModel();
        var curve = Curve();

        Assert.Equal(0, model.Update("monitor", 0, curve));
        Assert.Equal(35, model.Update("monitor", 1, curve, deadbandPercent: 2, smoothing: 0.35));
        Assert.Equal(58, model.Update("monitor", 1, curve, deadbandPercent: 2, smoothing: 0.35));
    }

    [Fact]
    public void DifferentCurvesApplyPerMonitor()
    {
        var model = new AmbientBrightnessModel();

        Assert.Equal(50, model.Update("a", 1, Curve(10, 50)));
        Assert.Equal(90, model.Update("b", 1, Curve(30, 90)));
        Assert.Null(model.Update("a", 1, Curve(10, 50)));

        model.Reset();
        Assert.Equal(50, model.Update("a", 1, Curve(10, 50)));
    }
}
