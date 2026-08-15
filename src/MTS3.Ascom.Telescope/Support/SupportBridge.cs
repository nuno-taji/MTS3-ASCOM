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

            SubscribeToStatusChanges();
        }

        public void Dispose()
        {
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
                try
                {
                    eventHistory.Add(
                        new SupportEventRecord(
                            DateTime.UtcNow,
                            "Status",
                            "PublicationFailed"));
                }
                catch
                {
                    // Diagnostic recording must never escape
                    // into mount operation code.
                }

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
