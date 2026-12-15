using Lighter.Models;
using Lighter.Services;

namespace Lighter.Tests;

public sealed class StateResolverTests
{
    private static readonly AdaptiveProfile HighProfile = new()
    {
        Name = "high",
        Targets = new()
        {
            ["monitor"] = new DisplayTarget { Brightness = 80, Contrast = 70 },
            ["*"] = new DisplayTarget { Brightness = 20, Warmth = 10 }
        }
    };

    private static readonly AdaptiveProfile LowProfile = new()
    {
        Name = "low",
        Targets = new()
        {
            ["monitor"] = new DisplayTarget { Brightness = 40, Warmth = 60, GammaDimming = true }
        }
    };

    [Fact]
    public void HigherPriorityWinsPerValue()
    {
        var rules = new[]
        {
            new AdaptiveRule { Id = "high", Priority = 800, ProfileName = "high" },
            new AdaptiveRule { Id = "low", Priority = 300, ProfileName = "low" }
        };

        var profiles = new Dictionary<string, AdaptiveProfile>
        {
            ["high"] = HighProfile,
            ["low"] = LowProfile
        };

        var result = StateResolver.Resolve(rules, profiles, new[] { "monitor" });
        var resolved = Assert.Single(result.Displays);

        Assert.Equal(80, resolved.Target.Brightness);
        Assert.Equal(60, resolved.Target.Warmth);
        Assert.Equal(70, resolved.Target.Contrast);
        Assert.True(resolved.Target.GammaDimming);
        Assert.Equal("high", resolved.BrightnessRule);
        Assert.Equal(new[] { "high", "low" }, resolved.AppliedRuleIds);
    }

    [Fact]
    public void WildcardProfileAppliesToUnknownMonitor()
    {
        var rules = new[] { new AdaptiveRule { Id = "high", Priority = 800, ProfileName = "high" } };
        var profiles = new Dictionary<string, AdaptiveProfile> { ["high"] = HighProfile };

        var result = StateResolver.Resolve(rules, profiles, new[] { "other" });
        var resolved = Assert.Single(result.Displays);

        Assert.Equal(20, resolved.Target.Brightness);
        Assert.Equal(10, resolved.Target.Warmth);
    }

    [Fact]
    public void ManualBrightnessOverridesRules()
    {
        var rules = new[] { new AdaptiveRule { Id = "high", Priority = 800, ProfileName = "high" } };
        var profiles = new Dictionary<string, AdaptiveProfile> { ["high"] = HighProfile };

        var result = StateResolver.Resolve(rules, profiles, new[] { "monitor" }, manualBrightness: 55);
        var resolved = Assert.Single(result.Displays);

        Assert.Equal(55, resolved.Target.Brightness);
        Assert.Equal("manual", resolved.BrightnessRule);
        Assert.True(result.ManualOverride);
    }

    [Fact]
    public void LowerTemporaryRuleStacksAndDisappearsOnRestore()
    {
        var appRule = new AdaptiveRule { Id = "app", Priority = 800, ProfileName = "high" };
        var temporaryRule = new AdaptiveRule { Id = "temp", Priority = 500, ProfileName = "low" };
        var profiles = new Dictionary<string, AdaptiveProfile>
        {
            ["high"] = HighProfile,
            ["low"] = LowProfile
        };

        var stacked = StateResolver.Resolve(new[] { appRule, temporaryRule }, profiles, new[] { "monitor" });
        var display = Assert.Single(stacked.Displays);
        Assert.Equal(80, display.Target.Brightness);
        Assert.Equal(60, display.Target.Warmth);
        Assert.True(display.Target.GammaDimming);
        Assert.Equal(new[] { "app", "temp" }, display.AppliedRuleIds);

        var restored = StateResolver.Resolve(new[] { appRule }, profiles, new[] { "monitor" });
        var restoredDisplay = Assert.Single(restored.Displays);
        Assert.Equal(80, restoredDisplay.Target.Brightness);
        Assert.Null(restoredDisplay.Target.Warmth);
        Assert.Null(restoredDisplay.Target.GammaDimming);
        Assert.Equal(new[] { "app" }, restoredDisplay.AppliedRuleIds);
    }

    [Fact]
    public void MissingProfileIsIgnored()
    {
        var rules = new[] { new AdaptiveRule { Id = "missing", Priority = 800, ProfileName = "does-not-exist" } };

        var result = StateResolver.Resolve(rules, new Dictionary<string, AdaptiveProfile>(), new[] { "monitor" });
        var resolved = Assert.Single(result.Displays);

        Assert.Null(resolved.Target.Brightness);
        Assert.Empty(resolved.AppliedRuleIds);
    }
}
