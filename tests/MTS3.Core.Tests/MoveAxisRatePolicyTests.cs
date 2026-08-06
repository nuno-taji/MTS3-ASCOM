using MTS3.Core.Safety;

namespace MTS3.Core.Tests;

public sealed class MoveAxisRatePolicyTests
{
    [Theory]
    [InlineData(0.0)]
    [InlineData(0.135)]
    [InlineData(-0.135)]
    public void IsSupported_AllowedRate_ReturnsTrue(
        double requestedRate)
    {
        bool result =
            MoveAxisRatePolicy.IsSupported(
                requestedRate);

        Assert.True(
            result);
    }

    [Theory]
    [InlineData(0.134)]
    [InlineData(-0.134)]
    [InlineData(0.136)]
    [InlineData(-0.136)]
    [InlineData(1.0)]
    [InlineData(-1.0)]
    public void IsSupported_UnsupportedFiniteRate_ReturnsFalse(
        double requestedRate)
    {
        bool result =
            MoveAxisRatePolicy.IsSupported(
                requestedRate);

        Assert.False(
            result);
    }

    [Fact]
    public void IsSupported_SmallFloatingPointDifference_ReturnsTrue()
    {
        double requestedRate =
            MoveAxisRatePolicy.SupportedRateDegreesPerSecond +
            0.0000000005;

        bool result =
            MoveAxisRatePolicy.IsSupported(
                requestedRate);

        Assert.True(
            result);
    }

    [Fact]
    public void IsSupported_NaN_ReturnsFalse()
    {
        bool result =
            MoveAxisRatePolicy.IsSupported(
                double.NaN);

        Assert.False(
            result);
    }

    [Theory]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void IsSupported_Infinity_ReturnsFalse(
        double requestedRate)
    {
        bool result =
            MoveAxisRatePolicy.IsSupported(
                requestedRate);

        Assert.False(
            result);
    }
}