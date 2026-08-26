using System.Globalization;

namespace MTS3.Core.StatusProtocol;

public static class StatusWireProtocol
{
    public const int ProtocolVersion = 1;
    public const string StatusKind = "status";
    public const int MaximumPayloadLength = 65536;

    public const string GotoUnknown = "unknown";
    public const string GotoIdle = "idle";
    public const string GotoStarting = "starting";
    public const string GotoMoving = "moving";
    public const string GotoSettling = "settling";
    public const string GotoStopping = "stopping";

    public const string MoveAxisUnknown = "unknown";
    public const string MoveAxisIdle = "idle";
    public const string MoveAxisPrimaryPositive = "primaryPositive";
    public const string MoveAxisPrimaryNegative = "primaryNegative";
    public const string MoveAxisPrimaryStopping = "primaryStopping";
    public const string MoveAxisSecondaryPositive = "secondaryPositive";
    public const string MoveAxisSecondaryNegative = "secondaryNegative";
    public const string MoveAxisSecondaryStopping = "secondaryStopping";

    public const string PublicMotionUnknown = "unknown";
    public const string PublicMotionTracking = "tracking";
    public const string PublicMotionGoto = "goto";
    public const string PublicMotionManualSlew = "manualSlew";
    public const string PublicMotionFraming = "framing";
    public const string PublicMotionStopping = "stopping";

    public const string StatusPipeNamePrefix =
        "ASCOM.MtsMTS3Telescope.Center.Status.v1.Session-";

    public static string CreateStatusPipeName(int sessionId)
    {
        return StatusPipeNamePrefix +
            sessionId.ToString(CultureInfo.InvariantCulture);
    }
}
