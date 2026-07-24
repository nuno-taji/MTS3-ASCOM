using MTS3.Core.Communication;

namespace MTS3.Core.Protocol;

public sealed class Lx200Protocol
{
    private readonly IMountTransport _transport;

    public Lx200Protocol(IMountTransport transport)
    {
        ArgumentNullException.ThrowIfNull(transport);

        _transport = transport;
    }

    public bool IsConnected => _transport.IsConnected;

    public void Connect()
    {
        _transport.Connect();
    }

    public void Disconnect()
    {
        _transport.Disconnect();
    }

    public string GetRightAscensionRaw()
    {
        return _transport.SendAndReadTerminated(
            Lx200Commands.GetRightAscension);
    }

    public double GetRightAscensionHours()
    {
        string response = GetRightAscensionRaw();

        return CoordinateParser.ParseRightAscensionHours(response);
    }

    public string GetDeclinationRaw()
    {
        return _transport.SendAndReadTerminated(
            Lx200Commands.GetDeclination);
    }

    public double GetDeclinationDegrees()
    {
        string response = GetDeclinationRaw();

        return CoordinateParser.ParseDeclinationDegrees(response);
    }

    public void StopAllMotion()
    {
        _transport.Send(Lx200Commands.StopAllMotion);
    }

    public void StopNorth()
    {
        _transport.Send(Lx200Commands.StopNorth);
    }

    public void StopSouth()
    {
        _transport.Send(Lx200Commands.StopSouth);
    }

    public void StopEast()
    {
        _transport.Send(Lx200Commands.StopEast);
    }

    public void StopWest()
    {
        _transport.Send(Lx200Commands.StopWest);
    }
}