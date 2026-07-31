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
}
