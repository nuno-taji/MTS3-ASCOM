using System.Globalization;

namespace MTS3.Core.Protocol;

public static class CoordinateFormatter
{
    private const int SecondsPerMinute = 60;
    private const int SecondsPerHour = 3600;
    private const int SecondsPerDay = 24 * SecondsPerHour;

    public static string FormatRightAscension(double hours)
    {
        if (!IsFinite(hours) || hours is < 0.0 or >= 24.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(hours),
                hours,
                "赤経は0以上24未満の時間で指定してください。");
        }

        int totalSeconds = checked(
            (int)Math.Round(
                hours * SecondsPerHour,
                MidpointRounding.AwayFromZero));

        totalSeconds %= SecondsPerDay;

        int formattedHours = totalSeconds / SecondsPerHour;
        int remainingSeconds = totalSeconds % SecondsPerHour;
        int minutes = remainingSeconds / SecondsPerMinute;
        int seconds = remainingSeconds % SecondsPerMinute;

        return string.Format(
            CultureInfo.InvariantCulture,
            "{0:00}:{1:00}:{2:00}",
            formattedHours,
            minutes,
            seconds);
    }

    public static string FormatDeclination(double degrees)
    {
        if (!IsFinite(degrees) || degrees is < -90.0 or > 90.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(degrees),
                degrees,
                "赤緯は-90度以上+90度以下で指定してください。");
        }

        char sign = degrees < 0.0 ? '-' : '+';
        double absoluteDegrees = Math.Abs(degrees);

        int totalArcSeconds = checked(
            (int)Math.Round(
                absoluteDegrees * SecondsPerHour,
                MidpointRounding.AwayFromZero));

        int maximumArcSeconds = 90 * SecondsPerHour;

        if (totalArcSeconds > maximumArcSeconds)
        {
            totalArcSeconds = maximumArcSeconds;
        }

        int formattedDegrees = totalArcSeconds / SecondsPerHour;
        int remainingArcSeconds = totalArcSeconds % SecondsPerHour;
        int arcMinutes = remainingArcSeconds / SecondsPerMinute;
        int arcSeconds = remainingArcSeconds % SecondsPerMinute;

        return string.Format(
            CultureInfo.InvariantCulture,
            "{0}{1:00}*{2:00}:{3:00}",
            sign,
            formattedDegrees,
            arcMinutes,
            arcSeconds);
    }

    private static bool IsFinite(double value)
    {
        return !double.IsNaN(value)
            && !double.IsInfinity(value);
    }
}