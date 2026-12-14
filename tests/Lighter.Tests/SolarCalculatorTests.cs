using Lighter.Models;

namespace Lighter.Tests;

public sealed class SolarCalculatorTests
{
    [Fact]
    public void ComputesLondonSolsticeTimes()
    {
        var date = new DateTime(2026, 6, 21);

        var ok = SolarCalculator.TryGetSunTimes(date, 51.5074, -0.1278, out var sunrise, out var sunset);

        Assert.True(ok);
        Assert.InRange(sunrise.TotalMinutes, 3 * 60 + 27, 3 * 60 + 57);
        Assert.InRange(sunset.TotalMinutes, 20 * 60 + 6, 20 * 60 + 36);
    }

    [Fact]
    public void ReturnsFalseDuringPolarDay()
    {
        var ok = SolarCalculator.TryGetSunTimes(new DateTime(2026, 6, 21), 80, 0, out _, out _);
        Assert.False(ok);
    }

    [Theory]
    [InlineData(91, 0)]
    [InlineData(0, 181)]
    [InlineData(double.NaN, 0)]
    public void RejectsInvalidCoordinates(double latitude, double longitude)
    {
        var ok = SolarCalculator.TryGetSunTimes(new DateTime(2026, 6, 21), latitude, longitude, out _, out _);
        Assert.False(ok);
    }
}
