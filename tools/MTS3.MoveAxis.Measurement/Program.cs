using System.Diagnostics;
using System.Globalization;
using MTS3.Core.Communication;
using MTS3.Core.Protocol;

namespace MTS3.MoveAxis.Measurement;

internal enum MeasurementDirection
{
    North,
    South,
    East,
    West
}

internal static class Program
{
    private const double MinimumMeasurementSeconds =
        1.0;

    private const double MaximumMeasurementSeconds =
        5.0;

    private static int Main(
        string[] args)
    {
        string? portName =
            args.Length > 0
                ? args[0]
                : null;

        if (string.IsNullOrWhiteSpace(portName))
        {
            Console.Write(
                "MTS-3 COM port name, for example COM4: ");

            portName =
                Console.ReadLine();
        }

        if (string.IsNullOrWhiteSpace(portName))
        {
            Console.Error.WriteLine(
                "A COM port name is required.");

            return 2;
        }

        bool measurementRequested =
            args.Length > 1;

        MeasurementDirection direction =
            default;

        double durationSeconds =
            0.0;

        if (measurementRequested)
        {
            if (args.Length != 3)
            {
                PrintUsage();

                return 2;
            }

            if (!TryParseDirection(
                    args[1],
                    out direction))
            {
                Console.Error.WriteLine(
                    "Direction must be north, south, east, or west.");

                return 2;
            }

            if (!double.TryParse(
                    args[2],
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out durationSeconds) ||
                durationSeconds < MinimumMeasurementSeconds ||
                durationSeconds > MaximumMeasurementSeconds)
            {
                Console.Error.WriteLine(
                    $"Measurement duration must be between " +
                    $"{MinimumMeasurementSeconds:F1} and " +
                    $"{MaximumMeasurementSeconds:F1} seconds.");

                return 2;
            }
        }

        SerialTransport? transport =
            null;

        try
        {
            SerialTransportOptions options =
                new SerialTransportOptions(
                    portName.Trim());

            options.TraceMessage =
                message =>
                    Console.WriteLine(
                        $"[Serial] {message}");

            transport =
                new SerialTransport(
                    options);

            Lx200Protocol protocol =
                new Lx200Protocol(
                    transport);

            Console.WriteLine(
                $"Connecting to {options.PortName}...");

            protocol.Connect();

            Console.WriteLine(
                "Connected.");

            (
                double startRightAscension,
                double startDeclination
            ) =
                ReadCoordinates(
                    protocol);

            PrintCoordinates(
                "Start",
                startRightAscension,
                startDeclination);

            if (measurementRequested)
            {
                RunMeasurement(
                    protocol,
                    direction,
                    durationSeconds,
                    startRightAscension,
                    startDeclination);
            }

            protocol.Disconnect();

            Console.WriteLine(
                "Disconnected.");

            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(
                $"{ex.GetType().FullName}: {ex.Message}");

            if (ex.InnerException != null)
            {
                Console.Error.WriteLine(
                    $"Inner exception: " +
                    $"{ex.InnerException.GetType().FullName}: " +
                    $"{ex.InnerException.Message}");
            }

            return 1;
        }
        finally
        {
            transport?.Dispose();
        }
    }

    private static void RunMeasurement(
        Lx200Protocol protocol,
        MeasurementDirection direction,
        double durationSeconds,
        double startRightAscension,
        double startDeclination)
    {
        string directionName =
            direction
                .ToString()
                .ToUpperInvariant();

        string requiredConfirmation =
            $"MOVE {directionName}";

        Console.WriteLine();
        Console.WriteLine(
            "WARNING: This operation will physically move the mount.");

        Console.WriteLine(
            "The tool will select LX200 Find speed, start the specified " +
            "direction, wait for the configured duration, and then send " +
            "the stop-all-motion command.");

        Console.WriteLine(
            $"Direction: {directionName}");

        Console.WriteLine(
            "Duration: " +
            durationSeconds.ToString(
                "F1",
                CultureInfo.InvariantCulture) +
            " seconds");

        Console.Write(
            $"Type {requiredConfirmation} exactly to continue: ");

        string? confirmation =
            Console.ReadLine();

        if (!string.Equals(
                confirmation,
                requiredConfirmation,
                StringComparison.Ordinal))
        {
            Console.WriteLine(
                "Measurement cancelled. No motion command was sent.");

            return;
        }

        using ManualResetEventSlim cancelRequested =
            new ManualResetEventSlim(false);

        ConsoleCancelEventHandler cancelHandler =
            (_, eventArgs) =>
            {
                eventArgs.Cancel =
                    true;

                cancelRequested.Set();
            };

        Console.CancelKeyPress +=
            cancelHandler;

        Stopwatch movementStopwatch =
            new Stopwatch();

        bool motionMayHaveStarted =
            false;

        Exception? pendingException =
            null;

        try
        {
            Console.WriteLine(
                "Selecting LX200 Find speed.");

            protocol.SelectFindSpeed();

            Console.WriteLine(
                $"Starting {directionName} movement. " +
                "Press Ctrl+C to request an early stop.");

            motionMayHaveStarted =
                true;

            movementStopwatch.Start();

            SendMoveCommand(
                protocol,
                direction);

            bool cancelledEarly =
                cancelRequested.Wait(
                    TimeSpan.FromSeconds(
                        durationSeconds));

            if (cancelledEarly)
            {
                Console.WriteLine(
                    "Early stop requested.");
            }
        }
        catch (Exception ex)
        {
            pendingException =
                ex;
        }
        finally
        {
            movementStopwatch.Stop();

            if (motionMayHaveStarted &&
                protocol.IsConnected)
            {
                try
                {
                    Console.WriteLine(
                        "Sending stop-all-motion command.");

                    protocol.StopAllMotion();

                    Console.WriteLine(
                        "Stop-all-motion command sent.");
                }
                catch (Exception stopException)
                {
                    Console.Error.WriteLine(
                        "CRITICAL: The stop-all-motion command failed. " +
                        "Stop the mount manually or switch off its power.");

                    if (pendingException == null)
                    {
                        pendingException =
                            stopException;
                    }
                    else
                    {
                        pendingException =
                            new AggregateException(
                                pendingException,
                                stopException);
                    }
                }
            }

            Console.CancelKeyPress -=
                cancelHandler;
        }

        if (pendingException != null)
        {
            throw new InvalidOperationException(
                "The movement measurement did not complete safely.",
                pendingException);
        }

        Console.WriteLine(
            "Waiting two seconds before reading the final coordinates.");

        Thread.Sleep(
            TimeSpan.FromSeconds(2));

        (
            double finalRightAscension,
            double finalDeclination
        ) =
            ReadCoordinates(
                protocol);

        PrintCoordinates(
            "Final",
            finalRightAscension,
            finalDeclination);

        double elapsedSeconds =
            movementStopwatch.Elapsed.TotalSeconds;

        double rightAscensionDeltaHours =
            NormalizeHourDifference(
                finalRightAscension -
                startRightAscension);

        double rightAscensionDeltaDegrees =
            rightAscensionDeltaHours *
            15.0;

        double declinationDeltaDegrees =
            finalDeclination -
            startDeclination;

        Console.WriteLine();
        Console.WriteLine(
            "Measurement result:");

        Console.WriteLine(
            "Command duration: " +
            elapsedSeconds.ToString(
                "F3",
                CultureInfo.InvariantCulture) +
            " seconds");

        Console.WriteLine(
            "RA coordinate change: " +
            rightAscensionDeltaDegrees.ToString(
                "F6",
                CultureInfo.InvariantCulture) +
            " degrees");

        Console.WriteLine(
            "Dec coordinate change: " +
            declinationDeltaDegrees.ToString(
                "F6",
                CultureInfo.InvariantCulture) +
            " degrees");

        if (elapsedSeconds > 0.0)
        {
            Console.WriteLine(
                "RA coordinate rate: " +
                (rightAscensionDeltaDegrees /
                 elapsedSeconds).ToString(
                    "F6",
                    CultureInfo.InvariantCulture) +
                " degrees/second");

            Console.WriteLine(
                "Dec coordinate rate: " +
                (declinationDeltaDegrees /
                 elapsedSeconds).ToString(
                    "F6",
                    CultureInfo.InvariantCulture) +
                " degrees/second");
        }

        Console.WriteLine(
            "These are coordinate-derived estimates. " +
            "The current MTS-3 coordinate response resolution limits " +
            "their precision.");
    }

    private static (
        double RightAscension,
        double Declination
    ) ReadCoordinates(
        Lx200Protocol protocol)
    {
        double rightAscension =
            protocol.GetRightAscensionHours();

        double declination =
            protocol.GetDeclinationDegrees();

        return (
            rightAscension,
            declination);
    }

    private static void PrintCoordinates(
        string label,
        double rightAscension,
        double declination)
    {
        Console.WriteLine(
            $"{label} right ascension: " +
            rightAscension.ToString(
                "R",
                CultureInfo.InvariantCulture) +
            " hours");

        Console.WriteLine(
            $"{label} declination: " +
            declination.ToString(
                "R",
                CultureInfo.InvariantCulture) +
            " degrees");
    }

    private static void SendMoveCommand(
        Lx200Protocol protocol,
        MeasurementDirection direction)
    {
        switch (direction)
        {
            case MeasurementDirection.North:
                protocol.MoveNorth();
                break;

            case MeasurementDirection.South:
                protocol.MoveSouth();
                break;

            case MeasurementDirection.East:
                protocol.MoveEast();
                break;

            case MeasurementDirection.West:
                protocol.MoveWest();
                break;

            default:
                throw new ArgumentOutOfRangeException(
                    nameof(direction));
        }
    }

    private static bool TryParseDirection(
        string value,
        out MeasurementDirection direction)
    {
        switch (value.Trim().ToLowerInvariant())
        {
            case "north":
                direction =
                    MeasurementDirection.North;
                return true;

            case "south":
                direction =
                    MeasurementDirection.South;
                return true;

            case "east":
                direction =
                    MeasurementDirection.East;
                return true;

            case "west":
                direction =
                    MeasurementDirection.West;
                return true;

            default:
                direction =
                    default;
                return false;
        }
    }

    private static double NormalizeHourDifference(
        double differenceHours)
    {
        while (differenceHours >= 12.0)
        {
            differenceHours -=
                24.0;
        }

        while (differenceHours < -12.0)
        {
            differenceHours +=
                24.0;
        }

        return differenceHours;
    }

    private static void PrintUsage()
    {
        Console.Error.WriteLine(
            "Read-only usage:");

        Console.Error.WriteLine(
            "  MTS3.MoveAxis.Measurement COM4");

        Console.Error.WriteLine(
            "Movement measurement usage:");

        Console.Error.WriteLine(
            "  MTS3.MoveAxis.Measurement COM4 east 3");
    }
}