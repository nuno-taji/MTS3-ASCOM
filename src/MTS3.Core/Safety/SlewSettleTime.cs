namespace MTS3.Core.Safety;

public static class SlewSettleTime
{
    public static bool HasElapsed(
        DateTime lastMotionUtc,
        DateTime nowUtc,
        TimeSpan settleTime)
    {
        return lastMotionUtc != DateTime.MinValue &&
               nowUtc - lastMotionUtc >= settleTime;
    }
}
