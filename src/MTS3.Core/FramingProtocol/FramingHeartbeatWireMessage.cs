using System.Runtime.Serialization;

namespace MTS3.Core.FramingProtocol;

[DataContract]
public sealed class FramingHeartbeatWireMessage
{
    public FramingHeartbeatWireMessage(
        int version,
        string kind,
        string framingSessionId)
    {
        Version = version;
        Kind = kind;
        FramingSessionId = framingSessionId;
    }

    [DataMember(
        Name = "version",
        Order = 1,
        IsRequired = true,
        EmitDefaultValue = true)]
    public int Version { get; private set; }

    [DataMember(
        Name = "kind",
        Order = 2,
        IsRequired = true,
        EmitDefaultValue = true)]
    public string Kind { get; private set; }

    [DataMember(
        Name = "framingSessionId",
        Order = 3,
        IsRequired = true,
        EmitDefaultValue = true)]
    public string FramingSessionId { get; private set; }
}
