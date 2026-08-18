using System.Text;
using MTS3.Core.RapUpProtocol;

namespace MTS3.Core.Tests;

public sealed class RapUpWireCodecResponseContractTests
{
    private static readonly UTF8Encoding Utf8WithoutBom =
        new(false, true);

    private const string EmptyGoldenJson =
        "{\"version\":1,\"kind\":\"rapUpSnapshot\",\"incidents\":[]}";

    [Fact]
    public void SerializeSnapshotResponse_EmptyResponse_ProducesExactGoldenJson()
    {
        byte[] payload =
            RapUpWireCodec.SerializeSnapshotResponse(
                CreateEmptyResponse());

        Assert.Equal(
            EmptyGoldenJson,
            Utf8WithoutBom.GetString(payload));
    }

    [Fact]
    public void RoundTrip_EmptyResponse_PreservesEveryTopLevelField()
    {
        RapUpSnapshotResponseWireMessage decoded =
            RapUpWireCodec.DeserializeSnapshotResponse(
                RapUpWireCodec.SerializeSnapshotResponse(
                    CreateEmptyResponse()));

        Assert.Equal(
            RapUpWireProtocol.ProtocolVersion,
            decoded.Version);
        Assert.Equal(
            RapUpWireProtocol.SnapshotResponseKind,
            decoded.Kind);

        RapUpIncidentWireRecord[]? incidents =
            decoded.Incidents;

        Assert.NotNull(incidents);
        Assert.Empty(incidents);
    }

    [Fact]
    public void SerializeSnapshotResponse_RejectsNullMessage()
    {
        Assert.Throws<ArgumentNullException>(
            () => RapUpWireCodec.SerializeSnapshotResponse(null!));
    }

    [Fact]
    public void DeserializeSnapshotResponse_RejectsNullPayload()
    {
        Assert.Throws<ArgumentNullException>(
            () => RapUpWireCodec.DeserializeSnapshotResponse(null!));
    }

    [Fact]
    public void DeserializeSnapshotResponse_RejectsMalformedJson()
    {
        Assert.Throws<InvalidDataException>(
            () => DeserializeJson("{not-json"));
    }

    [Fact]
    public void DeserializeSnapshotResponse_RejectsNonObjectRoot()
    {
        Assert.Throws<InvalidDataException>(
            () => DeserializeJson("[]"));
    }

    [Theory]
    [InlineData(
        "{\"kind\":\"rapUpSnapshot\",\"incidents\":[]}")]
    [InlineData(
        "{\"version\":1,\"incidents\":[]}")]
    [InlineData(
        "{\"version\":1,\"kind\":\"rapUpSnapshot\"}")]
    public void DeserializeSnapshotResponse_RejectsMissingRequiredKnownField(
        string json)
    {
        Assert.Throws<InvalidDataException>(
            () => DeserializeJson(json));
    }

    [Theory]
    [InlineData(
        "{\"version\":1,\"version\":1,\"kind\":\"rapUpSnapshot\",\"incidents\":[]}")]
    [InlineData(
        "{\"version\":1,\"kind\":\"rapUpSnapshot\",\"kind\":\"rapUpSnapshot\",\"incidents\":[]}")]
    [InlineData(
        "{\"version\":1,\"kind\":\"rapUpSnapshot\",\"incidents\":[],\"incidents\":[]}")]
    public void DeserializeSnapshotResponse_RejectsDuplicateKnownField(
        string json)
    {
        Assert.Throws<InvalidDataException>(
            () => DeserializeJson(json));
    }

    [Theory]
    [InlineData(
        "{\"version\":\"1\",\"kind\":\"rapUpSnapshot\",\"incidents\":[]}")]
    [InlineData(
        "{\"version\":1.0,\"kind\":\"rapUpSnapshot\",\"incidents\":[]}")]
    [InlineData(
        "{\"version\":true,\"kind\":\"rapUpSnapshot\",\"incidents\":[]}")]
    [InlineData(
        "{\"version\":null,\"kind\":\"rapUpSnapshot\",\"incidents\":[]}")]
    [InlineData(
        "{\"version\":1,\"kind\":123,\"incidents\":[]}")]
    [InlineData(
        "{\"version\":1,\"kind\":null,\"incidents\":[]}")]
    [InlineData(
        "{\"version\":1,\"kind\":\"rapUpSnapshot\",\"incidents\":{}}")]
    [InlineData(
        "{\"version\":1,\"kind\":\"rapUpSnapshot\",\"incidents\":\"not-array\"}")]
    public void DeserializeSnapshotResponse_RejectsWrongTopLevelTypes(
        string json)
    {
        Assert.Throws<InvalidDataException>(
            () => DeserializeJson(json));
    }

    [Fact]
    public void DeserializeSnapshotResponse_RejectsNullIncidentsArray()
    {
        Assert.Throws<InvalidDataException>(
            () => DeserializeJson(
                "{\"version\":1,\"kind\":\"rapUpSnapshot\",\"incidents\":null}"));
    }

    [Fact]
    public void DeserializeSnapshotResponse_RejectsNullIncidentElement()
    {
        Assert.Throws<InvalidDataException>(
            () => DeserializeJson(
                "{\"version\":1,\"kind\":\"rapUpSnapshot\",\"incidents\":[null]}"));
    }

    [Fact]
    public void DeserializeSnapshotResponse_RejectsUnsupportedVersion()
    {
        Assert.Throws<InvalidDataException>(
            () => DeserializeJson(
                "{\"version\":2,\"kind\":\"rapUpSnapshot\",\"incidents\":[]}"));
    }

    [Fact]
    public void DeserializeSnapshotResponse_RejectsUnsupportedKind()
    {
        Assert.Throws<InvalidDataException>(
            () => DeserializeJson(
                "{\"version\":1,\"kind\":\"unexpected\",\"incidents\":[]}"));
    }

    [Fact]
    public void DeserializeSnapshotResponse_ToleratesUnknownExtraFields()
    {
        RapUpSnapshotResponseWireMessage decoded =
            DeserializeJson(
                "{\"version\":1,\"kind\":\"rapUpSnapshot\",\"incidents\":[],\"futureField\":{\"nested\":true}}");

        Assert.Equal(
            RapUpWireProtocol.ProtocolVersion,
            decoded.Version);
        Assert.Equal(
            RapUpWireProtocol.SnapshotResponseKind,
            decoded.Kind);

        Assert.NotNull(decoded.Incidents);
        Assert.Empty(decoded.Incidents!);
    }

    [Fact]
    public void DeserializeSnapshotResponse_RejectsTrailingJsonValue()
    {
        Assert.Throws<InvalidDataException>(
            () => DeserializeJson(
                "{\"version\":1,\"kind\":\"rapUpSnapshot\",\"incidents\":[]}{}"));
    }

    [Fact]
    public void SerializeSnapshotResponse_RejectsUnsupportedVersion()
    {
        var message =
            new RapUpSnapshotResponseWireMessage(
                RapUpWireProtocol.ProtocolVersion + 1,
                RapUpWireProtocol.SnapshotResponseKind,
                Array.Empty<RapUpIncidentWireRecord>());

        Assert.Throws<InvalidDataException>(
            () => RapUpWireCodec.SerializeSnapshotResponse(message));
    }

    [Fact]
    public void SerializeSnapshotResponse_RejectsUnsupportedKind()
    {
        var message =
            new RapUpSnapshotResponseWireMessage(
                RapUpWireProtocol.ProtocolVersion,
                "unexpected",
                Array.Empty<RapUpIncidentWireRecord>());

        Assert.Throws<InvalidDataException>(
            () => RapUpWireCodec.SerializeSnapshotResponse(message));
    }

    [Fact]
    public void SerializeSnapshotResponse_RejectsNullIncidentsArray()
    {
        var message =
            new RapUpSnapshotResponseWireMessage(
                RapUpWireProtocol.ProtocolVersion,
                RapUpWireProtocol.SnapshotResponseKind,
                null!);

        Assert.Throws<InvalidDataException>(
            () => RapUpWireCodec.SerializeSnapshotResponse(message));
    }

    [Fact]
    public void SerializeSnapshotResponse_RejectsNullIncidentElement()
    {
        var message =
            new RapUpSnapshotResponseWireMessage(
                RapUpWireProtocol.ProtocolVersion,
                RapUpWireProtocol.SnapshotResponseKind,
                new RapUpIncidentWireRecord[]
                {
                    null!
                });

        Assert.Throws<InvalidDataException>(
            () => RapUpWireCodec.SerializeSnapshotResponse(message));
    }

    private static RapUpSnapshotResponseWireMessage CreateEmptyResponse()
    {
        return new RapUpSnapshotResponseWireMessage(
            RapUpWireProtocol.ProtocolVersion,
            RapUpWireProtocol.SnapshotResponseKind,
            Array.Empty<RapUpIncidentWireRecord>());
    }

    private static RapUpSnapshotResponseWireMessage DeserializeJson(
        string json)
    {
        return RapUpWireCodec.DeserializeSnapshotResponse(
            Utf8WithoutBom.GetBytes(json));
    }
}
