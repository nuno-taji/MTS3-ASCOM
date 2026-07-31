using System.IO.Ports;
using System.Text;

namespace MTS3.Core.Communication;

public sealed class SerialTransport : IMountTransport
{
    private readonly SerialPort _serialPort;
    private readonly Action<string>? _traceMessage;
    private readonly object _syncRoot = new();

    private bool _disposed;

    public SerialTransport(SerialTransportOptions options)
    {
        if (options == null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        if (string.IsNullOrWhiteSpace(options.PortName))
        {
            throw new ArgumentException(
                "COMポート名を指定してください。",
                nameof(options));
        }

        _traceMessage = options.TraceMessage;

        _serialPort = new SerialPort
        {
            PortName = options.PortName,
            BaudRate = options.BaudRate,
            DataBits = options.DataBits,
            Parity = options.Parity,
            StopBits = options.StopBits,
            Handshake = options.Handshake,
            ReadTimeout =
                checked((int)options.ReadTimeout.TotalMilliseconds),
            WriteTimeout =
                checked((int)options.WriteTimeout.TotalMilliseconds),
            Encoding = Encoding.ASCII
        };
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

    public void Connect()
    {
        lock (_syncRoot)
        {
            ThrowIfDisposed();

            if (_serialPort.IsOpen)
            {
                return;
            }

            _serialPort.Open();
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

        lock (_syncRoot)
        {
            ThrowIfDisposed();
            ThrowIfNotConnected();

            _serialPort.Write(command);

            TraceMessage($"TX: {command}");
        }
    }

    public string SendAndReadTerminated(
        string command,
        char terminator = '#')
    {
        ValidateCommand(command);

        lock (_syncRoot)
        {
            ThrowIfDisposed();
            ThrowIfNotConnected();

            _serialPort.Write(command);

            TraceMessage($"TX: {command}");

            string response =
                _serialPort.ReadTo(
                    terminator.ToString());

            TraceMessage($"RX: {response}");

            return response;
        }
    }

    public char SendAndReadSingleCharacter(string command)
    {
        ValidateCommand(command);

        lock (_syncRoot)
        {
            ThrowIfDisposed();
            ThrowIfNotConnected();

            _serialPort.Write(command);

            TraceMessage($"TX: {command}");

            int receivedValue = _serialPort.ReadChar();

            char response =
                checked((char)receivedValue);

            TraceMessage($"RX: {response}");

            return response;
        }
    }

    public string SendAndReadSingleCharacterOrTerminated(
    string command,
    char singleCharacterResponse,
    char terminator = '#')
    {
        ValidateCommand(command);

        lock (_syncRoot)
        {
            ThrowIfDisposed();
            ThrowIfNotConnected();

            _serialPort.Write(command);

            TraceMessage($"TX: {command}");

            int receivedValue = _serialPort.ReadChar();

            char firstCharacter =
                checked((char)receivedValue);

            if (firstCharacter == singleCharacterResponse)
            {
                string response =
                    firstCharacter.ToString();

                TraceMessage($"RX: {response}");

                return response;
            }

            try
            {
                string remainingResponse =
                    _serialPort.ReadTo(
                        terminator.ToString());

                string response =
                    $"{firstCharacter}{remainingResponse}";

                TraceMessage($"RX: {response}");

                return response;
            }
            catch (TimeoutException)
            {
                // MTS-3が先頭1文字だけを返した場合にも対応する。
                // 遅れて到着した不完全な応答を、次のコマンドへ
                // 持ち越さないよう受信バッファーを空にする。
                _serialPort.DiscardInBuffer();

                string response =
                    firstCharacter.ToString();

                TraceMessage($"RX: {response}");

                return response;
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
