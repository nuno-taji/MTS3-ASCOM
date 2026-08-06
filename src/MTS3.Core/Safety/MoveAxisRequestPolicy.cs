namespace MTS3.Core.Safety;

public enum MoveAxisAxis
{
    Primary,
    Secondary
}

public enum MoveAxisState
{
    Idle,
    PrimaryPositive,
    PrimaryNegative,
    PrimaryStopping,
    SecondaryPositive,
    SecondaryNegative,
    SecondaryStopping
}

public enum MoveAxisRequestDecision
{
    Start,
    Stop,
    NoOperation,
    Reject
}

public static class MoveAxisRequestPolicy
{
    public static MoveAxisRequestDecision Evaluate(
        MoveAxisState currentState,
        MoveAxisAxis requestedAxis,
        double requestedRate)
    {
        if (double.IsNaN(requestedRate) ||
            double.IsInfinity(requestedRate))
        {
            throw new ArgumentOutOfRangeException(
                nameof(requestedRate),
                "MoveAxis rate must be a finite number.");
        }

        if (requestedRate == 0.0)
        {
            return IsMovingOnAxis(
                    currentState,
                    requestedAxis)
                ? MoveAxisRequestDecision.Stop
                : MoveAxisRequestDecision.NoOperation;
        }

        if (currentState == MoveAxisState.Idle)
        {
            return MoveAxisRequestDecision.Start;
        }

        if (IsSameDirection(
                currentState,
                requestedAxis,
                requestedRate))
        {
            return MoveAxisRequestDecision.NoOperation;
        }

        return MoveAxisRequestDecision.Reject;
    }

    private static bool IsMovingOnAxis(
        MoveAxisState currentState,
        MoveAxisAxis requestedAxis)
    {
        return requestedAxis switch
        {
            MoveAxisAxis.Primary =>
                currentState == MoveAxisState.PrimaryPositive ||
                currentState == MoveAxisState.PrimaryNegative,

            MoveAxisAxis.Secondary =>
                currentState == MoveAxisState.SecondaryPositive ||
                currentState == MoveAxisState.SecondaryNegative,

            _ => throw new ArgumentOutOfRangeException(
                nameof(requestedAxis))
        };
    }

    private static bool IsSameDirection(
        MoveAxisState currentState,
        MoveAxisAxis requestedAxis,
        double requestedRate)
    {
        bool positive =
            requestedRate > 0.0;

        return requestedAxis switch
        {
            MoveAxisAxis.Primary when positive =>
                currentState == MoveAxisState.PrimaryPositive,

            MoveAxisAxis.Primary =>
                currentState == MoveAxisState.PrimaryNegative,

            MoveAxisAxis.Secondary when positive =>
                currentState == MoveAxisState.SecondaryPositive,

            MoveAxisAxis.Secondary =>
                currentState == MoveAxisState.SecondaryNegative,

            _ => throw new ArgumentOutOfRangeException(
                nameof(requestedAxis))
        };
    }
}