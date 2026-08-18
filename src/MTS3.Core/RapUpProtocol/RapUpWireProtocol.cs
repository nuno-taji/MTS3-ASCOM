using System.Globalization;

namespace MTS3.Core.RapUpProtocol;

public static class RapUpWireProtocol
{
    public const int ProtocolVersion = 1;
    public const string SnapshotRequestKind = "rapUpSnapshotRequest";
    public const string SnapshotResponseKind = "rapUpSnapshot";
    public const int MaximumPayloadLength = 1048576;

    public const string RapUpPipeNamePrefix =
        "ASCOM.MtsMTS3Telescope.Center.RapUp.v1.Session-";

    public static string CreateRapUpPipeName(int sessionId)
    {
        return RapUpPipeNamePrefix +
            sessionId.ToString(CultureInfo.InvariantCulture);
    }
}
