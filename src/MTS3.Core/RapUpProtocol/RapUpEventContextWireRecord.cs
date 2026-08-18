using System.Runtime.Serialization;

namespace MTS3.Core.RapUpProtocol;

[DataContract]
public sealed class RapUpEventContextWireRecord
{
    public RapUpEventContextWireRecord(
        string capturedUtc,
        string category,
        string code,
        string? detail)
    {
        CapturedUtc = capturedUtc;
        Category = category;
        Code = code;
        Detail = detail;
    }

    [DataMember(Name = "capturedUtc", Order = 1, IsRequired = true, EmitDefaultValue = true)]
    public string CapturedUtc { get; private set; }

    [DataMember(Name = "category", Order = 2, IsRequired = true, EmitDefaultValue = true)]
    public string Category { get; private set; }

    [DataMember(Name = "code", Order = 3, IsRequired = true, EmitDefaultValue = true)]
    public string Code { get; private set; }

    [DataMember(Name = "detail", Order = 4, IsRequired = true, EmitDefaultValue = true)]
    public string? Detail { get; private set; }
}
