namespace MTS3.Core.FramingProtocol;

public static class FramingWireProtocol
{
    public const int ProtocolVersion = 1;

    public const int MaximumPayloadLength =
        65536;

    public const string StartKind =
        "startFraming";

    public const string StopKind =
        "stopFraming";

    public const string HeartbeatKind =
        "framingHeartbeat";

    public const string StartResultKind =
        "startFramingResult";

    public const string StopResultKind =
        "stopFramingResult";

    public const string AxisPrimary =
        "primary";

    public const string AxisSecondary =
        "secondary";

    public const string DirectionPositive =
        "positive";

    public const string DirectionNegative =
        "negative";

    public const string SpeedFine =
        "fine";

    public const string SpeedFast =
        "fast";
}
