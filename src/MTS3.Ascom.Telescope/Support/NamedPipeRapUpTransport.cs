using System;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using SharedRapUpSnapshotResponseWireMessage =
    MTS3.Core.RapUpProtocol.RapUpSnapshotResponseWireMessage;
using SharedRapUpWireCodec =
    MTS3.Core.RapUpProtocol.RapUpWireCodec;

namespace ASCOM.LocalServer.Support
{
    internal sealed class NamedPipeRapUpTransport : IDisposable
    {
        private const int PipeBufferSize = 4096;

        private readonly object syncRoot =
            new object();

        private readonly string pipeName;

        private readonly Func<SharedRapUpSnapshotResponseWireMessage>
            responseProvider;

        private readonly Action<Exception> reportFailure;

        private readonly CancellationTokenSource shutdown =
            new CancellationTokenSource();

        private NamedPipeServerStream listeningServer;
        private NamedPipeServerStream connectedServer;

        private bool started;
        private bool disposed;

        internal NamedPipeRapUpTransport(
            string pipeName,
            Func<SharedRapUpSnapshotResponseWireMessage>
                responseProvider,
            Action<Exception> reportFailure = null)
        {
            if (pipeName == null)
            {
                throw new ArgumentNullException(
                    nameof(pipeName));
            }

            if (pipeName.Length == 0)
            {
                throw new ArgumentException(
                    "Pipe name must not be empty.",
                    nameof(pipeName));
            }

            if (responseProvider == null)
            {
                throw new ArgumentNullException(
                    nameof(responseProvider));
            }

            this.pipeName =
                pipeName;

            this.responseProvider =
                responseProvider;

            this.reportFailure =
                reportFailure;
        }

        internal void Start()
        {
            NamedPipeServerStream firstServer;

            lock (syncRoot)
            {
                if (disposed)
                {
                    throw new ObjectDisposedException(
                        nameof(NamedPipeRapUpTransport));
                }

                if (started)
                {
                    return;
                }

                firstServer =
                    CreateServerStream();

                listeningServer =
                    firstServer;

                started =
                    true;
            }

            _ = AcceptLoopAsync(
                firstServer);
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

                disposed =
                    true;

                listening =
                    listeningServer;

                connected =
                    connectedServer;

                listeningServer =
                    null;

                connectedServer =
                    null;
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

            SafeDispose(
                listening);

            if (!ReferenceEquals(
                    listening,
                    connected))
            {
                SafeDispose(
                    connected);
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
                        .WaitForConnectionAsync(
                            shutdown.Token)
                        .ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    ClearListeningServer(
                        server);

                    SafeDispose(
                        server);

                    return;
                }
                catch (ObjectDisposedException)
                {
                    ClearListeningServer(
                        server);

                    MarkStoppedIfNoEndpoint();

                    SafeDispose(
                        server);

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
                    ClearListeningServer(
                        server);

                    MarkStoppedIfNoEndpoint();

                    SafeDispose(
                        server);

                    if (!IsDisposed())
                    {
                        ReportFailure(
                            ex);
                    }

                    return;
                }

                if (!PromoteConnectedServer(
                        server))
                {
                    SafeDispose(
                        server);

                    return;
                }

                await HandleRequestAsync(
                        server)
                    .ConfigureAwait(false);

                DetachConnectedServer(
                    server);

                SafeDispose(
                    server);

                if (IsDisposed())
                {
                    return;
                }

                try
                {
                    server =
                        CreateServerStream();
                }
                catch (Exception ex)
                {
                    MarkStoppedIfNoEndpoint();

                    ReportFailure(
                        ex);

                    return;
                }

                if (!SetListeningServer(
                        server))
                {
                    SafeDispose(
                        server);

                    return;
                }
            }
        }

        private async Task HandleRequestAsync(
            NamedPipeServerStream server)
        {
            try
            {
                byte[] requestPayload =
                    await SharedRapUpWireCodec
                        .ReadPayloadFrameAsync(
                            server,
                            shutdown.Token)
                        .ConfigureAwait(false);

                SharedRapUpWireCodec
                    .DeserializeSnapshotRequest(
                        requestPayload);

                SharedRapUpSnapshotResponseWireMessage response =
                    responseProvider();

                byte[] responsePayload =
                    SharedRapUpWireCodec
                        .SerializeSnapshotResponse(
                            response);

                byte[] responseFrame =
                    SharedRapUpWireCodec
                        .FramePayload(
                            responsePayload);

                await server
                    .WriteAsync(
                        responseFrame,
                        0,
                        responseFrame.Length,
                        shutdown.Token)
                    .ConfigureAwait(false);

                await server
                    .FlushAsync(
                        shutdown.Token)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Expected during transport shutdown.
            }
            catch (ObjectDisposedException)
            {
                // Expected when shutdown disposes
                // the active request connection.
            }
            catch (Exception ex)
            {
                if (!IsDisposed())
                {
                    ReportFailure(
                        ex);
                }

                // A malformed, truncated, disconnected,
                // or otherwise failed request affects only
                // this support request. The connection is
                // closed by the accept loop and a fresh
                // listener is created for the next request.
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
                currentUser =
                    identity.User;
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

            var security =
                new PipeSecurity();

            security.SetAccessRuleProtection(
                true,
                false);

            security.AddAccessRule(
                new PipeAccessRule(
                    currentUser,
                    PipeAccessRights.FullControl,
                    AccessControlType.Allow));

            security.AddAccessRule(
                new PipeAccessRule(
                    networkSid,
                    PipeAccessRights.FullControl,
                    AccessControlType.Deny));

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

                listeningServer =
                    null;

                connectedServer =
                    server;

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

                listeningServer =
                    server;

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
                    listeningServer =
                        null;
                }
            }
        }

        private void DetachConnectedServer(
            NamedPipeServerStream server)
        {
            lock (syncRoot)
            {
                if (ReferenceEquals(
                        connectedServer,
                        server))
                {
                    connectedServer =
                        null;
                }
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
                    started =
                        false;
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

        private void ReportFailure(
            Exception exception)
        {
            if (reportFailure == null)
            {
                return;
            }

            try
            {
                reportFailure(
                    exception);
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