using System;
using System.IO;
using System.IO.Pipes;
using System.Threading;
using System.Threading.Tasks;
using MTS3.Core.LoggingProtocol;

namespace MTS3.Ascom.Center
{
    internal sealed class CenterLoggingClient
    {
        private readonly string pipeName;

        internal CenterLoggingClient(string pipeName)
        {
            if (pipeName == null)
            {
                throw new ArgumentNullException(nameof(pipeName));
            }

            if (string.IsNullOrWhiteSpace(pipeName))
            {
                throw new ArgumentException(
                    "Pipe name must not be empty or whitespace.",
                    nameof(pipeName));
            }

            this.pipeName = pipeName;
        }

        internal async Task<LoggingLevel> GetAsync(
            CancellationToken cancellationToken)
        {
            var request =
                new LoggingGetRequestWireMessage(
                    LoggingWireProtocol.ProtocolVersion,
                    LoggingWireProtocol.GetRequestKind);

            byte[] requestPayload =
                LoggingWireCodec.SerializeGetRequest(
                    request);

            LoggingStateResponseWireMessage response =
                await ExchangeAsync(
                        requestPayload,
                        cancellationToken)
                    .ConfigureAwait(false);

            return ParseLevel(
                response.Level);
        }

        internal async Task<LoggingLevel> SetAsync(
            LoggingLevel level,
            CancellationToken cancellationToken)
        {
            var request =
                new LoggingSetRequestWireMessage(
                    LoggingWireProtocol.ProtocolVersion,
                    LoggingWireProtocol.SetRequestKind,
                    FormatLevel(level));

            byte[] requestPayload =
                LoggingWireCodec.SerializeSetRequest(
                    request);

            LoggingStateResponseWireMessage response =
                await ExchangeAsync(
                        requestPayload,
                        cancellationToken)
                    .ConfigureAwait(false);

            return ParseLevel(
                response.Level);
        }

        private async Task<LoggingStateResponseWireMessage>
            ExchangeAsync(
                byte[] requestPayload,
                CancellationToken cancellationToken)
        {
            using (var client =
                new NamedPipeClientStream(
                    ".",
                    pipeName,
                    PipeDirection.InOut,
                    PipeOptions.Asynchronous))
            {
                await client
                    .ConnectAsync(
                        cancellationToken)
                    .ConfigureAwait(false);

                cancellationToken
                    .ThrowIfCancellationRequested();

                byte[] requestFrame =
                    LoggingWireCodec.FramePayload(
                        requestPayload);

                await client
                    .WriteAsync(
                        requestFrame,
                        0,
                        requestFrame.Length,
                        cancellationToken)
                    .ConfigureAwait(false);

                await client
                    .FlushAsync(
                        cancellationToken)
                    .ConfigureAwait(false);

                byte[] responsePayload =
                    await LoggingWireCodec
                        .ReadPayloadFrameAsync(
                            client,
                            cancellationToken)
                        .ConfigureAwait(false);

                return
                    LoggingWireCodec
                        .DeserializeStateResponse(
                            responsePayload);
            }
        }

        private static string FormatLevel(
            LoggingLevel level)
        {
            switch (level)
            {
                case LoggingLevel.Off:
                    return "Off";

                case LoggingLevel.Troubleshooting:
                    return "Troubleshooting";

                case LoggingLevel.Detailed:
                    return "Detailed";

                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(level),
                        level,
                        "Unsupported Logging level.");
            }
        }

        private static LoggingLevel ParseLevel(
            string level)
        {
            switch (level)
            {
                case "Off":
                    return LoggingLevel.Off;

                case "Troubleshooting":
                    return LoggingLevel.Troubleshooting;

                case "Detailed":
                    return LoggingLevel.Detailed;

                default:
                    throw new InvalidDataException(
                        "Unsupported Logging level: '" +
                        (level ?? "<null>") +
                        "'.");
            }
        }
    }
}
