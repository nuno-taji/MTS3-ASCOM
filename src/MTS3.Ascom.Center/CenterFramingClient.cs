using System;
using System.IO;
using System.IO.Pipes;
using System.Threading;
using System.Threading.Tasks;
using MTS3.Core.FramingProtocol;

namespace MTS3.Ascom.Center
{
    internal sealed class CenterFramingClient : IDisposable
    {
        private readonly string pipeName;

        private readonly object syncRoot =
            new object();

        private readonly SemaphoreSlim ioGate =
            new SemaphoreSlim(1, 1);

        private NamedPipeClientStream client;
        private NamedPipeClientStream pendingStartClient;
        private string activeSessionId;
        private bool stopPending;
        private bool disposed;

        internal CenterFramingClient(string pipeName)
        {
            if (pipeName == null)
            {
                throw new ArgumentNullException(
                    nameof(pipeName));
            }

            if (string.IsNullOrWhiteSpace(pipeName))
            {
                throw new ArgumentException(
                    "Pipe name must not be empty or whitespace.",
                    nameof(pipeName));
            }

            this.pipeName =
                pipeName;
        }

        internal Task<bool> TryStartSessionAsync(
            CancellationToken cancellationToken)
        {
            return
                TryStartSessionAsync(
                    FramingWireProtocol.AxisPrimary,
                    FramingWireProtocol.DirectionPositive,
                    cancellationToken);
        }

        internal Task<bool> TryStartSessionAsync(
            string axis,
            string direction,
            CancellationToken cancellationToken)
        {
            return
                TryStartSessionAsync(
                    axis,
                    direction,
                    FramingWireProtocol.SpeedFast,
                    cancellationToken);
        }

        internal async Task<bool> TryStartSessionAsync(
            string axis,
            string direction,
            string speed,
            CancellationToken cancellationToken)
        {
            string sessionId;
            NamedPipeClientStream newClient;

            lock (syncRoot)
            {
                if (disposed)
                {
                    throw new ObjectDisposedException(
                        nameof(CenterFramingClient));
                }

                if (client != null ||
                    pendingStartClient != null ||
                    activeSessionId != null)
                {
                    return false;
                }

                sessionId =
                    Guid.NewGuid().ToString("D");

                newClient =
                    new NamedPipeClientStream(
                        ".",
                        pipeName,
                        PipeDirection.InOut,
                        PipeOptions.Asynchronous);

                pendingStartClient =
                    newClient;
            }

            CancellationTokenRegistration cancellationRegistration =
                default(CancellationTokenRegistration);

            try
            {
                cancellationRegistration =
                    cancellationToken.Register(
                        () => CancelPendingStart(
                            newClient));

                await newClient
                    .ConnectAsync(
                        cancellationToken)
                    .ConfigureAwait(false);

                cancellationToken
                    .ThrowIfCancellationRequested();

                var message =
                    new FramingStartWireMessage(
                        FramingWireProtocol.ProtocolVersion,
                        FramingWireProtocol.StartKind,
                        sessionId,
                        axis,
                        direction,
                        speed);

                await WritePayloadAsync(
                        newClient,
                        FramingWireCodec.SerializeStart(
                            message),
                        cancellationToken)
                    .ConfigureAwait(false);

                byte[] responsePayload =
                    await FramingWireCodec
                        .ReadPayloadFrameAsync(
                            newClient,
                            cancellationToken)
                        .ConfigureAwait(false);

                FramingStartResultWireMessage response =
                    FramingWireCodec.DeserializeStartResult(
                        responsePayload);

                ValidateStartResult(
                    response,
                    sessionId);

                if (!response.Accepted)
                {
                    ClearPendingStartClient(
                        newClient);

                    newClient.Dispose();
                    return false;
                }

                lock (syncRoot)
                {
                    if (!disposed &&
                        ReferenceEquals(
                            pendingStartClient,
                            newClient))
                    {
                        pendingStartClient =
                            null;

                        client =
                            newClient;

                        activeSessionId =
                            sessionId;

                        return true;
                    }
                }

                newClient.Dispose();
                return false;
            }
            catch
            {
                ClearPendingStartClient(
                    newClient);

                try
                {
                    newClient.Dispose();
                }
                catch
                {
                    // Cleanup must not replace the original failure.
                }

                throw;
            }
            finally
            {
                cancellationRegistration.Dispose();
            }
        }

        internal async Task<bool> TrySendHeartbeatAsync(
            CancellationToken cancellationToken)
        {
            NamedPipeClientStream activeClient;
            string sessionId;

            lock (syncRoot)
            {
                if (disposed)
                {
                    throw new ObjectDisposedException(
                        nameof(CenterFramingClient));
                }

                if (stopPending)
                {
                    return false;
                }

                activeClient =
                    client;

                sessionId =
                    activeSessionId;
            }

            if (activeClient == null ||
                sessionId == null)
            {
                return false;
            }

            bool gateEntered =
                false;

            try
            {
                await ioGate
                    .WaitAsync(
                        cancellationToken)
                    .ConfigureAwait(false);

                gateEntered =
                    true;

                lock (syncRoot)
                {
                    if (disposed)
                    {
                        throw new ObjectDisposedException(
                            nameof(CenterFramingClient));
                    }

                    if (stopPending ||
                        !ReferenceEquals(
                            client,
                            activeClient) ||
                        !string.Equals(
                            activeSessionId,
                            sessionId,
                            StringComparison.Ordinal))
                    {
                        return false;
                    }
                }

                var message =
                    new FramingHeartbeatWireMessage(
                        FramingWireProtocol.ProtocolVersion,
                        FramingWireProtocol.HeartbeatKind,
                        sessionId);

                await WritePayloadAsync(
                        activeClient,
                        FramingWireCodec.SerializeHeartbeat(
                            message),
                        cancellationToken)
                    .ConfigureAwait(false);

                return true;
            }
            catch
            {
                CloseCurrentSessionNoThrow();
                throw;
            }
            finally
            {
                if (gateEntered)
                {
                    ioGate.Release();
                }
            }
        }

        internal async Task<bool> TryStopSessionAsync(
            CancellationToken cancellationToken)
        {
            NamedPipeClientStream activeClient;
            string sessionId;

            lock (syncRoot)
            {
                if (disposed)
                {
                    throw new ObjectDisposedException(
                        nameof(CenterFramingClient));
                }

                if (stopPending)
                {
                    return false;
                }

                activeClient =
                    client;

                sessionId =
                    activeSessionId;

                if (activeClient == null ||
                    sessionId == null)
                {
                    return false;
                }

                stopPending =
                    true;
            }

            bool gateEntered =
                false;

            try
            {
                await ioGate
                    .WaitAsync(
                        cancellationToken)
                    .ConfigureAwait(false);

                gateEntered =
                    true;

                var message =
                    new FramingStopWireMessage(
                        FramingWireProtocol.ProtocolVersion,
                        FramingWireProtocol.StopKind,
                        sessionId);

                await WritePayloadAsync(
                        activeClient,
                        FramingWireCodec.SerializeStop(
                            message),
                        cancellationToken)
                    .ConfigureAwait(false);

                byte[] responsePayload =
                    await FramingWireCodec
                        .ReadPayloadFrameAsync(
                            activeClient,
                            cancellationToken)
                        .ConfigureAwait(false);

                FramingStopResultWireMessage response =
                    FramingWireCodec.DeserializeStopResult(
                        responsePayload);

                ValidateStopResult(
                    response,
                    sessionId);

                return response.Accepted;
            }
            finally
            {
                if (gateEntered)
                {
                    ioGate.Release();
                }

                CloseCurrentSessionNoThrow();
            }
        }

        public void Dispose()
        {
            NamedPipeClientStream currentClient;
            NamedPipeClientStream pendingClient;

            lock (syncRoot)
            {
                if (disposed)
                {
                    return;
                }

                disposed =
                    true;

                currentClient =
                    client;

                pendingClient =
                    pendingStartClient;

                client =
                    null;

                pendingStartClient =
                    null;

                activeSessionId =
                    null;

                stopPending =
                    false;
            }

            SafeDispose(
                currentClient);

            if (!ReferenceEquals(
                    currentClient,
                    pendingClient))
            {
                SafeDispose(
                    pendingClient);
            }
        }

        private static async Task WritePayloadAsync(
            NamedPipeClientStream stream,
            byte[] payload,
            CancellationToken cancellationToken)
        {
            byte[] frame =
                FramingWireCodec.FramePayload(
                    payload);

            await stream
                .WriteAsync(
                    frame,
                    0,
                    frame.Length,
                    cancellationToken)
                .ConfigureAwait(false);

            await stream
                .FlushAsync(
                    cancellationToken)
                .ConfigureAwait(false);
        }

        private static void ValidateStartResult(
            FramingStartResultWireMessage response,
            string expectedSessionId)
        {
            if (response.Version !=
                    FramingWireProtocol.ProtocolVersion ||
                !string.Equals(
                    response.Kind,
                    FramingWireProtocol.StartResultKind,
                    StringComparison.Ordinal) ||
                !string.Equals(
                    response.FramingSessionId,
                    expectedSessionId,
                    StringComparison.Ordinal))
            {
                throw new InvalidDataException(
                    "The Framing START result does not match the active request.");
            }
        }

        private static void ValidateStopResult(
            FramingStopResultWireMessage response,
            string expectedSessionId)
        {
            if (response.Version !=
                    FramingWireProtocol.ProtocolVersion ||
                !string.Equals(
                    response.Kind,
                    FramingWireProtocol.StopResultKind,
                    StringComparison.Ordinal) ||
                !string.Equals(
                    response.FramingSessionId,
                    expectedSessionId,
                    StringComparison.Ordinal))
            {
                throw new InvalidDataException(
                    "The Framing STOP result does not match the active session.");
            }
        }

        private void CancelPendingStart(
            NamedPipeClientStream pendingClient)
        {
            NamedPipeClientStream clientToDispose =
                null;

            lock (syncRoot)
            {
                if (ReferenceEquals(
                        pendingStartClient,
                        pendingClient))
                {
                    pendingStartClient =
                        null;

                    clientToDispose =
                        pendingClient;
                }
            }

            SafeDispose(
                clientToDispose);
        }
        private void ClearPendingStartClient(
            NamedPipeClientStream pendingClient)
        {
            lock (syncRoot)
            {
                if (ReferenceEquals(
                        pendingStartClient,
                        pendingClient))
                {
                    pendingStartClient =
                        null;
                }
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
                // Framing pipe cleanup is best effort.
            }
        }

        private void CloseCurrentSessionNoThrow()
        {
            NamedPipeClientStream current;

            lock (syncRoot)
            {
                current =
                    client;

                client =
                    null;

                activeSessionId =
                    null;

                stopPending =
                    false;
            }

            SafeDispose(
                current);
        }

        private void ThrowIfDisposed()
        {
            lock (syncRoot)
            {
                if (disposed)
                {
                    throw new ObjectDisposedException(
                        nameof(CenterFramingClient));
                }
            }
        }
    }
}
