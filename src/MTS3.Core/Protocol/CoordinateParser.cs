using System.Globalization;
using System.Text.RegularExpressions;

namespace MTS3.Core.Protocol;

public static class CoordinateParser
{
    private static readonly Regex RightAscensionRegex =
        new Regex(
            @"^(?<hours>\d{2}):(?<minutes>\d{2})(?:(?:\.(?<minuteFraction>\d+))|(?::(?<seconds>\d{2}(?:\.\d+)?)))?$",
            RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex DeclinationRegex =
     new Regex(
         @"^(?<sign>[+-])(?<degrees>\d{2})[*°:](?<minutes>\d{2})(?::(?<seconds>\d{2}(?:\.\d+)?))?$",
         RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static bool IsLongRightAscensionFormat(string value)
    {
        ValidateValue(value, nameof(value));

        ParseRightAscensionHours(value);

        Match match =
            RightAscensionRegex.Match(
                value.Trim());

        if (!match.Success)
        {
            throw new FormatException(
                $"赤経の形式が正しくありません: {value}");
        }

        return match.Groups["seconds"].Success;
    }

    public static double ParseRightAscensionHours(string value)
    {
        ValidateValue(value, nameof(value));

        Match match = RightAscensionRegex.Match(value.Trim());

        if (!match.Success)
        {
            throw new FormatException(
                $"赤経の形式が正しくありません: {value}");
        }

        int hours = ParseInteger(match.Groups["hours"].Value);
        int minutes = ParseInteger(match.Groups["minutes"].Value);

        double seconds = match.Groups["seconds"].Success
            ? ParseDouble(match.Groups["seconds"].Value)
            : 0.0;

        double minuteFraction = match.Groups["minuteFraction"].Success
            ? ParseDouble(
                $"0.{match.Groups["minuteFraction"].Value}")
            : 0.0;

        if (hours is < 0 or > 23)
        {
            throw new FormatException(
                $"赤経の時は0～23である必要があります: {value}");
        }

        if (minutes is < 0 or > 59)
        {
            throw new FormatException(
                $"赤経の分は0～59である必要があります: {value}");
        }

        if (seconds is < 0 or >= 60)
        {
            throw new FormatException(
                $"赤経の秒は0以上60未満である必要があります: {value}");
        }

        return hours
            + (minutes + minuteFraction) / 60.0
            + seconds / 3600.0;
    }

    public static double ParseDeclinationDegrees(string value)
    {
        ValidateValue(value, nameof(value));

        Match match = DeclinationRegex.Match(value.Trim());

        if (!match.Success)
        {
            throw new FormatException(
                $"赤緯の形式が正しくありません: {value}");
        }

        int degrees = ParseInteger(match.Groups["degrees"].Value);
        int minutes = ParseInteger(match.Groups["minutes"].Value);

        double seconds = match.Groups["seconds"].Success
            ? ParseDouble(match.Groups["seconds"].Value)
            : 0.0;

        if (degrees is < 0 or > 90)
        {
            throw new FormatException(
                $"赤緯の度は0～90である必要があります: {value}");
        }

        if (minutes is < 0 or > 59)
        {
            throw new FormatException(
                $"赤緯の分は0～59である必要があります: {value}");
        }

        if (seconds is < 0 or >= 60)
        {
            throw new FormatException(
                $"赤緯の秒は0以上60未満である必要があります: {value}");
        }

        if (degrees == 90 && (minutes != 0 || seconds != 0))
        {
            throw new FormatException(
                $"赤緯90度では分と秒は0である必要があります: {value}");
        }

        double result =
            degrees
            + minutes / 60.0
            + seconds / 3600.0;

        return match.Groups["sign"].Value == "-"
            ? -result
            : result;
    }

    private static void ValidateValue(
        string value,
        string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException(
                "座標文字列を指定してください。",
                parameterName);
        }
    }

    private static int ParseInteger(string value)
    {
        return int.Parse(
            value,
            NumberStyles.None,
            CultureInfo.InvariantCulture);
    }

    private static double ParseDouble(string value)
    {
        return double.Parse(
            value,
            NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture);
    }
}