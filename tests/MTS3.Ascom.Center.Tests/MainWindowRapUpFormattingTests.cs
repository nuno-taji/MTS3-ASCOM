using System;
using System.Globalization;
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
            FormatRapUpSnapshot_GotoStopSent_ShowsUserFriendlyReport()
        {
            const string capturedUtc =
                "2026-08-19T01:32:15.0000000Z";

            var response = CreateResponse(
                capturedUtc,
                "GotoStartFailedOrUncertain",
                "SafetyStopCommandSent");

            string actual =
                MainWindow.FormatRapUpSnapshot(response);

            string expected =
                "Incidents: 1" +
                Environment.NewLine +
                Environment.NewLine +
                "Incident 1" +
                Environment.NewLine +
                "Time: " + FormatExpectedLocalTime(capturedUtc) +
                Environment.NewLine +
                "A problem occurred while starting GOTO." +
                Environment.NewLine +
                "The mount's motion state could not be confirmed." +
                Environment.NewLine +
                "A stop command was sent as a safety measure.";

            Assert.Equal(expected, actual);
        }

        [Fact]
        public void
            FormatRapUpSnapshot_GotoStopFailed_ShowsSafetyWarning()
        {
            const string capturedUtc =
                "2026-08-19T01:35:02.0000000Z";

            var response = CreateResponse(
                capturedUtc,
                "GotoStartFailedOrUncertain",
                "SafetyStopCommandFailed");

            string actual =
                MainWindow.FormatRapUpSnapshot(response);

            Assert.Contains(
                "A problem occurred while starting GOTO.",
                actual);
            Assert.Contains(
                "A stop command could not be sent.",
                actual);
            Assert.Contains(
                "Check the mount before continuing.",
                actual);
        }

        [Fact]
        public void
            FormatRapUpSnapshot_MoveAxisStopSent_ShowsUserFriendlyReport()
        {
            const string capturedUtc =
                "2026-08-19T01:40:00.0000000Z";

            var response = CreateResponse(
                capturedUtc,
                "MoveAxisStartFailedOrUncertain",
                "SafetyStopCommandSent");

            string actual =
                MainWindow.FormatRapUpSnapshot(response);

            Assert.Contains(
                "A problem occurred while starting manual movement.",
                actual);
            Assert.Contains(
                "A stop command was sent as a safety measure.",
                actual);
        }

        [Fact]
        public void
            FormatRapUpSnapshot_MoveAxisStopFailed_ShowsSafetyWarning()
        {
            const string capturedUtc =
                "2026-08-19T01:45:00.0000000Z";

            var response = CreateResponse(
                capturedUtc,
                "MoveAxisStartFailedOrUncertain",
                "SafetyStopCommandFailed");

            string actual =
                MainWindow.FormatRapUpSnapshot(response);

            Assert.Contains(
                "A problem occurred while starting manual movement.",
                actual);
            Assert.Contains(
                "A stop command could not be sent.",
                actual);
            Assert.Contains(
                "Check the mount before continuing.",
                actual);
        }

        [Fact]
        public void
            FormatRapUpSnapshot_MultipleIncidents_PreservesResponseOrder()
        {
            const string firstUtc =
                "2026-08-19T01:32:15.0000000Z";
            const string secondUtc =
                "2026-08-19T01:35:02.0000000Z";

            var response =
                new RapUpSnapshotResponseWireMessage(
                    RapUpWireProtocol.ProtocolVersion,
                    RapUpWireProtocol.SnapshotResponseKind,
                    new[]
                    {
                        new RapUpIncidentWireRecord(
                            firstUtc,
                            "GotoStartFailedOrUncertain",
                            "SafetyStopCommandSent",
                            null,
                            null,
                            null),
                        new RapUpIncidentWireRecord(
                            secondUtc,
                            "MoveAxisStartFailedOrUncertain",
                            "SafetyStopCommandFailed",
                            null,
                            null,
                            null)
                    });

            string actual =
                MainWindow.FormatRapUpSnapshot(response);

            int firstPosition =
                actual.IndexOf(
                    "A problem occurred while starting GOTO.",
                    StringComparison.Ordinal);
            int secondPosition =
                actual.IndexOf(
                    "A problem occurred while starting manual movement.",
                    StringComparison.Ordinal);

            Assert.True(firstPosition >= 0);
            Assert.True(secondPosition > firstPosition);
        }

        [Fact]
        public void
            FormatRapUpSnapshot_NullDetail_DoesNotAddSafetyText()
        {
            const string capturedUtc =
                "2026-08-19T01:40:00.0000000Z";

            var response = CreateResponse(
                capturedUtc,
                "MoveAxisStartFailedOrUncertain",
                null);

            string actual =
                MainWindow.FormatRapUpSnapshot(response);

            string expected =
                "Incidents: 1" +
                Environment.NewLine +
                Environment.NewLine +
                "Incident 1" +
                Environment.NewLine +
                "Time: " + FormatExpectedLocalTime(capturedUtc) +
                Environment.NewLine +
                "A problem occurred while starting manual movement." +
                Environment.NewLine +
                "The mount's motion state could not be confirmed.";

            Assert.Equal(expected, actual);
        }

        private static RapUpSnapshotResponseWireMessage CreateResponse(
            string capturedUtc,
            string issueCode,
            string? detail)
        {
            return new RapUpSnapshotResponseWireMessage(
                RapUpWireProtocol.ProtocolVersion,
                RapUpWireProtocol.SnapshotResponseKind,
                new[]
                {
                    new RapUpIncidentWireRecord(
                        capturedUtc,
                        issueCode,
                        detail,
                        null,
                        null,
                        null)
                });
        }

        private static string FormatExpectedLocalTime(string capturedUtc)
        {
            return DateTimeOffset.Parse(
                    capturedUtc,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind)
                .ToLocalTime()
                .ToString(
                    "yyyy-MM-dd HH:mm:ss",
                    CultureInfo.InvariantCulture);
        }
    }
}
