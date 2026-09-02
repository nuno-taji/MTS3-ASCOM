namespace MTS3.Core.Protocol;

public static class Lx200Commands
{
    public const string GetRightAscension = ":GR#";

    public const string GetDeclination = ":GD#";

    public const string GetTargetRightAscension = ":Gr#";

    public const string GetTargetDeclination = ":Gd#";

    public const string StartSlew = ":MS#";

    public const string SyncCoordinates = ":CM#";

    public const string MoveNorth = ":Mn#";

    public const string MoveSouth = ":Ms#";

    public const string MoveEast = ":Me#";

    public const string MoveWest = ":Mw#";

    public const string SelectFindSpeed = ":RM#";

    public const string SelectCenterSpeed = ":RC#";

    public const string ToggleCoordinateFormat = ":U#";

    public const string StopAllMotion = ":Q#";

    public const string StopNorth = ":Qn#";

    public const string StopSouth = ":Qs#";

    public const string StopEast = ":Qe#";

    public const string StopWest = ":Qw#";

    public static string SetTargetRightAscension(double hours)
    {
        string coordinate =
            CoordinateFormatter.FormatRightAscension(hours);

        return $":Sr{coordinate}#";
    }

    public static string SetTargetDeclination(double degrees)
    {
        string coordinate =
            CoordinateFormatter.FormatDeclination(degrees);

        return $":Sd{coordinate}#";
    }
}