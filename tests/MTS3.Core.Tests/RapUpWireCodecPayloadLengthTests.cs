using System.Text;
using MTS3.Core.RapUpProtocol;

namespace MTS3.Core.Tests;

public sealed class RapUpWireCodecPayloadLengthTests
{
    private static readonly UTF8Encoding Utf8WithoutBom =
        new(false, true);

    [Fact]
    public void Protocol_UsesOneMiBMaximumPayloadLength()
    {
        Assert.Equal(
            1024 * 1024,
            RapUpWireProtocol.MaximumPayloadLength);
    }

    [Fact]
    public void DeserializeSnapshotRequest_RejectsZeroLengthPayload()
    {
        Assert.Throws<InvalidDataException>(
            () => RapUpWireCodec.DeserializeSnapshotRequest(
                Array.Empty<byte>()));
    }

    [Fact]
    public void DeserializeSnapshotResponse_RejectsZeroLengthPayload()
    {
        Assert.Throws<InvalidDataException>(
            () => RapUpWireCodec.DeserializeSnapshotResponse(
                Array.Empty<byte>()));
    }

    [Fact]
    public void DeserializeSnapshotRequest_AcceptsPayloadAtMaximum()
    {
        const string prefix =
            "{\"version\":1,\"kind\":\"rapUpSnapshotRequest\"," +
            "\"futureField\":\"";

        const string suffix =
            "\"}";

        int fillerLength =
            RapUpWireProtocol.MaximumPayloadLength -
            Utf8WithoutBom.GetByteCount(prefix) -
            Utf8WithoutBom.GetByteCount(suffix);

        Assert.True(
            fillerLength > 0);

        string json =
            prefix +
            new string(
                'a',
                fillerLength) +
            suffix;

        byte[] payload =
            Utf8WithoutBom.GetBytes(json);

        Assert.Equal(
            RapUpWireProtocol.MaximumPayloadLength,
            payload.Length);

        RapUpSnapshotRequestWireMessage decoded =
            RapUpWireCodec.DeserializeSnapshotRequest(
                payload);

        Assert.Equal(
            RapUpWireProtocol.ProtocolVersion,
            decoded.Version);

        Assert.Equal(
            RapUpWireProtocol.SnapshotRequestKind,
            decoded.Kind);
    }

    [Fact]
    public void DeserializeSnapshotRequest_RejectsPayloadAboveMaximum()
    {
        byte[] payload =
            new byte[
                RapUpWireProtocol.MaximumPayloadLength + 1];

        Assert.Throws<InvalidDataException>(
            () => RapUpWireCodec.DeserializeSnapshotRequest(
                payload));
    }

    [Fact]
    public void DeserializeSnapshotResponse_RejectsPayloadAboveMaximum()
    {
        byte[] payload =
            new byte[
                RapUpWireProtocol.MaximumPayloadLength + 1];

        Assert.Throws<InvalidDataException>(
            () => RapUpWireCodec.DeserializeSnapshotResponse(
                payload));
    }

    [Fact]
    public void SerializeSnapshotResponse_RejectsSerializedPayloadAboveMaximum()
    {
        string oversizedValue =
            new(
                '"',
                RapUpWireProtocol.MaximumPayloadLength);

        var response =
            new RapUpSnapshotResponseWireMessage(
                RapUpWireProtocol.ProtocolVersion,
                RapUpWireProtocol.SnapshotResponseKind,
                new[]
                {
                    new RapUpIncidentWireRecord(
                        "2026-08-18T04:05:06.7890123Z",
                        "PayloadLimit",
                        null,
                        new RapUpStatusSnapshotWireRecord(
                            "2026-08-18T04:05:06.8000000Z",
                            0,
                            oversizedValue,
                            false,
                            "idle",
                            "idle",
                            false),
                        null,
                        null)
                });

        Assert.Throws<InvalidDataException>(
            () => RapUpWireCodec.SerializeSnapshotResponse(
                response));
    }

    [Fact]
    public void SnapshotRequest_RemainsFarBelowMaximumPayloadLength()
    {
        byte[] payload =
            RapUpWireCodec.SerializeSnapshotRequest(
                new RapUpSnapshotRequestWireMessage(
                    RapUpWireProtocol.ProtocolVersion,
                    RapUpWireProtocol.SnapshotRequestKind));

        Assert.Equal(
            43,
            payload.Length);

        Assert.True(
            payload.Length <
            RapUpWireProtocol.MaximumPayloadLength);
    }
}
