namespace Lighter.Models;

public enum BrightnessBackend
{
    Ddc,
    Wmi
}

public sealed class MonitorDevice
{
    public IntPtr Handle { get; init; }
    public string DeviceName { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string HardwareId { get; init; } = string.Empty;
    public int Width { get; init; }
    public int Height { get; init; }
    public int Left { get; init; }
    public int Top { get; init; }
    public bool IsPrimary { get; init; }
    public int Number { get; set; }

    public BrightnessBackend Backend { get; set; } = BrightnessBackend.Ddc;
    public string? WmiInstance { get; set; }
    public string Diagnostics { get; set; } = string.Empty;
    public bool Supported { get; set; }
    public int Minimum { get; set; }
    public int Maximum { get; set; }
    public int Percent { get; set; }

    public bool SupportsContrast { get; set; }
    public int Contrast { get; set; }
    public int ContrastMaximum { get; set; }

    public bool SupportsColorPreset { get; set; }
    public int ColorPreset { get; set; }
    public int ColorPresetMaximum { get; set; }

    public bool SupportsInputSource { get; set; }
    public int InputSource { get; set; }
    public int InputSourceMaximum { get; set; }

    public bool SupportsRgbGain { get; set; }
    public int RgbGainMaximum { get; set; }

    public bool SupportsVolume { get; set; }
    public int Volume { get; set; }
    public int VolumeMaximum { get; set; }

    public bool SupportsPowerMode { get; set; }
    public int PowerMode { get; set; }

    public int ProbeMilliseconds { get; set; }
    public int DdcDelayMs { get; set; } = 40;
    public int DdcRetries { get; set; } = 3;
    public int SafeMinPercent { get; set; }
    public int SafeMaxPercent { get; set; } = 100;
    public string CompatibilityName { get; set; } = string.Empty;
    public string CompatibilityModel { get; set; } = string.Empty;
    public string CompatibilityFirmware { get; set; } = string.Empty;
    public string CompatibilityConnection { get; set; } = string.Empty;
    public string CompatibilitySource { get; set; } = string.Empty;
    public bool CompatibilityVerified { get; set; }
    public List<string> CompatibilityQuirks { get; set; } = new();
    public List<string> CompatibilityTestResults { get; set; } = new();
    public Dictionary<string, int> InputSourceMap { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public bool HdrEnabled { get; set; }
    public bool TenBit { get; set; }
    public bool SupportsSdrWhiteLevel { get; set; }
    public uint SdrWhiteLevel { get; set; }
}
