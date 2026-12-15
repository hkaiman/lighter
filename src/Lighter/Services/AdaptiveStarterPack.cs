using Lighter.Models;

namespace Lighter.Services;

public static class AdaptiveStarterPack
{
    public static void EnsureSeeded(AppSettings settings)
    {
        if (settings.AdaptiveSeedApplied)
        {
            return;
        }

        foreach (var profile in CreateProfiles())
        {
            if (!settings.AdaptiveProfiles.Keys.Any(key =>
                    string.Equals(key, profile.Name, StringComparison.OrdinalIgnoreCase)))
            {
                settings.AdaptiveProfiles[profile.Name] = profile;
            }
        }

        foreach (var rule in CreateRules())
        {
            if (!settings.AdaptiveRules.Any(existing =>
                    string.Equals(existing.Id, rule.Id, StringComparison.OrdinalIgnoreCase)))
            {
                settings.AdaptiveRules.Add(rule);
            }
        }

        settings.AdaptiveSeedApplied = true;
    }

    public static List<AdaptiveProfile> CreateProfiles() => new()
    {
        new AdaptiveProfile
        {
            Name = "Coding",
            Targets = new(StringComparer.OrdinalIgnoreCase)
            {
                ["*"] = new DisplayTarget { Brightness = 85, Warmth = 20 }
            }
        },
        new AdaptiveProfile
        {
            Name = "Browsing",
            Targets = new(StringComparer.OrdinalIgnoreCase)
            {
                ["*"] = new DisplayTarget { Brightness = 80, Warmth = 35 }
            }
        },
        new AdaptiveProfile
        {
            Name = "Movie",
            Targets = new(StringComparer.OrdinalIgnoreCase)
            {
                ["*"] = new DisplayTarget { Brightness = 60, Warmth = 25 }
            }
        },
        new AdaptiveProfile
        {
            Name = "Gaming",
            Targets = new(StringComparer.OrdinalIgnoreCase)
            {
                ["*"] = new DisplayTarget { Brightness = 92, Warmth = 0 }
            }
        }
    };

    public static List<AdaptiveRule> CreateRules() => new()
    {
        Starter("starter-coding", "Code", "Coding"),
        Starter("starter-browsing", "chrome", "Browsing"),
        Starter("starter-movie", "vlc", "Movie", fullscreen: true),
        Starter("starter-gaming", "steam", "Gaming", fullscreen: true)
    };

    private static AdaptiveRule Starter(string id, string process, string profile, bool? fullscreen = null) => new()
    {
        Id = id,
        Enabled = false,
        Priority = RulePriority.Application,
        ProfileName = profile,
        Conditions = new RuleConditions { ProcessName = process, Fullscreen = fullscreen }
    };
}
