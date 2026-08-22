using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using MTS3.Core.FramingProtocol;

namespace MTS3.Core.Tests;

public sealed class FramingWireContractTests
{
    private static readonly UTF8Encoding Utf8WithoutBom =
        new(false, true);

    private const string TestFramingSessionId =
        "01234567-89ab-cdef-0123-456789abcdef";

    [Fact]
    public void Version1Identity_UsesExactProtocolTokens()
    {
        Assert.Equal(
            1,
            FramingWireProtocol.ProtocolVersion);

        Assert.Equal(
            "startFraming",
            FramingWireProtocol.StartKind);

        Assert.Equal(
            "stopFraming",
            FramingWireProtocol.StopKind);

        Assert.Equal(
            "framingHeartbeat",
            FramingWireProtocol.HeartbeatKind);

        Assert.Equal(
            "primary",
            FramingWireProtocol.AxisPrimary);

        Assert.Equal(
            "secondary",
            FramingWireProtocol.AxisSecondary);

        Assert.Equal(
            "positive",
            FramingWireProtocol.DirectionPositive);

        Assert.Equal(
            "negative",
            FramingWireProtocol.DirectionNegative);

        Assert.Equal(
            "fine",
            FramingWireProtocol.SpeedFine);

        Assert.Equal(
            "fast",
            FramingWireProtocol.SpeedFast);
    }

    [Fact]
    public void Constructors_PreserveEveryField()
    {
        var start =
            new FramingStartWireMessage(
                FramingWireProtocol.ProtocolVersion,
                FramingWireProtocol.StartKind,
                TestFramingSessionId,
                FramingWireProtocol.AxisPrimary,
                FramingWireProtocol.DirectionPositive,
                FramingWireProtocol.SpeedFine);

        Assert.Equal(1, start.Version);
        Assert.Equal("startFraming", start.Kind);
        Assert.Equal(
            TestFramingSessionId,
            start.FramingSessionId);
        Assert.Equal("primary", start.Axis);
        Assert.Equal("positive", start.Direction);
        Assert.Equal("fine", start.Speed);

        var stop =
            new FramingStopWireMessage(
                FramingWireProtocol.ProtocolVersion,
                FramingWireProtocol.StopKind,
                TestFramingSessionId);

        Assert.Equal(1, stop.Version);
        Assert.Equal("stopFraming", stop.Kind);
        Assert.Equal(
            TestFramingSessionId,
            stop.FramingSessionId);

        var heartbeat =
            new FramingHeartbeatWireMessage(
                FramingWireProtocol.ProtocolVersion,
                FramingWireProtocol.HeartbeatKind,
                TestFramingSessionId);

        Assert.Equal(1, heartbeat.Version);
        Assert.Equal(
            "framingHeartbeat",
            heartbeat.Kind);
        Assert.Equal(
            TestFramingSessionId,
            heartbeat.FramingSessionId);
    }

    [Fact]
    public void DataMembers_UseExactVersion1Contract()
    {
        AssertDataMember<FramingStartWireMessage>(
            nameof(FramingStartWireMessage.Version),
            "version",
            1);

        AssertDataMember<FramingStartWireMessage>(
            nameof(FramingStartWireMessage.Kind),
            "kind",
            2);

        AssertDataMember<FramingStartWireMessage>(
            nameof(FramingStartWireMessage.FramingSessionId),
            "framingSessionId",
            3);

        AssertDataMember<FramingStartWireMessage>(
            nameof(FramingStartWireMessage.Axis),
            "axis",
            4);

        AssertDataMember<FramingStartWireMessage>(
            nameof(FramingStartWireMessage.Direction),
            "direction",
            5);

        AssertDataMember<FramingStartWireMessage>(
            nameof(FramingStartWireMessage.Speed),
            "speed",
            6);

        AssertDataMember<FramingStopWireMessage>(
            nameof(FramingStopWireMessage.Version),
            "version",
            1);

        AssertDataMember<FramingStopWireMessage>(
            nameof(FramingStopWireMessage.Kind),
            "kind",
            2);

        AssertDataMember<FramingStopWireMessage>(
            nameof(FramingStopWireMessage.FramingSessionId),
            "framingSessionId",
            3);

        AssertDataMember<FramingHeartbeatWireMessage>(
            nameof(FramingHeartbeatWireMessage.Version),
            "version",
            1);

        AssertDataMember<FramingHeartbeatWireMessage>(
            nameof(FramingHeartbeatWireMessage.Kind),
            "kind",
            2);

        AssertDataMember<FramingHeartbeatWireMessage>(
            nameof(FramingHeartbeatWireMessage.FramingSessionId),
            "framingSessionId",
            3);
    }

    [Fact]
    public void FixedMessages_ProduceExactGoldenJson()
    {
        var start =
            new FramingStartWireMessage(
                1,
                "startFraming",
                TestFramingSessionId,
                "primary",
                "positive",
                "fine");

        Assert.Equal(
            "{\"version\":1,\"kind\":\"startFraming\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\",\"axis\":\"primary\",\"direction\":\"positive\",\"speed\":\"fine\"}",
            Serialize(start));

        var stop =
            new FramingStopWireMessage(
                1,
                "stopFraming",
                TestFramingSessionId);

        Assert.Equal(
            "{\"version\":1,\"kind\":\"stopFraming\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\"}",
            Serialize(stop));

        var heartbeat =
            new FramingHeartbeatWireMessage(
                1,
                "framingHeartbeat",
                TestFramingSessionId);

        Assert.Equal(
            "{\"version\":1,\"kind\":\"framingHeartbeat\",\"framingSessionId\":\"01234567-89ab-cdef-0123-456789abcdef\"}",
            Serialize(heartbeat));
    }

    private static void AssertDataMember<T>(
        string propertyName,
        string expectedName,
        int expectedOrder)
    {
        var property =
            typeof(T).GetProperty(propertyName);

        Assert.NotNull(property);

        DataMemberAttribute? attribute =
            property!
                .GetCustomAttributes(
                    typeof(DataMemberAttribute),
                    false)
                .Cast<DataMemberAttribute>()
                .SingleOrDefault();

        Assert.NotNull(attribute);

        Assert.Equal(
            expectedName,
            attribute!.Name);

        Assert.Equal(
            expectedOrder,
            attribute.Order);

        Assert.True(
            attribute.IsRequired);

        Assert.True(
            attribute.EmitDefaultValue);
    }

    private static string Serialize<T>(
        T message)
    {
        var serializer =
            new DataContractJsonSerializer(
                typeof(T));

        using var stream =
            new MemoryStream();

        serializer.WriteObject(
            stream,
            message);

        return Utf8WithoutBom.GetString(
            stream.ToArray());
    }
}
