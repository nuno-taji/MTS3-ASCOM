using System.IO.Ports;

namespace MTS3.Core.Communication;

public sealed class SerialTransport : IMountTransport
{
    private readonly SerialPort _serialPort;
    private readonly object _syncRoot = new();

    private bool _disposed;

    public SerialTransport(SerialTransportOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (string.IsNullOrWhiteSpace(options.PortName))
        {
            throw new ArgumentException(
                "COMポート名を指定してください。",
                nameof(options));
        }

        _serialPort = new SerialPort
        {
            PortName = options.PortName,
            BaudRate = options.BaudRate,
            DataBits = options.DataBits,
            Parity = options.Parity,
            StopBits = options.StopBits,
            Handshake = options.Handshake,
            ReadTimeout = checked((int)options.ReadTimeout.TotalMilliseconds),
            WriteTimeout = checked((int)options.WriteTimeout.TotalMilliseconds)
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

    private void ThrowIfDisposed()
    {
        if (_disposed)
        {
            throw new ObjectDisposedException(nameof(SerialTransport));
        }
    }
}