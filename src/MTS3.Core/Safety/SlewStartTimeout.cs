namespace MTS3.Core.Safety;

public static class SlewStartTimeout
{
    public static bool HasTimedOut(
        DateTime slewStartedUtc,
        DateTime nowUtc,
        TimeSpan timeout)
    {
        return slewStartedUtc != DateTime.MinValue &&
               nowUtc - slewStartedUtc >= timeout;
    }
}
