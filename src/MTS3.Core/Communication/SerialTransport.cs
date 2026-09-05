using System.IO.Ports;
using System.Text;

namespace MTS3.Core.Communication;

public sealed class SerialTransport : IMountTransport
{
    private const int LateResponseRecoveryTimeoutMilliseconds =
        1000;
    private readonly ISerialPortAdapter _serialPort;
    private readonly Action<string>? _traceMessage;
    private readonly Action<string>? _traceWireMessage;
    private readonly object _syncRoot = new();

    private bool _disposed;
    private bool _responseStreamSynchronized = true;

    public SerialTransport(SerialTransportOptions options)
    {
        if (options == null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        _traceMessage = options.TraceMessage;
        _traceWireMessage = options.TraceWireMessage;
        _serialPort =
            new SystemSerialPortAdapter(options);
    }

    public SerialTransport(
        ISerialPortAdapter serialPort,
        Action<string>? traceMessage = null,
        Action<string>? traceWireMessage = null)
    {
        _serialPort =
            serialPort ??
            throw new ArgumentNullException(nameof(serialPort));

        _traceMessage = traceMessage;
        _traceWireMessage = traceWireMessage;
    }

    public bool IsConnected
    {
        get
        {
            lock (_syncRoot)
            {
                return !_disposed && _serialPort.IsOpen;
            }
        }
    }
    public bool IsResponseStreamSynchronized
    {
        get
        {
            lock (_syncRoot)
            {
                return _responseStreamSynchronized;
            }
        }
    }

    public event Action<bool>? ResponseStreamSynchronizationChanged;

    public void Connect()
    {
        using var synchronizationChange =
            new ResponseStreamSynchronizationChange(this);

        lock (_syncRoot)
        {
            ThrowIfDisposed();

            if (_serialPort.IsOpen)
            {
                return;
            }

            _serialPort.Open();
            _serialPort.DiscardInBuffer();
            synchronizationChange.Set(true);
        }
    }

    public void Disconnect()
    {
        lock (_syncRoot)
        {
            if (_disposed || !_serialPort.IsOpen)
            {
                return;
            }

            _serialPort.Close();
        }
    }

    public void Send(string command)
    {
        ValidateCommand(command);

        using var synchronizationChange =
            new ResponseStreamSynchronizationChange(this);

        lock (_syncRoot)
        {
            ThrowIfDisposed();
            ThrowIfNotConnected();
            ThrowIfUnsafeCommandWhenResponseStreamNotSynchronized(
                command);


            try
            {
                _serialPort.Write(command);
            }
            catch (TimeoutException)
            {
                synchronizationChange.Set(false);

                TraceMessage(
                    "TX timeout. " +
                    "The response stream is now unsynchronized.");

                throw;
            }

            TraceWireMessage($"TX: {command}");
        }
    }

    public string SendAndReadTerminated(
        string command,
        char terminator = '#')
    {
        ValidateCommand(command);

        using var synchronizationChange =
            new ResponseStreamSynchronizationChange(this);

        lock (_syncRoot)
        {
            ThrowIfDisposed();
            ThrowIfNotConnected();
            ThrowIfResponseStreamNotSynchronized();

            try
            {
                _serialPort.Write(command);
            }
            catch (TimeoutException)
            {
                synchronizationChange.Set(false);

                TraceMessage(
                    "TX timeout. " +
                    "The response stream is now unsynchronized.");

                throw;
            }

            TraceWireMessage($"TX: {command}");

            int originalReadTimeout =
                _serialPort.ReadTimeout;

            try
            {
                try
                {
                    string response =
                        _serialPort.ReadTo(
                            terminator.ToString());

                    TraceWireMessage($"RX: {response}");

                    return response;
                }
                catch (TimeoutException)
                {
                    // Do not resend the command. MTS-3 may still be
                    // preparing the original response after a GOTO starts.
                    TraceMessage(
                        $"RX timeout after {originalReadTimeout} ms. " +
                        "Waiting for the delayed response.");

                    _serialPort.ReadTimeout =
                        LateResponseRecoveryTimeoutMilliseconds;

                    try
                    {
                        string lateResponse =
                            _serialPort.ReadTo(
                                terminator.ToString());

                        TraceWireMessage(
                            $"RX (late): {lateResponse}");

                        return lateResponse;
                    }
                    catch (TimeoutException)
                    {
                        synchronizationChange.Set(false);

                        TraceMessage(
                            "RX recovery timeout. " +
                            "The response stream is now unsynchronized.");

                        throw;
                    }
                }
            }
            catch (System.IO.IOException)
            {
                synchronizationChange.Set(false);

                TraceMessage(
                    "RX failed with an I/O error. " +
                    "The response stream is now unsynchronized.");

                throw;
            }
            finally
            {
                _serialPort.ReadTimeout =
                    originalReadTimeout;
            }
        }
    }

    public char SendAndReadSingleCharacter(string command)
    {
        ValidateCommand(command);

        using var synchronizationChange =
            new ResponseStreamSynchronizationChange(this);

        lock (_syncRoot)
        {
            ThrowIfDisposed();
            ThrowIfNotConnected();
            ThrowIfResponseStreamNotSynchronized();

            try
            {
                _serialPort.Write(command);
            }
            catch (TimeoutException)
            {
                synchronizationChange.Set(false);

                TraceMessage(
                    "TX timeout. " +
                    "The response stream is now unsynchronized.");

                throw;
            }

            TraceWireMessage($"TX: {command}");

            int originalReadTimeout =
                _serialPort.ReadTimeout;

            try
            {
                try
                {
                    int receivedValue =
                        _serialPort.ReadChar();

                    char response =
                        checked((char)receivedValue);

                    TraceWireMessage($"RX: {response}");

                    return response;
                }
                catch (TimeoutException)
                {
                    // Do not resend the command. The original
                    // one-character response may still arrive late.
                    TraceMessage(
                        $"RX timeout after {originalReadTimeout} ms. " +
                        "Waiting for the delayed response.");

                    _serialPort.ReadTimeout =
                        LateResponseRecoveryTimeoutMilliseconds;

                    try
                    {
                        int lateReceivedValue =
                            _serialPort.ReadChar();

                        char lateResponse =
                            checked((char)lateReceivedValue);

                        TraceWireMessage(
                            $"RX (late): {lateResponse}");

                        return lateResponse;
                    }
                    catch (TimeoutException)
                    {
                        synchronizationChange.Set(false);

                        TraceMessage(
                            "RX recovery timeout. " +
                            "The response stream is now unsynchronized.");

                        throw;
                    }
                }
            }
            catch (System.IO.IOException)
            {
                synchronizationChange.Set(false);

                TraceMessage(
                    "RX failed with an I/O error. " +
                    "The response stream is now unsynchronized.");

                throw;
            }
            finally
            {
                _serialPort.ReadTimeout =
                    originalReadTimeout;
            }
        }
    }
    public string SendAndReadSingleCharacterOrTerminated(
        string command,
        char singleCharacterResponse,
        char terminator = '#')
    {
        ValidateCommand(command);

        using var synchronizationChange =
            new ResponseStreamSynchronizationChange(this);

        lock (_syncRoot)
        {
            ThrowIfDisposed();
            ThrowIfNotConnected();
            ThrowIfResponseStreamNotSynchronized();

            try
            {
                _serialPort.Write(command);
            }
            catch (TimeoutException)
            {
                synchronizationChange.Set(false);

                TraceMessage(
                    "TX timeout. " +
                    "The response stream is now unsynchronized.");

                throw;
            }

            TraceWireMessage($"TX: {command}");

            int originalReadTimeout =
                _serialPort.ReadTimeout;

            try
            {
                int receivedValue;
                bool firstCharacterWasLate = false;

                try
                {
                    receivedValue =
                        _serialPort.ReadChar();
                }
                catch (TimeoutException)
                {
                    // Do not resend the command. The original first
                    // character may still arrive after the normal timeout.
                    TraceMessage(
                        $"RX timeout after {originalReadTimeout} ms. " +
                        "Waiting for the delayed response.");

                    _serialPort.ReadTimeout =
                        LateResponseRecoveryTimeoutMilliseconds;

                    try
                    {
                        receivedValue =
                            _serialPort.ReadChar();

                        firstCharacterWasLate = true;

                        // Use the normal timeout again if the response
                        // continues beyond the first character.
                        _serialPort.ReadTimeout =
                            originalReadTimeout;
                    }
                    catch (TimeoutException)
                    {
                        synchronizationChange.Set(false);

                        TraceMessage(
                            "RX recovery timeout. " +
                            "The response stream is now unsynchronized.");

                        throw;
                    }
                }

                char firstCharacter =
                    checked((char)receivedValue);

                if (firstCharacter == singleCharacterResponse)
                {
                    string response =
                        firstCharacter.ToString();

                    TraceWireMessage(
                        firstCharacterWasLate
                            ? $"RX (late): {response}"
                            : $"RX: {response}");

                    return response;
                }

                try
                {
                    string remainingResponse =
                        _serialPort.ReadTo(
                            terminator.ToString());

                    string response =
                        $"{firstCharacter}{remainingResponse}";

                    TraceWireMessage(
                        firstCharacterWasLate
                            ? $"RX (late): {response}"
                            : $"RX: {response}");

                    return response;
                }
                catch (TimeoutException)
                {
                    TraceMessage(
                        $"RX remainder timeout after " +
                        $"{originalReadTimeout} ms. " +
                        "Waiting for the delayed remainder.");

                    _serialPort.ReadTimeout =
                        LateResponseRecoveryTimeoutMilliseconds;

                    try
                    {
                        string lateRemainingResponse =
                            _serialPort.ReadTo(
                                terminator.ToString());

                        string response =
                            $"{firstCharacter}{lateRemainingResponse}";

                        TraceWireMessage(
                            $"RX (late remainder): {response}");

                        return response;
                    }
                    catch (TimeoutException)
                    {
                        // The first character is a valid GOTO result,
                        // but an unfinished remainder may still arrive
                        // and contaminate the next command response.
                        synchronizationChange.Set(false);

                        TraceMessage(
                            "RX remainder recovery timeout. " +
                            "The response stream is now unsynchronized.");

                        // Clear any bytes that have already arrived.
                        // Commands other than stop-motion commands will
                        // remain blocked until reconnection.
                        _serialPort.DiscardInBuffer();

                        string response =
                            firstCharacter.ToString();

                        TraceWireMessage(
                            firstCharacterWasLate
                                ? $"RX (late): {response}"
                                : $"RX: {response}");

                        return response;
                    }
                }
            }
            catch (System.IO.IOException)
            {
                synchronizationChange.Set(false);

                TraceMessage(
                    "RX failed with an I/O error. " +
                    "The response stream is now unsynchronized.");

                throw;
            }
            finally
            {
                _serialPort.ReadTimeout =
                    originalReadTimeout;
            }
        }
    }
    public void Dispose()
    {
        lock (_syncRoot)
        {
            if (_disposed)
            {
                return;
            }

            if (_serialPort.IsOpen)
            {
                _serialPort.Close();
            }

            _serialPort.Dispose();
            _disposed = true;
        }
    }

    private static void ValidateCommand(string command)
    {
        if (string.IsNullOrWhiteSpace(command))
        {
            throw new ArgumentException(
                "送信するコマンドを指定してください。",
                nameof(command));
        }
    }

    private void NotifyResponseStreamSynchronizationChangedSafely(
        bool synchronized)
    {
        Action<bool>? handlers =
            ResponseStreamSynchronizationChanged;

        if (handlers == null)
        {
            return;
        }

        foreach (Action<bool> handler in handlers.GetInvocationList())
        {
            try
            {
                handler(synchronized);
            }
            catch
            {
                // Status observers must never escape into serial control.
            }
        }
    }

    private sealed class ResponseStreamSynchronizationChange :
        IDisposable
    {
        private readonly SerialTransport owner;
        private bool? changedValue;
        private bool disposed;

        internal ResponseStreamSynchronizationChange(
            SerialTransport owner)
        {
            this.owner =
                owner ??
                throw new ArgumentNullException(nameof(owner));
        }

        internal void Set(
            bool synchronized)
        {
            if (owner._responseStreamSynchronized ==
                synchronized)
            {
                return;
            }

            owner._responseStreamSynchronized =
                synchronized;

            changedValue =
                synchronized;
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed =
                true;

            if (!changedValue.HasValue)
            {
                return;
            }

            owner.NotifyResponseStreamSynchronizationChangedSafely(
                changedValue.Value);
        }
    }
    private void TraceMessage(string message)
    {
        if (_traceMessage == null)
        {
            return;
        }

        try
        {
            _traceMessage(message);
        }
        catch
        {
        }
    }

    private void TraceWireMessage(string message)
    {
        if (_traceWireMessage == null)
        {
            return;
        }

        try
        {
            _traceWireMessage(message);
        }
        catch
        {
        }
    }

    private void ThrowIfUnsafeCommandWhenResponseStreamNotSynchronized(
        string command)
    {
        if (_responseStreamSynchronized)
        {
            return;
        }

        bool isStopCommand =
            command == ":Q#" ||
            command == ":Qn#" ||
            command == ":Qs#" ||
            command == ":Qe#" ||
            command == ":Qw#";

        if (!isStopCommand)
        {
            throw new InvalidOperationException(
                "The serial response stream is unsynchronized. " +
                "Only stop-motion commands are allowed until the " +
                "connection is closed and reopened.");
        }
    }
    private void ThrowIfResponseStreamNotSynchronized()
    {
        if (!_responseStreamSynchronized)
        {
            throw new InvalidOperationException(
                "The serial response stream is unsynchronized. " +
                "Disconnect and reconnect before sending another " +
                "command that expects a response.");
        }
    }
    private void ThrowIfNotConnected()
    {
        if (!_serialPort.IsOpen)
        {
            throw new InvalidOperationException(
                "MTS-3に接続されていません。");
        }
    }

    private void ThrowIfDisposed()
    {
        if (_disposed)
        {
            throw new ObjectDisposedException(
                nameof(SerialTransport));
        }
    }
}
