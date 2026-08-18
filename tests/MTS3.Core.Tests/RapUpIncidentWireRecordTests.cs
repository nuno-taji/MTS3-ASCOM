using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using MTS3.Core.RapUpProtocol;

namespace MTS3.Core.Tests;

public sealed class RapUpIncidentWireRecordTests
{
    private const string IncidentCapturedUtc =
        "2026-08-18T03:04:05.6789012Z";

    private static readonly UTF8Encoding Utf8WithoutBom =
        new(false, true);

    [Fact]
    public void Constructor_PreservesEveryField()
    {
        RapUpStatusSnapshotWireRecord status =
            CreateStatus();

        var before =
            new[]
            {
                CreateEvent(
                    "2026-08-18T03:04:04.0000000Z",
                    "Connection",
                    "Connected",
                    null)
            };

        var after =
            new[]
            {
                CreateEvent(
                    "2026-08-18T03:04:06.0000000Z",
                    "GOTO",
                    "Stopping",
                    null)
            };

        var record =
            new RapUpIncidentWireRecord(
                IncidentCapturedUtc,
                "GotoStartFailedOrUncertain",
                "SafetyStopCommandSent",
                status,
                before,
                after);

        Assert.Equal(IncidentCapturedUtc, record.CapturedUtc);
        Assert.Equal(
            "GotoStartFailedOrUncertain",
            record.IssueCode);
        Assert.Equal(
            "SafetyStopCommandSent",
            record.Detail);
        Assert.Same(status, record.StatusAtIncident);

        RapUpEventContextWireRecord[]? preservedBefore =
            record.BeforeIncident;
        RapUpEventContextWireRecord[]? preservedAfter =
            record.AfterIncident;

        Assert.NotNull(preservedBefore);
        Assert.NotNull(preservedAfter);
        Assert.NotSame(before, preservedBefore);
        Assert.NotSame(after, preservedAfter);
        Assert.Equal(before, preservedBefore);
        Assert.Equal(after, preservedAfter);
    }

    [Fact]
    public void HistoryArrays_AreDefensivelyCopiedOnInputAndRead()
    {
        RapUpEventContextWireRecord originalBefore =
            CreateEvent(
                "2026-08-18T03:04:04.0000000Z",
                "Connection",
                "Connected",
                null);

        RapUpEventContextWireRecord originalAfter =
            CreateEvent(
                "2026-08-18T03:04:06.0000000Z",
                "GOTO",
                "Stopping",
                null);

        RapUpEventContextWireRecord replacement =
            CreateEvent(
                "2026-08-18T03:04:08.0000000Z",
                "MoveAxis",
                "Idle",
                null);

        var before =
            new[] { originalBefore };

        var after =
            new[] { originalAfter };

        var record =
            new RapUpIncidentWireRecord(
                IncidentCapturedUtc,
                "GotoStartFailedOrUncertain",
                null,
                null,
                before,
                after);

        before[0] = replacement;
        after[0] = replacement;

        Assert.Same(
            originalBefore,
            record.BeforeIncident![0]);
        Assert.Same(
            originalAfter,
            record.AfterIncident![0]);

        RapUpEventContextWireRecord[] returnedBefore =
            record.BeforeIncident!;
        RapUpEventContextWireRecord[] returnedAfter =
            record.AfterIncident!;

        returnedBefore[0] = replacement;
        returnedAfter[0] = replacement;

        Assert.Same(
            originalBefore,
            record.BeforeIncident![0]);
        Assert.Same(
            originalAfter,
            record.AfterIncident![0]);
    }

    [Fact]
    public void DataMembers_UseExactVersion1Contract()
    {
        AssertDataMember(
            nameof(RapUpIncidentWireRecord.CapturedUtc),
            "capturedUtc",
            1);

        AssertDataMember(
            nameof(RapUpIncidentWireRecord.IssueCode),
            "issueCode",
            2);

        AssertDataMember(
            nameof(RapUpIncidentWireRecord.Detail),
            "detail",
            3);

        AssertDataMember(
            nameof(RapUpIncidentWireRecord.StatusAtIncident),
            "statusAtIncident",
            4);

        AssertDataMember(
            nameof(RapUpIncidentWireRecord.BeforeIncident),
            "beforeIncident",
            5);

        AssertDataMember(
            nameof(RapUpIncidentWireRecord.AfterIncident),
            "afterIncident",
            6);
    }

    [Fact]
    public void DataContract_FixedRecord_ProducesExactGoldenJson()
    {
        var before =
            new[]
            {
                CreateEvent(
                    "2026-08-18T03:04:03.0000000Z",
                    "Connection",
                    "Connected",
                    null),
                CreateEvent(
                    "2026-08-18T03:04:04.0000000Z",
                    "GOTO",
                    "Starting",
                    null)
            };

        var after =
            new[]
            {
                CreateEvent(
                    "2026-08-18T03:04:06.0000000Z",
                    "GOTO",
                    "Stopping",
                    null),
                CreateEvent(
                    "2026-08-18T03:04:07.0000000Z",
                    "GOTO",
                    "Idle",
                    null)
            };

        var record =
            new RapUpIncidentWireRecord(
                IncidentCapturedUtc,
                "GotoStartFailedOrUncertain",
                "SafetyStopCommandSent",
                CreateStatus(),
                before,
                after);

        string json = Serialize(record);

        Assert.Equal(
            "{\"capturedUtc\":\"2026-08-18T03:04:05.6789012Z\",\"issueCode\":\"GotoStartFailedOrUncertain\",\"detail\":\"SafetyStopCommandSent\",\"statusAtIncident\":{\"capturedUtc\":\"2026-08-18T03:04:05.7000000Z\",\"connectedAscomClientCount\":2,\"configuredComPort\":\"COM17\",\"cachedHardwareConnected\":true,\"gotoState\":\"stopping\",\"moveAxisState\":\"idle\",\"isCachedMotionActive\":true},\"beforeIncident\":[{\"capturedUtc\":\"2026-08-18T03:04:03.0000000Z\",\"category\":\"Connection\",\"code\":\"Connected\",\"detail\":null},{\"capturedUtc\":\"2026-08-18T03:04:04.0000000Z\",\"category\":\"GOTO\",\"code\":\"Starting\",\"detail\":null}],\"afterIncident\":[{\"capturedUtc\":\"2026-08-18T03:04:06.0000000Z\",\"category\":\"GOTO\",\"code\":\"Stopping\",\"detail\":null},{\"capturedUtc\":\"2026-08-18T03:04:07.0000000Z\",\"category\":\"GOTO\",\"code\":\"Idle\",\"detail\":null}]}",
            json);
    }

    [Fact]
    public void DataContract_NullNullableValues_AreEmittedAsNull()
    {
        var record =
            new RapUpIncidentWireRecord(
                IncidentCapturedUtc,
                "MoveAxisStartFailedOrUncertain",
                null,
                null,
                null,
                null);

        string json = Serialize(record);

        Assert.Equal(
            "{\"capturedUtc\":\"2026-08-18T03:04:05.6789012Z\",\"issueCode\":\"MoveAxisStartFailedOrUncertain\",\"detail\":null,\"statusAtIncident\":null,\"beforeIncident\":null,\"afterIncident\":null}",
            json);
    }

    [Fact]
    public void DataContract_EmptyHistories_AreEmittedAsEmptyArrays()
    {
        var record =
            new RapUpIncidentWireRecord(
                IncidentCapturedUtc,
                "GotoStartFailedOrUncertain",
                null,
                null,
                Array.Empty<RapUpEventContextWireRecord>(),
                Array.Empty<RapUpEventContextWireRecord>());

        string json = Serialize(record);

        Assert.Equal(
            "{\"capturedUtc\":\"2026-08-18T03:04:05.6789012Z\",\"issueCode\":\"GotoStartFailedOrUncertain\",\"detail\":null,\"statusAtIncident\":null,\"beforeIncident\":[],\"afterIncident\":[]}",
            json);
    }

    private static RapUpStatusSnapshotWireRecord CreateStatus()
    {
        return new RapUpStatusSnapshotWireRecord(
            "2026-08-18T03:04:05.7000000Z",
            2,
            "COM17",
            true,
            "stopping",
            "idle",
            true);
    }

    private static RapUpEventContextWireRecord CreateEvent(
        string capturedUtc,
        string category,
        string code,
        string? detail)
    {
        return new RapUpEventContextWireRecord(
            capturedUtc,
            category,
            code,
            detail);
    }

    private static string Serialize(
        RapUpIncidentWireRecord record)
    {
        var serializer =
            new DataContractJsonSerializer(
                typeof(RapUpIncidentWireRecord));

        using var stream = new MemoryStream();
        serializer.WriteObject(stream, record);

        return Utf8WithoutBom.GetString(
            stream.ToArray());
    }

    private static void AssertDataMember(
        string propertyName,
        string expectedName,
        int expectedOrder)
    {
        var property =
            typeof(RapUpIncidentWireRecord)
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
