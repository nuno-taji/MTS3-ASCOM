namespace MTS3.Core.Safety;

public static class SlewPositionChange
{
    public static bool HasChanged(
        double currentRightAscensionHours,
        double currentDeclinationDegrees,
        double previousRightAscensionHours,
        double previousDeclinationDegrees,
        double rightAscensionResolutionArcseconds,
        double declinationResolutionArcseconds)
    {
        double rightAscensionDifferenceHours =
            Math.Abs(
                currentRightAscensionHours -
                previousRightAscensionHours);

        // Use the shorter distance across the 0 / 24 hour boundary.
        if (rightAscensionDifferenceHours > 12.0)
        {
            rightAscensionDifferenceHours =
                24.0 - rightAscensionDifferenceHours;
        }

        double rightAscensionDifferenceArcseconds =
            rightAscensionDifferenceHours *
            15.0 *
            3600.0;

        double declinationDifferenceArcseconds =
            Math.Abs(
                currentDeclinationDegrees -
                previousDeclinationDegrees) *
            3600.0;

        return
            rightAscensionDifferenceArcseconds >=
                rightAscensionResolutionArcseconds ||
            declinationDifferenceArcseconds >=
                declinationResolutionArcseconds;
    }
}