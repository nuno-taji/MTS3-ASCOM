using MTS3.Core.Safety;

namespace MTS3.Core.Tests;

public sealed class SlewPositionChangeTests
{
    [Fact]
    public void HasChanged_NoCoordinateChange_ReturnsFalse()
    {
        bool result =
            SlewPositionChange.HasChanged(
                12.0,
                30.0,
                12.0,
                30.0,
                60.0,
                60.0);

        Assert.False(result);
    }

    [Fact]
    public void HasChanged_RightAscensionBelowResolution_ReturnsFalse()
    {
        double rightAscensionDifferenceHours =
            59.0 /
            15.0 /
            3600.0;

        bool result =
            SlewPositionChange.HasChanged(
                rightAscensionDifferenceHours,
                0.0,
                0.0,
                0.0,
                60.0,
                60.0);

        Assert.False(result);
    }

    [Fact]
    public void HasChanged_RightAscensionAtResolution_ReturnsTrue()
    {
        double rightAscensionDifferenceHours =
            60.0 /
            15.0 /
            3600.0;

        bool result =
            SlewPositionChange.HasChanged(
                rightAscensionDifferenceHours,
                0.0,
                0.0,
                0.0,
                60.0,
                60.0);

        Assert.True(result);
    }

    [Fact]
    public void HasChanged_DeclinationAtResolution_ReturnsTrue()
    {
        double declinationDifferenceDegrees =
            60.0 /
            3600.0;

        bool result =
            SlewPositionChange.HasChanged(
                0.0,
                declinationDifferenceDegrees,
                0.0,
                0.0,
                60.0,
                60.0);

        Assert.True(result);
    }

    [Fact]
    public void HasChanged_RightAscensionAcrossTwentyFourHoursUsesShorterDistance()
    {
        bool result =
            SlewPositionChange.HasChanged(
                0.0005,
                0.0,
                23.9995,
                0.0,
                60.0,
                60.0);

        Assert.False(result);
    }
}