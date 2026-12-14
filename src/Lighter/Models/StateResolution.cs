namespace Lighter.Models;

public sealed class ResolvedDisplay
{
    public string MonitorKey { get; init; } = string.Empty;
    public DisplayTarget Target { get; } = new();
    public List<string> AppliedRuleIds { get; } = new();
    public string? BrightnessRule { get; set; }
}

public sealed class StateResolutionResult
{
    public IReadOnlyList<ResolvedDisplay> Displays { get; init; } = Array.Empty<ResolvedDisplay>();
    public IReadOnlyList<string> ActiveRuleIds { get; init; } = Array.Empty<string>();
    public bool ManualOverride { get; init; }
}
