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

    internal enum SupportFramingState
    {
        Unknown,
        Idle,
        Active,
        Stopping
    }

    internal enum SupportPublicMotion
    {
        Unknown,
        Tracking,
        Goto,
        ManualSlew,
        Framing,
        Stopping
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
            : this(
                capturedUtc,
                connectedAscomClientCount,
                configuredComPort,
                cachedHardwareConnected,
                gotoState,
                moveAxisState,
                SupportFramingState.Unknown)
        {
        }

        internal StatusSnapshot(
            DateTime capturedUtc,
            int connectedAscomClientCount,
            string configuredComPort,
            bool cachedHardwareConnected,
            SupportGotoState gotoState,
            SupportMoveAxisState moveAxisState,
            SupportFramingState framingState)
            : this(
                capturedUtc,
                connectedAscomClientCount,
                configuredComPort,
                cachedHardwareConnected,
                null,
                gotoState,
                moveAxisState,
                framingState)
        {
        }

        internal StatusSnapshot(
            DateTime capturedUtc,
            int connectedAscomClientCount,
            string configuredComPort,
            bool cachedHardwareConnected,
            bool? communicationSynchronized,
            SupportGotoState gotoState,
            SupportMoveAxisState moveAxisState,
            SupportFramingState framingState)
        {
            CapturedUtc = capturedUtc;
            ConnectedAscomClientCount = connectedAscomClientCount;
            ConfiguredComPort = configuredComPort;
            CachedHardwareConnected = cachedHardwareConnected;
            CommunicationSynchronized = communicationSynchronized;
            GotoState = gotoState;
            MoveAxisState = moveAxisState;
            FramingState = framingState;

            // Keep the existing diagnostic meaning unchanged.
            // Framing is intentionally not folded into this legacy value.
            IsCachedMotionActive =
                gotoState != SupportGotoState.Idle ||
                moveAxisState != SupportMoveAxisState.Idle;

            PublicMotion =
                DerivePublicMotion(
                    cachedHardwareConnected,
                    gotoState,
                    moveAxisState,
                    framingState);
        }

        private static SupportPublicMotion DerivePublicMotion(
            bool cachedHardwareConnected,
            SupportGotoState gotoState,
            SupportMoveAxisState moveAxisState,
            SupportFramingState framingState)
        {
            // A disconnected mount must never be presented as moving
            // or tracking based on stale cached motion state.
            if (!cachedHardwareConnected)
            {
                return SupportPublicMotion.Unknown;
            }

            // Stopping has priority because it represents an unresolved
            // physical-stop transition.
            if (gotoState == SupportGotoState.Stopping ||
                IsMoveAxisStopping(moveAxisState) ||
                framingState == SupportFramingState.Stopping)
            {
                return SupportPublicMotion.Stopping;
            }

            // Never guess through an unknown internal state.
            if (gotoState == SupportGotoState.Unknown ||
                moveAxisState == SupportMoveAxisState.Unknown ||
                framingState == SupportFramingState.Unknown)
            {
                return SupportPublicMotion.Unknown;
            }

            bool gotoActive =
                gotoState == SupportGotoState.Starting ||
                gotoState == SupportGotoState.Moving ||
                gotoState == SupportGotoState.Settling;

            bool moveAxisActive =
                IsMoveAxisActive(moveAxisState);

            bool framingActive =
                framingState == SupportFramingState.Active;

            int activeMotionKinds = 0;

            if (gotoActive)
            {
                activeMotionKinds++;
            }

            if (moveAxisActive)
            {
                activeMotionKinds++;
            }

            if (framingActive)
            {
                activeMotionKinds++;
            }

            // Existing hardware gates should prevent this, but the
            // support display must not guess if state is inconsistent.
            if (activeMotionKinds > 1)
            {
                return SupportPublicMotion.Unknown;
            }

            if (gotoActive)
            {
                return SupportPublicMotion.Goto;
            }

            if (moveAxisActive)
            {
                return SupportPublicMotion.ManualSlew;
            }

            if (framingActive)
            {
                return SupportPublicMotion.Framing;
            }

            if (gotoState == SupportGotoState.Idle &&
                moveAxisState == SupportMoveAxisState.Idle &&
                framingState == SupportFramingState.Idle)
            {
                return SupportPublicMotion.Tracking;
            }

            return SupportPublicMotion.Unknown;
        }

        private static bool IsMoveAxisActive(
            SupportMoveAxisState state)
        {
            return
                state == SupportMoveAxisState.PrimaryPositive ||
                state == SupportMoveAxisState.PrimaryNegative ||
                state == SupportMoveAxisState.SecondaryPositive ||
                state == SupportMoveAxisState.SecondaryNegative;
        }

        private static bool IsMoveAxisStopping(
            SupportMoveAxisState state)
        {
            return
                state == SupportMoveAxisState.PrimaryStopping ||
                state == SupportMoveAxisState.SecondaryStopping;
        }

        internal DateTime CapturedUtc { get; }

        internal int ConnectedAscomClientCount { get; }

        internal string ConfiguredComPort { get; }

        internal bool CachedHardwareConnected { get; }

        internal bool? CommunicationSynchronized { get; }

        internal SupportGotoState GotoState { get; }

        internal SupportMoveAxisState MoveAxisState { get; }

        internal SupportFramingState FramingState { get; }

        internal bool IsCachedMotionActive { get; }

        internal SupportPublicMotion PublicMotion { get; }
    }
}
