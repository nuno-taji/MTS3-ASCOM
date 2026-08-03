using System.IO.Ports;
using System.Text;

namespace MTS3.Core.Communication;

internal sealed class SystemSerialPortAdapter : ISerialPortAdapter
{
    private readonly SerialPort _serialPort;

    public SystemSerialPortAdapter(
        SerialTransportOptions options)
    {
        if (options == null)
        {
            throw new ArgumentNullException(nameof(options));
        }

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

    public bool IsOpen => _serialPort.IsOpen;

    public int ReadTimeout
    {
        get => _serialPort.ReadTimeout;
        set => _serialPort.ReadTimeout = value;
    }

    public void Open()
    {
        _serialPort.Open();
    }

    public void Close()
    {
        _serialPort.Close();
    }

    public void Write(string text)
    {
        _serialPort.Write(text);
    }

    public string ReadTo(string value)
    {
        return _serialPort.ReadTo(value);
    }

    public int ReadChar()
    {
        return _serialPort.ReadChar();
    }

    public void DiscardInBuffer()
    {
        _serialPort.DiscardInBuffer();
    }

    public void Dispose()
    {
        _serialPort.Dispose();
    }
}
