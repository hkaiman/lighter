using Lighter.Models;
using Lighter.Services;

namespace Lighter.Tests;

public sealed class Phase10ReliabilityTests
{
    [Fact]
    public void PriorityBandsAreStrictlyOrdered()
    {
        var bands = new[]
        {
            RulePriority.Manual,
            RulePriority.Application,
            RulePriority.Workspace,
            RulePriority.Temporary,
            RulePriority.Schedule,
            RulePriority.Battery,
            RulePriority.Idle,
            RulePriority.Ambient,
            RulePriority.Base
        };

        for (var i = 1; i < bands.Length; i++)
        {
            Assert.True(bands[i - 1] > bands[i]);
        }
    }

    [Fact]
    public void AppBeatsWorkspaceBeatsAmbientAndFallsBackWhenRemoved()
    {
        var profiles = new Dictionary<string, AdaptiveProfile>
        {
            ["App"] = new() { Name = "App", Targets = new() { ["*"] = new DisplayTarget { Brightness = 90, Warmth = 10 } } },
            ["Work"] = new() { Name = "Work", Targets = new() { ["*"] = new DisplayTarget { Brightness = 60, Warmth = 20 } } },
            ["Ambient"] = new() { Name = "Ambient", Targets = new() { ["*"] = new DisplayTarget { Brightness = 20, Warmth = 30 } } }
        };
        var app = new AdaptiveRule { Id = "app", Priority = RulePriority.Application, ProfileName = "App" };
        var workspace = new AdaptiveRule { Id = "workspace", Priority = RulePriority.Workspace, ProfileName = "Work" };
        var ambient = new AdaptiveRule { Id = "ambient", Priority = RulePriority.Ambient, ProfileName = "Ambient" };

        var all = StateResolver.Resolve(new[] { ambient, workspace, app }, profiles, new[] { "monitor" });
        Assert.Equal(90, all.Displays[0].Target.Brightness);
        Assert.Equal(10, all.Displays[0].Target.Warmth);
        Assert.Equal(new[] { "app", "workspace", "ambient" }, all.Displays[0].AppliedRuleIds);

        var noApp = StateResolver.Resolve(new[] { ambient, workspace }, profiles, new[] { "monitor" });
        Assert.Equal(60, noApp.Displays[0].Target.Brightness);

        var onlyAmbient = StateResolver.Resolve(new[] { ambient }, profiles, new[] { "monitor" });
        Assert.Equal(20, onlyAmbient.Displays[0].Target.Brightness);
    }

    [Fact]
    public void ManualOverrideAndPausedContextsWin()
    {
        var profiles = new Dictionary<string, AdaptiveProfile>
        {
            ["App"] = new() { Name = "App", Targets = new() { ["*"] = new DisplayTarget { Brightness = 90 } } }
        };
        var app = new AdaptiveRule { Id = "app", Priority = RulePriority.Application, ProfileName = "App" };

        var manual = StateResolver.Resolve(new[] { app }, profiles, new[] { "monitor" }, manualBrightness: 42);
        Assert.Equal(42, manual.Displays[0].Target.Brightness);
        Assert.Equal("manual", manual.Displays[0].BrightnessRule);
        Assert.True(manual.ManualOverride);

        var locked = new ContextSnapshot(DateTime.Now, "Code", false, false, 100, TimeSpan.Zero, TimeSpan.FromHours(21), "A", IsLocked: true);
        var displayOff = locked with { IsLocked = false, IsDisplayOff = true };
        Assert.Empty(RuleEvaluator.Evaluate(new[] { app }, locked));
        Assert.Empty(RuleEvaluator.Evaluate(new[] { app }, displayOff));
    }

    [Fact]
    public void KpiTrackerReportsStartupAndMemory()
    {
        KpiTracker.MarkStartup();
        KpiTracker.MarkInteractive();
        KpiTracker.SampleCpu();
        var snapshot = KpiTracker.Snapshot();

        Assert.True(snapshot.Startup.HasValue);
        Assert.True(snapshot.WorkingSetMb > 0);
        Assert.InRange(snapshot.IdleCpuPercent, 0, 100);
    }
}
