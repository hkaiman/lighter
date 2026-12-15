namespace Lighter.Services;

public static class DisplayPowerState
{
    public static bool IsOff { get; private set; }

    public static void SetDisplayOff(bool off) => IsOff = off;
}
