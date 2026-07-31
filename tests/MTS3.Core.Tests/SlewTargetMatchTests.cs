using MTS3.Core.Safety;

namespace MTS3.Core.Tests;

public sealed class SlewTargetMatchTests
{
    [Fact]
    public void IsMatch_ExactCoordinates_ReturnsTrue()
    {
        bool result =
            SlewTargetMatch.IsMatch(
                12.0,
                30.0,
                12.0,
                30.0);

        Assert.True(result);
    }

    [Fact]
    public void IsMatch_RightAscensionWithinSameFormattedSecond_ReturnsTrue()
    {
        double targetRightAscension =
            12.0 +
            0.4 / 3600.0;

        bool result =
            SlewTargetMatch.IsMatch(
                12.0,
                30.0,
                targetRightAscension,
                30.0);

        Assert.True(result);
    }

    [Fact]
    public void IsMatch_RightAscensionInDifferentFormattedSecond_ReturnsFalse()
    {
        double targetRightAscension =
            12.0 +
            0.6 / 3600.0;

        bool result =
            SlewTargetMatch.IsMatch(
                12.0,
                30.0,
                targetRightAscension,
                30.0);

        Assert.False(result);
    }

    [Fact]
    public void IsMatch_DeclinationWithinSameFormattedArcsecond_ReturnsTrue()
    {
        double targetDeclination =
            30.0 +
            0.4 / 3600.0;

        bool result =
            SlewTargetMatch.IsMatch(
                12.0,
                30.0,
                12.0,
                targetDeclination);

        Assert.True(result);
    }

    [Fact]
    public void IsMatch_DeclinationInDifferentFormattedArcsecond_ReturnsFalse()
    {
        double targetDeclination =
            30.0 +
            0.6 / 3600.0;

        bool result =
            SlewTargetMatch.IsMatch(
                12.0,
                30.0,
                12.0,
                targetDeclination);

        Assert.False(result);
    }

    [Fact]
    public void IsMatch_RightAscensionAcrossTwentyFourHours_ReturnsTrue()
    {
        bool result =
            SlewTargetMatch.IsMatch(
                23.9998888889,
                30.0,
                0.0,
                30.0);

        Assert.True(result);
    }
}