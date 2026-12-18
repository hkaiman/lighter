using System.Runtime.InteropServices;

namespace Lighter.Services;

public sealed record DisplayColorState(bool HdrEnabled, bool TenBit);

public enum HdrBrightnessPath
{
    Hardware,
    HdrSdrWhiteLevel,
    SoftwareOverlay,
    UnsupportedHdr
}

public static class DisplayColorProbe
{
    private const uint QdcOnlyActivePaths = 2;
    private const int GetSourceName = 1;
    private const int GetAdvancedColorInfo = 9;
    private const int GetSdrWhiteLevel = 11;
    private const int SetSdrWhiteLevel = 12;

    public static DisplayColorState? QueryFor(string? gdiDeviceName)
    {
        if (string.IsNullOrWhiteSpace(gdiDeviceName))
        {
            return null;
        }

        try
        {
            var target = QueryTargets().FirstOrDefault(entry =>
                string.Equals(entry.GdiName, gdiDeviceName, StringComparison.OrdinalIgnoreCase));
            return target?.State;
        }
        catch
        {
            return null;
        }
    }

    public static IReadOnlyDictionary<string, DisplayColorState> QueryAll()
    {
        var result = new Dictionary<string, DisplayColorState>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var entry in QueryTargets())
            {
                result[entry.GdiName] = entry.State;
            }
        }
        catch
        {
            // display configuration probing is best-effort
        }

        return result;
    }

    public static bool TryGetSdrWhiteLevel(string? gdiDeviceName, out uint whiteLevel)
    {
        whiteLevel = 0;
        if (string.IsNullOrWhiteSpace(gdiDeviceName))
        {
            return false;
        }

        try
        {
            var target = QueryTargets().FirstOrDefault(entry =>
                string.Equals(entry.GdiName, gdiDeviceName, StringComparison.OrdinalIgnoreCase));
            if (target is null)
            {
                return false;
            }

            var info = new SdrWhiteLevelInfo
            {
                Header = new Header
                {
                    Type = GetSdrWhiteLevel,
                    Size = (uint)Marshal.SizeOf<SdrWhiteLevelInfo>(),
                    AdapterId = target.AdapterId,
                    Id = target.TargetId
                }
            };

            if (DisplayConfigGetDeviceInfo(ref info) != 0)
            {
                return false;
            }

            whiteLevel = info.SdrWhiteLevel;
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static bool TrySetSdrWhiteLevel(string? gdiDeviceName, uint whiteLevel)
    {
        if (string.IsNullOrWhiteSpace(gdiDeviceName))
        {
            return false;
        }

        try
        {
            var target = QueryTargets().FirstOrDefault(entry =>
                string.Equals(entry.GdiName, gdiDeviceName, StringComparison.OrdinalIgnoreCase));
            if (target is null)
            {
                return false;
            }

            var info = new SdrWhiteLevelInfo
            {
                Header = new Header
                {
                    Type = SetSdrWhiteLevel,
                    Size = (uint)Marshal.SizeOf<SdrWhiteLevelInfo>(),
                    AdapterId = target.AdapterId,
                    Id = target.TargetId
                },
                SdrWhiteLevel = whiteLevel
            };

            return DisplayConfigSetDeviceInfo(ref info) == 0;
        }
        catch
        {
            return false;
        }
    }

    private static List<TargetEntry> QueryTargets()
    {
        var result = new List<TargetEntry>();
        if (GetDisplayConfigBufferSizes(QdcOnlyActivePaths, out var pathCount, out var modeCount) != 0
            || pathCount == 0)
        {
            return result;
        }

        var paths = new PathInfo[pathCount];
        var modes = new ModeInfo[modeCount > 0 ? modeCount : 1];
        if (QueryDisplayConfig(QdcOnlyActivePaths, ref pathCount, paths, ref modeCount, modes, IntPtr.Zero) != 0)
        {
            return result;
        }

        for (var i = 0; i < pathCount; i++)
        {
            var path = paths[i];
            var sourceName = new SourceDeviceName
            {
                Header = new Header
                {
                    Type = GetSourceName,
                    Size = (uint)Marshal.SizeOf<SourceDeviceName>(),
                    AdapterId = path.Source.AdapterId,
                    Id = path.Source.Id
                }
            };

            if (DisplayConfigGetDeviceInfo(ref sourceName) != 0)
            {
                continue;
            }

            var name = sourceName.ViewGdiDeviceName?.TrimEnd('\0');
            if (string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            var advanced = new AdvancedColorInfo
            {
                Header = new Header
                {
                    Type = GetAdvancedColorInfo,
                    Size = (uint)Marshal.SizeOf<AdvancedColorInfo>(),
                    AdapterId = path.Target.AdapterId,
                    Id = path.Target.Id
                }
            };

            if (DisplayConfigGetDeviceInfo(ref advanced) != 0)
            {
                continue;
            }

            var hdr = ((advanced.Value >> 1) & 1) == 1;
            var tenBit = advanced.BitsPerColorChannel >= 10;
            result.Add(new TargetEntry(name, path.Target.AdapterId, path.Target.Id, new DisplayColorState(hdr, tenBit)));
        }

        return result;
    }

    private sealed record TargetEntry(string GdiName, Luid AdapterId, uint TargetId, DisplayColorState State);

    [StructLayout(LayoutKind.Sequential)]
    private struct Luid
    {
        public uint LowPart;
        public int HighPart;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rational
    {
        public uint Numerator;
        public uint Denominator;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SourceInfo
    {
        public Luid AdapterId;
        public uint Id;
        public uint ModeInfoIdx;
        public uint StatusFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TargetInfo
    {
        public Luid AdapterId;
        public uint Id;
        public uint ModeInfoIdx;
        public uint OutputTechnology;
        public uint Rotation;
        public uint Scaling;
        public Rational RefreshRate;
        public uint ScanLineOrdering;
        public int TargetAvailable;
        public uint StatusFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PathInfo
    {
        public SourceInfo Source;
        public TargetInfo Target;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Explicit, Size = 128)]
    private struct ModeInfo
    {
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Header
    {
        public int Type;
        public uint Size;
        public Luid AdapterId;
        public uint Id;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SourceDeviceName
    {
        public Header Header;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string ViewGdiDeviceName;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AdvancedColorInfo
    {
        public Header Header;
        public uint Value;
        public uint ColorEncoding;
        public uint BitsPerColorChannel;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SdrWhiteLevelInfo
    {
        public Header Header;
        public uint SdrWhiteLevel;
    }

    [DllImport("user32.dll")]
    private static extern int GetDisplayConfigBufferSizes(uint flags, out uint numPathArrayElements, out uint numModeInfoArrayElements);

    [DllImport("user32.dll")]
    private static extern int QueryDisplayConfig(
        uint flags,
        ref uint numPathArrayElements,
        [Out] PathInfo[] pathInfoArray,
        ref uint numModeInfoArrayElements,
        [Out] ModeInfo[] modeInfoArray,
        IntPtr currentTopologyId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int DisplayConfigGetDeviceInfo(ref SourceDeviceName deviceName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int DisplayConfigGetDeviceInfo(ref AdvancedColorInfo colorInfo);

    [DllImport("user32.dll")]
    private static extern int DisplayConfigGetDeviceInfo(ref SdrWhiteLevelInfo whiteLevelInfo);

    [DllImport("user32.dll")]
    private static extern int DisplayConfigSetDeviceInfo(ref SdrWhiteLevelInfo whiteLevelInfo);
}
