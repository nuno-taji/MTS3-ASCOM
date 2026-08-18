using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using MTS3.Core.RapUpProtocol;

namespace MTS3.Core.Tests;

public sealed class RapUpStatusSnapshotWireRecordTests
{
    private const string FixedCapturedUtc =
        "2026-08-18T02:03:04.5678901Z";

    private static readonly UTF8Encoding Utf8WithoutBom =
        new(false, true);

    [Fact]
    public void Constructor_PreservesEveryField()
    {
        var record = CreateRecord();

        Assert.Equal(FixedCapturedUtc, record.CapturedUtc);
        Assert.Equal(2, record.ConnectedAscomClientCount);
        Assert.Equal("COM17", record.ConfiguredComPort);
        Assert.True(record.CachedHardwareConnected);
        Assert.Equal("moving", record.GotoState);
        Assert.Equal("primaryPositive", record.MoveAxisState);
        Assert.True(record.IsCachedMotionActive);
    }

    [Fact]
    public void DataMembers_UseExactVersion1Contract()
    {
        AssertDataMember(
            nameof(RapUpStatusSnapshotWireRecord.CapturedUtc),
            "capturedUtc",
            1);

        AssertDataMember(
            nameof(RapUpStatusSnapshotWireRecord.ConnectedAscomClientCount),
            "connectedAscomClientCount",
            2);

        AssertDataMember(
            nameof(RapUpStatusSnapshotWireRecord.ConfiguredComPort),
            "configuredComPort",
            3);

        AssertDataMember(
            nameof(RapUpStatusSnapshotWireRecord.CachedHardwareConnected),
            "cachedHardwareConnected",
            4);

        AssertDataMember(
            nameof(RapUpStatusSnapshotWireRecord.GotoState),
            "gotoState",
            5);

        AssertDataMember(
            nameof(RapUpStatusSnapshotWireRecord.MoveAxisState),
            "moveAxisState",
            6);

        AssertDataMember(
            nameof(RapUpStatusSnapshotWireRecord.IsCachedMotionActive),
            "isCachedMotionActive",
            7);
    }

    [Fact]
    public void DataContract_FixedRecord_ProducesExactGoldenJson()
    {
        string json = Serialize(CreateRecord());

        Assert.Equal(
            "{\"capturedUtc\":\"2026-08-18T02:03:04.5678901Z\",\"connectedAscomClientCount\":2,\"configuredComPort\":\"COM17\",\"cachedHardwareConnected\":true,\"gotoState\":\"moving\",\"moveAxisState\":\"primaryPositive\",\"isCachedMotionActive\":true}",
            json);
    }

    [Fact]
    public void DataContract_NullConfiguredComPort_IsEmittedAsNull()
    {
        var record =
            new RapUpStatusSnapshotWireRecord(
                FixedCapturedUtc,
                0,
                null,
                false,
                "idle",
                "idle",
                false);

        string json = Serialize(record);

        Assert.Equal(
            "{\"capturedUtc\":\"2026-08-18T02:03:04.5678901Z\",\"connectedAscomClientCount\":0,\"configuredComPort\":null,\"cachedHardwareConnected\":false,\"gotoState\":\"idle\",\"moveAxisState\":\"idle\",\"isCachedMotionActive\":false}",
            json);
    }

    private static RapUpStatusSnapshotWireRecord CreateRecord()
    {
        return new RapUpStatusSnapshotWireRecord(
            FixedCapturedUtc,
            2,
            "COM17",
            true,
            "moving",
            "primaryPositive",
            true);
    }

    private static string Serialize(
        RapUpStatusSnapshotWireRecord record)
    {
        var serializer =
            new DataContractJsonSerializer(
                typeof(RapUpStatusSnapshotWireRecord));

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
            typeof(RapUpStatusSnapshotWireRecord)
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
