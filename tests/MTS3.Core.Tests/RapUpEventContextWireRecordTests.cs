using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using MTS3.Core.RapUpProtocol;

namespace MTS3.Core.Tests;

public sealed class RapUpEventContextWireRecordTests
{
    private const string FixedCapturedUtc =
        "2026-08-18T01:02:03.4567890Z";

    private static readonly UTF8Encoding Utf8WithoutBom =
        new(false, true);

    [Fact]
    public void Constructor_PreservesEveryField()
    {
        var record =
            new RapUpEventContextWireRecord(
                FixedCapturedUtc,
                "GOTO",
                "Stopping",
                "detail-value");

        Assert.Equal(FixedCapturedUtc, record.CapturedUtc);
        Assert.Equal("GOTO", record.Category);
        Assert.Equal("Stopping", record.Code);
        Assert.Equal("detail-value", record.Detail);
    }

    [Fact]
    public void DataMembers_UseExactVersion1Contract()
    {
        AssertDataMember(
            nameof(RapUpEventContextWireRecord.CapturedUtc),
            "capturedUtc",
            1);

        AssertDataMember(
            nameof(RapUpEventContextWireRecord.Category),
            "category",
            2);

        AssertDataMember(
            nameof(RapUpEventContextWireRecord.Code),
            "code",
            3);

        AssertDataMember(
            nameof(RapUpEventContextWireRecord.Detail),
            "detail",
            4);
    }

    [Fact]
    public void DataContract_FixedRecord_ProducesExactGoldenJson()
    {
        var record =
            new RapUpEventContextWireRecord(
                FixedCapturedUtc,
                "MoveAxis",
                "PrimaryStopping",
                "detail-value");

        string json = Serialize(record);

        Assert.Equal(
            "{\"capturedUtc\":\"2026-08-18T01:02:03.4567890Z\",\"category\":\"MoveAxis\",\"code\":\"PrimaryStopping\",\"detail\":\"detail-value\"}",
            json);
    }

    [Fact]
    public void DataContract_NullDetail_IsEmittedAsNull()
    {
        var record =
            new RapUpEventContextWireRecord(
                FixedCapturedUtc,
                "Connection",
                "Connected",
                null);

        string json = Serialize(record);

        Assert.Equal(
            "{\"capturedUtc\":\"2026-08-18T01:02:03.4567890Z\",\"category\":\"Connection\",\"code\":\"Connected\",\"detail\":null}",
            json);
    }

    private static string Serialize(
        RapUpEventContextWireRecord record)
    {
        var serializer =
            new DataContractJsonSerializer(
                typeof(RapUpEventContextWireRecord));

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
            typeof(RapUpEventContextWireRecord)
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
