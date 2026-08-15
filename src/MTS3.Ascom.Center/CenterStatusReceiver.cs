using System;
using System.IO;
using System.IO.Pipes;
using System.Threading;
using System.Threading.Tasks;
using MTS3.Core.StatusProtocol;

namespace MTS3.Ascom.Center
{
    internal sealed class CenterStatusReceiver : IDisposable
    {
        private readonly object syncRoot = new object();
        private readonly string pipeName;
        private readonly CancellationTokenSource shutdown =
            new CancellationTokenSource();

        private NamedPipeClientStream activeClient;
        private bool started;
        private bool disposed;
        private bool connected;

        internal CenterStatusReceiver(string pipeName)
        {
            if (pipeName == null)
            {
                throw new ArgumentNullException(nameof(pipeName));
            }

            if (string.IsNullOrWhiteSpace(pipeName))
            {
                throw new ArgumentException(
                    "Pipe name must not be empty or whitespace.",
                    nameof(pipeName));
            }

            this.pipeName = pipeName;
        }

        internal event Action<bool> ConnectionChanged;

        internal event Action<StatusWireMessage> StatusReceived;

        internal void Start()
        {
            CancellationToken cancellationToken;

            lock (syncRoot)
            {
                if (disposed || started)
                {
                    return;
                }

                started = true;
                cancellationToken = shutdown.Token;
            }

            _ = RunAsync(cancellationToken);
        }

        public void Dispose()
        {
            NamedPipeClientStream client;

            lock (syncRoot)
            {
                if (disposed)
                {
                    return;
                }

                disposed = true;
                connected = false;
                client = activeClient;
                activeClient = null;
            }

            try
            {
                shutdown.Cancel();
            }
            catch
            {
                // Receiver shutdown is best effort.
            }

            SafeDispose(client);
        }

        private async Task RunAsync(
            CancellationToken cancellationToken)
        {
            try
            {
                while (!cancellationToken.IsCancellationRequested)
                {
                    var client = CreateClient();
                    bool connectionEstablished = false;
                    bool reconnect = false;

                    if (!TrySetActiveClient(client))
                    {
                        SafeDispose(client);
                        return;
                    }

                    try
                    {
                        await client
                            .ConnectAsync(cancellationToken)
                            .ConfigureAwait(false);

                        cancellationToken.ThrowIfCancellationRequested();

                        connectionEstablished = true;
                        SetConnectionState(true);

                        while (!cancellationToken.IsCancellationRequested)
                        {
                            StatusWireMessage message =
                                await StatusWireCodec
                                    .ReadFrameAsync(
                                        client,
                                        cancellationToken)
                                    .ConfigureAwait(false);

                            PublishStatus(message);
                        }
                    }
                    catch (OperationCanceledException)
                        when (cancellationToken.IsCancellationRequested)
                    {
                        return;
                    }
                    catch (ObjectDisposedException)
                        when (cancellationToken.IsCancellationRequested ||
                              IsDisposed())
                    {
                        return;
                    }
                    catch (InvalidDataException)
                        when (connectionEstablished)
                    {
                        reconnect = true;
                    }
                    catch (IOException)
                        when (connectionEstablished)
                    {
                        if (cancellationToken.IsCancellationRequested ||
                            IsDisposed())
                        {
                            return;
                        }

                        reconnect = true;
                    }
                    catch (UnauthorizedAccessException)
                    {
                        return;
                    }
                    catch
                    {
                        return;
                    }
                    finally
                    {
                        if (connectionEstablished)
                        {
                            SetConnectionState(false);
                        }

                        ClearActiveClient(client);
                        SafeDispose(client);
                    }

                    if (!reconnect)
                    {
                        return;
                    }
                }
            }
            catch
            {
                // The internally owned lifetime task must not fault.
            }
            finally
            {
                SetConnectionState(false);
            }
        }

        private NamedPipeClientStream CreateClient()
        {
            return new NamedPipeClientStream(
                ".",
                pipeName,
                PipeDirection.In,
                PipeOptions.Asynchronous);
        }

        private bool TrySetActiveClient(
            NamedPipeClientStream client)
        {
            lock (syncRoot)
            {
                if (disposed)
                {
                    return false;
                }

                activeClient = client;
                return true;
            }
        }

        private void ClearActiveClient(
            NamedPipeClientStream client)
        {
            lock (syncRoot)
            {
                if (ReferenceEquals(activeClient, client))
                {
                    activeClient = null;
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

        private void SetConnectionState(bool value)
        {
            Action<bool> subscribers;

            lock (syncRoot)
            {
                if (disposed)
                {
                    return;
                }

                if (connected == value)
                {
                    return;
                }

                connected = value;
                subscribers = ConnectionChanged;
            }

            InvokeSubscribers(subscribers, value);
        }

        private void PublishStatus(StatusWireMessage message)
        {
            Action<StatusWireMessage> subscribers;

            lock (syncRoot)
            {
                if (disposed || !connected)
                {
                    return;
                }

                subscribers = StatusReceived;
            }

            InvokeSubscribers(subscribers, message);
        }

        private static void InvokeSubscribers<T>(
            Action<T> subscribers,
            T value)
        {
            if (subscribers == null)
            {
                return;
            }

            foreach (Delegate subscriber in
                subscribers.GetInvocationList())
            {
                try
                {
                    ((Action<T>)subscriber)(value);
                }
                catch
                {
                    // One subscriber must not affect the receiver or
                    // suppress delivery to the remaining subscribers.
                }
            }
        }

        private static void SafeDispose(IDisposable value)
        {
            if (value == null)
            {
                return;
            }

            try
            {
                value.Dispose();
            }
            catch
            {
                // Receiver cleanup is best effort.
            }
        }
    }
}
