using System.Management;

namespace Lighter.Services;

internal sealed record WmiBrightnessState(string InstanceName, int Percent);

internal sealed class WmiBrightnessService
{
    private static readonly ManagementScope Scope = new(@"\\.\root\wmi");

    public bool TryRead(out WmiBrightnessState? state)
    {
        state = null;

        try
        {
            using var searcher = new ManagementObjectSearcher(
                Scope,
                new ObjectQuery("SELECT InstanceName, CurrentBrightness, Active FROM WmiMonitorBrightness"));

            using var results = searcher.Get();
            foreach (ManagementBaseObject item in results)
            {
                using var monitor = (ManagementObject)item;
                if (monitor["Active"] is bool active && !active)
                {
                    continue;
                }

                if (monitor["InstanceName"] is not string instanceName
                    || monitor["CurrentBrightness"] is not byte current)
                {
                    continue;
                }

                state = new WmiBrightnessState(instanceName, current);
                return true;
            }
        }
        catch
        {
            state = null;
        }

        return state is not null;
    }

    public bool Set(string instanceName, int percent)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(
                Scope,
                new ObjectQuery("SELECT * FROM WmiMonitorBrightnessMethods"));

            using var results = searcher.Get();
            foreach (ManagementBaseObject item in results)
            {
                using var monitor = (ManagementObject)item;
                if (!string.Equals(monitor["InstanceName"] as string, instanceName, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                using var parameters = monitor.GetMethodParameters("WmiSetBrightness");
                parameters["Timeout"] = (uint)1;
                parameters["Brightness"] = (byte)Math.Clamp(percent, 0, 100);
                monitor.InvokeMethod("WmiSetBrightness", parameters, null);
                return true;
            }
        }
        catch
        {
            return false;
        }

        return false;
    }
}
