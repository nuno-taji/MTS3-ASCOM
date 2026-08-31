using System;
using MTS3.Core.FramingProtocol;

namespace MTS3.Ascom.Center
{
    internal static class FramingWireDirectionMapper
    {
        internal static void MapToWireDirection(
            FramingSkyDirection skyDirection,
            out string axis,
            out string direction)
        {
            switch (skyDirection)
            {
                case FramingSkyDirection.East:
                    axis =
                        FramingWireProtocol.AxisPrimary;
                    direction =
                        FramingWireProtocol.DirectionPositive;
                    return;

                case FramingSkyDirection.West:
                    axis =
                        FramingWireProtocol.AxisPrimary;
                    direction =
                        FramingWireProtocol.DirectionNegative;
                    return;

                case FramingSkyDirection.North:
                    axis =
                        FramingWireProtocol.AxisSecondary;
                    direction =
                        FramingWireProtocol.DirectionPositive;
                    return;

                case FramingSkyDirection.South:
                    axis =
                        FramingWireProtocol.AxisSecondary;
                    direction =
                        FramingWireProtocol.DirectionNegative;
                    return;

                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(skyDirection));
            }
        }
    }
}