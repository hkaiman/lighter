using Lighter.Models;
using Lighter.Services;

namespace Lighter.Tests;

public sealed class RuleEvaluatorTests
{
    private static ContextSnapshot Context(
        string? process = null,
        bool fullscreen = false,
        bool onBattery = false,
        int? battery = 100,
        int idleMinutes = 0,
        int hour = 12,
        string topology = "A")
        => new(
            DateTime.Now,
            process,
            fullscreen,
            onBattery,
            battery,
            TimeSpan.FromMinutes(idleMinutes),
            TimeSpan.FromHours(hour),
            topology);

    [Fact]
    public void MatchesProcessWithOrWithoutExtension()
    {
        var rule = new AdaptiveRule
        {
            Conditions = new RuleConditions { ProcessName = "Code.exe" }
        };

        Assert.True(RuleEvaluator.Matches(rule, Context(process: "Code")));
        Assert.True(RuleEvaluator.Matches(rule, Context(process: "code.exe")));
        Assert.False(RuleEvaluator.Matches(rule, Context(process: "devenv")));
    }

    [Fact]
    public void MatchesAllSpecifiedConditions()
    {
        var rule = new AdaptiveRule
        {
            Conditions = new RuleConditions
            {
                OnBattery = true,
                BatteryBelowPercent = 30,
                IdleAtLeastMinutes = 5,
                Fullscreen = false
            }
        };

        Assert.True(RuleEvaluator.Matches(rule, Context(onBattery: true, battery: 20, idleMinutes: 7)));
        Assert.False(RuleEvaluator.Matches(rule, Context(onBattery: false, battery: 20, idleMinutes: 7)));
        Assert.False(RuleEvaluator.Matches(rule, Context(onBattery: true, battery: 60, idleMinutes: 7)));
        Assert.False(RuleEvaluator.Matches(rule, Context(onBattery: true, battery: 20, idleMinutes: 1)));
    }

    [Fact]
    public void MatchesTimeWindow()
    {
        var rule = new AdaptiveRule
        {
            Conditions = new RuleConditions { StartTime = "20:00", EndTime = "07:00" }
        };

        Assert.True(RuleEvaluator.Matches(rule, Context(hour: 23)));
        Assert.True(RuleEvaluator.Matches(rule, Context(hour: 2)));
        Assert.False(RuleEvaluator.Matches(rule, Context(hour: 12)));
    }

    [Fact]
    public void NeverMatchesWhileLocked()
    {
        var rule = new AdaptiveRule { Conditions = new RuleConditions() };
        var context = Context() with { IsLocked = true };

        Assert.False(RuleEvaluator.Matches(rule, context));
        Assert.Empty(RuleEvaluator.Evaluate(new[] { rule }, context));
    }

    [Fact]
    public void NeverMatchesWhileDisplayIsOff()
    {
        var rule = new AdaptiveRule { Conditions = new RuleConditions() };
        var context = Context() with { IsDisplayOff = true };

        Assert.False(RuleEvaluator.Matches(rule, context));
        Assert.Empty(RuleEvaluator.Evaluate(new[] { rule }, context));
    }

    [Fact]
    public void SortsActiveRulesByPriority()
    {
        var rules = new[]
        {
            new AdaptiveRule { Id = "low", Priority = 100, Conditions = new RuleConditions() },
            new AdaptiveRule { Id = "high", Priority = 800, Conditions = new RuleConditions() },
            new AdaptiveRule { Id = "off", Enabled = false, Priority = 1000, Conditions = new RuleConditions() },
            new AdaptiveRule { Id = "battery", Priority = 300, Conditions = new RuleConditions { OnBattery = true } }
        };

        var active = RuleEvaluator.Evaluate(rules, Context(onBattery: true));

        Assert.Equal(new[] { "high", "battery", "low" }, active.Select(rule => rule.Id));
    }
}
