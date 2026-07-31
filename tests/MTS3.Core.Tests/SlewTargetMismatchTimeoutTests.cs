using MTS3.Core.Safety;

namespace MTS3.Core.Tests;

public sealed class SlewTargetMismatchTimeoutTests
{
    [Fact]
    public void HasTimedOut_NoLastMotionTime_ReturnsFalse()
    {
        bool result =
            SlewTargetMismatchTimeout.HasTimedOut(
                DateTime.MinValue,
                new DateTime(2026, 7, 31, 12, 0, 0, DateTimeKind.Utc),
                TimeSpan.FromSeconds(30));

        Assert.False(result);
    }

    [Fact]
    public void HasTimedOut_BeforeTimeout_ReturnsFalse()
    {
        DateTime lastMotionUtc =
            new DateTime(2026, 7, 31, 12, 0, 0, DateTimeKind.Utc);

        bool result =
            SlewTargetMismatchTimeout.HasTimedOut(
                lastMotionUtc,
                lastMotionUtc.AddSeconds(29),
                TimeSpan.FromSeconds(30));

        Assert.False(result);
    }

    [Fact]
    public void HasTimedOut_AtTimeout_ReturnsTrue()
    {
        DateTime lastMotionUtc =
            new DateTime(2026, 7, 31, 12, 0, 0, DateTimeKind.Utc);

        bool result =
            SlewTargetMismatchTimeout.HasTimedOut(
                lastMotionUtc,
                lastMotionUtc.AddSeconds(30),
                TimeSpan.FromSeconds(30));

        Assert.True(result);
    }

    [Fact]
    public void HasTimedOut_AfterTimeout_ReturnsTrue()
    {
        DateTime lastMotionUtc =
            new DateTime(2026, 7, 31, 12, 0, 0, DateTimeKind.Utc);

        bool result =
            SlewTargetMismatchTimeout.HasTimedOut(
                lastMotionUtc,
                lastMotionUtc.AddSeconds(31),
                TimeSpan.FromSeconds(30));

        Assert.True(result);
    }
}
