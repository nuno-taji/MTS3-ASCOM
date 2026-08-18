using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using MTS3.Core.RapUpProtocol;

namespace MTS3.Core.Tests;

public sealed class RapUpSnapshotRequestWireMessageTests
{
    private static readonly UTF8Encoding Utf8WithoutBom =
        new(false, true);

    [Fact]
    public void Constructor_PreservesEveryField()
    {
        var message =
            new RapUpSnapshotRequestWireMessage(
                RapUpWireProtocol.ProtocolVersion,
                RapUpWireProtocol.SnapshotRequestKind);

        Assert.Equal(1, message.Version);
        Assert.Equal(
            "rapUpSnapshotRequest",
            message.Kind);
    }

    [Fact]
    public void DataMembers_UseExactVersion1Contract()
    {
        DataMemberAttribute version =
            ReadDataMember(nameof(RapUpSnapshotRequestWireMessage.Version));

        DataMemberAttribute kind =
            ReadDataMember(nameof(RapUpSnapshotRequestWireMessage.Kind));

        Assert.Equal("version", version.Name);
        Assert.Equal(1, version.Order);
        Assert.True(version.IsRequired);
        Assert.True(version.EmitDefaultValue);

        Assert.Equal("kind", kind.Name);
        Assert.Equal(2, kind.Order);
        Assert.True(kind.IsRequired);
        Assert.True(kind.EmitDefaultValue);
    }

    [Fact]
    public void DataContract_FixedRequest_ProducesExactGoldenJson()
    {
        var message =
            new RapUpSnapshotRequestWireMessage(
                1,
                "rapUpSnapshotRequest");

        var serializer =
            new DataContractJsonSerializer(
                typeof(RapUpSnapshotRequestWireMessage));

        using var stream = new MemoryStream();
        serializer.WriteObject(stream, message);

        string json =
            Utf8WithoutBom.GetString(stream.ToArray());

        Assert.Equal(
            "{\"version\":1,\"kind\":\"rapUpSnapshotRequest\"}",
            json);
    }

    private static DataMemberAttribute ReadDataMember(
        string propertyName)
    {
        var property =
            typeof(RapUpSnapshotRequestWireMessage)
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
        return attribute!;
    }
}
