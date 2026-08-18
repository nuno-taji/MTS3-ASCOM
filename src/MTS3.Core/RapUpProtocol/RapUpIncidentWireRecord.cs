using System.Runtime.Serialization;

namespace MTS3.Core.RapUpProtocol;

[DataContract]
public sealed class RapUpIncidentWireRecord
{
    private RapUpEventContextWireRecord[]? beforeIncident;
    private RapUpEventContextWireRecord[]? afterIncident;

    public RapUpIncidentWireRecord(
        string capturedUtc,
        string issueCode,
        string? detail,
        RapUpStatusSnapshotWireRecord? statusAtIncident,
        RapUpEventContextWireRecord[]? beforeIncident,
        RapUpEventContextWireRecord[]? afterIncident)
    {
        CapturedUtc = capturedUtc;
        IssueCode = issueCode;
        Detail = detail;
        StatusAtIncident = statusAtIncident;
        BeforeIncident = beforeIncident;
        AfterIncident = afterIncident;
    }

    [DataMember(Name = "capturedUtc", Order = 1, IsRequired = true, EmitDefaultValue = true)]
    public string CapturedUtc { get; private set; }

    [DataMember(Name = "issueCode", Order = 2, IsRequired = true, EmitDefaultValue = true)]
    public string IssueCode { get; private set; }

    [DataMember(Name = "detail", Order = 3, IsRequired = true, EmitDefaultValue = true)]
    public string? Detail { get; private set; }

    [DataMember(Name = "statusAtIncident", Order = 4, IsRequired = true, EmitDefaultValue = true)]
    public RapUpStatusSnapshotWireRecord? StatusAtIncident { get; private set; }

    [DataMember(Name = "beforeIncident", Order = 5, IsRequired = true, EmitDefaultValue = true)]
    public RapUpEventContextWireRecord[]? BeforeIncident
    {
        get
        {
            return beforeIncident == null
                ? null
                : (RapUpEventContextWireRecord[])beforeIncident.Clone();
        }
        private set
        {
            beforeIncident = value == null
                ? null
                : (RapUpEventContextWireRecord[])value.Clone();
        }
    }

    [DataMember(Name = "afterIncident", Order = 6, IsRequired = true, EmitDefaultValue = true)]
    public RapUpEventContextWireRecord[]? AfterIncident
    {
        get
        {
            return afterIncident == null
                ? null
                : (RapUpEventContextWireRecord[])afterIncident.Clone();
        }
        private set
        {
            afterIncident = value == null
                ? null
                : (RapUpEventContextWireRecord[])value.Clone();
        }
    }
}
