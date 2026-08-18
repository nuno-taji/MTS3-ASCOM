using System.Text;
using MTS3.Core.RapUpProtocol;

namespace MTS3.Core.Tests;

public sealed class RapUpWireCodecRequestContractTests
{
    private static readonly UTF8Encoding Utf8WithoutBom =
        new(false, true);

    private const string GoldenJson =
        "{\"version\":1,\"kind\":\"rapUpSnapshotRequest\"}";

    [Fact]
    public void SerializeSnapshotRequest_FixedMessage_ProducesExactGoldenJson()
    {
        byte[] payload =
            RapUpWireCodec.SerializeSnapshotRequest(
                CreateRequest());

        Assert.Equal(
            GoldenJson,
            Utf8WithoutBom.GetString(payload));
    }

    [Fact]
    public void RoundTrip_PreservesEveryRequestField()
    {
        RapUpSnapshotRequestWireMessage decoded =
            RapUpWireCodec.DeserializeSnapshotRequest(
                RapUpWireCodec.SerializeSnapshotRequest(
                    CreateRequest()));

        Assert.Equal(
            RapUpWireProtocol.ProtocolVersion,
            decoded.Version);
        Assert.Equal(
            RapUpWireProtocol.SnapshotRequestKind,
            decoded.Kind);
    }

    [Fact]
    public void SerializeSnapshotRequest_RejectsNullMessage()
    {
        Assert.Throws<ArgumentNullException>(
            () => RapUpWireCodec.SerializeSnapshotRequest(null!));
    }

    [Fact]
    public void DeserializeSnapshotRequest_RejectsNullPayload()
    {
        Assert.Throws<ArgumentNullException>(
            () => RapUpWireCodec.DeserializeSnapshotRequest(null!));
    }

    [Fact]
    public void DeserializeSnapshotRequest_RejectsMalformedJson()
    {
        Assert.Throws<InvalidDataException>(
            () => DeserializeJson("{not-json"));
    }

    [Fact]
    public void DeserializeSnapshotRequest_RejectsNonObjectRoot()
    {
        Assert.Throws<InvalidDataException>(
            () => DeserializeJson("[]"));
    }

    [Theory]
    [InlineData("{\"kind\":\"rapUpSnapshotRequest\"}")]
    [InlineData("{\"version\":1}")]
    public void DeserializeSnapshotRequest_RejectsMissingRequiredKnownField(
        string json)
    {
        Assert.Throws<InvalidDataException>(
            () => DeserializeJson(json));
    }

    [Theory]
    [InlineData(
        "{\"version\":1,\"version\":1,\"kind\":\"rapUpSnapshotRequest\"}")]
    [InlineData(
        "{\"version\":1,\"kind\":\"rapUpSnapshotRequest\",\"kind\":\"rapUpSnapshotRequest\"}")]
    public void DeserializeSnapshotRequest_RejectsDuplicateKnownField(
        string json)
    {
        Assert.Throws<InvalidDataException>(
            () => DeserializeJson(json));
    }

    [Theory]
    [InlineData(
        "{\"version\":\"1\",\"kind\":\"rapUpSnapshotRequest\"}")]
    [InlineData(
        "{\"version\":1.0,\"kind\":\"rapUpSnapshotRequest\"}")]
    [InlineData(
        "{\"version\":true,\"kind\":\"rapUpSnapshotRequest\"}")]
    [InlineData(
        "{\"version\":null,\"kind\":\"rapUpSnapshotRequest\"}")]
    [InlineData(
        "{\"version\":1,\"kind\":123}")]
    [InlineData(
        "{\"version\":1,\"kind\":null}")]
    public void DeserializeSnapshotRequest_RejectsWrongPrimitiveTypes(
        string json)
    {
        Assert.Throws<InvalidDataException>(
            () => DeserializeJson(json));
    }

    [Fact]
    public void DeserializeSnapshotRequest_RejectsUnsupportedVersion()
    {
        Assert.Throws<InvalidDataException>(
            () => DeserializeJson(
                "{\"version\":2,\"kind\":\"rapUpSnapshotRequest\"}"));
    }

    [Fact]
    public void DeserializeSnapshotRequest_RejectsUnsupportedKind()
    {
        Assert.Throws<InvalidDataException>(
            () => DeserializeJson(
                "{\"version\":1,\"kind\":\"unexpected\"}"));
    }

    [Fact]
    public void DeserializeSnapshotRequest_ToleratesUnknownExtraFields()
    {
        RapUpSnapshotRequestWireMessage decoded =
            DeserializeJson(
                "{\"version\":1,\"kind\":\"rapUpSnapshotRequest\",\"futureField\":{\"nested\":true}}");

        Assert.Equal(
            RapUpWireProtocol.ProtocolVersion,
            decoded.Version);
        Assert.Equal(
            RapUpWireProtocol.SnapshotRequestKind,
            decoded.Kind);
    }

    [Fact]
    public void DeserializeSnapshotRequest_RejectsTrailingJsonValue()
    {
        Assert.Throws<InvalidDataException>(
            () => DeserializeJson(
                "{\"version\":1,\"kind\":\"rapUpSnapshotRequest\"}{}"));
    }

    [Fact]
    public void SerializeSnapshotRequest_RejectsUnsupportedVersion()
    {
        var message =
            new RapUpSnapshotRequestWireMessage(
                RapUpWireProtocol.ProtocolVersion + 1,
                RapUpWireProtocol.SnapshotRequestKind);

        Assert.Throws<InvalidDataException>(
            () => RapUpWireCodec.SerializeSnapshotRequest(message));
    }

    [Fact]
    public void SerializeSnapshotRequest_RejectsUnsupportedKind()
    {
        var message =
            new RapUpSnapshotRequestWireMessage(
                RapUpWireProtocol.ProtocolVersion,
                "unexpected");

        Assert.Throws<InvalidDataException>(
            () => RapUpWireCodec.SerializeSnapshotRequest(message));
    }

    private static RapUpSnapshotRequestWireMessage CreateRequest()
    {
        return new RapUpSnapshotRequestWireMessage(
            RapUpWireProtocol.ProtocolVersion,
            RapUpWireProtocol.SnapshotRequestKind);
    }

    private static RapUpSnapshotRequestWireMessage DeserializeJson(
        string json)
    {
        return RapUpWireCodec.DeserializeSnapshotRequest(
            Utf8WithoutBom.GetBytes(json));
    }
}
