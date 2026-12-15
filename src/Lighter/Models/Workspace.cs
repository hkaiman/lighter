namespace Lighter.Models;

public sealed class Workspace
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public string TopologySignature { get; set; } = string.Empty;
    public Dictionary<string, DisplayTarget> Targets { get; set; } = new();
    public Dictionary<string, string> LinkGroupByMonitor { get; set; } = new();

    public Workspace Clone() => new()
    {
        Id = Id,
        Name = Name,
        TopologySignature = TopologySignature,
        Targets = Targets.ToDictionary(pair => pair.Key, pair => pair.Value.Clone(), StringComparer.OrdinalIgnoreCase),
        LinkGroupByMonitor = new Dictionary<string, string>(LinkGroupByMonitor, StringComparer.OrdinalIgnoreCase)
    };
}
