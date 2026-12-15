namespace Lighter.Services;

using Lighter.Models;

public static class RuleEvaluator
{
    public static List<AdaptiveRule> Evaluate(IEnumerable<AdaptiveRule> rules, ContextSnapshot context)
    {
        return rules
            .Where(rule => rule.Enabled && Matches(rule, context))
            .OrderByDescending(rule => rule.Priority)
            .ThenBy(rule => rule.Id, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static bool Matches(AdaptiveRule rule, ContextSnapshot context)
    {
        if (context.IsLocked || context.IsDisplayOff)
        {
            return false;
        }

        var conditions = rule.Conditions;

        if (!string.IsNullOrWhiteSpace(conditions.ProcessName))
        {
            var expected = NormalizeProcessName(conditions.ProcessName);
            var actual = NormalizeProcessName(context.ForegroundProcess);
            if (string.IsNullOrEmpty(expected) || !string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        if (conditions.Fullscreen.HasValue && context.IsFullscreen != conditions.Fullscreen.Value)
        {
            return false;
        }

        if (conditions.OnBattery.HasValue && context.OnBattery != conditions.OnBattery.Value)
        {
            return false;
        }

        if (conditions.BatteryBelowPercent.HasValue
            && (!context.BatteryPercent.HasValue || context.BatteryPercent.Value > conditions.BatteryBelowPercent.Value))
        {
            return false;
        }

        if (conditions.IdleAtLeastMinutes.HasValue
            && context.IdleTime < TimeSpan.FromMinutes(Math.Max(0, conditions.IdleAtLeastMinutes.Value)))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(conditions.StartTime) || !string.IsNullOrWhiteSpace(conditions.EndTime))
        {
            if (!ScheduleTime.TryParse(conditions.StartTime, out var start)
                || !ScheduleTime.TryParse(conditions.EndTime, out var end)
                || !ScheduleTime.IsActive(context.LocalTime, start, end))
            {
                return false;
            }
        }

        if (!string.IsNullOrWhiteSpace(conditions.TopologySignature)
            && !string.Equals(conditions.TopologySignature, context.TopologySignature, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }

    private static string? NormalizeProcessName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var name = value.Trim().Trim('"');
        var slash = name.LastIndexOfAny(new[] { '\\', '/' });
        if (slash >= 0)
        {
            name = name[(slash + 1)..];
        }

        return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? name[..^4]
            : name;
    }
}
