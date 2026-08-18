using System.Text;
using MTS3.Core.RapUpProtocol;

namespace MTS3.Core.Tests;

public sealed class RapUpWireCodecSingleJsonValueTests
{
    private static readonly UTF8Encoding Utf8WithoutBom =
        new(false, true);

    private const string ValidRequest =
        "{\"version\":1,\"kind\":\"rapUpSnapshotRequest\"}";

    [Fact]
    public void DeserializeSnapshotRequest_AcceptsLeadingAndTrailingWhitespace()
    {
        RapUpSnapshotRequestWireMessage decoded =
            DeserializeJson(
                " \t\r\n" +
                ValidRequest +
                "\r\n\t ");

        Assert.Equal(
            RapUpWireProtocol.ProtocolVersion,
            decoded.Version);

        Assert.Equal(
            RapUpWireProtocol.SnapshotRequestKind,
            decoded.Kind);
    }

    [Fact]
    public void DeserializeSnapshotRequest_AcceptsStructuralCharactersInsideString()
    {
        RapUpSnapshotRequestWireMessage decoded =
            DeserializeJson(
                "{\"version\":1,\"kind\":\"rapUpSnapshotRequest\"," +
                "\"futureField\":\"a\\\"}[]b\"}");

        Assert.Equal(
            RapUpWireProtocol.ProtocolVersion,
            decoded.Version);

        Assert.Equal(
            RapUpWireProtocol.SnapshotRequestKind,
            decoded.Kind);
    }

    [Theory]
    [InlineData(" true")]
    [InlineData(" []")]
    [InlineData(" {}")]
    public void DeserializeSnapshotRequest_RejectsAnyTrailingJsonValue(
        string trailingValue)
    {
        Assert.Throws<InvalidDataException>(
            () => DeserializeJson(
                ValidRequest +
                trailingValue));
    }

    private static RapUpSnapshotRequestWireMessage DeserializeJson(
        string json)
    {
        return RapUpWireCodec.DeserializeSnapshotRequest(
            Utf8WithoutBom.GetBytes(json));
    }
}
