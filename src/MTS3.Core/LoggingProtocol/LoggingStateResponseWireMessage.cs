using System.Runtime.Serialization;

namespace MTS3.Core.LoggingProtocol;

[DataContract]
public sealed class LoggingStateResponseWireMessage
{
    public LoggingStateResponseWireMessage(
        int version,
        string kind,
        string level)
    {
        Version = version;
        Kind = kind;
        Level = level;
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
        Name = "level",
        Order = 3,
        IsRequired = true)]
    public string Level { get; private set; }
}
