using System;
using System.Globalization;
using SharedStatusWireMessage =
    MTS3.Core.StatusProtocol.StatusWireMessage;
using SharedStatusWireProtocol =
    MTS3.Core.StatusProtocol.StatusWireProtocol;

namespace ASCOM.LocalServer.Support
{
    internal static class StatusWireProducerAdapter
    {
        internal static SharedStatusWireMessage CreateMessage(
            StatusSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            return new SharedStatusWireMessage(
                SharedStatusWireProtocol.ProtocolVersion,
                SharedStatusWireProtocol.StatusKind,
                snapshot.CapturedUtc
                    .ToUniversalTime()
                    .ToString("O", CultureInfo.InvariantCulture),
                snapshot.ConnectedAscomClientCount,
                snapshot.ConfiguredComPort,
                snapshot.CachedHardwareConnected,
                MapGotoState(snapshot.GotoState),
                MapMoveAxisState(snapshot.MoveAxisState),
                snapshot.IsCachedMotionActive,
                MapPublicMotion(snapshot.PublicMotion),
                snapshot.CommunicationSynchronized);
        }

        private static string MapGotoState(
            SupportGotoState state)
        {
            switch (state)
            {
                case SupportGotoState.Idle:
                    return SharedStatusWireProtocol.GotoIdle;
                case SupportGotoState.Starting:
                    return SharedStatusWireProtocol.GotoStarting;
                case SupportGotoState.Moving:
                    return SharedStatusWireProtocol.GotoMoving;
                case SupportGotoState.Settling:
                    return SharedStatusWireProtocol.GotoSettling;
                case SupportGotoState.Stopping:
                    return SharedStatusWireProtocol.GotoStopping;
                case SupportGotoState.Unknown:
                default:
                    return SharedStatusWireProtocol.GotoUnknown;
            }
        }

        private static string MapMoveAxisState(
            SupportMoveAxisState state)
        {
            switch (state)
            {
                case SupportMoveAxisState.Idle:
                    return SharedStatusWireProtocol.MoveAxisIdle;
                case SupportMoveAxisState.PrimaryPositive:
                    return SharedStatusWireProtocol.MoveAxisPrimaryPositive;
                case SupportMoveAxisState.PrimaryNegative:
                    return SharedStatusWireProtocol.MoveAxisPrimaryNegative;
                case SupportMoveAxisState.PrimaryStopping:
                    return SharedStatusWireProtocol.MoveAxisPrimaryStopping;
                case SupportMoveAxisState.SecondaryPositive:
                    return SharedStatusWireProtocol.MoveAxisSecondaryPositive;
                case SupportMoveAxisState.SecondaryNegative:
                    return SharedStatusWireProtocol.MoveAxisSecondaryNegative;
                case SupportMoveAxisState.SecondaryStopping:
                    return SharedStatusWireProtocol.MoveAxisSecondaryStopping;
                case SupportMoveAxisState.Unknown:
                default:
                    return SharedStatusWireProtocol.MoveAxisUnknown;
            }
        }

        private static string MapPublicMotion(
            SupportPublicMotion motion)
        {
            switch (motion)
            {
                case SupportPublicMotion.Tracking:
                    return SharedStatusWireProtocol.PublicMotionTracking;
                case SupportPublicMotion.Goto:
                    return SharedStatusWireProtocol.PublicMotionGoto;
                case SupportPublicMotion.ManualSlew:
                    return SharedStatusWireProtocol.PublicMotionManualSlew;
                case SupportPublicMotion.Framing:
                    return SharedStatusWireProtocol.PublicMotionFraming;
                case SupportPublicMotion.Stopping:
                    return SharedStatusWireProtocol.PublicMotionStopping;
                case SupportPublicMotion.Unknown:
                default:
                    return SharedStatusWireProtocol.PublicMotionUnknown;
            }
        }
    }
}
