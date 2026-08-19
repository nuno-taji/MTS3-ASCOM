using System;
using MTS3.Ascom.Center;
using MTS3.Core.RapUpProtocol;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class MainWindowRapUpFormattingTests
    {
        [Fact]
        public void
            FormatRapUpSnapshot_EmptyResponse_ShowsZeroAndNoIncidents()
        {
            var response =
                new RapUpSnapshotResponseWireMessage(
                    RapUpWireProtocol.ProtocolVersion,
                    RapUpWireProtocol.SnapshotResponseKind,
                    Array.Empty<RapUpIncidentWireRecord>());

            string actual =
                MainWindow.FormatRapUpSnapshot(response);

            string expected =
                "Incidents: 0" +
                Environment.NewLine +
                Environment.NewLine +
                "No incidents.";

            Assert.Equal(expected, actual);
        }

        [Fact]
        public void
            FormatRapUpSnapshot_ShowsIncidentsInOrder()
        {
            var response =
                new RapUpSnapshotResponseWireMessage(
                    RapUpWireProtocol.ProtocolVersion,
                    RapUpWireProtocol.SnapshotResponseKind,
                    new[]
                    {
                        new RapUpIncidentWireRecord(
                            "2026-08-19T01:32:15.0000000Z",
                            "GotoStartFailedOrUncertain",
                            "SafetyStopCommandSent",
                            null,
                            null,
                            null),
                        new RapUpIncidentWireRecord(
                            "2026-08-19T01:35:02.0000000Z",
                            "MoveAxisStartFailedOrUncertain",
                            "SafetyStopCommandFailed",
                            null,
                            null,
                            null)
                    });

            string actual =
                MainWindow.FormatRapUpSnapshot(response);

            string expected =
                "Incidents: 2" +
                Environment.NewLine +
                Environment.NewLine +
                "2026-08-19T01:32:15.0000000Z" +
                Environment.NewLine +
                "GotoStartFailedOrUncertain" +
                Environment.NewLine +
                "SafetyStopCommandSent" +
                Environment.NewLine +
                Environment.NewLine +
                "2026-08-19T01:35:02.0000000Z" +
                Environment.NewLine +
                "MoveAxisStartFailedOrUncertain" +
                Environment.NewLine +
                "SafetyStopCommandFailed";

            Assert.Equal(expected, actual);
        }

        [Fact]
        public void
            FormatRapUpSnapshot_NullDetail_DoesNotAddPlaceholderLine()
        {
            var response =
                new RapUpSnapshotResponseWireMessage(
                    RapUpWireProtocol.ProtocolVersion,
                    RapUpWireProtocol.SnapshotResponseKind,
                    new[]
                    {
                        new RapUpIncidentWireRecord(
                            "2026-08-19T01:40:00.0000000Z",
                            "MoveAxisStartFailedOrUncertain",
                            null,
                            null,
                            null,
                            null)
                    });

            string actual =
                MainWindow.FormatRapUpSnapshot(response);

            string expected =
                "Incidents: 1" +
                Environment.NewLine +
                Environment.NewLine +
                "2026-08-19T01:40:00.0000000Z" +
                Environment.NewLine +
                "MoveAxisStartFailedOrUncertain";

            Assert.Equal(expected, actual);
        }
    }
}