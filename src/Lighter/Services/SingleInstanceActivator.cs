using System.Threading;

namespace Lighter.Services;

internal static class SingleInstanceActivator
{
    public static void Activate()
    {
        for (var attempt = 0; attempt < 20; attempt++)
        {
            var window = NativeMethods.FindWindow(null, "Lighter");
            if (window != IntPtr.Zero)
            {
                NativeMethods.ShowWindow(window, 9);
                NativeMethods.SetForegroundWindow(window);
                return;
            }

            Thread.Sleep(150);
        }
    }
}
