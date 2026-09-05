using System.Runtime.Serialization;

namespace MTS3.Core.LoggingProtocol;

[DataContract]
public sealed class LoggingGetRequestWireMessage
{
    public LoggingGetRequestWireMessage(
        int version,
        string kind)
    {
        Version = version;
        Kind = kind;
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
}
