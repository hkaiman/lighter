using Lighter.Models;

namespace Lighter.Tests;

public sealed class BrightnessScheduleTests
{
    [Fact]
    public void CloneCopiesEveryField()
    {
        var schedule = new BrightnessSchedule
        {
            Enabled = false,
            Start = "21:30",
            End = "06:45",
            Percent = 30,
            Solar = true,
            TargetKey = "LEN40A9|Display",
            TargetName = "Display 1"
        };

        var clone = schedule.Clone();

        Assert.False(clone.Enabled);
        Assert.Equal("21:30", clone.Start);
        Assert.Equal("06:45", clone.End);
        Assert.Equal(30, clone.Percent);
        Assert.True(clone.Solar);
        Assert.False(clone.FixedTimesEnabled);
        Assert.Equal("LEN40A9|Display", clone.TargetKey);
        Assert.Equal("Display 1", clone.TargetName);
    }

    [Theory]
    [InlineData(120, 100)]
    [InlineData(-1, 0)]
    [InlineData(55, 55)]
    public void PercentIsClamped(int input, int expected)
    {
        var schedule = new BrightnessSchedule { Percent = input };
        Assert.Equal(expected, schedule.Percent);
    }
}

