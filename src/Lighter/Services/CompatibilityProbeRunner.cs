using System.Text.Json;
using Lighter.Models;

namespace Lighter.Services;

public sealed class CompatibilityTestResult
{
    public string Test { get; set; } = string.Empty;
    public string Result { get; set; } = "SKIP";
    public string Detail { get; set; } = string.Empty;
}

public sealed class CompatibilitySubmission
{
    public MonitorCompatibilityEntry Monitor { get; set; } = new();
    public List<CompatibilityTestResult> Tests { get; set; } = new();
}

public static class CompatibilityProbeRunner
{
    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    public static CompatibilitySubmission Run(MonitorDevice device)
    {
        var tests = new List<CompatibilityTestResult>
        {
            new()
            {
                Test = "brightness",
                Result = device.Supported ? "PASS" : "SKIP",
                Detail = device.Supported ? device.Backend.ToString() : "software fallback only"
            },
            new()
            {
                Test = "ddc_probe",
                Result = device.Supported && device.Backend == BrightnessBackend.Ddc ? "PASS" : "SKIP",
                Detail = $"{device.ProbeMilliseconds} ms"
            },
            new()
            {
                Test = "contrast",
                Result = device.SupportsContrast ? "PASS" : "SKIP",
                Detail = device.SupportsContrast ? "supported" : "not reported"
            },
            new()
            {
                Test = "color_preset",
                Result = device.SupportsColorPreset ? "PASS" : "SKIP",
                Detail = device.SupportsColorPreset ? "supported" : "not reported"
            },
            new()
            {
                Test = "input_source",
                Result = device.SupportsInputSource ? "PASS" : "SKIP",
                Detail = device.InputSourceMap.Count > 0
                    ? string.Join(", ", device.InputSourceMap.Select(pair => $"{pair.Key}={pair.Value}"))
                    : "supported/current only"
            },
            new()
            {
                Test = "volume",
                Result = device.SupportsVolume ? "PASS" : "SKIP",
                Detail = device.SupportsVolume ? "supported" : "not reported"
            },
            new()
            {
                Test = "power_mode",
                Result = device.SupportsPowerMode ? "PASS" : "SKIP",
                Detail = device.SupportsPowerMode ? "supported; confirmation required" : "not reported"
            },
            new()
            {
                Test = "rgb_gain",
                Result = device.SupportsRgbGain ? "PASS" : "SKIP",
                Detail = device.SupportsRgbGain ? $"max {device.RgbGainMaximum}" : "gamma fallback"
            },
            new()
            {
                Test = "hdr",
                Result = device.HdrEnabled ? "PASS" : "SKIP",
                Detail = device.HdrEnabled
                    ? (device.SupportsSdrWhiteLevel ? "HDR with SDR white-level control" : "HDR without white-level control")
                    : "SDR mode"
            },
            new()
            {
                Test = "ten_bit",
                Result = device.TenBit ? "PASS" : "SKIP",
                Detail = device.TenBit ? "10-bit desktop mode" : "8-bit desktop mode"
            }
        };

        var vcps = new List<string>();
        if (device.Supported) vcps.Add("0x10");
        if (device.SupportsContrast) vcps.Add("0x12");
        if (device.SupportsColorPreset) vcps.Add("0x14");
        if (device.SupportsInputSource) vcps.Add("0x60");
        if (device.SupportsVolume) vcps.Add("0x62");
        if (device.SupportsPowerMode) vcps.Add("0xD6");
        if (device.SupportsRgbGain)
        {
            vcps.Add("0x16");
            vcps.Add("0x18");
            vcps.Add("0x1A");
        }

        var colorControls = new List<string>();
        if (device.SupportsColorPreset) colorControls.Add("Color preset");
        if (device.SupportsRgbGain) colorControls.Add("RGB gain");
        if (device.HdrEnabled && device.SupportsSdrWhiteLevel) colorControls.Add("HDR SDR white level");
        if (!device.Supported) colorControls.Add("Gamma/software fallback");

        var entry = new MonitorCompatibilityEntry
        {
            HardwareId = string.IsNullOrWhiteSpace(device.HardwareId) ? "UNKNOWN" : device.HardwareId,
            Name = string.IsNullOrWhiteSpace(device.CompatibilityName) ? device.Description : device.CompatibilityName,
            Model = device.CompatibilityModel,
            Firmware = device.CompatibilityFirmware,
            Connection = device.CompatibilityConnection,
            SupportedVcps = vcps,
            ColorControls = colorControls,
            TestResults = tests.Select(test => $"{test.Test}: {test.Result} ({test.Detail})").ToList(),
            SafeMinBrightness = device.SafeMinPercent,
            SafeMaxBrightness = device.SafeMaxPercent,
            DdcDelayMs = device.DdcDelayMs,
            Retries = device.DdcRetries,
            InputSources = new Dictionary<string, int>(device.InputSourceMap, StringComparer.OrdinalIgnoreCase),
            Quirks = device.CompatibilityQuirks.ToList(),
            Source = "community-probe",
            Verified = false
        };

        return new CompatibilitySubmission { Monitor = entry, Tests = tests };
    }

    public static string BuildDatabaseJson(IEnumerable<MonitorDevice> devices)
    {
        var database = new CompatibilityDatabase
        {
            Version = 3,
            Monitors = devices.Select(device => Run(device).Monitor).ToList()
        };

        return JsonSerializer.Serialize(database, WriteOptions);
    }
}
