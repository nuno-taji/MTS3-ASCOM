namespace MTS3.Core.LoggingProtocol;

public static class LoggingWireProtocol
{
    public const int ProtocolVersion = 1;

    public const string GetRequestKind = "loggingGet";
    public const string SetRequestKind = "loggingSet";
    public const string StateResponseKind = "loggingState";

    public const int MaximumPayloadLength = 65536;
    public const string LoggingPipeNamePrefix =
        "ASCOM.MtsMTS3Telescope.Center.Logging.v1.Session-";

    public static string CreateLoggingPipeName(
        int sessionId)
    {
        return LoggingPipeNamePrefix +
            sessionId.ToString();
    }
}