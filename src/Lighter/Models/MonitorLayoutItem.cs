namespace Lighter.Models;

public sealed class MonitorLayoutItem
{
    public string Label { get; init; } = string.Empty;
    public double X { get; init; }
    public double Y { get; init; }
    public double Width { get; init; }
    public double Height { get; init; }
    public bool IsPrimary { get; init; }
}
