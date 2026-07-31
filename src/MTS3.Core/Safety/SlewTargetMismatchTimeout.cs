namespace MTS3.Core.Safety;

public static class SlewTargetMismatchTimeout
{
    public static bool HasTimedOut(
        DateTime lastMotionUtc,
        DateTime nowUtc,
        TimeSpan timeout)
    {
        return lastMotionUtc != DateTime.MinValue &&
               nowUtc - lastMotionUtc >= timeout;
    }
}
