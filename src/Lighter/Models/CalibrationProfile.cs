namespace Lighter.Models;

public sealed class CalibrationTarget
{
    public int Kelvin { get; set; } = 6500;
    public double Gamma { get; set; } = 1.0;
    public int? Contrast { get; set; }
    public int? Brightness { get; set; }

    public bool IsNeutral => Kelvin >= 6500 && Math.Abs(Gamma - 1.0) < 0.001 && !Contrast.HasValue;

    public CalibrationTarget Clone() => new()
    {
        Kelvin = Kelvin,
        Gamma = Gamma,
        Contrast = Contrast,
        Brightness = Brightness
    };
}

public sealed class CalibrationProfile
{
    public string Name { get; set; } = "Calibration";
    public Dictionary<string, CalibrationTarget> Targets { get; set; } = new();

    public CalibrationProfile Clone() => new()
    {
        Name = Name,
        Targets = Targets.ToDictionary(pair => pair.Key, pair => pair.Value.Clone(), StringComparer.OrdinalIgnoreCase)
    };
}
