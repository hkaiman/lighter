using Lighter.Models;

namespace Lighter.Services;

public sealed record TopologyMonitor(
    string HardwareId,
    int Left,
    int Top,
    int Width,
    int Height,
    bool IsPrimary);

public static class WorkspaceMatcher
{
    public static string BuildSignature(IEnumerable<TopologyMonitor> monitors)
    {
        var ordered = monitors
            .OrderBy(monitor => monitor.Left)
            .ThenBy(monitor => monitor.Top)
            .ThenBy(monitor => monitor.HardwareId, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (ordered.Count == 0)
        {
            return "none";
        }

        return string.Join("|", ordered.Select(monitor =>
            $"{(monitor.IsPrimary ? "*" : string.Empty)}{monitor.HardwareId}" +
            $"@{monitor.Left},{monitor.Top},{monitor.Width}x{monitor.Height}"));
    }

    public static Workspace? Match(IEnumerable<Workspace> workspaces, string signature)
    {
        if (string.IsNullOrWhiteSpace(signature))
        {
            return null;
        }

        return workspaces.FirstOrDefault(workspace =>
            string.Equals(workspace.TopologySignature, signature, StringComparison.OrdinalIgnoreCase));
    }
}
