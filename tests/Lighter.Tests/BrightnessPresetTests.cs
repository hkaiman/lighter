using Lighter.Models;

namespace Lighter.Tests;

public sealed class BrightnessPresetTests
{
    [Fact]
    public void CloneCopiesEveryField()
    {
        var preset = new BrightnessPreset
        {
            Name = "Work",
            Percent = 80,
            TargetKey = "LEN40A9|Display",
            TargetName = "Display 1"
        };

        var clone = preset.Clone();

        Assert.Equal("Work", clone.Name);
        Assert.Equal(80, clone.Percent);
        Assert.Equal("LEN40A9|Display", clone.TargetKey);
        Assert.Equal("Display 1", clone.TargetName);
    }

    [Theory]
    [InlineData(150, 100)]
    [InlineData(-5, 0)]
    [InlineData(42, 42)]
    public void PercentIsClamped(int input, int expected)
    {
        var preset = new BrightnessPreset { Percent = input };
        Assert.Equal(expected, preset.Percent);
    }
}
