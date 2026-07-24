namespace MTS3.Core.Communication;

public interface IMountTransport : IDisposable
{
    bool IsConnected { get; }

    void Connect();

    void Disconnect();
}