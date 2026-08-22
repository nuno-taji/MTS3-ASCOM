using System.Runtime.Serialization;

namespace MTS3.Core.FramingProtocol;

[DataContract]
public sealed class FramingStartResultWireMessage
{
    public FramingStartResultWireMessage(
        int version,
        string kind,
        string framingSessionId,
        bool accepted)
    {
        Version = version;
        Kind = kind;
        FramingSessionId = framingSessionId;
        Accepted = accepted;
    }

    [DataMember(
        Name = "version",
        Order = 1,
        IsRequired = true)]
    public int Version { get; private set; }

    [DataMember(
        Name = "kind",
        Order = 2,
        IsRequired = true)]
    public string Kind { get; private set; }

    [DataMember(
        Name = "framingSessionId",
        Order = 3,
        IsRequired = true)]
    public string FramingSessionId { get; private set; }

    [DataMember(
        Name = "accepted",
        Order = 4,
        IsRequired = true)]
    public bool Accepted { get; private set; }
}
