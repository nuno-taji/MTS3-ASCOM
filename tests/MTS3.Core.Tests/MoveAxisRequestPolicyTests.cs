using MTS3.Core.Safety;

namespace MTS3.Core.Tests;

public sealed class MoveAxisRequestPolicyTests
{
    [Theory]
    [InlineData(
        MoveAxisState.Idle,
        MoveAxisAxis.Primary,
        1.0,
        MoveAxisRequestDecision.Start)]
    [InlineData(
        MoveAxisState.Idle,
        MoveAxisAxis.Secondary,
        -1.0,
        MoveAxisRequestDecision.Start)]
    [InlineData(
        MoveAxisState.Idle,
        MoveAxisAxis.Primary,
        0.0,
        MoveAxisRequestDecision.NoOperation)]
    [InlineData(
        MoveAxisState.Idle,
        MoveAxisAxis.Secondary,
        0.0,
        MoveAxisRequestDecision.NoOperation)]
    [InlineData(
        MoveAxisState.PrimaryPositive,
        MoveAxisAxis.Primary,
        1.0,
        MoveAxisRequestDecision.NoOperation)]
    [InlineData(
        MoveAxisState.PrimaryPositive,
        MoveAxisAxis.Primary,
        -1.0,
        MoveAxisRequestDecision.Reject)]
    [InlineData(
        MoveAxisState.PrimaryPositive,
        MoveAxisAxis.Secondary,
        1.0,
        MoveAxisRequestDecision.Reject)]
    [InlineData(
        MoveAxisState.PrimaryPositive,
        MoveAxisAxis.Primary,
        0.0,
        MoveAxisRequestDecision.Stop)]
    [InlineData(
        MoveAxisState.PrimaryPositive,
        MoveAxisAxis.Secondary,
        0.0,
        MoveAxisRequestDecision.NoOperation)]
    [InlineData(
        MoveAxisState.PrimaryNegative,
        MoveAxisAxis.Primary,
        -1.0,
        MoveAxisRequestDecision.NoOperation)]
    [InlineData(
        MoveAxisState.SecondaryPositive,
        MoveAxisAxis.Secondary,
        1.0,
        MoveAxisRequestDecision.NoOperation)]
    [InlineData(
        MoveAxisState.SecondaryNegative,
        MoveAxisAxis.Secondary,
        -1.0,
        MoveAxisRequestDecision.NoOperation)]
    [InlineData(
        MoveAxisState.SecondaryNegative,
        MoveAxisAxis.Secondary,
        1.0,
        MoveAxisRequestDecision.Reject)]
    [InlineData(
        MoveAxisState.SecondaryNegative,
        MoveAxisAxis.Secondary,
        0.0,
        MoveAxisRequestDecision.Stop)]
    [InlineData(
        MoveAxisState.PrimaryStopping,
        MoveAxisAxis.Primary,
        0.0,
        MoveAxisRequestDecision.NoOperation)]
    [InlineData(
        MoveAxisState.PrimaryStopping,
        MoveAxisAxis.Secondary,
        1.0,
        MoveAxisRequestDecision.Reject)]
    [InlineData(
        MoveAxisState.SecondaryStopping,
        MoveAxisAxis.Secondary,
        0.0,
        MoveAxisRequestDecision.NoOperation)]
    [InlineData(
        MoveAxisState.SecondaryStopping,
        MoveAxisAxis.Primary,
        -1.0,
        MoveAxisRequestDecision.Reject)]
    public void Evaluate_ReturnsExpectedDecision(
        MoveAxisState currentState,
        MoveAxisAxis requestedAxis,
        double requestedRate,
        MoveAxisRequestDecision expectedDecision)
    {
        MoveAxisRequestDecision result =
            MoveAxisRequestPolicy.Evaluate(
                currentState,
                requestedAxis,
                requestedRate);

        Assert.Equal(
            expectedDecision,
            result);
    }

    [Fact]
    public void Evaluate_NaNRate_ThrowsArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => MoveAxisRequestPolicy.Evaluate(
                MoveAxisState.Idle,
                MoveAxisAxis.Primary,
                double.NaN));
    }

    [Fact]
    public void Evaluate_InfiniteRate_ThrowsArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => MoveAxisRequestPolicy.Evaluate(
                MoveAxisState.Idle,
                MoveAxisAxis.Primary,
                double.PositiveInfinity));
    }
}