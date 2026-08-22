using System;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using MTS3.Core.FramingProtocol;

namespace ASCOM.LocalServer.Support
{
    /// <summary>
    /// Ordered persistent Named Pipe transport for
    /// MTS3-ASCOM Center Framing control.
    /// </summary>
    internal sealed class NamedPipeFramingTransport : IDisposable
    {
        private const int PipeBufferSize = 4096;

        private readonly object syncRoot =
            new object();

        private readonly string pipeName;

        private readonly Func<
            FramingStartWireMessage,
            FramingStartResultWireMessage> startHandler;

        private readonly Action<
            FramingHeartbeatWireMessage> heartbeatHandler;

        private readonly Func<
            FramingStopWireMessage,
            FramingStopResultWireMessage> stopHandler;

        private readonly Action clientDisconnected;
        private readonly Action<Exception> reportFailure;

        private readonly CancellationTokenSource shutdown =
            new CancellationTokenSource();

        private NamedPipeServerStream listeningServer;
        private NamedPipeServerStream connectedServer;

        private bool started;
        private bool disposed;

        internal NamedPipeFramingTransport(
            string pipeName,
            Func<
                FramingStartWireMessage,
                FramingStartResultWireMessage> startHandler,
            Action<
                FramingHeartbeatWireMessage> heartbeatHandler,
            Func<
                FramingStopWireMessage,
                FramingStopResultWireMessage> stopHandler,
            Action clientDisconnected,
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

            if (startHandler == null)
            {
                throw new ArgumentNullException(
                    nameof(startHandler));
            }

            if (heartbeatHandler == null)
            {
                throw new ArgumentNullException(
                    nameof(heartbeatHandler));
            }

            if (stopHandler == null)
            {
                throw new ArgumentNullException(
                    nameof(stopHandler));
            }

            if (clientDisconnected == null)
            {
                throw new ArgumentNullException(
                    nameof(clientDisconnected));
            }

            this.pipeName =
                pipeName;

            this.startHandler =
                startHandler;

            this.heartbeatHandler =
                heartbeatHandler;

            this.stopHandler =
                stopHandler;

            this.clientDisconnected =
                clientDisconnected;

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
                        nameof(NamedPipeFramingTransport));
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
                // Framing transport shutdown must not
                // interrupt Local Server cleanup.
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

                    SafeDispose(
                        server);

                    if (!IsDisposed())
                    {
                        MarkStoppedIfNoEndpoint();

                        ReportFailure(
                            new IOException(
                                "Framing Named Pipe listener was unexpectedly disposed."));
                    }

                    return;
                }
                catch (Exception ex)
                {
                    ClearListeningServer(
                        server);

                    SafeDispose(
                        server);

                    if (!IsDisposed())
                    {
                        MarkStoppedIfNoEndpoint();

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

                Exception connectionFailure =
                    await HandleConnectionAsync(
                            server)
                        .ConfigureAwait(false);

                if (IsDisposed())
                {
                    DetachConnectedServer(
                        server);

                    SafeDispose(
                        server);

                    return;
                }

                // Safety ordering is intentional:
                // the higher Framing layer must process the
                // old client's disconnect before this transport
                // publishes a listener for a replacement client.
                bool disconnectCompleted =
                    NotifyClientDisconnected();

                DetachConnectedServer(
                    server);

                SafeDispose(
                    server);

                if (connectionFailure != null)
                {
                    ReportFailure(
                        connectionFailure);
                }

                if (!disconnectCompleted)
                {
                    // Fail closed. If the safety-critical
                    // disconnect callback failed, do not accept
                    // a replacement Framing client.
                    return;
                }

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

        private async Task<Exception> HandleConnectionAsync(
            NamedPipeServerStream server)
        {
            try
            {
                while (!shutdown.IsCancellationRequested)
                {
                    byte[] payload =
                        await FramingWireCodec
                            .ReadPayloadFrameAsync(
                                server,
                                shutdown.Token)
                            .ConfigureAwait(false);

                    await DispatchPayloadAsync(
                            server,
                            payload)
                        .ConfigureAwait(false);
                }

                return null;
            }
            catch (OperationCanceledException)
            {
                // Expected during transport shutdown.
                return null;
            }
            catch (ObjectDisposedException)
            {
                // Expected when transport shutdown disposes
                // the active connection.
                return null;
            }
            catch (EndOfStreamException)
            {
                // Client disconnect is a normal Framing
                // connection-lifecycle event.
                return null;
            }
            catch (IOException)
            {
                // Client disconnect is a normal Framing
                // connection-lifecycle event.
                return null;
            }
            catch (Exception ex)
            {
                // Malformed frames, unknown kinds and handler
                // failures terminate this connection. Return
                // the failure so the disconnect safety callback
                // runs before diagnostic failure reporting.
                return ex;
            }
        }

        private async Task DispatchPayloadAsync(
            NamedPipeServerStream server,
            byte[] payload)
        {
            string kind =
                FramingWireCodec.ReadMessageKind(
                    payload);

            switch (kind)
            {
                case FramingWireProtocol.StartKind:
                {
                    FramingStartWireMessage message =
                        FramingWireCodec.DeserializeStart(
                            payload);

                    FramingStartResultWireMessage result =
                        startHandler(
                            message);

                    await WriteResponseAsync(
                            server,
                            FramingWireCodec.SerializeStartResult(
                                result))
                        .ConfigureAwait(false);

                    return;
                }

                case FramingWireProtocol.HeartbeatKind:
                {
                    FramingHeartbeatWireMessage message =
                        FramingWireCodec.DeserializeHeartbeat(
                            payload);

                    heartbeatHandler(
                        message);

                    // Heartbeat intentionally has no response.
                    return;
                }

                case FramingWireProtocol.StopKind:
                {
                    FramingStopWireMessage message =
                        FramingWireCodec.DeserializeStop(
                            payload);

                    FramingStopResultWireMessage result =
                        stopHandler(
                            message);

                    await WriteResponseAsync(
                            server,
                            FramingWireCodec.SerializeStopResult(
                                result))
                        .ConfigureAwait(false);

                    return;
                }

                default:
                    throw new InvalidDataException(
                        "Unsupported Framing message kind: '" +
                        kind +
                        "'.");
            }
        }

        private async Task WriteResponseAsync(
            NamedPipeServerStream server,
            byte[] payload)
        {
            byte[] frame =
                FramingWireCodec.FramePayload(
                    payload);

            await server
                .WriteAsync(
                    frame,
                    0,
                    frame.Length,
                    shutdown.Token)
                .ConfigureAwait(false);

            await server
                .FlushAsync(
                    shutdown.Token)
                .ConfigureAwait(false);
        }

        private NamedPipeServerStream
            CreateServerStream()
        {
            return
                new NamedPipeServerStream(
                    pipeName,
                    PipeDirection.InOut,
                    1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous,
                    PipeBufferSize,
                    PipeBufferSize,
                    CreatePipeSecurity());
        }

        private static PipeSecurity
            CreatePipeSecurity()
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

                connectedServer =
                    null;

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

        private bool NotifyClientDisconnected()
        {
            try
            {
                clientDisconnected();

                return true;
            }
            catch (Exception ex)
            {
                if (!IsDisposed())
                {
                    ReportFailure(
                        ex);
                }

                return false;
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
                // the Framing transport.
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
                // Framing transport cleanup is best effort.
            }
        }
    }
}
