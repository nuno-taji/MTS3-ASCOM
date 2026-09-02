using MTS3.Core.Protocol;

namespace MTS3.Core.Tests;

public sealed class Lx200ProtocolTests
{
    [Fact]
    public void Connect_ConnectsTransport()
    {
        using var transport = new FakeMountTransport();
        var protocol = new Lx200Protocol(transport);

        protocol.Connect();

        Assert.True(protocol.IsConnected);
    }

    [Fact]
    public void Disconnect_DisconnectsTransport()
    {
        using var transport = new FakeMountTransport();
        var protocol = new Lx200Protocol(transport);

        protocol.Connect();
        protocol.Disconnect();

        Assert.False(protocol.IsConnected);
    }

    [Fact]
    public void GetRightAscensionRaw_SendsExpectedCommand()
    {
        using var transport = new FakeMountTransport();
        var protocol = new Lx200Protocol(transport);

        transport.QueueTerminatedResponse("12:34:56");

        protocol.Connect();

        string result = protocol.GetRightAscensionRaw();

        Assert.Equal("12:34:56", result);
        Assert.Equal(
            Lx200Commands.GetRightAscension,
            Assert.Single(transport.SentCommands));
    }

    [Fact]
    public void EnsureLongRightAscensionFormat_AlreadyLong_DoesNotToggle()
    {
        using var transport = new FakeMountTransport();
        var protocol = new Lx200Protocol(transport);

        transport.QueueTerminatedResponse("12:34:56");

        protocol.Connect();

        protocol.EnsureLongRightAscensionFormat();

        Assert.Equal(
            Lx200Commands.GetRightAscension,
            Assert.Single(transport.SentCommands));
    }

    [Fact]
    public void EnsureLongRightAscensionFormat_ShortFormat_TogglesAndVerifies()
    {
        using var transport = new FakeMountTransport();
        var protocol = new Lx200Protocol(transport);

        transport.QueueTerminatedResponse("12:34.5");
        transport.QueueTerminatedResponse("12:34:56");

        protocol.Connect();

        protocol.EnsureLongRightAscensionFormat();

        Assert.Equal(
            new[]
            {
                Lx200Commands.GetRightAscension,
                Lx200Commands.ToggleCoordinateFormat,
                Lx200Commands.GetRightAscension
            },
            transport.SentCommands);
    }

    [Fact]
    public void EnsureLongRightAscensionFormat_RemainsShort_ThrowsException()
    {
        using var transport = new FakeMountTransport();
        var protocol = new Lx200Protocol(transport);

        transport.QueueTerminatedResponse("12:34.5");
        transport.QueueTerminatedResponse("12:34.6");

        protocol.Connect();

        Assert.Throws<InvalidOperationException>(
            () => protocol.EnsureLongRightAscensionFormat());

        Assert.Equal(
            new[]
            {
                Lx200Commands.GetRightAscension,
                Lx200Commands.ToggleCoordinateFormat,
                Lx200Commands.GetRightAscension
            },
            transport.SentCommands);
    }

    [Fact]
    public void EnsureLongRightAscensionFormat_InvalidResponse_DoesNotToggle()
    {
        using var transport = new FakeMountTransport();
        var protocol = new Lx200Protocol(transport);

        transport.QueueTerminatedResponse("invalid");

        protocol.Connect();

        Assert.ThrowsAny<Exception>(
            () => protocol.EnsureLongRightAscensionFormat());

        Assert.Equal(
            Lx200Commands.GetRightAscension,
            Assert.Single(transport.SentCommands));
    }

    [Fact]
    public void GetRightAscensionHours_ParsesResponse()
    {
        using var transport = new FakeMountTransport();
        var protocol = new Lx200Protocol(transport);

        transport.QueueTerminatedResponse("12:30:00");

        protocol.Connect();

        double result = protocol.GetRightAscensionHours();

        Assert.Equal(12.5, result, precision: 8);
    }

    [Fact]
    public void GetDeclinationDegrees_ParsesResponse()
    {
        using var transport = new FakeMountTransport();
        var protocol = new Lx200Protocol(transport);

        transport.QueueTerminatedResponse("-30*30:00");

        protocol.Connect();

        double result = protocol.GetDeclinationDegrees();

        Assert.Equal(-30.5, result, precision: 8);
    }

    [Fact]
    public void GetTargetRightAscensionRaw_SendsExpectedCommand()
    {
        using var transport = new FakeMountTransport();
        var protocol = new Lx200Protocol(transport);

        transport.QueueTerminatedResponse("12:34:56");

        protocol.Connect();

        string result = protocol.GetTargetRightAscensionRaw();

        Assert.Equal("12:34:56", result);
        Assert.Equal(
            Lx200Commands.GetTargetRightAscension,
            Assert.Single(transport.SentCommands));
    }

    [Fact]
    public void GetTargetDeclinationRaw_SendsExpectedCommand()
    {
        using var transport = new FakeMountTransport();
        var protocol = new Lx200Protocol(transport);

        transport.QueueTerminatedResponse("-30*30:00");

        protocol.Connect();

        string result = protocol.GetTargetDeclinationRaw();

        Assert.Equal("-30*30:00", result);
        Assert.Equal(
            Lx200Commands.GetTargetDeclination,
            Assert.Single(transport.SentCommands));
    }

    [Fact]
    public void GetTargetRightAscensionHours_ParsesResponse()
    {
        using var transport = new FakeMountTransport();
        var protocol = new Lx200Protocol(transport);

        transport.QueueTerminatedResponse("12:30:00");

        protocol.Connect();

        double result = protocol.GetTargetRightAscensionHours();

        Assert.Equal(12.5, result, precision: 8);
    }

    [Fact]
    public void GetTargetDeclinationDegrees_ParsesResponse()
    {
        using var transport = new FakeMountTransport();
        var protocol = new Lx200Protocol(transport);

        transport.QueueTerminatedResponse("-30*30:00");

        protocol.Connect();

        double result = protocol.GetTargetDeclinationDegrees();

        Assert.Equal(-30.5, result, precision: 8);
    }

    [Fact]
    public void SetTargetRightAscension_Accepted_ReturnsTrue()
    {
        using var transport = new FakeMountTransport();
        var protocol = new Lx200Protocol(transport);

        transport.QueueSingleCharacterResponse('1');

        protocol.Connect();

        bool result =
            protocol.SetTargetRightAscension(12.5);

        Assert.True(result);
        Assert.Equal(
            ":Sr12:30:00#",
            Assert.Single(transport.SentCommands));
    }

    [Fact]
    public void SetTargetDeclination_Accepted_ReturnsTrue()
    {
        using var transport = new FakeMountTransport();
        var protocol = new Lx200Protocol(transport);

        transport.QueueSingleCharacterResponse('1');

        protocol.Connect();

        bool result =
            protocol.SetTargetDeclination(-30.5);

        Assert.True(result);
        Assert.Equal(
            ":Sd-30*30:00#",
            Assert.Single(transport.SentCommands));
    }

    [Fact]
    public void SyncCoordinatesRaw_SendsExpectedCommand()
    {
        using var transport = new FakeMountTransport();
        var protocol = new Lx200Protocol(transport);

        transport.QueueTerminatedResponse(
            "Coordinates matched");

        protocol.Connect();

        string result =
            protocol.SyncCoordinatesRaw();

        Assert.Equal(
            "Coordinates matched",
            result);

        Assert.Equal(
            Lx200Commands.SyncCoordinates,
            Assert.Single(transport.SentCommands));
    }

    [Fact]
    public void SyncToCoordinates_SendsCommandsInExpectedOrder()
    {
        using var transport = new FakeMountTransport();
        var protocol = new Lx200Protocol(transport);

        transport.QueueSingleCharacterResponse('1');
        transport.QueueSingleCharacterResponse('1');
        transport.QueueTerminatedResponse(
            "Coordinates matched");

        protocol.Connect();

        string result =
            protocol.SyncToCoordinates(
                12.5,
                -30.5);

        Assert.Equal(
            "Coordinates matched",
            result);

        Assert.Equal(
            new[]
            {
                ":Sr12:30:00#",
                ":Sd-30*30:00#",
                ":CM#"
            },
            transport.SentCommands);
    }

    [Theory]
    [InlineData("0", SlewStartResult.Started)]
    [InlineData("1", SlewStartResult.BelowHorizon)]
    [InlineData(
    "1Object below horizon",
    SlewStartResult.BelowHorizon)]
    [InlineData("2", SlewStartResult.AboveElevationLimit)]
    [InlineData(
    "2Object above elevation limit",
    SlewStartResult.AboveElevationLimit)]
    public void StartSlew_KnownResponse_ReturnsExpectedResult(
    string response,
    SlewStartResult expected)
    {
        using var transport = new FakeMountTransport();
        var protocol = new Lx200Protocol(transport);

        transport.QueueSingleCharacterOrTerminatedResponse(
            response);

        protocol.Connect();

        SlewStartResult result = protocol.StartSlew();

        Assert.Equal(expected, result);

        Assert.Equal(
            Lx200Commands.StartSlew,
            Assert.Single(transport.SentCommands));
    }

    [Fact]
    public void StartSlew_UnexpectedResponse_Throws()
    {
        using var transport = new FakeMountTransport();
        var protocol = new Lx200Protocol(transport);

        transport.QueueSingleCharacterOrTerminatedResponse(
            "XUnexpected response");

        protocol.Connect();

        InvalidOperationException exception =
            Assert.Throws<InvalidOperationException>(
                () => protocol.StartSlew());

        Assert.Contains(
            "XUnexpected response",
            exception.Message);
    }

    [Fact]
    public void SlewToCoordinates_SendsCommandsInExpectedOrder()
    {
        using var transport = new FakeMountTransport();
        var protocol = new Lx200Protocol(transport);

        transport.QueueSingleCharacterResponse('1');
        transport.QueueSingleCharacterResponse('1');
        transport.QueueSingleCharacterOrTerminatedResponse("0");

        protocol.Connect();

        SlewStartResult result =
            protocol.SlewToCoordinates(12.5, -30.5);

        Assert.Equal(SlewStartResult.Started, result);

        Assert.Equal(
            new[]
            {
                ":Sr12:30:00#",
                ":Sd-30*30:00#",
                ":MS#"
            },
            transport.SentCommands);
    }

    [Fact]
    public void StopAllMotion_SendsExpectedCommand()
    {
        using var transport = new FakeMountTransport();
        var protocol = new Lx200Protocol(transport);

        protocol.Connect();

        protocol.StopAllMotion();

        Assert.Equal(
            Lx200Commands.StopAllMotion,
            Assert.Single(transport.SentCommands));
    }

    [Fact]
    public void SelectFindSpeed_SendsExpectedCommand()
    {
        using var transport = new FakeMountTransport();
        var protocol = new Lx200Protocol(transport);

        protocol.Connect();

        protocol.SelectFindSpeed();

        Assert.Equal(
            Lx200Commands.SelectFindSpeed,
            Assert.Single(transport.SentCommands));
    }

    [Fact]
    public void SelectCenterSpeed_SendsExpectedCommand()
    {
        using var transport = new FakeMountTransport();
        var protocol = new Lx200Protocol(transport);

        protocol.Connect();

        protocol.SelectCenterSpeed();

        Assert.Equal(
            Lx200Commands.SelectCenterSpeed,
            Assert.Single(transport.SentCommands));
    }
    [Fact]
    public void ToggleCoordinateFormat_SendsExpectedCommand()
    {
        using var transport = new FakeMountTransport();
        var protocol = new Lx200Protocol(transport);

        protocol.Connect();

        protocol.ToggleCoordinateFormat();

        Assert.Equal(
            Lx200Commands.ToggleCoordinateFormat,
            Assert.Single(transport.SentCommands));
    }

    [Theory]
    [InlineData("North", Lx200Commands.StopNorth)]
    [InlineData("South", Lx200Commands.StopSouth)]
    [InlineData("East", Lx200Commands.StopEast)]
    [InlineData("West", Lx200Commands.StopWest)]
    public void DirectionalStop_SendsExpectedCommand(
        string direction,
        string expectedCommand)
    {
        using var transport = new FakeMountTransport();
        var protocol = new Lx200Protocol(transport);

        protocol.Connect();

        switch (direction)
        {
            case "North":
                protocol.StopNorth();
                break;

            case "South":
                protocol.StopSouth();
                break;

            case "East":
                protocol.StopEast();
                break;

            case "West":
                protocol.StopWest();
                break;

            default:
                throw new InvalidOperationException(
                    $"未対応の方向です: {direction}");
        }

        Assert.Equal(
            expectedCommand,
            Assert.Single(transport.SentCommands));
    }

    [Theory]
    [InlineData("North", Lx200Commands.MoveNorth)]
    [InlineData("South", Lx200Commands.MoveSouth)]
    [InlineData("East", Lx200Commands.MoveEast)]
    [InlineData("West", Lx200Commands.MoveWest)]
    public void DirectionalMove_SendsExpectedCommand(
        string direction,
        string expectedCommand)
    {
        using var transport = new FakeMountTransport();
        var protocol = new Lx200Protocol(transport);

        protocol.Connect();

        switch (direction)
        {
            case "North":
                protocol.MoveNorth();
                break;

            case "South":
                protocol.MoveSouth();
                break;

            case "East":
                protocol.MoveEast();
                break;

            case "West":
                protocol.MoveWest();
                break;

            default:
                throw new InvalidOperationException(
                    $"未対応の方向です: {direction}");
        }

        Assert.Equal(
            expectedCommand,
            Assert.Single(transport.SentCommands));
    }
}