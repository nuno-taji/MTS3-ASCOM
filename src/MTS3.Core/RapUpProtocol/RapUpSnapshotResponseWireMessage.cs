using System.Runtime.Serialization;

namespace MTS3.Core.RapUpProtocol;

[DataContract]
public sealed class RapUpSnapshotResponseWireMessage
{
    private RapUpIncidentWireRecord[]? incidents;

    public RapUpSnapshotResponseWireMessage(
        int version,
        string kind,
        RapUpIncidentWireRecord[] incidents)
    {
        Version = version;
        Kind = kind;
        Incidents = incidents;
    }

    [DataMember(Name = "version", Order = 1, IsRequired = true, EmitDefaultValue = true)]
    public int Version { get; private set; }

    [DataMember(Name = "kind", Order = 2, IsRequired = true, EmitDefaultValue = true)]
    public string Kind { get; private set; }

    [DataMember(Name = "incidents", Order = 3, IsRequired = true, EmitDefaultValue = true)]
    public RapUpIncidentWireRecord[]? Incidents
    {
        get
        {
            return incidents == null
                ? null
                : (RapUpIncidentWireRecord[])incidents.Clone();
        }
        private set
        {
            incidents = value == null
                ? null
                : (RapUpIncidentWireRecord[])value.Clone();
        }
    }
}
