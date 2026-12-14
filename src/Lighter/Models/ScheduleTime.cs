using System.Globalization;

namespace Lighter.Models;

public static class ScheduleTime
{
    private static readonly string[] Formats =
    {
        @"h\:mm",
        @"hh\:mm",
        @"h\:mm\:ss",
        @"hh\:mm\:ss"
    };

    public static bool TryParse(string? text, out TimeSpan time)
        => TimeSpan.TryParseExact(text?.Trim(), Formats, CultureInfo.InvariantCulture, out time)
           && time >= TimeSpan.Zero
           && time < TimeSpan.FromDays(1);

    public static bool IsActive(TimeSpan now, TimeSpan start, TimeSpan end)
        => start <= end
            ? now >= start && now < end
            : now >= start || now < end;
}
