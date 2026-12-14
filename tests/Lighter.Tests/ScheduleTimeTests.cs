using Lighter.Models;

namespace Lighter.Tests;

public sealed class ScheduleTimeTests
{
    [Theory]
    [InlineData("22:00", 22, 0)]
    [InlineData("7:05", 7, 5)]
    [InlineData("07:05:30", 7, 5, 30)]
    public void TryParseAcceptsValidTimes(string text, int hours, int minutes, int seconds = 0)
    {
        Assert.True(ScheduleTime.TryParse(text, out var time));
        Assert.Equal(new TimeSpan(hours, minutes, seconds), time);
    }

    [Theory]
    [InlineData("24:00")]
    [InlineData("7:5")]
    [InlineData("noon")]
    [InlineData("")]
    public void TryParseRejectsInvalidTimes(string text)
    {
        Assert.False(ScheduleTime.TryParse(text, out _));
    }

    [Fact]
    public void DaytimeRangeIsExclusiveAtEnd()
    {
        var start = TimeSpan.FromHours(9);
        var end = TimeSpan.FromHours(17);

        Assert.True(ScheduleTime.IsActive(TimeSpan.FromHours(9), start, end));
        Assert.True(ScheduleTime.IsActive(new TimeSpan(16, 59, 59), start, end));
        Assert.False(ScheduleTime.IsActive(TimeSpan.FromHours(17), start, end));
        Assert.False(ScheduleTime.IsActive(new TimeSpan(8, 59, 59), start, end));
    }

    [Fact]
    public void OvernightRangeWrapsMidnight()
    {
        var start = TimeSpan.FromHours(22);
        var end = TimeSpan.FromHours(7);

        Assert.True(ScheduleTime.IsActive(TimeSpan.FromHours(23), start, end));
        Assert.True(ScheduleTime.IsActive(TimeSpan.Zero, start, end));
        Assert.True(ScheduleTime.IsActive(new TimeSpan(6, 59, 59), start, end));
        Assert.False(ScheduleTime.IsActive(TimeSpan.FromHours(7), start, end));
        Assert.False(ScheduleTime.IsActive(TimeSpan.FromHours(12), start, end));
    }

    [Fact]
    public void EqualStartAndEndIsNeverActive()
    {
        var start = TimeSpan.FromHours(10);
        var end = TimeSpan.FromHours(10);

        Assert.False(ScheduleTime.IsActive(TimeSpan.FromHours(10), start, end));
    }
}
