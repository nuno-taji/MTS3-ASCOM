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

    [Fact]
    public void IsWithinTolerance_ExactCoordinates_ReturnsTrue()
    {
        bool result =
            SlewTargetMatch.IsWithinTolerance(
                12.0,
                30.0,
                12.0,
                30.0,
                1.0,
                1.0);

        Assert.True(result);
    }

    [Fact]
    public void IsWithinTolerance_RightAscensionExactlyOneSecond_ReturnsTrue()
    {
        double currentRightAscension =
            12.0 +
            1.0 / 3600.0;

        bool result =
            SlewTargetMatch.IsWithinTolerance(
                currentRightAscension,
                30.0,
                12.0,
                30.0,
                1.0,
                1.0);

        Assert.True(result);
    }

    [Fact]
    public void IsWithinTolerance_RightAscensionMoreThanOneSecond_ReturnsFalse()
    {
        double currentRightAscension =
            12.0 +
            1.1 / 3600.0;

        bool result =
            SlewTargetMatch.IsWithinTolerance(
                currentRightAscension,
                30.0,
                12.0,
                30.0,
                1.0,
                1.0);

        Assert.False(result);
    }

    [Fact]
    public void IsWithinTolerance_RightAscensionAcrossTwentyFourHours_ReturnsTrue()
    {
        double currentRightAscension =
            23.0 +
            59.0 / 60.0 +
            59.0 / 3600.0;

        bool result =
            SlewTargetMatch.IsWithinTolerance(
                currentRightAscension,
                30.0,
                0.0,
                30.0,
                1.0,
                1.0);

        Assert.True(result);
    }

    [Fact]
    public void IsWithinTolerance_DeclinationExactlyOneArcsecond_ReturnsTrue()
    {
        double currentDeclination =
            30.0 +
            1.0 / 3600.0;

        bool result =
            SlewTargetMatch.IsWithinTolerance(
                12.0,
                currentDeclination,
                12.0,
                30.0,
                1.0,
                1.0);

        Assert.True(result);
    }

    [Fact]
    public void IsWithinTolerance_DeclinationMoreThanOneArcsecond_ReturnsFalse()
    {
        double currentDeclination =
            30.0 +
            1.1 / 3600.0;

        bool result =
            SlewTargetMatch.IsWithinTolerance(
                12.0,
                currentDeclination,
                12.0,
                30.0,
                1.0,
                1.0);

        Assert.False(result);
    }

    [Fact]
    public void IsWithinTolerance_DeclinationExactlyTwoArcseconds_ReturnsTrue()
    {
        double currentDeclination =
            30.0 +
            2.0 / 3600.0;

        bool result =
            SlewTargetMatch.IsWithinTolerance(
                12.0,
                currentDeclination,
                12.0,
                30.0,
                1.0,
                2.0);

        Assert.True(result);
    }

    [Fact]
    public void IsWithinTolerance_DeclinationMoreThanTwoArcseconds_ReturnsFalse()
    {
        double currentDeclination =
            30.0 +
            2.1 / 3600.0;

        bool result =
            SlewTargetMatch.IsWithinTolerance(
                12.0,
                currentDeclination,
                12.0,
                30.0,
                1.0,
                2.0);

        Assert.False(result);
    }

    [Fact]
    public void IsWithinTolerance_RightAscensionExactlyTwoSeconds_ReturnsTrue()
    {
        double currentRightAscension =
            12.0 +
            2.0 / 3600.0;

        bool result =
            SlewTargetMatch.IsWithinTolerance(
                currentRightAscension,
                30.0,
                12.0,
                30.0,
                2.0,
                30.0);

        Assert.True(result);
    }

    [Fact]
    public void IsWithinTolerance_RightAscensionMoreThanTwoSeconds_ReturnsFalse()
    {
        double currentRightAscension =
            12.0 +
            2.1 / 3600.0;

        bool result =
            SlewTargetMatch.IsWithinTolerance(
                currentRightAscension,
                30.0,
                12.0,
                30.0,
                2.0,
                30.0);

        Assert.False(result);
    }

    [Fact]
    public void IsWithinTolerance_DeclinationExactlyThirtyArcseconds_ReturnsTrue()
    {
        double currentDeclination =
            30.0 +
            30.0 / 3600.0;

        bool result =
            SlewTargetMatch.IsWithinTolerance(
                12.0,
                currentDeclination,
                12.0,
                30.0,
                2.0,
                30.0);

        Assert.True(result);
    }

    [Fact]
    public void IsWithinTolerance_DeclinationMoreThanThirtyArcseconds_ReturnsFalse()
    {
        double currentDeclination =
            30.0 +
            30.1 / 3600.0;

        bool result =
            SlewTargetMatch.IsWithinTolerance(
                12.0,
                currentDeclination,
                12.0,
                30.0,
                2.0,
                30.0);

        Assert.False(result);
    }
}
