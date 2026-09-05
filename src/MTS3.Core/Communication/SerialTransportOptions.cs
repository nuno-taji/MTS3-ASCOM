using System.IO.Ports;

namespace MTS3.Core.Communication;

public sealed class SerialTransportOptions
{
    public SerialTransportOptions(string portName)
    {
        if (string.IsNullOrWhiteSpace(portName))
        {
            throw new ArgumentException(
                "COMポート名を指定してください。",
                nameof(portName));
        }

        PortName = portName;
    }

    public string PortName { get; }

    public int BaudRate { get; set; } = 9600;

    public int DataBits { get; set; } = 8;

    public Parity Parity { get; set; } = Parity.None;

    public StopBits StopBits { get; set; } = StopBits.One;

    public Handshake Handshake { get; set; } = Handshake.None;

    public TimeSpan ReadTimeout { get; set; } =
        TimeSpan.FromSeconds(2);

    public TimeSpan WriteTimeout { get; set; } =
        TimeSpan.FromSeconds(2);

    public Action<string>? TraceMessage { get; set; }

    public Action<string>? TraceWireMessage { get; set; }
}
