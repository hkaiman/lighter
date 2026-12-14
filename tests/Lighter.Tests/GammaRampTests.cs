using Lighter.Models;

namespace Lighter.Tests;

public sealed class GammaRampTests
{
    [Fact]
    public void IdentityRampIsLinear()
    {
        var ramp = GammaRamp.Build(1.0, 0);

        for (var i = 0; i < 256; i++)
        {
            var expected = (ushort)(i * 257);
            Assert.Equal(expected, ramp[i]);
            Assert.Equal(expected, ramp[256 + i]);
            Assert.Equal(expected, ramp[512 + i]);
        }
    }

    [Fact]
    public void DimFactorScalesAllChannels()
    {
        var ramp = GammaRamp.Build(0.5, 0);

        Assert.Equal(0, ramp[0]);
        Assert.Equal(32768, ramp[255]);
        Assert.Equal(ramp[255], ramp[256 + 255]);
        Assert.Equal(ramp[255], ramp[512 + 255]);
    }

    [Fact]
    public void WarmthReducesBlueMost()
    {
        var ramp = GammaRamp.Build(1.0, 100);

        var red = ramp[255];
        var green = ramp[256 + 255];
        var blue = ramp[512 + 255];

        Assert.True(red > green);
        Assert.True(green > blue);
        Assert.InRange(blue, 26000, 26500);
    }

    [Fact]
    public void ValuesAreClamped()
    {
        var ramp = GammaRamp.Build(2.0, 0);

        Assert.Equal(65535, ramp[255]);
        Assert.All(ramp, value => Assert.InRange(value, (ushort)0, (ushort)65535));
    }
}
