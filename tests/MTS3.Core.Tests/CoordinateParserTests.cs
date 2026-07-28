using MTS3.Core.Protocol;

namespace MTS3.Core.Tests;

public sealed class CoordinateParserTests
{
    [Theory]
    [InlineData("12:30.0", 12.5)]
    [InlineData("12:30:00", 12.5)]
    [InlineData("23:59:59", 23.9997222222)]
    public void ParseRightAscensionHours_ValidValue_ReturnsHours(
        string value,
        double expected)
    {
        double result =
            CoordinateParser.ParseRightAscensionHours(value);

        Assert.Equal(expected, result, precision: 8);
    }

    [Theory]
    [InlineData("12:34.5", false)]
    [InlineData("12:34:56", true)]
    [InlineData("12:34:56.7", true)]
    public void IsLongRightAscensionFormat_ValidValue_ReturnsExpectedResult(
        string value,
        bool expected)
    {
        bool result =
            CoordinateParser.IsLongRightAscensionFormat(value);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("")]
    [InlineData("invalid")]
    [InlineData("24:00:00")]
    [InlineData("12:60:00")]
    public void IsLongRightAscensionFormat_InvalidValue_ThrowsException(
        string value)
    {
        Assert.ThrowsAny<Exception>(
            () => CoordinateParser.IsLongRightAscensionFormat(value));
    }

    [Theory]
    [InlineData("+30*30", 30.5)]
    [InlineData("-30*30", -30.5)]
    [InlineData("+12*34:56", 12.5822222222)]
    [InlineData("-12°34:56", -12.5822222222)]
    [InlineData("+11:47", 11.7833333333)]
    [InlineData("-11:47", -11.7833333333)]
    [InlineData("-11:47:30", -11.7916666667)]
    public void ParseDeclinationDegrees_ValidValue_ReturnsDegrees(
        string value,
        double expected)
    {
        double result =
            CoordinateParser.ParseDeclinationDegrees(value);

        Assert.Equal(expected, result, precision: 8);
    }

    [Theory]
    [InlineData("")]
    [InlineData("24:00:00")]
    [InlineData("12:60:00")]
    [InlineData("invalid")]
    public void ParseRightAscensionHours_InvalidValue_ThrowsException(
        string value)
    {
        Assert.ThrowsAny<Exception>(
            () => CoordinateParser.ParseRightAscensionHours(value));
    }

    [Theory]
    [InlineData("")]
    [InlineData("+91*00")]
    [InlineData("+90*00:01")]
    [InlineData("+12*60")]
    [InlineData("invalid")]
    public void ParseDeclinationDegrees_InvalidValue_ThrowsException(
        string value)
    {
        Assert.ThrowsAny<Exception>(
            () => CoordinateParser.ParseDeclinationDegrees(value));
    }
}