using System;
using System.Diagnostics;
using SharedRapUpWireProtocol =
    MTS3.Core.RapUpProtocol.RapUpWireProtocol;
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

        private readonly object diagnosticRecordLock =
            new object();

        private readonly SupportIncidentPersistenceQueue incidentPersistenceQueue =
            null;

        private readonly SupportStateProvider statusProvider;
        private readonly LatestWinsStatusPublisher statusPublisher;
        private readonly NamedPipeStatusTransport statusTransport;
        private readonly NamedPipeRapUpTransport rapUpTransport;

        internal SupportBridge()
        {
            SupportStateProvider provider;
            LatestWinsStatusPublisher publisher;
            NamedPipeStatusTransport transport;
            NamedPipeRapUpTransport rapUp;
            SupportIncidentPersistenceQueue persistenceQueue;

            TryStartDefaultStatusPipeline(
                out provider,
                out publisher,
                out transport);

            TryStartDefaultRapUpPipeline(
                eventHistory,
                out rapUp);

            TryStartDefaultIncidentPersistence(
                eventHistory,
                out persistenceQueue);

            statusProvider = provider;
            statusPublisher = publisher;
            statusTransport = transport;
            rapUpTransport = rapUp;
            incidentPersistenceQueue = persistenceQueue;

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
            rapUpTransport = null;

            SubscribeToDiagnosticEvents();
            SubscribeToStatusChanges();
        }

        internal SupportBridge(
            string statusPipeName,
            string rapUpPipeName)
        {
            SupportStateProvider provider;
            LatestWinsStatusPublisher publisher;
            NamedPipeStatusTransport transport;
            NamedPipeRapUpTransport rapUp;

            TryStartStatusPipeline(
                statusPipeName,
                out provider,
                out publisher,
                out transport);

            TryStartRapUpPipeline(
                rapUpPipeName,
                eventHistory,
                out rapUp);

            statusProvider = provider;
            statusPublisher = publisher;
            statusTransport = transport;
            rapUpTransport = rapUp;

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
                incidentPersistenceQueue);

            SafeDispose(
                rapUpTransport);

            SafeDispose(
                statusTransport);

            SafeDispose(
                statusPublisher);
        }

        private static void
            TryStartDefaultIncidentPersistence(
                SupportEventHistory history,
                out SupportIncidentPersistenceQueue persistenceQueue)
        {
            persistenceQueue =
                null;

            SupportIncidentPersistenceQueue candidateQueue =
                null;

            try
            {
                var writer =
                    new SupportIncidentFileWriter(
                        SupportIncidentFileWriter.GetDefaultDestinationDirectory());

                candidateQueue =
                    new SupportIncidentPersistenceQueue(
                        history,
                        writer);

                candidateQueue.Start();

                persistenceQueue =
                    candidateQueue;
            }
            catch
            {
                SafeDispose(
                    candidateQueue);

                // Disable only durable Incident persistence.
                // Local Server and mount control must remain available.
            }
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
            TryStartDefaultRapUpPipeline(
                SupportEventHistory history,
                out NamedPipeRapUpTransport transport)
        {
            transport = null;

            try
            {
                TryStartRapUpPipeline(
                    CreateDefaultRapUpPipeName(),
                    history,
                    out transport);
            }
            catch
            {
                // Support startup is fail-closed for Rap-up IPC,
                // but mount startup must remain fail-open.
            }
        }

        private static string
            CreateDefaultRapUpPipeName()
        {
            using (Process currentProcess =
                Process.GetCurrentProcess())
            {
                return SharedRapUpWireProtocol.CreateRapUpPipeName(
                    currentProcess.SessionId);
            }
        }

        private static void
            TryStartRapUpPipeline(
                string pipeName,
                SupportEventHistory history,
                out NamedPipeRapUpTransport transport)
        {
            transport = null;

            NamedPipeRapUpTransport candidateTransport = null;

            try
            {
                candidateTransport =
                    new NamedPipeRapUpTransport(
                        pipeName,
                        () =>
                            RapUpWireProducerAdapter.CreateSnapshotResponse(
                                SupportIncidentRapUpFactory.CreateAll(
                                    history)));

                candidateTransport.Start();

                transport = candidateTransport;
            }
            catch
            {
                SafeDispose(
                    candidateTransport);

                // Disable only the support Rap-up pipeline.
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
            RecordEvent(
                new SupportEventRecord(
                    DateTime.UtcNow,
                    "Connection",
                    connected ? "Connected" : "Disconnected"));
        }

        private void RecordGotoStateChanged(
            string state)
        {
            RecordEvent(
                new SupportEventRecord(
                    DateTime.UtcNow,
                    "GOTO",
                    state));
        }

        private void RecordMoveAxisStateChanged(
            string state)
        {
            RecordEvent(
                new SupportEventRecord(
                    DateTime.UtcNow,
                    "MoveAxis",
                    state));
        }

        private void RecordEvent(
            SupportEventRecord record)
        {
            lock (diagnosticRecordLock)
            {
                eventHistory.Add(
                    record);

                TryRecordAfterContextSafely(
                    record);
            }
        }

        private void RecordIncidentOccurred(
            string code,
            string detail)
        {
            lock (diagnosticRecordLock)
            {
                DateTime capturedUtc =
                    DateTime.UtcNow;

                StatusSnapshot statusAtIncident =
                    null;

                try
                {
                    statusAtIncident =
                        new SupportStateProvider().CaptureStatus();
                }
                catch
                {
                    // Incident history must survive status capture failure.
                }

                SupportEventRecord incident =
                    eventHistory.AddIncident(
                        capturedUtc,
                        code,
                        detail,
                        statusAtIncident);

                TryEnqueueIncidentSafely(
                    incident);
            }
        }

        private void TryEnqueueIncidentSafely(
            SupportEventRecord incident)
        {
            if (incidentPersistenceQueue == null)
            {
                return;
            }

            try
            {
                incidentPersistenceQueue.TryEnqueue(
                    incident);
            }
            catch
            {
                // Durable diagnostics must never escape into mount control.
            }
        }

        private void TryRecordAfterContextSafely(
            SupportEventRecord record)
        {
            if (incidentPersistenceQueue == null)
            {
                return;
            }

            try
            {
                incidentPersistenceQueue.TryRecordAfterContext(
                    record);
            }
            catch
            {
                // Durable diagnostics must never escape into mount control.
            }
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
