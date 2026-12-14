using Lighter.Models;

namespace Lighter.Tests;

public sealed class BrightnessScaleTests
{
    [Theory]
    [InlineData(0u, 0u, 255u, 0)]
    [InlineData(50u, 0u, 100u, 50)]
    [InlineData(255u, 0u, 255u, 100)]
    [InlineData(128u, 0u, 255u, 50)]
    [InlineData(123u, 100u, 100u, 0)]
    public void ToPercentMapsNativeValues(uint value, uint minimum, uint maximum, int expected)
    {
        Assert.Equal(expected, BrightnessScale.ToPercent(value, minimum, maximum));
    }

    [Theory]
    [InlineData(50, 0u, 100u, 50u)]
    [InlineData(0, 0u, 255u, 0u)]
    [InlineData(100, 0u, 255u, 255u)]
    [InlineData(150, 0u, 100u, 100u)]
    [InlineData(-5, 0u, 100u, 0u)]
    [InlineData(50, 10u, 20u, 15u)]
    public void ToNativeMapsPercentages(int percent, uint minimum, uint maximum, uint expected)
    {
        Assert.Equal(expected, BrightnessScale.ToNative(percent, minimum, maximum));
    }
}
