using System;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using MTS3.Core.LoggingProtocol;

namespace ASCOM.LocalServer.Logging
{
    internal sealed class NamedPipeLoggingTransport : IDisposable
    {
        private const int PipeBufferSize = 4096;

        private readonly object syncRoot =
            new object();

        private readonly string pipeName;
        private readonly Func<LoggingLevel> currentLevelProvider;
        private readonly Func<LoggingLevel, LoggingLevel> setLevel;
        private readonly Action<Exception> reportFailure;

        private readonly CancellationTokenSource shutdown =
            new CancellationTokenSource();

        private NamedPipeServerStream listeningServer;
        private NamedPipeServerStream connectedServer;

        private bool started;
        private bool disposed;

        internal NamedPipeLoggingTransport(
            string pipeName,
            Func<LoggingLevel> currentLevelProvider,
            Func<LoggingLevel, LoggingLevel> setLevel,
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

            if (currentLevelProvider == null)
            {
                throw new ArgumentNullException(
                    nameof(currentLevelProvider));
            }

            if (setLevel == null)
            {
                throw new ArgumentNullException(
                    nameof(setLevel));
            }

            this.pipeName =
                pipeName;

            this.currentLevelProvider =
                currentLevelProvider;

            this.setLevel =
                setLevel;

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
                        nameof(NamedPipeLoggingTransport));
                }

                if (started)
                {
                    return;
                }

                firstServer =
                    CreateServerStream();

                listeningServer =
                    firstServer;

                started = true;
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

                disposed = true;

                shutdown.Cancel();

                listening =
                    listeningServer;

                connected =
                    connectedServer;

                listeningServer =
                    null;

                connectedServer =
                    null;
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

                NamedPipeServerStream nextServer;

                try
                {
                    nextServer =
                        CreateServerStream();
                }
                catch (Exception ex)
                {
                    if (!IsDisposed())
                    {
                        ReportFailure(
                            ex);
                    }

                    return;
                }

                if (!SetListeningServer(
                        nextServer))
                {
                    SafeDispose(
                        nextServer);

                    return;
                }

                server =
                    nextServer;
            }
        }

        private async Task HandleRequestAsync(
            NamedPipeServerStream server)
        {
            try
            {
                byte[] requestPayload =
                    await LoggingWireCodec
                        .ReadPayloadFrameAsync(
                            server,
                            shutdown.Token)
                        .ConfigureAwait(false);

                string kind =
                    LoggingWireCodec
                        .ReadMessageKind(
                            requestPayload);

                LoggingLevel appliedLevel;

                switch (kind)
                {
                    case LoggingWireProtocol.GetRequestKind:
                        LoggingWireCodec
                            .DeserializeGetRequest(
                                requestPayload);

                        appliedLevel =
                            currentLevelProvider();
                        break;

                    case LoggingWireProtocol.SetRequestKind:
                        LoggingSetRequestWireMessage request =
                            LoggingWireCodec
                                .DeserializeSetRequest(
                                    requestPayload);

                        appliedLevel =
                            setLevel(
                                ParseWireLevel(
                                    request.Level));
                        break;

                    default:
                        throw new InvalidDataException(
                            "Unsupported Logging message kind: '" +
                            kind +
                            "'.");
                }

                var response =
                    new LoggingStateResponseWireMessage(
                        LoggingWireProtocol.ProtocolVersion,
                        LoggingWireProtocol.StateResponseKind,
                        FormatWireLevel(
                            appliedLevel));

                byte[] responsePayload =
                    LoggingWireCodec
                        .SerializeStateResponse(
                            response);

                byte[] responseFrame =
                    LoggingWireCodec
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
                // Expected when shutdown disposes an active request.
            }
            catch (Exception ex)
            {
                if (!IsDisposed())
                {
                    ReportFailure(
                        ex);
                }

                // A failed Logging request affects only this request.
                // The connection is closed and the next listener is fresh.
            }
        }

        private static LoggingLevel ParseWireLevel(
            string level)
        {
            switch (level)
            {
                case "Off":
                    return LoggingLevel.Off;
                case "Troubleshooting":
                    return LoggingLevel.Troubleshooting;
                case "Detailed":
                    return LoggingLevel.Detailed;
                default:
                    throw new InvalidDataException(
                        "Unsupported Logging level: '" +
                        (level ?? "<null>") +
                        "'.");
            }
        }

        private static string FormatWireLevel(
            LoggingLevel level)
        {
            switch (level)
            {
                case LoggingLevel.Off:
                    return "Off";
                case LoggingLevel.Troubleshooting:
                    return "Troubleshooting";
                case LoggingLevel.Detailed:
                    return "Detailed";
                default:
                    throw new InvalidDataException(
                        "Unsupported applied Logging level: " +
                        level.ToString() +
                        ".");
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
                    "Current Windows identity has no SID.");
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
            catch (Exception)
            {
                // Logging diagnostics must remain fail-open.
            }
        }

        private static void SafeDispose(
            IDisposable value)
        {
            if (value == null)
            {
                return;
            }

            try
            {
                value.Dispose();
            }
            catch (Exception)
            {
                // Best-effort transport cleanup only.
            }
        }
    }
}
