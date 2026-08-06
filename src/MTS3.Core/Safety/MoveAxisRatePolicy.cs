namespace MTS3.Core.Safety;

/// <summary>
/// Defines the single fixed angular rate supported by the MTS-3
/// MoveAxis implementation.
/// </summary>
public static class MoveAxisRatePolicy
{
    /// <summary>
    /// Coordinate-derived nominal LX200 Find speed in degrees per second.
    /// </summary>
    public const double SupportedRateDegreesPerSecond =
        0.135;

    private const double ComparisonToleranceDegreesPerSecond =
        0.000000001;

    /// <summary>
    /// Returns true for a zero-rate stop request or for either sign of the
    /// single supported non-zero MoveAxis rate.
    /// </summary>
    public static bool IsSupported(
        double requestedRate)
    {
        if (double.IsNaN(requestedRate) ||
            double.IsInfinity(requestedRate))
        {
            return false;
        }

        if (requestedRate == 0.0)
        {
            return true;
        }

        double absoluteRateDifference =
            Math.Abs(
                Math.Abs(requestedRate) -
                SupportedRateDegreesPerSecond);

        return
            absoluteRateDifference <=
            ComparisonToleranceDegreesPerSecond;
    }
}