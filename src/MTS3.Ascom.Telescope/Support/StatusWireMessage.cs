using System.Runtime.Serialization;

namespace ASCOM.LocalServer.Support
{
    [DataContract]
    internal sealed class StatusWireMessage
    {
        internal StatusWireMessage(
            int version,
            string kind,
            string capturedUtc,
            int connectedAscomClientCount,
            string configuredComPort,
            bool cachedHardwareConnected,
            string gotoState,
            string moveAxisState,
            bool isCachedMotionActive)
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
        }

        [DataMember(Name = "version", Order = 1, IsRequired = true, EmitDefaultValue = true)]
        internal int Version { get; private set; }

        [DataMember(Name = "kind", Order = 2, IsRequired = true, EmitDefaultValue = true)]
        internal string Kind { get; private set; }

        [DataMember(Name = "capturedUtc", Order = 3, IsRequired = true, EmitDefaultValue = true)]
        internal string CapturedUtc { get; private set; }

        [DataMember(Name = "connectedAscomClientCount", Order = 4, IsRequired = true, EmitDefaultValue = true)]
        internal int ConnectedAscomClientCount { get; private set; }

        [DataMember(Name = "configuredComPort", Order = 5, IsRequired = true, EmitDefaultValue = true)]
        internal string ConfiguredComPort { get; private set; }

        [DataMember(Name = "cachedHardwareConnected", Order = 6, IsRequired = true, EmitDefaultValue = true)]
        internal bool CachedHardwareConnected { get; private set; }

        [DataMember(Name = "gotoState", Order = 7, IsRequired = true, EmitDefaultValue = true)]
        internal string GotoState { get; private set; }

        [DataMember(Name = "moveAxisState", Order = 8, IsRequired = true, EmitDefaultValue = true)]
        internal string MoveAxisState { get; private set; }

        [DataMember(Name = "isCachedMotionActive", Order = 9, IsRequired = true, EmitDefaultValue = true)]
        internal bool IsCachedMotionActive { get; private set; }
    }
}
