using System.IO.Ports;

namespace MTS3.Core.Communication;

public sealed class SerialTransportOptions
{
    public required string PortName { get; init; }

    public int BaudRate { get; init; } = 9600;

    public int DataBits { get; init; } = 8;

    public Parity Parity { get; init; } = Parity.None;

    public StopBits StopBits { get; init; } = StopBits.One;

    public Handshake Handshake { get; init; } = Handshake.None;

    public TimeSpan ReadTimeout { get; init; } = TimeSpan.FromSeconds(2);

    public TimeSpan WriteTimeout { get; init; } = TimeSpan.FromSeconds(2);
}