namespace Lighter.Models;

public sealed class AdaptiveProfile
{
    public string Name { get; set; } = string.Empty;
    public Dictionary<string, DisplayTarget> Targets { get; set; } = new();

    public DisplayTarget? TargetFor(string monitorKey)
    {
        if (Targets.TryGetValue(monitorKey, out var target))
        {
            return target;
        }

        return Targets.TryGetValue("*", out var wildcard) ? wildcard : null;
    }

    public AdaptiveProfile Clone() => new()
    {
        Name = Name,
        Targets = Targets.ToDictionary(pair => pair.Key, pair => pair.Value.Clone(), StringComparer.OrdinalIgnoreCase)
    };
}
