using System.Diagnostics;

namespace Lighter.Services;

public sealed record KpiSnapshot(TimeSpan? Startup, double WorkingSetMb, double IdleCpuPercent);

public static class KpiTracker
{
    private static readonly Process CurrentProcess = Process.GetCurrentProcess();
    private static Stopwatch? _startupWatch;
    private static TimeSpan? _startupElapsed;
    private static TimeSpan _lastCpu;
    private static DateTime _lastSampleUtc;
    private static double _idleCpuPercent;

    public static void MarkStartup()
    {
        _startupElapsed = null;
        _startupWatch = Stopwatch.StartNew();
    }

    public static void MarkInteractive()
    {
        if (_startupWatch is null)
        {
            return;
        }

        _startupWatch.Stop();
        _startupElapsed = _startupWatch.Elapsed;
    }

    public static void SampleCpu()
    {
        try
        {
            var cpu = CurrentProcess.TotalProcessorTime;
            var now = DateTime.UtcNow;
            if (_lastSampleUtc != default && now > _lastSampleUtc)
            {
                var elapsedMs = (now - _lastSampleUtc).TotalMilliseconds;
                var cpuMs = (cpu - _lastCpu).TotalMilliseconds;
                if (elapsedMs > 0)
                {
                    _idleCpuPercent = Math.Clamp(cpuMs / (elapsedMs * Environment.ProcessorCount) * 100, 0, 100);
                }
            }

            _lastCpu = cpu;
            _lastSampleUtc = now;
        }
        catch
        {
            // KPI sampling is best-effort
        }
    }

    public static KpiSnapshot Snapshot()
    {
        try
        {
            CurrentProcess.Refresh();
            var workingSetMb = CurrentProcess.WorkingSet64 / (1024.0 * 1024.0);
            return new KpiSnapshot(_startupElapsed, workingSetMb, _idleCpuPercent);
        }
        catch
        {
            return new KpiSnapshot(_startupElapsed, 0, _idleCpuPercent);
        }
    }
}
