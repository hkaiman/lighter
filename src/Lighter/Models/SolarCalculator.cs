namespace Lighter.Models;

public static class SolarCalculator
{
    public static bool TryGetSunTimes(
        DateTime date,
        double latitude,
        double longitude,
        out TimeSpan sunriseUtc,
        out TimeSpan sunsetUtc)
    {
        sunriseUtc = default;
        sunsetUtc = default;

        if (double.IsNaN(latitude) || double.IsNaN(longitude)
            || latitude < -89.8 || latitude > 89.8
            || longitude < -180 || longitude > 180)
        {
            return false;
        }

        var dayOfYear = date.DayOfYear;
        var gamma = 2 * Math.PI / 365.0 * (dayOfYear - 1);

        var equationOfTime = 229.18 * (
            0.000075
            + 0.001868 * Math.Cos(gamma)
            - 0.032077 * Math.Sin(gamma)
            - 0.014615 * Math.Cos(2 * gamma)
            - 0.040849 * Math.Sin(2 * gamma));

        var declination = 0.006918
            - 0.399912 * Math.Cos(gamma)
            + 0.070257 * Math.Sin(gamma)
            - 0.006758 * Math.Cos(2 * gamma)
            + 0.000907 * Math.Sin(2 * gamma)
            - 0.002697 * Math.Cos(3 * gamma)
            + 0.00148 * Math.Sin(3 * gamma);

        var latitudeRadians = latitude * Math.PI / 180.0;
        var zenithRadians = 90.833 * Math.PI / 180.0;
        var cosHourAngle = Math.Cos(zenithRadians) / (Math.Cos(latitudeRadians) * Math.Cos(declination))
            - Math.Tan(latitudeRadians) * Math.Tan(declination);

        if (cosHourAngle < -1 || cosHourAngle > 1)
        {
            return false;
        }

        var hourAngle = Math.Acos(cosHourAngle) * 180.0 / Math.PI;

        var sunriseMinutes = 720 - 4 * (longitude + hourAngle) - equationOfTime;
        var sunsetMinutes = 720 - 4 * (longitude - hourAngle) - equationOfTime;

        sunriseUtc = NormalizeMinutes(sunriseMinutes);
        sunsetUtc = NormalizeMinutes(sunsetMinutes);
        return true;
    }

    private static TimeSpan NormalizeMinutes(double minutes)
    {
        var normalized = minutes % 1440;
        if (normalized < 0)
        {
            normalized += 1440;
        }

        return TimeSpan.FromMinutes(normalized);
    }
}
