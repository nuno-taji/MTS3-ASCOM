using System.Text;
using MTS3.Core.FramingProtocol;

namespace MTS3.Core.Tests;

public sealed class FramingWireResultCodecContractTests
{
    private static readonly UTF8Encoding Utf8WithoutBom =
        new(false, true);

    private const string SessionId =
        "01234567-89ab-cdef-0123-456789abcdef";

    [Fact]
    public void StartResult_RoundTrip_PreservesEveryField()
    {
        var message =
            new FramingStartResultWireMessage(
                FramingWireProtocol.ProtocolVersion,
                FramingWireProtocol.StartResultKind,
                SessionId,
                true);

        byte[] payload =
            FramingWireCodec.SerializeStartResult(message);

        Assert.Equal(
            "{\"version\":1,\"kind\":\"startFramingResult\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"accepted\":true}",
            Utf8WithoutBom.GetString(payload));

        FramingStartResultWireMessage decoded =
            FramingWireCodec.DeserializeStartResult(payload);

        Assert.Equal(message.Version, decoded.Version);
        Assert.Equal(message.Kind, decoded.Kind);
        Assert.Equal(
            message.FramingSessionId,
            decoded.FramingSessionId);
        Assert.Equal(message.Accepted, decoded.Accepted);
    }

    [Fact]
    public void StopResult_RoundTrip_PreservesEveryField()
    {
        var message =
            new FramingStopResultWireMessage(
                FramingWireProtocol.ProtocolVersion,
                FramingWireProtocol.StopResultKind,
                SessionId,
                false);

        byte[] payload =
            FramingWireCodec.SerializeStopResult(message);

        Assert.Equal(
            "{\"version\":1,\"kind\":\"stopFramingResult\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"accepted\":false}",
            Utf8WithoutBom.GetString(payload));

        FramingStopResultWireMessage decoded =
            FramingWireCodec.DeserializeStopResult(payload);

        Assert.Equal(message.Version, decoded.Version);
        Assert.Equal(message.Kind, decoded.Kind);
        Assert.Equal(
            message.FramingSessionId,
            decoded.FramingSessionId);
        Assert.Equal(message.Accepted, decoded.Accepted);
    }

    [Fact]
    public void SerializeResults_RejectInvalidIdentity()
    {
        Assert.Throws<InvalidDataException>(
            () => FramingWireCodec.SerializeStartResult(
                new FramingStartResultWireMessage(
                    FramingWireProtocol.ProtocolVersion + 1,
                    FramingWireProtocol.StartResultKind,
                    SessionId,
                    true)));

        Assert.Throws<InvalidDataException>(
            () => FramingWireCodec.SerializeStartResult(
                new FramingStartResultWireMessage(
                    FramingWireProtocol.ProtocolVersion,
                    "unexpected",
                    SessionId,
                    true)));

        Assert.Throws<InvalidDataException>(
            () => FramingWireCodec.SerializeStopResult(
                new FramingStopResultWireMessage(
                    FramingWireProtocol.ProtocolVersion,
                    FramingWireProtocol.StopResultKind,
                    "not-a-guid",
                    true)));

        Assert.Throws<InvalidDataException>(
            () => FramingWireCodec.SerializeStopResult(
                new FramingStopResultWireMessage(
                    FramingWireProtocol.ProtocolVersion,
                    FramingWireProtocol.StopResultKind,
                    Guid.Empty.ToString("D"),
                    true)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("{not-json")]
    [InlineData(
        "{\"version\":1,\"kind\":\"startFramingResult\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"accepted\":true}{}")]
    public void DeserializeStartResult_RejectsMalformedOrNonSingleObject(
        string json)
    {
        Assert.Throws<InvalidDataException>(
            () => FramingWireCodec.DeserializeStartResult(
                Bytes(json)));
    }

    [Theory]
    [InlineData(
        "{\"kind\":\"startFramingResult\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"accepted\":true}")]
    [InlineData(
        "{\"version\":1,\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"accepted\":true}")]
    [InlineData(
        "{\"version\":1,\"kind\":\"startFramingResult\",\"accepted\":true}")]
    [InlineData(
        "{\"version\":1,\"kind\":\"startFramingResult\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\"}")]
    public void DeserializeStartResult_RejectsMissingRequiredKnownField(
        string json)
    {
        Assert.Throws<InvalidDataException>(
            () => FramingWireCodec.DeserializeStartResult(
                Bytes(json)));
    }

    [Theory]
    [InlineData(
        "{\"version\":1,\"version\":1,\"kind\":\"startFramingResult\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"accepted\":true}")]
    [InlineData(
        "{\"version\":1,\"kind\":\"startFramingResult\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"accepted\":true,\"accepted\":true}")]
    public void DeserializeStartResult_RejectsDuplicateKnownField(
        string json)
    {
        Assert.Throws<InvalidDataException>(
            () => FramingWireCodec.DeserializeStartResult(
                Bytes(json)));
    }

    [Theory]
    [InlineData(
        "{\"version\":\"1\",\"kind\":\"startFramingResult\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"accepted\":true}")]
    [InlineData(
        "{\"version\":1,\"kind\":123,\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"accepted\":true}")]
    [InlineData(
        "{\"version\":1,\"kind\":\"startFramingResult\",\"framingSessionId\":123,\"accepted\":true}")]
    [InlineData(
        "{\"version\":1,\"kind\":\"startFramingResult\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"accepted\":\"true\"}")]
    public void DeserializeStartResult_RejectsWrongPrimitiveTypes(
        string json)
    {
        Assert.Throws<InvalidDataException>(
            () => FramingWireCodec.DeserializeStartResult(
                Bytes(json)));
    }

    [Theory]
    [InlineData(
        "{\"version\":2,\"kind\":\"startFramingResult\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"accepted\":true}")]
    [InlineData(
        "{\"version\":1,\"kind\":\"unexpected\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"accepted\":true}")]
    [InlineData(
        "{\"version\":1,\"kind\":\"startFramingResult\",\"framingSessionId\":\"not-a-guid\",\"accepted\":true}")]
    [InlineData(
        "{\"version\":1,\"kind\":\"startFramingResult\",\"framingSessionId\":\"00000000-0000-0000-0000-000000000000\",\"accepted\":true}")]
    public void DeserializeStartResult_RejectsUnsupportedIdentity(
        string json)
    {
        Assert.Throws<InvalidDataException>(
            () => FramingWireCodec.DeserializeStartResult(
                Bytes(json)));
    }

    [Fact]
    public void DeserializeStartResult_ToleratesUnknownExtraField()
    {
        FramingStartResultWireMessage message =
            FramingWireCodec.DeserializeStartResult(
                Bytes(
                    "{\"version\":1,\"kind\":\"startFramingResult\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"accepted\":true,\"futureField\":{\"nested\":true}}"));

        Assert.Equal(SessionId, message.FramingSessionId);
        Assert.True(message.Accepted);
    }

    [Fact]
    public void DeserializeStopResult_RejectsWrongKindOrIdentity()
    {
        Assert.Throws<InvalidDataException>(
            () => FramingWireCodec.DeserializeStopResult(
                Bytes(
                    "{\"version\":1,\"kind\":\"startFramingResult\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"accepted\":true}")));

        Assert.Throws<InvalidDataException>(
            () => FramingWireCodec.DeserializeStopResult(
                Bytes(
                    "{\"version\":1,\"kind\":\"stopFramingResult\",\"framingSessionId\":\"not-a-guid\",\"accepted\":true}")));
    }

    [Theory]
    [InlineData(
        "{\"version\":1,\"kind\":\"stopFramingResult\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\"}")]
    [InlineData(
        "{\"version\":1,\"kind\":\"stopFramingResult\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"accepted\":1}")]
    public void DeserializeStopResult_RejectsMissingOrInvalidAccepted(
        string json)
    {
        Assert.Throws<InvalidDataException>(
            () => FramingWireCodec.DeserializeStopResult(
                Bytes(json)));
    }

    private static byte[] Bytes(
        string json)
    {
        return Utf8WithoutBom.GetBytes(json);
    }
}
