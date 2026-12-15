namespace Lighter.Models;

public static class RulePriority
{
    public const int Manual = 1000;
    public const int Application = 800;
    public const int Workspace = 600;
    public const int Temporary = 500;
    public const int Schedule = 400;
    public const int Battery = 300;
    public const int Idle = 200;
    public const int Ambient = 100;
    public const int Base = 0;
}

public sealed class RuleConditions
{
    public string? ProcessName { get; set; }
    public bool? Fullscreen { get; set; }
    public bool? OnBattery { get; set; }
    public int? BatteryBelowPercent { get; set; }
    public int? IdleAtLeastMinutes { get; set; }
    public string? StartTime { get; set; }
    public string? EndTime { get; set; }
    public string? TopologySignature { get; set; }

    public RuleConditions Clone() => new()
    {
        ProcessName = ProcessName,
        Fullscreen = Fullscreen,
        OnBattery = OnBattery,
        BatteryBelowPercent = BatteryBelowPercent,
        IdleAtLeastMinutes = IdleAtLeastMinutes,
        StartTime = StartTime,
        EndTime = EndTime,
        TopologySignature = TopologySignature
    };
}

public sealed class AdaptiveRule
{
    public string Id { get; set; } = string.Empty;
    public bool Enabled { get; set; } = true;
    public int Priority { get; set; } = RulePriority.Application;
    public RuleConditions Conditions { get; set; } = new();
    public string ProfileName { get; set; } = string.Empty;
    public int CooldownMs { get; set; } = 2000;

    public AdaptiveRule Clone() => new()
    {
        Id = Id,
        Enabled = Enabled,
        Priority = Priority,
        Conditions = Conditions.Clone(),
        ProfileName = ProfileName,
        CooldownMs = CooldownMs
    };
}
