using MTS3.Core.Protocol;

namespace MTS3.Core.Tests;

public sealed class CoordinateFormatterTests
{
    [Theory]
    [InlineData(0.0, "00:00:00")]
    [InlineData(12.5, "12:30:00")]
    [InlineData(23.9997222222, "23:59:59")]
    [InlineData(23.9998888889, "00:00:00")]
    public void FormatRightAscension_ValidValue_ReturnsLongFormat(
        double hours,
        string expected)
    {
        string result =
            CoordinateFormatter.FormatRightAscension(hours);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData(0.0, "+00*00:00")]
    [InlineData(30.5, "+30*30:00")]
    [InlineData(30.0001388889, "+30*00:01")]
    [InlineData(-30.5, "-30*30:00")]
    [InlineData(90.0, "+90*00:00")]
    [InlineData(-90.0, "-90*00:00")]
    public void FormatDeclination_ValidValue_ReturnsLongFormat(
        double degrees,
        string expected)
    {
        string result =
            CoordinateFormatter.FormatDeclination(degrees);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(24.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void FormatRightAscension_InvalidValue_ThrowsException(
        double hours)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CoordinateFormatter.FormatRightAscension(hours));
    }

    [Theory]
    [InlineData(-90.1)]
    [InlineData(90.1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void FormatDeclination_InvalidValue_ThrowsException(
        double degrees)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CoordinateFormatter.FormatDeclination(degrees));
    }

    [Fact]
    public void SetTargetRightAscension_ReturnsExpectedCommand()
    {
        string result =
            Lx200Commands.SetTargetRightAscension(12.5);

        Assert.Equal(":Sr12:30:00#", result);
    }

    [Fact]
    public void SetTargetDeclination_ReturnsExpectedCommand()
    {
        string result =
            Lx200Commands.SetTargetDeclination(-30.5);

        Assert.Equal(":Sd-30*30:00#", result);
    }

    [Fact]
    public void SyncCoordinates_HasExpectedCommand()
    {
        Assert.Equal(
            ":CM#",
            Lx200Commands.SyncCoordinates);
    }
}
