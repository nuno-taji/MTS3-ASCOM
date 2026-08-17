using System;
using System.Diagnostics;
using SharedStatusWireProtocol =
    MTS3.Core.StatusProtocol.StatusWireProtocol;

namespace ASCOM.LocalServer.Support
{
    /// <summary>
    /// Process-owned lifecycle boundary for support services.
    /// </summary>
    internal sealed class SupportBridge : IDisposable
    {
        // Initial bounded size only; final capacity is decided after measurement.
        private const int InitialEventHistoryCapacity = 32;

        private readonly SupportEventHistory eventHistory =
            new SupportEventHistory(InitialEventHistoryCapacity);
        private readonly SupportStateProvider statusProvider;
        private readonly LatestWinsStatusPublisher statusPublisher;
        private readonly NamedPipeStatusTransport statusTransport;

        internal SupportBridge()
        {
            SupportStateProvider provider;
            LatestWinsStatusPublisher publisher;
            NamedPipeStatusTransport transport;

            TryStartDefaultStatusPipeline(
                out provider,
                out publisher,
                out transport);

            statusProvider = provider;
            statusPublisher = publisher;
            statusTransport = transport;

            SubscribeToDiagnosticEvents();
            SubscribeToStatusChanges();
        }

        internal SupportBridge(
            string statusPipeName)
        {
            SupportStateProvider provider;
            LatestWinsStatusPublisher publisher;
            NamedPipeStatusTransport transport;

            TryStartStatusPipeline(
                statusPipeName,
                out provider,
                out publisher,
                out transport);

            statusProvider = provider;
            statusPublisher = publisher;
            statusTransport = transport;

            SubscribeToDiagnosticEvents();
            SubscribeToStatusChanges();
        }

        public void Dispose()
        {
            HardwareSupportDiagnosticEvents.HardwareConnectionChanged -=
                RecordHardwareConnectionChanged;

            HardwareSupportDiagnosticEvents.GotoStateChanged -=
                RecordGotoStateChanged;

            HardwareSupportDiagnosticEvents.MoveAxisStateChanged -=
                RecordMoveAxisStateChanged;

            HardwareSupportDiagnosticEvents.IncidentOccurred -=
                RecordIncidentOccurred;

            HardwareSupportStatusEvents.StatusChanged -=
                PublishCurrentStatusSafely;

            SafeDispose(
                statusTransport);

            SafeDispose(
                statusPublisher);
        }

        private static void
            TryStartDefaultStatusPipeline(
                out SupportStateProvider provider,
                out LatestWinsStatusPublisher publisher,
                out NamedPipeStatusTransport transport)
        {
            provider = null;
            publisher = null;
            transport = null;

            try
            {
                TryStartStatusPipeline(
                    CreateDefaultStatusPipeName(),
                    out provider,
                    out publisher,
                    out transport);
            }
            catch
            {
                // Support startup is fail-closed for IPC,
                // but mount startup must remain fail-open.
            }
        }

        private static string
            CreateDefaultStatusPipeName()
        {
            using (Process currentProcess =
                Process.GetCurrentProcess())
            {
                return SharedStatusWireProtocol.CreateStatusPipeName(
                    currentProcess.SessionId);
            }
        }

        private static void
            TryStartStatusPipeline(
                string pipeName,
                out SupportStateProvider provider,
                out LatestWinsStatusPublisher publisher,
                out NamedPipeStatusTransport transport)
        {
            provider = null;
            publisher = null;
            transport = null;

            SupportStateProvider candidateProvider = null;
            LatestWinsStatusPublisher candidatePublisher = null;
            NamedPipeStatusTransport candidateTransport = null;

            try
            {
                candidateProvider =
                    new SupportStateProvider();

                candidateTransport =
                    new NamedPipeStatusTransport(
                        pipeName,
                        () => PublishCurrentStatus(
                            candidateProvider,
                            candidatePublisher));

                candidatePublisher =
                    new LatestWinsStatusPublisher(
                        candidateTransport.SendStatusAsync);

                candidateTransport.Start();

                provider = candidateProvider;
                publisher = candidatePublisher;
                transport = candidateTransport;
            }
            catch
            {
                SafeDispose(
                    candidateTransport);

                SafeDispose(
                    candidatePublisher);

                // Disable only the support status pipeline.
            }
        }

        private static void PublishCurrentStatus(
            SupportStateProvider provider,
            LatestWinsStatusPublisher publisher)
        {
            if (provider == null ||
                publisher == null)
            {
                return;
            }

            StatusSnapshot snapshot =
                provider.CaptureStatus();

            publisher.Publish(
                snapshot);
        }

        private void SubscribeToDiagnosticEvents()
        {
            HardwareSupportDiagnosticEvents.HardwareConnectionChanged +=
                RecordHardwareConnectionChanged;

            HardwareSupportDiagnosticEvents.GotoStateChanged +=
                RecordGotoStateChanged;

            HardwareSupportDiagnosticEvents.MoveAxisStateChanged +=
                RecordMoveAxisStateChanged;

            HardwareSupportDiagnosticEvents.IncidentOccurred +=
                RecordIncidentOccurred;
        }

        private void RecordHardwareConnectionChanged(
            bool connected)
        {
            eventHistory.Add(
                new SupportEventRecord(
                    DateTime.UtcNow,
                    "Connection",
                    connected ? "Connected" : "Disconnected"));
        }

        private void RecordGotoStateChanged(
            string state)
        {
            eventHistory.Add(
                new SupportEventRecord(
                    DateTime.UtcNow,
                    "GOTO",
                    state));
        }

        private void RecordMoveAxisStateChanged(
            string state)
        {
            eventHistory.Add(
                new SupportEventRecord(
                    DateTime.UtcNow,
                    "MoveAxis",
                    state));
        }

        private void RecordIncidentOccurred(
            string code,
            string detail)
        {
            DateTime capturedUtc = DateTime.UtcNow;
            StatusSnapshot statusAtIncident = null;

            try
            {
                statusAtIncident =
                    new SupportStateProvider().CaptureStatus();
            }
            catch
            {
                // Incident history must survive status capture failure.
            }

            eventHistory.Add(
                new SupportEventRecord(
                    capturedUtc,
                    "Incident",
                    code,
                    detail,
                    statusAtIncident));
        }

        private void SubscribeToStatusChanges()
        {
            if (statusProvider == null ||
                statusPublisher == null ||
                statusTransport == null)
            {
                return;
            }

            HardwareSupportStatusEvents.StatusChanged +=
                PublishCurrentStatusSafely;
        }

        private void PublishCurrentStatusSafely()
        {
            try
            {
                PublishCurrentStatus(
                    statusProvider,
                    statusPublisher);
            }
            catch
            {
                // Support publication failure must never escape
                // into mount operation code.
            }
        }

        private static void SafeDispose(
            IDisposable disposable)
        {
            if (disposable == null)
            {
                return;
            }

            try
            {
                disposable.Dispose();
            }
            catch
            {
                // Support cleanup must never interrupt
                // Local Server shutdown or mount startup.
            }
        }
    }
}
