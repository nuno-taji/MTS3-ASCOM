using System.Text;
using System.Text.RegularExpressions;
using MTS3.Core.StatusProtocol;

namespace MTS3.Core.Tests;

public sealed class StatusWireCodecContractTests
{
    private const string FixedCapturedUtc =
        "2026-08-12T01:02:03.4567890Z";

    private const string GoldenJson =
        "{\"version\":1,\"kind\":\"status\",\"capturedUtc\":\"2026-08-12T01:02:03.4567890Z\",\"connectedAscomClientCount\":2,\"configuredComPort\":\"COM17\",\"cachedHardwareConnected\":true,\"gotoState\":\"moving\",\"moveAxisState\":\"primaryPositive\",\"isCachedMotionActive\":true}";

    private static readonly UTF8Encoding Utf8WithoutBom =
        new(false, true);

    private static readonly string[] ExpectedPropertyNames =
    {
        "version",
        "kind",
        "capturedUtc",
        "connectedAscomClientCount",
        "configuredComPort",
        "cachedHardwareConnected",
        "gotoState",
        "moveAxisState",
        "isCachedMotionActive"
    };

    public static IEnumerable<object[]> GotoTokens()
    {
        yield return new object[] { StatusWireProtocol.GotoUnknown, "unknown" };
        yield return new object[] { StatusWireProtocol.GotoIdle, "idle" };
        yield return new object[] { StatusWireProtocol.GotoStarting, "starting" };
        yield return new object[] { StatusWireProtocol.GotoMoving, "moving" };
        yield return new object[] { StatusWireProtocol.GotoSettling, "settling" };
        yield return new object[] { StatusWireProtocol.GotoStopping, "stopping" };
    }

    public static IEnumerable<object[]> MoveAxisTokens()
    {
        yield return new object[] { StatusWireProtocol.MoveAxisUnknown, "unknown" };
        yield return new object[] { StatusWireProtocol.MoveAxisIdle, "idle" };
        yield return new object[] { StatusWireProtocol.MoveAxisPrimaryPositive, "primaryPositive" };
        yield return new object[] { StatusWireProtocol.MoveAxisPrimaryNegative, "primaryNegative" };
        yield return new object[] { StatusWireProtocol.MoveAxisPrimaryStopping, "primaryStopping" };
        yield return new object[] { StatusWireProtocol.MoveAxisSecondaryPositive, "secondaryPositive" };
        yield return new object[] { StatusWireProtocol.MoveAxisSecondaryNegative, "secondaryNegative" };
        yield return new object[] { StatusWireProtocol.MoveAxisSecondaryStopping, "secondaryStopping" };
    }

    [Fact]
    public void SerializeStatus_FixedMessage_ProducesExactGoldenJson()
    {
        byte[] payload =
            StatusWireCodec.SerializeStatus(CreateFixedMessage());

        Assert.Equal(
            Utf8WithoutBom.GetBytes(GoldenJson),
            payload);
        Assert.Equal(
            GoldenJson,
            Utf8WithoutBom.GetString(payload));
        Assert.False(
            payload.Take(3).SequenceEqual(
                new byte[] { 0xEF, 0xBB, 0xBF }));
    }

    [Fact]
    public void SerializeStatus_UsesExactVersion1Contract()
    {
        byte[] payload =
            StatusWireCodec.SerializeStatus(CreateFixedMessage());
        string json =
            Utf8WithoutBom.GetString(payload);

        Assert.Equal(
            ExpectedPropertyNames,
            ReadPropertyNames(json));
        Assert.Contains("\"version\":1", json);
        Assert.Contains("\"kind\":\"status\"", json);
        Assert.DoesNotContain(
            "__type",
            json,
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void RoundTrip_PreservesEveryStatusField()
    {
        StatusWireMessage decoded =
            StatusWireCodec.DeserializeStatus(
                StatusWireCodec.SerializeStatus(
                    CreateFixedMessage()));

        Assert.Equal(1, decoded.Version);
        Assert.Equal("status", decoded.Kind);
        Assert.Equal(FixedCapturedUtc, decoded.CapturedUtc);
        Assert.Equal(2, decoded.ConnectedAscomClientCount);
        Assert.Equal("COM17", decoded.ConfiguredComPort);
        Assert.True(decoded.CachedHardwareConnected);
        Assert.Equal("moving", decoded.GotoState);
        Assert.Equal("primaryPositive", decoded.MoveAxisState);
        Assert.True(decoded.IsCachedMotionActive);
    }

    [Theory]
    [MemberData(nameof(GotoTokens))]
    public void RoundTrip_AcceptsEveryGotoToken(
        string token,
        string expectedToken)
    {
        StatusWireMessage decoded =
            RoundTrip(
                CreateMessage(
                    gotoState: token));

        Assert.Equal(expectedToken, token);
        Assert.Equal(expectedToken, decoded.GotoState);
    }

    [Theory]
    [MemberData(nameof(MoveAxisTokens))]
    public void RoundTrip_AcceptsEveryMoveAxisToken(
        string token,
        string expectedToken)
    {
        StatusWireMessage decoded =
            RoundTrip(
                CreateMessage(
                    moveAxisState: token));

        Assert.Equal(expectedToken, token);
        Assert.Equal(expectedToken, decoded.MoveAxisState);
    }

    [Fact]
    public void ConfiguredComPort_NullRoundTrips()
    {
        StatusWireMessage message =
            CreateMessage(configuredComPort: null);

        byte[] payload =
            StatusWireCodec.SerializeStatus(message);
        StatusWireMessage decoded =
            StatusWireCodec.DeserializeStatus(payload);

        Assert.Contains(
            "\"configuredComPort\":null",
            Utf8WithoutBom.GetString(payload));
        Assert.Null(decoded.ConfiguredComPort);
    }

    [Fact]
    public void ConfiguredComPort_EmptyRoundTrips()
    {
        StatusWireMessage decoded =
            RoundTrip(
                CreateMessage(
                    configuredComPort: string.Empty));

        Assert.Equal(
            string.Empty,
            decoded.ConfiguredComPort);
    }

    [Fact]
    public void Deserialize_RejectsMalformedJson()
    {
        Assert.Throws<InvalidDataException>(
            () => StatusWireCodec.DeserializeStatus(
                Utf8WithoutBom.GetBytes("{not-json")));
    }

    [Fact]
    public void Deserialize_RejectsNonObjectRoot()
    {
        Assert.Throws<InvalidDataException>(
            () => StatusWireCodec.DeserializeStatus(
                Utf8WithoutBom.GetBytes("[]")));
    }

    [Fact]
    public void Deserialize_RejectsMissingRequiredKnownField()
    {
        string json =
            CreateValidJson().Replace(
                ",\"gotoState\":\"idle\"",
                string.Empty);

        Assert.Throws<InvalidDataException>(
            () => DeserializeJson(json));
    }

    [Fact]
    public void Deserialize_RejectsDuplicateKnownField()
    {
        string json =
            CreateValidJson();
        json = json.Insert(
            json.Length - 1,
            ",\"gotoState\":\"idle\"");

        Assert.Throws<InvalidDataException>(
            () => DeserializeJson(json));
    }

    [Theory]
    [InlineData("version", "\"version\":1", "\"version\":\"1\"")]
    [InlineData(
        "connectedAscomClientCount",
        "\"connectedAscomClientCount\":0",
        "\"connectedAscomClientCount\":\"7\"")]
    [InlineData(
        "configuredComPort",
        "\"configuredComPort\":null",
        "\"configuredComPort\":123")]
    [InlineData(
        "capturedUtc",
        "\"capturedUtc\":\"2026-08-12T01:02:03.4567890Z\"",
        "\"capturedUtc\":123")]
    [InlineData(
        "cachedHardwareConnected",
        "\"cachedHardwareConnected\":false",
        "\"cachedHardwareConnected\":\"false\"")]
    [InlineData(
        "isCachedMotionActive",
        "\"isCachedMotionActive\":false",
        "\"isCachedMotionActive\":\"true\"")]
    [InlineData("kind", "\"kind\":\"status\"", "\"kind\":1")]
    [InlineData("gotoState", "\"gotoState\":\"idle\"", "\"gotoState\":false")]
    [InlineData("version", "\"version\":1", "\"version\":1.5")]
    [InlineData(
        "connectedAscomClientCount",
        "\"connectedAscomClientCount\":0",
        "\"connectedAscomClientCount\":7.5")]
    [InlineData(
        "version",
        "\"version\":1",
        "\"version\":2147483648")]
    [InlineData(
        "moveAxisState",
        "\"moveAxisState\":\"idle\"",
        "\"moveAxisState\":false")]
    public void Deserialize_RejectsWrongPrimitiveTypes(
        string fieldName,
        string original,
        string replacement)
    {
        string json =
            CreateValidJson().Replace(
                original,
                replacement);

        InvalidDataException exception =
            Assert.Throws<InvalidDataException>(
                () => DeserializeJson(json));

        Assert.Contains(
            fieldName,
            exception.Message,
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(int.MinValue)]
    [InlineData(int.MaxValue)]
    public void Deserialize_AcceptsInt32BoundaryValues(
        int connectedAscomClientCount)
    {
        string json =
            CreateValidJson().Replace(
                "\"connectedAscomClientCount\":0",
                $"\"connectedAscomClientCount\":{connectedAscomClientCount}");

        StatusWireMessage decoded =
            DeserializeJson(json);

        Assert.Equal(
            connectedAscomClientCount,
            decoded.ConnectedAscomClientCount);
    }

    [Fact]
    public void Deserialize_RejectsUnsupportedVersion()
    {
        string json =
            CreateValidJson().Replace(
                "\"version\":1",
                "\"version\":2");

        Assert.Throws<InvalidDataException>(
            () => DeserializeJson(json));
    }

    [Fact]
    public void Deserialize_RejectsUnsupportedKind()
    {
        string json =
            CreateValidJson().Replace(
                "\"kind\":\"status\"",
                "\"kind\":\"control\"");

        Assert.Throws<InvalidDataException>(
            () => DeserializeJson(json));
    }

    [Fact]
    public void Deserialize_ToleratesUnknownExtraFields()
    {
        string json =
            CreateValidJson();
        json = json.Insert(
            json.Length - 1,
            ",\"futureField\":\"ignored\"");

        StatusWireMessage decoded =
            DeserializeJson(json);

        Assert.Equal(
            StatusWireProtocol.StatusKind,
            decoded.Kind);
    }

    [Theory]
    [InlineData("gotoState")]
    [InlineData("moveAxisState")]
    public void Deserialize_RejectsUnrecognizedStateTokens(
        string propertyName)
    {
        string json =
            CreateValidJson().Replace(
                $"\"{propertyName}\":\"idle\"",
                $"\"{propertyName}\":\"unexpected\"");

        Assert.Throws<InvalidDataException>(
            () => DeserializeJson(json));
    }

    [Fact]
    public void Deserialize_RejectsNonUtcCapturedValue()
    {
        string json =
            CreateValidJson().Replace(
                FixedCapturedUtc,
                "2026-08-12T01:02:03.4567890");

        Assert.Throws<InvalidDataException>(
            () => DeserializeJson(json));
    }

    [Theory]
    [InlineData("version")]
    [InlineData("kind")]
    [InlineData("capturedUtc")]
    [InlineData("gotoState")]
    [InlineData("moveAxisState")]
    public void SerializeStatus_RejectsInvalidProtocolMessage(
        string invalidMember)
    {
        StatusWireMessage message =
            invalidMember switch
            {
                "version" => CreateMessage(version: 2),
                "kind" => CreateMessage(kind: "control"),
                "capturedUtc" => CreateMessage(
                    capturedUtc: "2026-08-12T01:02:03.4567890"),
                "gotoState" => CreateMessage(
                    gotoState: "unexpected"),
                "moveAxisState" => CreateMessage(
                    moveAxisState: "unexpected"),
                _ => throw new ArgumentOutOfRangeException(
                    nameof(invalidMember))
            };

        Assert.Throws<InvalidDataException>(
            () => StatusWireCodec.SerializeStatus(message));
    }

    private static StatusWireMessage CreateFixedMessage()
    {
        return new StatusWireMessage(
            StatusWireProtocol.ProtocolVersion,
            StatusWireProtocol.StatusKind,
            FixedCapturedUtc,
            2,
            "COM17",
            true,
            StatusWireProtocol.GotoMoving,
            StatusWireProtocol.MoveAxisPrimaryPositive,
            true);
    }

    private static StatusWireMessage CreateMessage(
        int version = StatusWireProtocol.ProtocolVersion,
        string kind = StatusWireProtocol.StatusKind,
        string capturedUtc = FixedCapturedUtc,
        int connectedAscomClientCount = 0,
        string? configuredComPort = null,
        bool cachedHardwareConnected = false,
        string gotoState = StatusWireProtocol.GotoIdle,
        string moveAxisState = StatusWireProtocol.MoveAxisIdle,
        bool isCachedMotionActive = false)
    {
        return new StatusWireMessage(
            version,
            kind,
            capturedUtc,
            connectedAscomClientCount,
            configuredComPort,
            cachedHardwareConnected,
            gotoState,
            moveAxisState,
            isCachedMotionActive);
    }

    private static StatusWireMessage RoundTrip(
        StatusWireMessage message)
    {
        return StatusWireCodec.DeserializeStatus(
            StatusWireCodec.SerializeStatus(message));
    }

    private static string CreateValidJson()
    {
        return Utf8WithoutBom.GetString(
            StatusWireCodec.SerializeStatus(
                CreateMessage()));
    }

    private static StatusWireMessage DeserializeJson(
        string json)
    {
        return StatusWireCodec.DeserializeStatus(
            Utf8WithoutBom.GetBytes(json));
    }

    private static string[] ReadPropertyNames(string json)
    {
        return Regex.Matches(
                json,
                "\\\"(?<name>[A-Za-z][A-Za-z0-9]*)\\\":")
            .Cast<Match>()
            .Select(match => match.Groups["name"].Value)
            .ToArray();
    }
}
