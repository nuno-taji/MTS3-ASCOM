using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using MTS3.Core.RapUpProtocol;

namespace MTS3.Core.Tests;

public sealed class RapUpSnapshotResponseWireMessageTests
{
    private static readonly UTF8Encoding Utf8WithoutBom =
        new(false, true);

    [Fact]
    public void Constructor_PreservesEveryField()
    {
        var incidents =
            new[]
            {
                CreateIncident()
            };

        var message =
            new RapUpSnapshotResponseWireMessage(
                1,
                "rapUpSnapshot",
                incidents);

        Assert.Equal(1, message.Version);
        Assert.Equal("rapUpSnapshot", message.Kind);

        RapUpIncidentWireRecord[]? preserved =
            message.Incidents;

        Assert.NotNull(preserved);
        Assert.NotSame(incidents, preserved);
        Assert.Equal(incidents, preserved);
    }

    [Fact]
    public void Incidents_AreDefensivelyCopiedOnInputAndRead()
    {
        RapUpIncidentWireRecord original =
            CreateIncident();

        RapUpIncidentWireRecord replacement =
            new RapUpIncidentWireRecord(
                "2026-08-18T04:05:06.0000000Z",
                "MoveAxisStartFailedOrUncertain",
                null,
                null,
                null,
                null);

        var incidents =
            new[] { original };

        var message =
            new RapUpSnapshotResponseWireMessage(
                1,
                "rapUpSnapshot",
                incidents);

        incidents[0] = replacement;

        Assert.Same(
            original,
            message.Incidents![0]);

        RapUpIncidentWireRecord[] returned =
            message.Incidents!;

        returned[0] = replacement;

        Assert.Same(
            original,
            message.Incidents![0]);
    }

    [Fact]
    public void DataMembers_UseExactVersion1Contract()
    {
        AssertDataMember(
            nameof(RapUpSnapshotResponseWireMessage.Version),
            "version",
            1);

        AssertDataMember(
            nameof(RapUpSnapshotResponseWireMessage.Kind),
            "kind",
            2);

        AssertDataMember(
            nameof(RapUpSnapshotResponseWireMessage.Incidents),
            "incidents",
            3);
    }

    [Fact]
    public void DataContract_EmptyIncidents_ProducesExactGoldenJson()
    {
        var message =
            new RapUpSnapshotResponseWireMessage(
                1,
                "rapUpSnapshot",
                Array.Empty<RapUpIncidentWireRecord>());

        string json = Serialize(message);

        Assert.Equal(
            "{\"version\":1,\"kind\":\"rapUpSnapshot\",\"incidents\":[]}",
            json);
    }

    [Fact]
    public void DataContract_FixedResponse_ProducesExactGoldenJson()
    {
        var message =
            new RapUpSnapshotResponseWireMessage(
                1,
                "rapUpSnapshot",
                new[]
                {
                    CreateIncident()
                });

        string json = Serialize(message);

        Assert.Equal(
            "{\"version\":1,\"kind\":\"rapUpSnapshot\",\"incidents\":[{\"capturedUtc\":\"2026-08-18T04:05:06.7890123Z\",\"issueCode\":\"GotoStartFailedOrUncertain\",\"detail\":\"SafetyStopCommandSent\",\"statusAtIncident\":{\"capturedUtc\":\"2026-08-18T04:05:06.8000000Z\",\"connectedAscomClientCount\":2,\"configuredComPort\":\"COM17\",\"cachedHardwareConnected\":true,\"gotoState\":\"stopping\",\"moveAxisState\":\"idle\",\"isCachedMotionActive\":true},\"beforeIncident\":[],\"afterIncident\":[{\"capturedUtc\":\"2026-08-18T04:05:07.0000000Z\",\"category\":\"GOTO\",\"code\":\"Stopping\",\"detail\":null}]}]}",
            json);
    }

    private static RapUpIncidentWireRecord CreateIncident()
    {
        return new RapUpIncidentWireRecord(
            "2026-08-18T04:05:06.7890123Z",
            "GotoStartFailedOrUncertain",
            "SafetyStopCommandSent",
            new RapUpStatusSnapshotWireRecord(
                "2026-08-18T04:05:06.8000000Z",
                2,
                "COM17",
                true,
                "stopping",
                "idle",
                true),
            Array.Empty<RapUpEventContextWireRecord>(),
            new[]
            {
                new RapUpEventContextWireRecord(
                    "2026-08-18T04:05:07.0000000Z",
                    "GOTO",
                    "Stopping",
                    null)
            });
    }

    private static string Serialize(
        RapUpSnapshotResponseWireMessage message)
    {
        var serializer =
            new DataContractJsonSerializer(
                typeof(RapUpSnapshotResponseWireMessage));

        using var stream = new MemoryStream();
        serializer.WriteObject(stream, message);

        return Utf8WithoutBom.GetString(
            stream.ToArray());
    }

    private static void AssertDataMember(
        string propertyName,
        string expectedName,
        int expectedOrder)
    {
        var property =
            typeof(RapUpSnapshotResponseWireMessage)
                .GetProperty(propertyName);

        Assert.NotNull(property);

        DataMemberAttribute? attribute =
            property!
                .GetCustomAttributes(
                    typeof(DataMemberAttribute),
                    false)
                .Cast<DataMemberAttribute>()
                .SingleOrDefault();

        Assert.NotNull(attribute);
        Assert.Equal(expectedName, attribute!.Name);
        Assert.Equal(expectedOrder, attribute.Order);
        Assert.True(attribute.IsRequired);
        Assert.True(attribute.EmitDefaultValue);
    }
}
