using System.Globalization;
using MTS3.Core.Communication;
using MTS3.Core.Protocol;

namespace MTS3.MoveAxis.Measurement;

internal static class Program
{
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

            double rightAscension =
                protocol.GetRightAscensionHours();

            double declination =
                protocol.GetDeclinationDegrees();

            Console.WriteLine(
                "Right ascension: " +
                rightAscension.ToString(
                    "R",
                    CultureInfo.InvariantCulture) +
                " hours");

            Console.WriteLine(
                "Declination: " +
                declination.ToString(
                    "R",
                    CultureInfo.InvariantCulture) +
                " degrees");

            protocol.Disconnect();

            Console.WriteLine(
                "Disconnected.");

            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(
                $"{ex.GetType().FullName}: {ex.Message}");

            return 1;
        }
        finally
        {
            transport?.Dispose();
        }
    }
}