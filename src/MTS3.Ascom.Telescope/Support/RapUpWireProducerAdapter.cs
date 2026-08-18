using System;
using System.Globalization;
using SharedRapUpEventContextWireRecord =
    MTS3.Core.RapUpProtocol.RapUpEventContextWireRecord;
using SharedRapUpIncidentWireRecord =
    MTS3.Core.RapUpProtocol.RapUpIncidentWireRecord;
using SharedRapUpSnapshotResponseWireMessage =
    MTS3.Core.RapUpProtocol.RapUpSnapshotResponseWireMessage;
using SharedRapUpStatusSnapshotWireRecord =
    MTS3.Core.RapUpProtocol.RapUpStatusSnapshotWireRecord;
using SharedRapUpWireProtocol =
    MTS3.Core.RapUpProtocol.RapUpWireProtocol;
using SharedStatusWireProtocol =
    MTS3.Core.StatusProtocol.StatusWireProtocol;

namespace ASCOM.LocalServer.Support
{
    internal static class RapUpWireProducerAdapter
    {
        internal static SharedRapUpSnapshotResponseWireMessage
            CreateSnapshotResponse(
                SupportIncidentRapUp[] rapUps)
        {
            if (rapUps == null)
            {
                throw new ArgumentNullException(nameof(rapUps));
            }

            var incidents =
                new SharedRapUpIncidentWireRecord[rapUps.Length];

            for (int index = 0;
                 index < rapUps.Length;
                 index++)
            {
                incidents[index] =
                    CreateIncident(
                        rapUps[index]);
            }

            return new SharedRapUpSnapshotResponseWireMessage(
                SharedRapUpWireProtocol.ProtocolVersion,
                SharedRapUpWireProtocol.SnapshotResponseKind,
                incidents);
        }

        private static SharedRapUpIncidentWireRecord
            CreateIncident(
                SupportIncidentRapUp rapUp)
        {
            return new SharedRapUpIncidentWireRecord(
                FormatUtc(rapUp.CapturedUtc),
                rapUp.IssueCode,
                rapUp.Detail,
                CreateStatusSnapshot(
                    rapUp.StatusAtIncident),
                CreateEventContexts(
                    rapUp.BeforeIncident),
                CreateEventContexts(
                    rapUp.AfterIncident));
        }

        private static SharedRapUpStatusSnapshotWireRecord
            CreateStatusSnapshot(
                StatusSnapshot snapshot)
        {
            if (snapshot == null)
            {
                return null;
            }

            return new SharedRapUpStatusSnapshotWireRecord(
                FormatUtc(snapshot.CapturedUtc),
                snapshot.ConnectedAscomClientCount,
                snapshot.ConfiguredComPort,
                snapshot.CachedHardwareConnected,
                MapGotoState(snapshot.GotoState),
                MapMoveAxisState(snapshot.MoveAxisState),
                snapshot.IsCachedMotionActive);
        }

        private static SharedRapUpEventContextWireRecord[]
            CreateEventContexts(
                SupportEventContext[] contexts)
        {
            if (contexts == null)
            {
                return null;
            }

            var records =
                new SharedRapUpEventContextWireRecord[
                    contexts.Length];

            for (int index = 0;
                 index < contexts.Length;
                 index++)
            {
                SupportEventContext context =
                    contexts[index];

                records[index] =
                    new SharedRapUpEventContextWireRecord(
                        FormatUtc(context.CapturedUtc),
                        context.Category,
                        context.Code,
                        context.Detail);
            }

            return records;
        }

        private static string FormatUtc(
            DateTime value)
        {
            return value
                .ToUniversalTime()
                .ToString(
                    "O",
                    CultureInfo.InvariantCulture);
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
    }
}