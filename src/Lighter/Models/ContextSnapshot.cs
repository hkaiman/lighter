namespace Lighter.Models;

public sealed record ContextSnapshot(
    DateTime Timestamp,
    string? ForegroundProcess,
    bool IsFullscreen,
    bool OnBattery,
    int? BatteryPercent,
    TimeSpan IdleTime,
    TimeSpan LocalTime,
    string TopologySignature,
    bool IsLocked = false,
    bool IsDisplayOff = false);
