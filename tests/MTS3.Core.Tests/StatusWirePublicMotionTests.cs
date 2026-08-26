using System.IO;
using System.Reflection;
using System.Text;
using MTS3.Core.StatusProtocol;
using Xunit;

namespace MTS3.Core.Tests;

public sealed class StatusWirePublicMotionTests
{
    private static readonly UTF8Encoding Utf8WithoutBom =
        new(false, true);

    [Fact]
    public void DeserializeStatus_RecognizesOptionalPublicMotion()
    {
        StatusWireMessage decoded =
            DeserializeWithPublicMotion("framing");

        PropertyInfo? property =
            typeof(StatusWireMessage).GetProperty(
                "PublicMotion",
                BindingFlags.Instance | BindingFlags.Public);

        Assert.NotNull(property);

        Assert.Equal(
            "framing",
            property!.GetValue(decoded) as string);
    }

    [Fact]
    public void DeserializeStatus_RejectsInvalidPublicMotionWhenPresent()
    {
        Assert.Throws<InvalidDataException>(
            () => DeserializeWithPublicMotion(
                "warpSpeed"));
    }

    [Fact]
    public void DeserializeStatus_LegacyVersion1WithoutPublicMotion_RemainsAccepted()
    {
        const string json =
            "{\"version\":1," +
            "\"kind\":\"status\"," +
            "\"capturedUtc\":\"2026-08-26T00:00:00.0000000Z\"," +
            "\"connectedAscomClientCount\":1," +
            "\"configuredComPort\":\"COM4\"," +
            "\"cachedHardwareConnected\":true," +
            "\"gotoState\":\"idle\"," +
            "\"moveAxisState\":\"idle\"," +
            "\"isCachedMotionActive\":false}";

        StatusWireMessage decoded =
            StatusWireCodec.DeserializeStatus(
                Utf8WithoutBom.GetBytes(json));

        Assert.Equal(
            StatusWireProtocol.GotoIdle,
            decoded.GotoState);

        Assert.Equal(
            StatusWireProtocol.MoveAxisIdle,
            decoded.MoveAxisState);

        Assert.False(
            decoded.IsCachedMotionActive);
    }

    private static StatusWireMessage DeserializeWithPublicMotion(
        string publicMotion)
    {
        string json =
            "{\"version\":1," +
            "\"kind\":\"status\"," +
            "\"capturedUtc\":\"2026-08-26T00:00:00.0000000Z\"," +
            "\"connectedAscomClientCount\":1," +
            "\"configuredComPort\":\"COM4\"," +
            "\"cachedHardwareConnected\":true," +
            "\"gotoState\":\"idle\"," +
            "\"moveAxisState\":\"idle\"," +
            "\"isCachedMotionActive\":false," +
            "\"publicMotion\":\"" +
            publicMotion +
            "\"}";

        return StatusWireCodec.DeserializeStatus(
            Utf8WithoutBom.GetBytes(json));
    }
}
