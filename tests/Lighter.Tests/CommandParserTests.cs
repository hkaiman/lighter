using Lighter.Services;

namespace Lighter.Tests;

public sealed class CommandParserTests
{
    [Theory]
    [InlineData("--show", "show")]
    [InlineData("--quick", "quick")]
    [InlineData("--smoke-test", "smoke-test")]
    [InlineData("--set all 40", "set-all:40")]
    [InlineData("--set 2 35", "set-display:2:35")]
    [InlineData("--set 2:35", "set-display:2:35")]
    [InlineData("--brightness 55", "set-all:55")]
    [InlineData("--master 55", "set-all:55")]
    [InlineData("--display 2 --brightness 25", "set-display:2:25")]
    [InlineData("--preset Night", "preset:Night")]
    [InlineData("--preset", null)]
    [InlineData("--set all 150", "set-all:100")]
    [InlineData("--set all -5", "set-all:0")]
    [InlineData("--unknown", null)]
    public void ParsesCommandLine(string commandLine, string? expected)
    {
        var args = commandLine.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(expected, CommandParser.Parse(args));
    }

    [Theory]
    [InlineData("lighter://show", "show")]
    [InlineData("lighter://quick", "quick")]
    [InlineData("lighter://set?value=40", "set-all:40")]
    [InlineData("lighter://set?display=all&value=40", "set-all:40")]
    [InlineData("lighter://set?display=2&value=35", "set-display:2:35")]
    [InlineData("lighter://master?brightness=55", "set-all:55")]
    [InlineData("lighter://preset?name=Night", "preset:Night")]
    [InlineData("lighter://preset/Night", "preset:Night")]
    [InlineData("https://example.com", null)]
    [InlineData("lighter://set?value=oops", null)]
    public void ParsesUris(string uri, string? expected)
    {
        Assert.Equal(expected, CommandParser.ParseUri(uri));
    }
}


