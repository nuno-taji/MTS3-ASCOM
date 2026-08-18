using System.Runtime.Serialization;

namespace MTS3.Core.RapUpProtocol;

[DataContract]
public sealed class RapUpSnapshotRequestWireMessage
{
    public RapUpSnapshotRequestWireMessage(
        int version,
        string kind)
    {
        Version = version;
        Kind = kind;
    }

    [DataMember(Name = "version", Order = 1, IsRequired = true, EmitDefaultValue = true)]
    public int Version { get; private set; }

    [DataMember(Name = "kind", Order = 2, IsRequired = true, EmitDefaultValue = true)]
    public string Kind { get; private set; }
}
