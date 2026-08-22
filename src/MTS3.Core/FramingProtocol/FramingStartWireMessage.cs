using System.Runtime.Serialization;

namespace MTS3.Core.FramingProtocol;

[DataContract]
public sealed class FramingStartWireMessage
{
    public FramingStartWireMessage(
        int version,
        string kind,
        string framingSessionId,
        string axis,
        string direction,
        string speed)
    {
        Version = version;
        Kind = kind;
        FramingSessionId = framingSessionId;
        Axis = axis;
        Direction = direction;
        Speed = speed;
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

    [DataMember(
        Name = "axis",
        Order = 4,
        IsRequired = true,
        EmitDefaultValue = true)]
    public string Axis { get; private set; }

    [DataMember(
        Name = "direction",
        Order = 5,
        IsRequired = true,
        EmitDefaultValue = true)]
    public string Direction { get; private set; }

    [DataMember(
        Name = "speed",
        Order = 6,
        IsRequired = true,
        EmitDefaultValue = true)]
    public string Speed { get; private set; }
}
