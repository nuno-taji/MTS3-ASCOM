using MTS3.Core.Safety;

namespace MTS3.Core.Tests;

public sealed class SlewStopTimeoutTests
{
    [Fact]
    public void HasTimedOut_NoStoppingStartTime_ReturnsFalse()
    {
        bool result =
            SlewStopTimeout.HasTimedOut(
                DateTime.MinValue,
                new DateTime(2026, 7, 29, 12, 0, 0, DateTimeKind.Utc),
                TimeSpan.FromSeconds(30));

        Assert.False(result);
    }

    [Fact]
    public void HasTimedOut_BeforeTimeout_ReturnsFalse()
    {
        DateTime stoppingStartedUtc =
            new DateTime(2026, 7, 29, 12, 0, 0, DateTimeKind.Utc);

        bool result =
            SlewStopTimeout.HasTimedOut(
                stoppingStartedUtc,
                stoppingStartedUtc.AddSeconds(29),
                TimeSpan.FromSeconds(30));

        Assert.False(result);
    }

    [Fact]
    public void HasTimedOut_AtTimeout_ReturnsTrue()
    {
        DateTime stoppingStartedUtc =
            new DateTime(2026, 7, 29, 12, 0, 0, DateTimeKind.Utc);

        bool result =
            SlewStopTimeout.HasTimedOut(
                stoppingStartedUtc,
                stoppingStartedUtc.AddSeconds(30),
                TimeSpan.FromSeconds(30));

        Assert.True(result);
    }

    [Fact]
    public void HasTimedOut_AfterTimeout_ReturnsTrue()
    {
        DateTime stoppingStartedUtc =
            new DateTime(2026, 7, 29, 12, 0, 0, DateTimeKind.Utc);

        bool result =
            SlewStopTimeout.HasTimedOut(
                stoppingStartedUtc,
                stoppingStartedUtc.AddSeconds(31),
                TimeSpan.FromSeconds(30));

        Assert.True(result);
    }
}