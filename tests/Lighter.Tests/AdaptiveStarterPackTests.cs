using Lighter.Models;
using Lighter.Services;

namespace Lighter.Tests;

public sealed class AdaptiveStarterPackTests
{
    [Fact]
    public void SeedsDisabledStarterRulesAndProfilesOnce()
    {
        var settings = new AppSettings();
        AdaptiveStarterPack.EnsureSeeded(settings);

        Assert.True(settings.AdaptiveSeedApplied);
        Assert.Equal(4, settings.AdaptiveRules.Count);
        Assert.All(settings.AdaptiveRules, rule => Assert.False(rule.Enabled));
        Assert.Contains("Coding", settings.AdaptiveProfiles.Keys);
        Assert.Contains("Browsing", settings.AdaptiveProfiles.Keys);
        Assert.Contains("Movie", settings.AdaptiveProfiles.Keys);
        Assert.Contains("Gaming", settings.AdaptiveProfiles.Keys);

        settings.AdaptiveRules.Clear();
        AdaptiveStarterPack.EnsureSeeded(settings);
        Assert.Empty(settings.AdaptiveRules);
    }

    [Fact]
    public void ProfileCloneIsIndependent()
    {
        var profile = AdaptiveStarterPack.CreateProfiles()[0];
        var clone = profile.Clone();
        clone.Targets["*"].Brightness = 10;

        Assert.NotEqual(clone.Targets["*"].Brightness, profile.Targets["*"].Brightness);
    }
}
