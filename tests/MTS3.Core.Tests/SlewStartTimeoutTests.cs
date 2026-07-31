using MTS3.Core.Safety;

namespace MTS3.Core.Tests;

public sealed class SlewStartTimeoutTests
{
    [Fact]
    public void HasTimedOut_NoSlewStartTime_ReturnsFalse()
    {
        bool result =
            SlewStartTimeout.HasTimedOut(
                DateTime.MinValue,
                new DateTime(2026, 7, 31, 12, 0, 0, DateTimeKind.Utc),
                TimeSpan.FromSeconds(10));

        Assert.False(result);
    }

    [Fact]
    public void HasTimedOut_BeforeTimeout_ReturnsFalse()
    {
        DateTime slewStartedUtc =
            new DateTime(2026, 7, 31, 12, 0, 0, DateTimeKind.Utc);

        bool result =
            SlewStartTimeout.HasTimedOut(
                slewStartedUtc,
                slewStartedUtc.AddSeconds(9),
                TimeSpan.FromSeconds(10));

        Assert.False(result);
    }

    [Fact]
    public void HasTimedOut_AtTimeout_ReturnsTrue()
    {
        DateTime slewStartedUtc =
            new DateTime(2026, 7, 31, 12, 0, 0, DateTimeKind.Utc);

        bool result =
            SlewStartTimeout.HasTimedOut(
                slewStartedUtc,
                slewStartedUtc.AddSeconds(10),
                TimeSpan.FromSeconds(10));

        Assert.True(result);
    }

    [Fact]
    public void HasTimedOut_AfterTimeout_ReturnsTrue()
    {
        DateTime slewStartedUtc =
            new DateTime(2026, 7, 31, 12, 0, 0, DateTimeKind.Utc);

        bool result =
            SlewStartTimeout.HasTimedOut(
                slewStartedUtc,
                slewStartedUtc.AddSeconds(11),
                TimeSpan.FromSeconds(10));

        Assert.True(result);
    }
}
