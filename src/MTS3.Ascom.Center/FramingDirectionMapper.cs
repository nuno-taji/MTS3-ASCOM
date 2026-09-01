using System;

namespace MTS3.Ascom.Center
{
    internal enum FramingArrowDirection
    {
        Up,
        Right,
        Down,
        Left
    }

    internal enum FramingSkyDirection
    {
        North,
        East,
        South,
        West
    }

    internal static class FramingDirectionMapper
    {
        internal static FramingSkyDirection MapMountSkyDirection(
            int cameraClockwiseDegrees,
            FramingArrowDirection arrow)
        {
            return Opposite(
                MapImageSkyDirection(
                    cameraClockwiseDegrees,
                    arrow));
        }

        private static FramingSkyDirection MapImageSkyDirection(
            int cameraClockwiseDegrees,
            FramingArrowDirection arrow)
        {
            switch (cameraClockwiseDegrees)
            {
                case 0:
                    return MapOrientationZero(
                        arrow);

                case 90:
                    return RotateClockwise(
                        MapOrientationZero(arrow),
                        1);

                case 180:
                    return RotateClockwise(
                        MapOrientationZero(arrow),
                        2);

                case 270:
                    return RotateClockwise(
                        MapOrientationZero(arrow),
                        3);

                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(cameraClockwiseDegrees),
                        "Camera orientation must be 0, 90, 180, or 270 degrees.");
            }
        }

        private static FramingSkyDirection MapOrientationZero(
            FramingArrowDirection arrow)
        {
            switch (arrow)
            {
                case FramingArrowDirection.Up:
                    return FramingSkyDirection.North;

                case FramingArrowDirection.Right:
                    return FramingSkyDirection.West;

                case FramingArrowDirection.Down:
                    return FramingSkyDirection.South;

                case FramingArrowDirection.Left:
                    return FramingSkyDirection.East;

                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(arrow));
            }
        }

        private static FramingSkyDirection RotateClockwise(
            FramingSkyDirection direction,
            int quarterTurns)
        {
            FramingSkyDirection result =
                direction;

            for (int i = 0; i < quarterTurns; i++)
            {
                switch (result)
                {
                    case FramingSkyDirection.North:
                        result =
                            FramingSkyDirection.West;
                        break;

                    case FramingSkyDirection.West:
                        result =
                            FramingSkyDirection.South;
                        break;

                    case FramingSkyDirection.South:
                        result =
                            FramingSkyDirection.East;
                        break;

                    case FramingSkyDirection.East:
                        result =
                            FramingSkyDirection.North;
                        break;

                    default:
                        throw new ArgumentOutOfRangeException(
                            nameof(direction));
                }
            }

            return result;
        }

        private static FramingSkyDirection Opposite(
            FramingSkyDirection direction)
        {
            switch (direction)
            {
                case FramingSkyDirection.North:
                    return FramingSkyDirection.South;

                case FramingSkyDirection.East:
                    return FramingSkyDirection.West;

                case FramingSkyDirection.South:
                    return FramingSkyDirection.North;

                case FramingSkyDirection.West:
                    return FramingSkyDirection.East;

                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(direction));
            }
        }
    }
}