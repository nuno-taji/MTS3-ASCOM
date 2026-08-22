using System.Text;
using MTS3.Core.FramingProtocol;

namespace MTS3.Core.Tests;

public sealed class FramingWireMessageKindTests
{
    private static readonly UTF8Encoding Utf8WithoutBom =
        new(false, true);

    [Theory]
    [InlineData(
        "{\"version\":1,\"kind\":\"startFraming\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"axis\":\"primary\",\"direction\":\"positive\",\"speed\":\"fine\"}",
        "startFraming")]
    [InlineData(
        "{\"version\":1,\"kind\":\"stopFraming\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\"}",
        "stopFraming")]
    [InlineData(
        "{\"version\":1,\"kind\":\"framingHeartbeat\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\"}",
        "framingHeartbeat")]
    [InlineData(
        "{\"version\":1,\"kind\":\"startFramingResult\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"accepted\":true}",
        "startFramingResult")]
    [InlineData(
        "{\"version\":1,\"kind\":\"stopFramingResult\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"accepted\":false}",
        "stopFramingResult")]
    public void ReadMessageKind_ReturnsExactKind(
        string json,
        string expected)
    {
        string actual =
            FramingWireCodec.ReadMessageKind(
                Bytes(json));

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void ReadMessageKind_ReturnsUnknownStringForCallerToReject()
    {
        string actual =
            FramingWireCodec.ReadMessageKind(
                Bytes(
                    "{\"version\":1,\"kind\":\"futureFramingMessage\"}"));

        Assert.Equal(
            "futureFramingMessage",
            actual);
    }

    [Theory]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("{not-json")]
    [InlineData(
        "{\"version\":1,\"kind\":\"startFraming\"}{}")]
    public void ReadMessageKind_RejectsMalformedOrNonSingleObject(
        string json)
    {
        Assert.Throws<InvalidDataException>(
            () => FramingWireCodec.ReadMessageKind(
                Bytes(json)));
    }

    [Fact]
    public void ReadMessageKind_RejectsMissingKind()
    {
        Assert.Throws<InvalidDataException>(
            () => FramingWireCodec.ReadMessageKind(
                Bytes(
                    "{\"version\":1}")));
    }

    [Fact]
    public void ReadMessageKind_RejectsDuplicateKind()
    {
        Assert.Throws<InvalidDataException>(
            () => FramingWireCodec.ReadMessageKind(
                Bytes(
                    "{\"kind\":\"startFraming\",\"kind\":\"stopFraming\"}")));
    }

    [Theory]
    [InlineData("{\"kind\":123}")]
    [InlineData("{\"kind\":true}")]
    [InlineData("{\"kind\":null}")]
    [InlineData("{\"kind\":{}}")]
    [InlineData("{\"kind\":[]}")]
    public void ReadMessageKind_RejectsNonStringKind(
        string json)
    {
        Assert.Throws<InvalidDataException>(
            () => FramingWireCodec.ReadMessageKind(
                Bytes(json)));
    }

    [Fact]
    public void ReadMessageKind_ToleratesUnknownExtraFields()
    {
        string actual =
            FramingWireCodec.ReadMessageKind(
                Bytes(
                    "{\"future\":{\"nested\":true},\"kind\":\"startFraming\",\"another\":123}"));

        Assert.Equal(
            FramingWireProtocol.StartKind,
            actual);
    }

    [Fact]
    public void ReadMessageKind_RejectsNullPayload()
    {
        Assert.Throws<ArgumentNullException>(
            () => FramingWireCodec.ReadMessageKind(null!));
    }

    private static byte[] Bytes(
        string json)
    {
        return Utf8WithoutBom.GetBytes(json);
    }
}
