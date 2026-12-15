namespace Lighter.Models;

public sealed class AmbientCurve
{
    public int MinPercent { get; set; } = 20;
    public int MaxPercent { get; set; } = 90;
    public double Response { get; set; } = 1.0;

    public AmbientCurve Clone() => new()
    {
        MinPercent = MinPercent,
        MaxPercent = MaxPercent,
        Response = Response
    };
}
