using MTS3.Core.Communication;

namespace MTS3.Core.Protocol;

public sealed class Lx200Protocol
{
    private readonly IMountTransport _transport;

    public Lx200Protocol(IMountTransport transport)
    {
        if (transport == null)
        {
            throw new ArgumentNullException(nameof(transport));
        }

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

    public void EnsureLongRightAscensionFormat()
    {
        string response =
            GetRightAscensionRaw();

        if (CoordinateParser.IsLongRightAscensionFormat(response))
        {
            return;
        }

        ToggleCoordinateFormat();

        string verificationResponse =
            GetRightAscensionRaw();

        if (!CoordinateParser.IsLongRightAscensionFormat(
                verificationResponse))
        {
            throw new InvalidOperationException(
                "赤経応答を長形式へ切り替えられませんでした。");
        }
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

    public string GetTargetRightAscensionRaw()
    {
        return _transport.SendAndReadTerminated(
            Lx200Commands.GetTargetRightAscension);
    }

    public string GetTargetDeclinationRaw()
    {
        return _transport.SendAndReadTerminated(
            Lx200Commands.GetTargetDeclination);
    }

    public double GetTargetRightAscensionHours()
    {
        string response = GetTargetRightAscensionRaw();

        return CoordinateParser.ParseRightAscensionHours(response);
    }

    public double GetTargetDeclinationDegrees()
    {
        string response = GetTargetDeclinationRaw();

        return CoordinateParser.ParseDeclinationDegrees(response);
    }

    public bool SetTargetRightAscension(double hours)
    {
        string command =
            Lx200Commands.SetTargetRightAscension(hours);

        char response =
            _transport.SendAndReadSingleCharacter(command);

        return ParseBooleanResponse(
            response,
            "目標赤経設定");
    }

    public bool SetTargetDeclination(double degrees)
    {
        string command =
            Lx200Commands.SetTargetDeclination(degrees);

        char response =
            _transport.SendAndReadSingleCharacter(command);

        return ParseBooleanResponse(
            response,
            "目標赤緯設定");
    }

    public string SyncCoordinatesRaw()
    {
        return _transport.SendAndReadTerminated(
            Lx200Commands.SyncCoordinates);
    }

    public string SyncToCoordinates(
        double rightAscensionHours,
        double declinationDegrees)
    {
        if (!SetTargetRightAscension(rightAscensionHours))
        {
            throw new InvalidOperationException(
                "MTS-3が同期用の赤経を受理しませんでした。");
        }

        if (!SetTargetDeclination(declinationDegrees))
        {
            throw new InvalidOperationException(
                "MTS-3が同期用の赤緯を受理しませんでした。");
        }

        return SyncCoordinatesRaw();
    }

    public SlewStartResult StartSlew()
    {
        string response =
            _transport.SendAndReadSingleCharacterOrTerminated(
                Lx200Commands.StartSlew,
                '0');

        if (string.IsNullOrEmpty(response))
        {
            throw new InvalidOperationException(
                "GOTO開始コマンドに対して空の応答を受信しました。");
        }

        return response[0] switch
        {
            '0' => SlewStartResult.Started,
            '1' => SlewStartResult.BelowHorizon,
            '2' => SlewStartResult.AboveElevationLimit,

            _ => throw new InvalidOperationException(
                $"GOTO開始コマンドに対して予期しない応答を受信しました: {response}")
        };
    }

    public SlewStartResult SlewToCoordinates(
        double rightAscensionHours,
        double declinationDegrees)
    {
        if (!SetTargetRightAscension(rightAscensionHours))
        {
            throw new InvalidOperationException(
                "MTS-3が目標赤経を受理しませんでした。");
        }

        if (!SetTargetDeclination(declinationDegrees))
        {
            throw new InvalidOperationException(
                "MTS-3が目標赤緯を受理しませんでした。");
        }

        return StartSlew();
    }

    public void MoveNorth()
    {
        _transport.Send(Lx200Commands.MoveNorth);
    }

    public void MoveSouth()
    {
        _transport.Send(Lx200Commands.MoveSouth);
    }

    public void MoveEast()
    {
        _transport.Send(Lx200Commands.MoveEast);
    }

    public void MoveWest()
    {
        _transport.Send(Lx200Commands.MoveWest);
    }

    public void SelectFindSpeed()
    {
        _transport.Send(Lx200Commands.SelectFindSpeed);
    }

    public void SelectCenterSpeed()
    {
        _transport.Send(Lx200Commands.SelectCenterSpeed);
    }

    public void ToggleCoordinateFormat()
    {
        _transport.Send(
            Lx200Commands.ToggleCoordinateFormat);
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

    private static bool ParseBooleanResponse(
        char response,
        string operationName)
    {
        return response switch
        {
            '1' => true,
            '0' => false,

            _ => throw new InvalidOperationException(
                $"{operationName}に対して予期しない応答を受信しました: {response}")
        };
    }
}
