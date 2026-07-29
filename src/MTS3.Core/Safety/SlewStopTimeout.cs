namespace MTS3.Core.Safety;

public static class SlewStopTimeout
{
    public static bool HasTimedOut(
        DateTime stoppingStartedUtc,
        DateTime nowUtc,
        TimeSpan timeout)
    {
        return stoppingStartedUtc != DateTime.MinValue &&
               nowUtc - stoppingStartedUtc >= timeout;
    }
}