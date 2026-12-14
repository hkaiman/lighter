namespace Lighter.Services;

using Lighter.Models;

public static class StateResolver
{
    public static StateResolutionResult Resolve(
        IReadOnlyList<AdaptiveRule> activeRules,
        IReadOnlyDictionary<string, AdaptiveProfile> profiles,
        IEnumerable<string> monitorKeys,
        int? manualBrightness = null)
    {
        var orderedRules = activeRules
            .OrderByDescending(rule => rule.Priority)
            .ThenBy(rule => rule.Id, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var displays = new List<ResolvedDisplay>();

        foreach (var key in monitorKeys.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var resolved = new ResolvedDisplay { MonitorKey = key };

            if (manualBrightness.HasValue)
            {
                resolved.Target.Brightness = Math.Clamp(manualBrightness.Value, 0, 100);
                resolved.BrightnessRule = "manual";
            }

            foreach (var rule in orderedRules)
            {
                if (!profiles.TryGetValue(rule.ProfileName, out var profile))
                {
                    continue;
                }

                var target = profile.TargetFor(key);
                if (target is null)
                {
                    continue;
                }

                resolved.AppliedRuleIds.Add(rule.Id);

                if (!resolved.Target.Brightness.HasValue && target.Brightness.HasValue)
                {
                    resolved.Target.Brightness = Math.Clamp(target.Brightness.Value, 0, 100);
                    resolved.BrightnessRule = rule.Id;
                }

                if (!resolved.Target.Warmth.HasValue && target.Warmth.HasValue)
                {
                    resolved.Target.Warmth = Math.Clamp(target.Warmth.Value, 0, 100);
                }

                if (!resolved.Target.GammaDimming.HasValue && target.GammaDimming.HasValue)
                {
                    resolved.Target.GammaDimming = target.GammaDimming.Value;
                }

                if (!resolved.Target.Contrast.HasValue && target.Contrast.HasValue)
                {
                    resolved.Target.Contrast = Math.Clamp(target.Contrast.Value, 0, 100);
                }
            }

            displays.Add(resolved);
        }

        return new StateResolutionResult
        {
            Displays = displays,
            ActiveRuleIds = orderedRules.Select(rule => rule.Id).ToList(),
            ManualOverride = manualBrightness.HasValue
        };
    }
}
