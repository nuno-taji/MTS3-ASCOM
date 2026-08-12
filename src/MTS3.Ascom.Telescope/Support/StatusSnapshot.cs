using System;

namespace ASCOM.LocalServer.Support
{
    internal enum SupportGotoState
    {
        Unknown,
        Idle,
        Starting,
        Moving,
        Settling,
        Stopping
    }

    internal enum SupportMoveAxisState
    {
        Unknown,
        Idle,
        PrimaryPositive,
        PrimaryNegative,
        PrimaryStopping,
        SecondaryPositive,
        SecondaryNegative,
        SecondaryStopping
    }

    internal sealed class StatusSnapshot
    {
        internal StatusSnapshot(
            DateTime capturedUtc,
            int connectedAscomClientCount,
            string configuredComPort,
            bool cachedHardwareConnected,
            SupportGotoState gotoState,
            SupportMoveAxisState moveAxisState)
        {
            CapturedUtc = capturedUtc;
            ConnectedAscomClientCount = connectedAscomClientCount;
            ConfiguredComPort = configuredComPort;
            CachedHardwareConnected = cachedHardwareConnected;
            GotoState = gotoState;
            MoveAxisState = moveAxisState;
            IsCachedMotionActive =
                gotoState != SupportGotoState.Idle ||
                moveAxisState != SupportMoveAxisState.Idle;
        }

        internal DateTime CapturedUtc { get; }

        internal int ConnectedAscomClientCount { get; }

        internal string ConfiguredComPort { get; }

        internal bool CachedHardwareConnected { get; }

        internal SupportGotoState GotoState { get; }

        internal SupportMoveAxisState MoveAxisState { get; }

        internal bool IsCachedMotionActive { get; }
    }
}
