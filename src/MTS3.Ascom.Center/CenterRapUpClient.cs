using System;
using System.IO.Pipes;
using System.Threading;
using System.Threading.Tasks;
using MTS3.Core.RapUpProtocol;

namespace MTS3.Ascom.Center
{
    internal sealed class CenterRapUpClient
    {
        private readonly string pipeName;

        internal CenterRapUpClient(string pipeName)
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

        internal async Task<RapUpSnapshotResponseWireMessage>
            RequestSnapshotAsync(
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
                    .ConnectAsync(cancellationToken)
                    .ConfigureAwait(false);

                cancellationToken.ThrowIfCancellationRequested();

                var request =
                    new RapUpSnapshotRequestWireMessage(
                        RapUpWireProtocol.ProtocolVersion,
                        RapUpWireProtocol.SnapshotRequestKind);

                byte[] requestPayload =
                    RapUpWireCodec.SerializeSnapshotRequest(
                        request);

                byte[] requestFrame =
                    RapUpWireCodec.FramePayload(
                        requestPayload);

                await client
                    .WriteAsync(
                        requestFrame,
                        0,
                        requestFrame.Length,
                        cancellationToken)
                    .ConfigureAwait(false);

                await client
                    .FlushAsync(cancellationToken)
                    .ConfigureAwait(false);

                byte[] responsePayload =
                    await RapUpWireCodec
                        .ReadPayloadFrameAsync(
                            client,
                            cancellationToken)
                        .ConfigureAwait(false);

                return
                    RapUpWireCodec.DeserializeSnapshotResponse(
                        responsePayload);
            }
        }
    }
}
