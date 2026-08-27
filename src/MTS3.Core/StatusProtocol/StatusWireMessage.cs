using System.Runtime.Serialization;

namespace MTS3.Core.StatusProtocol;

[DataContract]
public sealed class StatusWireMessage
{
    public StatusWireMessage(
        int version,
        string kind,
        string capturedUtc,
        int connectedAscomClientCount,
        string? configuredComPort,
        bool cachedHardwareConnected,
        string gotoState,
        string moveAxisState,
        bool isCachedMotionActive,
        string? publicMotion = null,
        bool? communicationSynchronized = null)
    {
        Version = version;
        Kind = kind;
        CapturedUtc = capturedUtc;
        ConnectedAscomClientCount = connectedAscomClientCount;
        ConfiguredComPort = configuredComPort;
        CachedHardwareConnected = cachedHardwareConnected;
        GotoState = gotoState;
        MoveAxisState = moveAxisState;
        IsCachedMotionActive = isCachedMotionActive;
        PublicMotion = publicMotion;
        CommunicationSynchronized = communicationSynchronized;
    }

    [DataMember(Name = "version", Order = 1, IsRequired = true, EmitDefaultValue = true)]
    public int Version { get; private set; }

    [DataMember(Name = "kind", Order = 2, IsRequired = true, EmitDefaultValue = true)]
    public string Kind { get; private set; }

    [DataMember(Name = "capturedUtc", Order = 3, IsRequired = true, EmitDefaultValue = true)]
    public string CapturedUtc { get; private set; }

    [DataMember(Name = "connectedAscomClientCount", Order = 4, IsRequired = true, EmitDefaultValue = true)]
    public int ConnectedAscomClientCount { get; private set; }

    [DataMember(Name = "configuredComPort", Order = 5, IsRequired = true, EmitDefaultValue = true)]
    public string? ConfiguredComPort { get; private set; }

    [DataMember(Name = "cachedHardwareConnected", Order = 6, IsRequired = true, EmitDefaultValue = true)]
    public bool CachedHardwareConnected { get; private set; }

    [DataMember(Name = "gotoState", Order = 7, IsRequired = true, EmitDefaultValue = true)]
    public string GotoState { get; private set; }

    [DataMember(Name = "moveAxisState", Order = 8, IsRequired = true, EmitDefaultValue = true)]
    public string MoveAxisState { get; private set; }

    [DataMember(Name = "isCachedMotionActive", Order = 9, IsRequired = true, EmitDefaultValue = true)]
    public bool IsCachedMotionActive { get; private set; }

    [DataMember(Name = "publicMotion", Order = 10, IsRequired = false, EmitDefaultValue = false)]
    public string? PublicMotion { get; private set; }

    [DataMember(Name = "communicationSynchronized", Order = 11, IsRequired = false, EmitDefaultValue = false)]
    public bool? CommunicationSynchronized { get; private set; }
}
