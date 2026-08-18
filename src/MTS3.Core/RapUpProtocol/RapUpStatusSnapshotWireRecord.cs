using System.Runtime.Serialization;

namespace MTS3.Core.RapUpProtocol;

[DataContract]
public sealed class RapUpStatusSnapshotWireRecord
{
    public RapUpStatusSnapshotWireRecord(
        string capturedUtc,
        int connectedAscomClientCount,
        string? configuredComPort,
        bool cachedHardwareConnected,
        string gotoState,
        string moveAxisState,
        bool isCachedMotionActive)
    {
        CapturedUtc = capturedUtc;
        ConnectedAscomClientCount = connectedAscomClientCount;
        ConfiguredComPort = configuredComPort;
        CachedHardwareConnected = cachedHardwareConnected;
        GotoState = gotoState;
        MoveAxisState = moveAxisState;
        IsCachedMotionActive = isCachedMotionActive;
    }

    [DataMember(Name = "capturedUtc", Order = 1, IsRequired = true, EmitDefaultValue = true)]
    public string CapturedUtc { get; private set; }

    [DataMember(Name = "connectedAscomClientCount", Order = 2, IsRequired = true, EmitDefaultValue = true)]
    public int ConnectedAscomClientCount { get; private set; }

    [DataMember(Name = "configuredComPort", Order = 3, IsRequired = true, EmitDefaultValue = true)]
    public string? ConfiguredComPort { get; private set; }

    [DataMember(Name = "cachedHardwareConnected", Order = 4, IsRequired = true, EmitDefaultValue = true)]
    public bool CachedHardwareConnected { get; private set; }

    [DataMember(Name = "gotoState", Order = 5, IsRequired = true, EmitDefaultValue = true)]
    public string GotoState { get; private set; }

    [DataMember(Name = "moveAxisState", Order = 6, IsRequired = true, EmitDefaultValue = true)]
    public string MoveAxisState { get; private set; }

    [DataMember(Name = "isCachedMotionActive", Order = 7, IsRequired = true, EmitDefaultValue = true)]
    public bool IsCachedMotionActive { get; private set; }
}
