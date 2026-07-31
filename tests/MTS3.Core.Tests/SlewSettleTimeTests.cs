using MTS3.Core.Safety;

namespace MTS3.Core.Tests;

public sealed class SlewSettleTimeTests
{
    [Fact]
    public void HasElapsed_NoLastMotionTime_ReturnsFalse()
    {
        bool result =
            SlewSettleTime.HasElapsed(
                DateTime.MinValue,
                new DateTime(2026, 7, 31, 12, 0, 0, DateTimeKind.Utc),
                TimeSpan.FromSeconds(2));

        Assert.False(result);
    }

    [Fact]
    public void HasElapsed_BeforeSettleTime_ReturnsFalse()
    {
        DateTime lastMotionUtc =
            new DateTime(2026, 7, 31, 12, 0, 0, DateTimeKind.Utc);

        bool result =
            SlewSettleTime.HasElapsed(
                lastMotionUtc,
                lastMotionUtc.AddSeconds(1),
                TimeSpan.FromSeconds(2));

        Assert.False(result);
    }

    [Fact]
    public void HasElapsed_AtSettleTime_ReturnsTrue()
    {
        DateTime lastMotionUtc =
            new DateTime(2026, 7, 31, 12, 0, 0, DateTimeKind.Utc);

        bool result =
            SlewSettleTime.HasElapsed(
                lastMotionUtc,
                lastMotionUtc.AddSeconds(2),
                TimeSpan.FromSeconds(2));

        Assert.True(result);
    }

    [Fact]
    public void HasElapsed_AfterSettleTime_ReturnsTrue()
    {
        DateTime lastMotionUtc =
            new DateTime(2026, 7, 31, 12, 0, 0, DateTimeKind.Utc);

        bool result =
            SlewSettleTime.HasElapsed(
                lastMotionUtc,
                lastMotionUtc.AddSeconds(3),
                TimeSpan.FromSeconds(2));

        Assert.True(result);
    }
}
