using System.IO.Ports;

namespace MTS3.Core.Communication;

public sealed class SerialTransport
{
    private readonly SerialTransportOptions _options;
    private readonly SerialPort _serialPort;

    public SerialTransport(SerialTransportOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        _options = options;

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
}