using System.Text.Json;
using Lighter.Models;

namespace Lighter.Services;

public interface IHardwareValidationTarget
{
    string HardwareId { get; }
    string Name { get; }
    bool Supported { get; }
    int Brightness { get; }
    int Contrast { get; }
    int Volume { get; }
    bool SupportsContrast { get; }
    bool SupportsVolume { get; }
    bool SetBrightness(int percent);
    bool SetContrast(int percent);
    bool SetVolume(int percent);
    MonitorDevice Snapshot();
}

public sealed class SimulatedDisplay : IHardwareValidationTarget
{
    public string HardwareId { get; set; } = "SIM-0001";
    public string Name { get; set; } = "Simulated monitor";
    public bool Supported { get; set; } = true;
    public BrightnessBackend Backend { get; set; } = BrightnessBackend.Ddc;
    public bool SupportsContrast { get; set; } = true;
    public bool SupportsVolume { get; set; } = true;
    public bool SupportsColorPreset { get; set; } = true;
    public bool SupportsInputSource { get; set; } = true;
    public bool SupportsPowerMode { get; set; } = true;
    public bool SupportsRgbGain { get; set; } = true;
    public int RgbGainMaximum { get; set; } = 100;
    public bool HdrEnabled { get; set; }
    public bool SupportsSdrWhiteLevel { get; set; }
    public bool TenBit { get; set; }
    public int ProbeMilliseconds { get; set; } = 5;
    public int DdcDelayMs { get; set; } = 40;
    public int DdcRetries { get; set; } = 3;
    public int SafeMinPercent { get; set; }
    public int SafeMaxPercent { get; set; } = 100;
    public int FailNextWrites { get; set; }
    public int WriteDelayMs { get; set; }
    public bool Disconnected { get; private set; }
    public int WriteCount { get; private set; }
    public int Failures { get; private set; }

    public int Brightness { get; private set; } = 50;
    public int Contrast { get; private set; } = 50;
    public int Volume { get; private set; } = 50;

    public void Disconnect() => Disconnected = true;

    public void Reconnect() => Disconnected = false;

    public bool SetBrightness(int percent) => Write(DisplaySetting.Brightness, percent);
    public bool SetContrast(int percent) => SupportsContrast && Write(DisplaySetting.Contrast, percent);
    public bool SetVolume(int percent) => SupportsVolume && Write(DisplaySetting.Volume, percent);

    private bool Write(DisplaySetting setting, int value)
    {
        if (!Supported || Disconnected)
        {
            return false;
        }

        WriteCount++;
        if (FailNextWrites > 0)
        {
            FailNextWrites--;
            Failures++;
            return false;
        }

        if (WriteDelayMs > 0)
        {
            Thread.Sleep(WriteDelayMs);
        }

        var clamped = Math.Clamp(value, SafeMinPercent, SafeMaxPercent);
        switch (setting)
        {
            case DisplaySetting.Brightness:
                Brightness = clamped;
                break;
            case DisplaySetting.Contrast:
                Contrast = clamped;
                break;
            case DisplaySetting.Volume:
                Volume = clamped;
                break;
        }

        return true;
    }

    private enum DisplaySetting
    {
        Brightness,
        Contrast,
        Volume
    }

    public MonitorDevice Snapshot() => new()
    {
        HardwareId = HardwareId,
        Description = Name,
        CompatibilityName = Name,
        CompatibilityModel = Name,
        Supported = Supported,
        Backend = Backend,
        SupportsContrast = SupportsContrast,
        SupportsVolume = SupportsVolume,
        SupportsColorPreset = SupportsColorPreset,
        SupportsInputSource = SupportsInputSource,
        SupportsPowerMode = SupportsPowerMode,
        SupportsRgbGain = SupportsRgbGain,
        RgbGainMaximum = RgbGainMaximum,
        HdrEnabled = HdrEnabled,
        SupportsSdrWhiteLevel = SupportsSdrWhiteLevel,
        TenBit = TenBit,
        ProbeMilliseconds = ProbeMilliseconds,
        DdcDelayMs = DdcDelayMs,
        DdcRetries = DdcRetries,
        SafeMinPercent = SafeMinPercent,
        SafeMaxPercent = SafeMaxPercent,
        Percent = Brightness,
        Contrast = Contrast,
        Volume = Volume
    };
}

public sealed record HardwareTestResult(string Test, string Result, string Detail);

public sealed class HardwareTargetReport
{
    public string HardwareId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool Supported { get; set; }
    public bool HdrEnabled { get; set; }
    public bool TenBit { get; set; }
    public int WriteCount { get; set; }
    public int Failures { get; set; }
    public int RetriesUsed { get; set; }
    public List<HardwareTestResult> Tests { get; set; } = new();
    public MonitorCompatibilityEntry? Compatibility { get; set; }
}

public sealed class HardwareValidationReport
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };

    public DateTimeOffset TimestampUtc { get; set; } = DateTimeOffset.UtcNow;
    public string AppVersion { get; set; } = string.Empty;
    public long DurationMs { get; set; }
    public List<HardwareTargetReport> Targets { get; set; } = new();

    public int Passed => Targets.Sum(target => target.Tests.Count(test => test.Result == "PASS"));
    public int Failed => Targets.Sum(target => target.Tests.Count(test => test.Result == "FAIL"));
    public int Skipped => Targets.Sum(target => target.Tests.Count(test => test.Result == "SKIP"));

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    public static HardwareValidationReport? Parse(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<HardwareValidationReport>(json, JsonOptions);
        }
        catch
        {
            return null;
        }
    }

    public string ToMarkdown()
    {
        var lines = new List<string>
        {
            $"# Lighter hardware validation report",
            "",
            $"- Timestamp (UTC): {TimestampUtc:O}",
            $"- App version: {AppVersion}",
            $"- Duration: {DurationMs} ms",
            $"- Results: {Passed} passed, {Failed} failed, {Skipped} skipped",
            "",
            "| Hardware ID | Name | Supported | HDR | 10-bit | Writes | Retries | Failures |",
            "|---|---|---|---|---|---|---|---|"
        };

        foreach (var target in Targets)
        {
            lines.Add($"| {target.HardwareId} | {target.Name} | {target.Supported} | {target.HdrEnabled} | {target.TenBit} | {target.WriteCount} | {target.RetriesUsed} | {target.Failures} |");
        }

        foreach (var target in Targets)
        {
            lines.Add("");
            lines.Add($"## {target.HardwareId} — {target.Name}");
            foreach (var test in target.Tests)
            {
                lines.Add($"- **{test.Test}**: {test.Result} — {test.Detail}");
            }
        }

        return string.Join("\n", lines);
    }
}

public sealed class HardwareValidationOptions
{
    public int RetryAttempts { get; set; } = 3;
    public int SoakIterations { get; set; } = 5;
}

public static class HardwareValidationRunner
{
    public static HardwareValidationReport Run(
        IEnumerable<IHardwareValidationTarget> targets,
        HardwareValidationOptions? options = null)
    {
        options ??= new HardwareValidationOptions();
        var retries = Math.Clamp(options.RetryAttempts, 1, 10);
        var soak = Math.Clamp(options.SoakIterations, 0, 1000);
        var started = DateTime.UtcNow;
        var report = new HardwareValidationReport { AppVersion = UpdateService.CurrentVersion.ToString(3) };

        foreach (var target in targets)
        {
            var targetReport = new HardwareTargetReport
            {
                HardwareId = target.HardwareId,
                Name = target.Name,
                Supported = target.Supported,
                HdrEnabled = target.Snapshot().HdrEnabled,
                TenBit = target.Snapshot().TenBit,
                Compatibility = CompatibilityProbeRunner.Run(target.Snapshot()).Monitor
            };

            var initialBrightness = target.Brightness;
            var initialContrast = target.Contrast;
            var initialVolume = target.Volume;

            if (!target.Supported)
            {
                targetReport.Tests.Add(new HardwareTestResult("brightness", "SKIP", "software fallback only"));
            }
            else
            {
                var (brightnessOk, brightnessRetries) = WriteWithRetry(
                    () => target.SetBrightness(25), retries, targetReport);
                targetReport.Tests.Add(new HardwareTestResult(
                    "brightness",
                    brightnessOk ? "PASS" : "FAIL",
                    brightnessOk ? $"set 25% with {brightnessRetries} retries" : "write failed after retries"));

                var (restoreOk, _) = WriteWithRetry(
                    () => target.SetBrightness(initialBrightness), retries, targetReport);
                var restored = target.Brightness == initialBrightness;
                targetReport.Tests.Add(new HardwareTestResult(
                    "restore",
                    restoreOk && restored ? "PASS" : "FAIL",
                    restored ? $"restored {initialBrightness}%" : $"expected {initialBrightness}%, got {target.Brightness}%"));

                if (target.SupportsContrast)
                {
                    var (ok, _) = WriteWithRetry(() => target.SetContrast(40), retries, targetReport);
                    WriteWithRetry(() => target.SetContrast(initialContrast), retries, targetReport);
                    targetReport.Tests.Add(new HardwareTestResult(
                        "contrast",
                        ok && target.Contrast == initialContrast ? "PASS" : "FAIL",
                        $"set 40% then restored {target.Contrast}%"));
                }
                else
                {
                    targetReport.Tests.Add(new HardwareTestResult("contrast", "SKIP", "not reported"));
                }

                if (target.SupportsVolume)
                {
                    var (ok, _) = WriteWithRetry(() => target.SetVolume(40), retries, targetReport);
                    WriteWithRetry(() => target.SetVolume(initialVolume), retries, targetReport);
                    targetReport.Tests.Add(new HardwareTestResult(
                        "volume",
                        ok && target.Volume == initialVolume ? "PASS" : "FAIL",
                        $"set 40% then restored {target.Volume}%"));
                }
                else
                {
                    targetReport.Tests.Add(new HardwareTestResult("volume", "SKIP", "not reported"));
                }

                var soakFailures = 0;
                for (var i = 0; i < soak; i++)
                {
                    var value = 40 + i % 20;
                    if (!target.SetBrightness(value))
                    {
                        soakFailures++;
                    }
                }

                var soakRestored = target.SetBrightness(initialBrightness) && target.Brightness == initialBrightness;
                targetReport.Tests.Add(new HardwareTestResult(
                    "soak",
                    soakFailures == 0 && soakRestored ? "PASS" : "FAIL",
                    $"{soak} writes, {soakFailures} failures, restored={soakRestored}"));
            }

            if (target is SimulatedDisplay simulated)
            {
                targetReport.WriteCount = simulated.WriteCount;
                targetReport.Failures = simulated.Failures;
            }

            report.Targets.Add(targetReport);
        }

        report.DurationMs = (long)(DateTime.UtcNow - started).TotalMilliseconds;
        return report;
    }

    private static (bool Ok, int Retries) WriteWithRetry(Func<bool> write, int maxAttempts, HardwareTargetReport targetReport)
    {
        var retries = 0;
        for (var attempt = 0; attempt < maxAttempts; attempt++)
        {
            if (write())
            {
                return (true, retries);
            }

            retries++;
            targetReport.RetriesUsed++;
        }

        return (false, retries);
    }
}
