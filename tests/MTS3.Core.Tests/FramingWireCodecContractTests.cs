using System.Text;
using MTS3.Core.FramingProtocol;

namespace MTS3.Core.Tests;

public sealed class FramingWireCodecContractTests
{
    private static readonly UTF8Encoding Utf8WithoutBom =
        new(false, true);

    private const string SessionId =
        "01234567-89ab-cdef-0123-456789abcdef";

    [Fact]
    public void Start_RoundTrip_PreservesEveryField()
    {
        var message =
            new FramingStartWireMessage(
                FramingWireProtocol.ProtocolVersion,
                FramingWireProtocol.StartKind,
                SessionId,
                FramingWireProtocol.AxisPrimary,
                FramingWireProtocol.DirectionPositive,
                FramingWireProtocol.SpeedFine);

        byte[] payload =
            FramingWireCodec.SerializeStart(message);

        Assert.Equal(
            "{\"version\":1,\"kind\":\"startFraming\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"axis\":\"primary\",\"direction\":\"positive\",\"speed\":\"fine\"}",
            Utf8WithoutBom.GetString(payload));

        FramingStartWireMessage decoded =
            FramingWireCodec.DeserializeStart(payload);

        Assert.Equal(message.Version, decoded.Version);
        Assert.Equal(message.Kind, decoded.Kind);
        Assert.Equal(
            message.FramingSessionId,
            decoded.FramingSessionId);
        Assert.Equal(message.Axis, decoded.Axis);
        Assert.Equal(
            message.Direction,
            decoded.Direction);
        Assert.Equal(message.Speed, decoded.Speed);
    }

    [Fact]
    public void Stop_RoundTrip_PreservesEveryField()
    {
        var message =
            new FramingStopWireMessage(
                FramingWireProtocol.ProtocolVersion,
                FramingWireProtocol.StopKind,
                SessionId);

        byte[] payload =
            FramingWireCodec.SerializeStop(message);

        Assert.Equal(
            "{\"version\":1,\"kind\":\"stopFraming\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\"}",
            Utf8WithoutBom.GetString(payload));

        FramingStopWireMessage decoded =
            FramingWireCodec.DeserializeStop(payload);

        Assert.Equal(message.Version, decoded.Version);
        Assert.Equal(message.Kind, decoded.Kind);
        Assert.Equal(
            message.FramingSessionId,
            decoded.FramingSessionId);
    }

    [Fact]
    public void Heartbeat_RoundTrip_PreservesEveryField()
    {
        var message =
            new FramingHeartbeatWireMessage(
                FramingWireProtocol.ProtocolVersion,
                FramingWireProtocol.HeartbeatKind,
                SessionId);

        byte[] payload =
            FramingWireCodec.SerializeHeartbeat(message);

        Assert.Equal(
            "{\"version\":1,\"kind\":\"framingHeartbeat\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\"}",
            Utf8WithoutBom.GetString(payload));

        FramingHeartbeatWireMessage decoded =
            FramingWireCodec.DeserializeHeartbeat(payload);

        Assert.Equal(message.Version, decoded.Version);
        Assert.Equal(message.Kind, decoded.Kind);
        Assert.Equal(
            message.FramingSessionId,
            decoded.FramingSessionId);
    }

    [Fact]
    public void SerializeStart_RejectsUnsupportedValues()
    {
        Assert.Throws<InvalidDataException>(
            () => FramingWireCodec.SerializeStart(
                CreateStart(
                    version:
                        FramingWireProtocol.ProtocolVersion + 1)));

        Assert.Throws<InvalidDataException>(
            () => FramingWireCodec.SerializeStart(
                CreateStart(kind: "unexpected")));

        Assert.Throws<InvalidDataException>(
            () => FramingWireCodec.SerializeStart(
                CreateStart(
                    framingSessionId: "not-a-guid")));

        Assert.Throws<InvalidDataException>(
            () => FramingWireCodec.SerializeStart(
                CreateStart(
                    framingSessionId:
                        Guid.Empty.ToString("D"))));

        Assert.Throws<InvalidDataException>(
            () => FramingWireCodec.SerializeStart(
                CreateStart(axis: "tertiary")));

        Assert.Throws<InvalidDataException>(
            () => FramingWireCodec.SerializeStart(
                CreateStart(direction: "unexpected")));

        Assert.Throws<InvalidDataException>(
            () => FramingWireCodec.SerializeStart(
                CreateStart(speed: "unexpected")));
    }

    [Fact]
    public void SerializeStopAndHeartbeat_RejectInvalidIdentity()
    {
        Assert.Throws<InvalidDataException>(
            () => FramingWireCodec.SerializeStop(
                new FramingStopWireMessage(
                    FramingWireProtocol.ProtocolVersion,
                    FramingWireProtocol.StopKind,
                    "not-a-guid")));

        Assert.Throws<InvalidDataException>(
            () => FramingWireCodec.SerializeHeartbeat(
                new FramingHeartbeatWireMessage(
                    FramingWireProtocol.ProtocolVersion,
                    FramingWireProtocol.HeartbeatKind,
                    Guid.Empty.ToString("D"))));
    }

    [Theory]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("{not-json")]
    [InlineData(
        "{\"version\":1,\"kind\":\"startFraming\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"axis\":\"primary\",\"direction\":\"positive\",\"speed\":\"fine\"}{}")]
    public void DeserializeStart_RejectsMalformedOrNonSingleObject(
        string json)
    {
        Assert.Throws<InvalidDataException>(
            () => FramingWireCodec.DeserializeStart(
                Bytes(json)));
    }

    [Theory]
    [InlineData(
        "{\"kind\":\"startFraming\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"axis\":\"primary\",\"direction\":\"positive\",\"speed\":\"fine\"}")]
    [InlineData(
        "{\"version\":1,\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"axis\":\"primary\",\"direction\":\"positive\",\"speed\":\"fine\"}")]
    [InlineData(
        "{\"version\":1,\"kind\":\"startFraming\",\"axis\":\"primary\",\"direction\":\"positive\",\"speed\":\"fine\"}")]
    [InlineData(
        "{\"version\":1,\"kind\":\"startFraming\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"direction\":\"positive\",\"speed\":\"fine\"}")]
    [InlineData(
        "{\"version\":1,\"kind\":\"startFraming\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"axis\":\"primary\",\"speed\":\"fine\"}")]
    [InlineData(
        "{\"version\":1,\"kind\":\"startFraming\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"axis\":\"primary\",\"direction\":\"positive\"}")]
    public void DeserializeStart_RejectsMissingRequiredKnownField(
        string json)
    {
        Assert.Throws<InvalidDataException>(
            () => FramingWireCodec.DeserializeStart(
                Bytes(json)));
    }

    [Theory]
    [InlineData(
        "{\"version\":1,\"version\":1,\"kind\":\"startFraming\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"axis\":\"primary\",\"direction\":\"positive\",\"speed\":\"fine\"}")]
    [InlineData(
        "{\"version\":1,\"kind\":\"startFraming\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"axis\":\"primary\",\"axis\":\"primary\",\"direction\":\"positive\",\"speed\":\"fine\"}")]
    public void DeserializeStart_RejectsDuplicateKnownField(
        string json)
    {
        Assert.Throws<InvalidDataException>(
            () => FramingWireCodec.DeserializeStart(
                Bytes(json)));
    }

    [Theory]
    [InlineData(
        "{\"version\":\"1\",\"kind\":\"startFraming\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"axis\":\"primary\",\"direction\":\"positive\",\"speed\":\"fine\"}")]
    [InlineData(
        "{\"version\":1,\"kind\":123,\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"axis\":\"primary\",\"direction\":\"positive\",\"speed\":\"fine\"}")]
    [InlineData(
        "{\"version\":1,\"kind\":\"startFraming\",\"framingSessionId\":123,\"axis\":\"primary\",\"direction\":\"positive\",\"speed\":\"fine\"}")]
    [InlineData(
        "{\"version\":1,\"kind\":\"startFraming\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"axis\":123,\"direction\":\"positive\",\"speed\":\"fine\"}")]
    [InlineData(
        "{\"version\":1,\"kind\":\"startFraming\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"axis\":\"primary\",\"direction\":123,\"speed\":\"fine\"}")]
    [InlineData(
        "{\"version\":1,\"kind\":\"startFraming\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"axis\":\"primary\",\"direction\":\"positive\",\"speed\":123}")]
    public void DeserializeStart_RejectsWrongPrimitiveTypes(
        string json)
    {
        Assert.Throws<InvalidDataException>(
            () => FramingWireCodec.DeserializeStart(
                Bytes(json)));
    }

    [Theory]
    [InlineData(
        "{\"version\":2,\"kind\":\"startFraming\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"axis\":\"primary\",\"direction\":\"positive\",\"speed\":\"fine\"}")]
    [InlineData(
        "{\"version\":1,\"kind\":\"unexpected\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"axis\":\"primary\",\"direction\":\"positive\",\"speed\":\"fine\"}")]
    [InlineData(
        "{\"version\":1,\"kind\":\"startFraming\",\"framingSessionId\":\"not-a-guid\",\"axis\":\"primary\",\"direction\":\"positive\",\"speed\":\"fine\"}")]
    [InlineData(
        "{\"version\":1,\"kind\":\"startFraming\",\"framingSessionId\":\"00000000-0000-0000-0000-000000000000\",\"axis\":\"primary\",\"direction\":\"positive\",\"speed\":\"fine\"}")]
    [InlineData(
        "{\"version\":1,\"kind\":\"startFraming\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"axis\":\"tertiary\",\"direction\":\"positive\",\"speed\":\"fine\"}")]
    [InlineData(
        "{\"version\":1,\"kind\":\"startFraming\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"axis\":\"primary\",\"direction\":\"unexpected\",\"speed\":\"fine\"}")]
    [InlineData(
        "{\"version\":1,\"kind\":\"startFraming\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"axis\":\"primary\",\"direction\":\"positive\",\"speed\":\"unexpected\"}")]
    public void DeserializeStart_RejectsUnsupportedValues(
        string json)
    {
        Assert.Throws<InvalidDataException>(
            () => FramingWireCodec.DeserializeStart(
                Bytes(json)));
    }

    [Fact]
    public void DeserializeStart_ToleratesUnknownExtraField()
    {
        FramingStartWireMessage message =
            FramingWireCodec.DeserializeStart(
                Bytes(
                    "{\"version\":1,\"kind\":\"startFraming\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"axis\":\"primary\",\"direction\":\"positive\",\"speed\":\"fine\",\"futureField\":{\"nested\":true}}"));

        Assert.Equal(SessionId, message.FramingSessionId);
        Assert.Equal(
            FramingWireProtocol.AxisPrimary,
            message.Axis);
    }

    [Fact]
    public void DeserializeStopAndHeartbeat_RejectWrongKindOrIdentity()
    {
        Assert.Throws<InvalidDataException>(
            () => FramingWireCodec.DeserializeStop(
                Bytes(
                    "{\"version\":1,\"kind\":\"startFraming\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\"}")));

        Assert.Throws<InvalidDataException>(
            () => FramingWireCodec.DeserializeHeartbeat(
                Bytes(
                    "{\"version\":1,\"kind\":\"framingHeartbeat\",\"framingSessionId\":\"not-a-guid\"}")));
    }

    private static FramingStartWireMessage CreateStart(
        int version =
            FramingWireProtocol.ProtocolVersion,
        string kind =
            FramingWireProtocol.StartKind,
        string framingSessionId =
            SessionId,
        string axis =
            FramingWireProtocol.AxisPrimary,
        string direction =
            FramingWireProtocol.DirectionPositive,
        string speed =
            FramingWireProtocol.SpeedFine)
    {
        return new FramingStartWireMessage(
            version,
            kind,
            framingSessionId,
            axis,
            direction,
            speed);
    }

    private static byte[] Bytes(
        string json)
    {
        return Utf8WithoutBom.GetBytes(json);
    }
}
