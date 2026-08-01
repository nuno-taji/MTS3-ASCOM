using MTS3.Core.Protocol;

namespace MTS3.Core.Safety;

public static class SlewTargetMatch
{
    public static bool IsMatch(
        double currentRightAscensionHours,
        double currentDeclinationDegrees,
        double targetRightAscensionHours,
        double targetDeclinationDegrees)
    {
        string currentRightAscensionCoordinate =
            CoordinateFormatter.FormatRightAscension(
                currentRightAscensionHours);

        string currentDeclinationCoordinate =
            CoordinateFormatter.FormatDeclination(
                currentDeclinationDegrees);

        string targetRightAscensionCoordinate =
            CoordinateFormatter.FormatRightAscension(
                targetRightAscensionHours);

        string targetDeclinationCoordinate =
            CoordinateFormatter.FormatDeclination(
                targetDeclinationDegrees);

        return
            string.Equals(
                currentRightAscensionCoordinate,
                targetRightAscensionCoordinate,
                StringComparison.Ordinal) &&
            string.Equals(
                currentDeclinationCoordinate,
                targetDeclinationCoordinate,
                StringComparison.Ordinal);
    }

    public static bool IsWithinTolerance(
        double currentRightAscensionHours,
        double currentDeclinationDegrees,
        double targetRightAscensionHours,
        double targetDeclinationDegrees,
        double rightAscensionToleranceSecondsOfTime,
        double declinationToleranceArcseconds)
    {
        double rightAscensionDifferenceHours =
            Math.Abs(
                currentRightAscensionHours -
                targetRightAscensionHours);

        // Use the shorter distance across the 0 / 24 hour boundary.
        if (rightAscensionDifferenceHours > 12.0)
        {
            rightAscensionDifferenceHours =
                24.0 - rightAscensionDifferenceHours;
        }

        double rightAscensionDifferenceSecondsOfTime =
            rightAscensionDifferenceHours *
            3600.0;

        double declinationDifferenceArcseconds =
            Math.Abs(
                currentDeclinationDegrees -
                targetDeclinationDegrees) *
            3600.0;

        const double comparisonEpsilon = 1e-9;

        return
            rightAscensionDifferenceSecondsOfTime <=
                rightAscensionToleranceSecondsOfTime +
                comparisonEpsilon &&
            declinationDifferenceArcseconds <=
                declinationToleranceArcseconds +
                comparisonEpsilon;
    }
}
