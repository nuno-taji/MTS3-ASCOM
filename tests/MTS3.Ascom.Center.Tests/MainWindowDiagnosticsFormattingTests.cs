using MTS3.Core.RapUpProtocol;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class MainWindowDiagnosticsFormattingTests
    {
        [Fact]
        public void FormatRapUpSnapshot_HistoricalContext_ShowsRecordedFacts()
        {
            var status =
                new RapUpStatusSnapshotWireRecord(
                    "2026-08-27T08:00:00.0000000Z",
                    2,
                    "COM4",
                    true,
                    "Moving",
                    "Idle",
                    true);

            var before =
                new[]
                {
                    new RapUpEventContextWireRecord(
                        "2026-08-27T07:59:58.0000000Z",
                        "Status",
                        "BeforeCode",
                        "before-detail")
                };

            var after =
                new[]
                {
                    new RapUpEventContextWireRecord(
                        "2026-08-27T08:00:02.0000000Z",
                        "Status",
                        "AfterCode",
                        "after-detail")
                };

            var incident =
                new RapUpIncidentWireRecord(
                    "2026-08-27T08:00:00.0000000Z",
                    "GotoStartFailedOrUncertain",
                    "SafetyStopCommandSent",
                    status,
                    before,
                    after);

            var response =
                new RapUpSnapshotResponseWireMessage(
                    RapUpWireProtocol.ProtocolVersion,
                    RapUpWireProtocol.SnapshotResponseKind,
                    new[] { incident });

            string actual =
                MainWindow.FormatRapUpSnapshot(
                    response);

            Assert.Contains(
                "Status at incident:",
                actual);

            Assert.Contains(
                "Clients: 2",
                actual);

            Assert.Contains(
                "COM: COM4",
                actual);

            Assert.Contains(
                "Hardware: Connected",
                actual);

            Assert.Contains(
                "GOTO: Moving",
                actual);

            Assert.Contains(
                "MoveAxis: Idle",
                actual);

            Assert.Contains(
                "Motion active: Yes",
                actual);

            Assert.Contains(
                "Before incident:",
                actual);

            Assert.Contains(
                "BeforeCode",
                actual);

            Assert.Contains(
                "before-detail",
                actual);

            Assert.Contains(
                "After incident:",
                actual);

            Assert.Contains(
                "AfterCode",
                actual);

            Assert.Contains(
                "after-detail",
                actual);
        }
    }
}