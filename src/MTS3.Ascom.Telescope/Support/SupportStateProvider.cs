using System;
using ASCOM.MtsMTS3Telescope.Telescope;

namespace ASCOM.LocalServer.Support
{
    internal sealed class HardwareSupportState
    {
        internal HardwareSupportState(
            DateTime capturedUtc,
            int connectedAscomClientCount,
            string configuredComPort,
            bool cachedHardwareConnected,
            SupportGotoState gotoState,
            SupportMoveAxisState moveAxisState,
            SupportFramingState framingState)
        {
            CapturedUtc = capturedUtc;
            ConnectedAscomClientCount = connectedAscomClientCount;
            ConfiguredComPort = configuredComPort;
            CachedHardwareConnected = cachedHardwareConnected;
            GotoState = gotoState;
            MoveAxisState = moveAxisState;
            FramingState = framingState;
        }

        internal DateTime CapturedUtc { get; }

        internal int ConnectedAscomClientCount { get; }

        internal string ConfiguredComPort { get; }

        internal bool CachedHardwareConnected { get; }

        internal SupportGotoState GotoState { get; }

        internal SupportMoveAxisState MoveAxisState { get; }

        internal SupportFramingState FramingState { get; }
    }

    internal sealed class SupportStateProvider
    {
        internal StatusSnapshot CaptureStatus()
        {
            HardwareSupportState state =
                TelescopeHardware.CaptureSupportState();

            return new StatusSnapshot(
                state.CapturedUtc,
                state.ConnectedAscomClientCount,
                state.ConfiguredComPort,
                state.CachedHardwareConnected,
                state.GotoState,
                state.MoveAxisState,
                state.FramingState);
        }
    }
}
