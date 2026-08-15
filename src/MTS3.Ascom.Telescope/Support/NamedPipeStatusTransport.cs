using System;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using SharedStatusWireCodec =
    MTS3.Core.StatusProtocol.StatusWireCodec;
using SharedStatusWireMessage =
    MTS3.Core.StatusProtocol.StatusWireMessage;

namespace ASCOM.LocalServer.Support
{
    /// <summary>
    /// Independent status-only Named Pipe server transport for
    /// MTS3-ASCOM Center.
    /// </summary>
    internal sealed class NamedPipeStatusTransport : IDisposable
    {
        private const int PipeBufferSize = 4096;

        private readonly object syncRoot = new object();
        private readonly string pipeName;
        private readonly Action clientConnected;
        private readonly Action<Exception> reportFailure;

        private readonly CancellationTokenSource shutdown =
            new CancellationTokenSource();

        private NamedPipeServerStream listeningServer;
        private NamedPipeServerStream connectedServer;

        private bool started;
        private bool disposed;

        internal NamedPipeStatusTransport(
            string pipeName,
            Action clientConnected = null,
            Action<Exception> reportFailure = null)
        {
            if (pipeName == null)
            {
                throw new ArgumentNullException(nameof(pipeName));
            }

            if (pipeName.Length == 0)
            {
                throw new ArgumentException(
                    "Pipe name must not be empty.",
                    nameof(pipeName));
            }

            this.pipeName = pipeName;
            this.clientConnected = clientConnected;
            this.reportFailure = reportFailure;
        }

        internal void Start()
        {
            NamedPipeServerStream firstServer;

            lock (syncRoot)
            {
                if (disposed)
                {
                    throw new ObjectDisposedException(
                        nameof(NamedPipeStatusTransport));
                }

                if (started)
                {
                    return;
                }

                firstServer = CreateServerStream();

                listeningServer = firstServer;
                started = true;
            }

            _ = AcceptLoopAsync(firstServer);
        }

        internal async Task SendStatusAsync(
            StatusSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            NamedPipeServerStream server;

            lock (syncRoot)
            {
                if (disposed || connectedServer == null)
                {
                    return;
                }

                server = connectedServer;
            }

            SharedStatusWireMessage message =
                StatusWireProducerAdapter.CreateMessage(snapshot);

            byte[] payload =
                SharedStatusWireCodec.SerializeStatus(message);

            byte[] frame =
                SharedStatusWireCodec.FramePayload(payload);

            try
            {
                await server
                    .WriteAsync(
                        frame,
                        0,
                        frame.Length,
                        shutdown.Token)
                    .ConfigureAwait(false);
            }
            catch
            {
                bool wasCurrent =
                    DetachConnectedServer(server);

                SafeDispose(server);

                if (IsDisposed() || !wasCurrent)
                {
                    return;
                }

                throw;
            }
        }

        public void Dispose()
        {
            NamedPipeServerStream listening;
            NamedPipeServerStream connected;

            lock (syncRoot)
            {
                if (disposed)
                {
                    return;
                }

                disposed = true;

                listening = listeningServer;
                connected = connectedServer;

                listeningServer = null;
                connectedServer = null;
            }

            try
            {
                shutdown.Cancel();
            }
            catch
            {
                // Support shutdown must not interrupt
                // Local Server cleanup.
            }

            SafeDispose(listening);

            if (!ReferenceEquals(listening, connected))
            {
                SafeDispose(connected);
            }
        }

        private async Task AcceptLoopAsync(
            NamedPipeServerStream server)
        {
            while (true)
            {
                try
                {
                    await server
                        .WaitForConnectionAsync(shutdown.Token)
                        .ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    ClearListeningServer(server);
                    SafeDispose(server);
                    return;
                }
                catch (ObjectDisposedException)
                {
                    ClearListeningServer(server);
                    MarkStoppedIfNoEndpoint();
                    SafeDispose(server);

                    if (!IsDisposed())
                    {
                        ReportFailure(
                            new IOException(
                                "Named Pipe listener was unexpectedly disposed."));
                    }

                    return;
                }
                catch (Exception ex)
                {
                    ClearListeningServer(server);
                    MarkStoppedIfNoEndpoint();
                    SafeDispose(server);

                    if (!IsDisposed())
                    {
                        ReportFailure(ex);
                    }

                    return;
                }

                if (!PromoteConnectedServer(server))
                {
                    SafeDispose(server);
                    return;
                }

                NotifyClientConnected();

                await MonitorConnectionAsync(server)
                    .ConfigureAwait(false);

                DetachConnectedServer(server);
                SafeDispose(server);

                if (IsDisposed())
                {
                    return;
                }

                try
                {
                    server = CreateServerStream();
                }
                catch (Exception ex)
                {
                    MarkStoppedIfNoEndpoint();
                    ReportFailure(ex);
                    return;
                }

                if (!SetListeningServer(server))
                {
                    SafeDispose(server);
                    return;
                }
            }
        }

        private async Task MonitorConnectionAsync(
            NamedPipeServerStream server)
        {
            var buffer = new byte[1];

            try
            {
                int bytesRead = await server
                    .ReadAsync(
                        buffer,
                        0,
                        buffer.Length,
                        shutdown.Token)
                    .ConfigureAwait(false);

                if (bytesRead > 0)
                {
                    ReportFailure(
                        new InvalidDataException(
                            "Unexpected inbound data on " +
                            "status-only Named Pipe."));
                }
            }
            catch (OperationCanceledException)
            {
                // Expected during transport shutdown.
            }
            catch (ObjectDisposedException)
            {
                // Expected when shutdown or a write failure
                // detaches the pipe.
            }
            catch (IOException)
            {
                // Center disconnect is a normal support-only event.
            }
            catch (Exception ex)
            {
                if (!IsDisposed())
                {
                    ReportFailure(ex);
                }
            }
        }

        private NamedPipeServerStream CreateServerStream()
        {
            return new NamedPipeServerStream(
                pipeName,
                PipeDirection.InOut,
                1,
                PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous,
                PipeBufferSize,
                PipeBufferSize,
                CreatePipeSecurity());
        }

        private static PipeSecurity CreatePipeSecurity()
        {
            SecurityIdentifier currentUser;

            using (WindowsIdentity identity =
                WindowsIdentity.GetCurrent())
            {
                currentUser = identity.User;
            }

            if (currentUser == null)
            {
                throw new InvalidOperationException(
                    "Could not determine the current Windows user SID.");
            }

            var networkSid =
                new SecurityIdentifier(
                    WellKnownSidType.NetworkSid,
                    null);

            var security = new PipeSecurity();

            security.SetAccessRuleProtection(
                true,
                false);

            security.AddAccessRule(
                new PipeAccessRule(
                    networkSid,
                    PipeAccessRights.FullControl,
                    AccessControlType.Deny));

            security.AddAccessRule(
                new PipeAccessRule(
                    currentUser,
                    PipeAccessRights.FullControl,
                    AccessControlType.Allow));

            return security;
        }

        private bool PromoteConnectedServer(
            NamedPipeServerStream server)
        {
            lock (syncRoot)
            {
                if (disposed ||
                    !ReferenceEquals(
                        listeningServer,
                        server))
                {
                    return false;
                }

                listeningServer = null;
                connectedServer = server;

                return true;
            }
        }

        private bool SetListeningServer(
            NamedPipeServerStream server)
        {
            lock (syncRoot)
            {
                if (disposed)
                {
                    return false;
                }

                listeningServer = server;
                return true;
            }
        }

        private void ClearListeningServer(
            NamedPipeServerStream server)
        {
            lock (syncRoot)
            {
                if (ReferenceEquals(
                    listeningServer,
                    server))
                {
                    listeningServer = null;
                }
            }
        }

        private bool DetachConnectedServer(
            NamedPipeServerStream server)
        {
            lock (syncRoot)
            {
                if (!ReferenceEquals(
                    connectedServer,
                    server))
                {
                    return false;
                }

                connectedServer = null;
                return true;
            }
        }

        private void MarkStoppedIfNoEndpoint()
        {
            lock (syncRoot)
            {
                if (!disposed &&
                    listeningServer == null &&
                    connectedServer == null)
                {
                    started = false;
                }
            }
        }
        private bool IsDisposed()
        {
            lock (syncRoot)
            {
                return disposed;
            }
        }

        private void NotifyClientConnected()
        {
            if (clientConnected == null)
            {
                return;
            }

            try
            {
                clientConnected();
            }
            catch (Exception ex)
            {
                ReportFailure(ex);
            }
        }

        private void ReportFailure(
            Exception exception)
        {
            if (reportFailure == null)
            {
                return;
            }

            try
            {
                reportFailure(exception);
            }
            catch
            {
                // Failure reporting must never break
                // the support transport.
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
                // Support cleanup is best effort.
            }
        }
    }
}
