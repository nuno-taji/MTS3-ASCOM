using System;
using System.IO.Pipes;
using System.Threading;
using System.Threading.Tasks;
using MTS3.Ascom.Center;
using MTS3.Core.RapUpProtocol;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class CenterRapUpClientTests
    {
        private const int DeadlockGuardMilliseconds = 10000;

        [Fact]
        public void Constructor_NullPipeName_Throws()
        {
            Assert.Throws<ArgumentNullException>(
                () => new CenterRapUpClient(null!));
        }

        [Theory]
        [InlineData("")]
        [InlineData(" ")]
        [InlineData("\t")]
        public void Constructor_EmptyOrWhitespacePipeName_Throws(
            string pipeName)
        {
            Assert.Throws<ArgumentException>(
                () => new CenterRapUpClient(pipeName));
        }

        [Fact]
        public async Task
            RequestSnapshotAsync_SendsSharedRequestAndReturnsResponse()
        {
            string pipeName = CreatePipeName();

            RapUpSnapshotResponseWireMessage expected =
                CreateEmptyResponse();

            using (NamedPipeServerStream server =
                CreateServer(pipeName))
            {
                Task<RapUpSnapshotRequestWireMessage> serverTask =
                    ServeOneSnapshotAsync(
                        server,
                        expected);

                var client =
                    new CenterRapUpClient(pipeName);

                Task<RapUpSnapshotResponseWireMessage> clientTask =
                    client.RequestSnapshotAsync(
                        CancellationToken.None);

                RapUpSnapshotRequestWireMessage request =
                    await AwaitWithDeadlockGuard(serverTask);

                RapUpSnapshotResponseWireMessage actual =
                    await AwaitWithDeadlockGuard(clientTask);

                Assert.Equal(
                    RapUpWireProtocol.ProtocolVersion,
                    request.Version);
                Assert.Equal(
                    RapUpWireProtocol.SnapshotRequestKind,
                    request.Kind);

                Assert.Equal(
                    expected.Version,
                    actual.Version);
                Assert.Equal(
                    expected.Kind,
                    actual.Kind);
                Assert.NotNull(actual.Incidents);
                Assert.Empty(actual.Incidents!);
            }
        }

        [Fact]
        public async Task
            SequentialRequests_UseFreshPipeConnections()
        {
            string pipeName = CreatePipeName();

            var client =
                new CenterRapUpClient(pipeName);

            RapUpSnapshotResponseWireMessage response =
                CreateEmptyResponse();

            using (NamedPipeServerStream firstServer =
                CreateServer(pipeName))
            {
                Task<RapUpSnapshotRequestWireMessage> firstServerTask =
                    ServeOneSnapshotAsync(
                        firstServer,
                        response);

                Task<RapUpSnapshotResponseWireMessage> firstClientTask =
                    client.RequestSnapshotAsync(
                        CancellationToken.None);

                RapUpSnapshotRequestWireMessage firstRequest =
                    await AwaitWithDeadlockGuard(
                        firstServerTask);

                RapUpSnapshotResponseWireMessage firstResponse =
                    await AwaitWithDeadlockGuard(
                        firstClientTask);

                Assert.Equal(
                    RapUpWireProtocol.SnapshotRequestKind,
                    firstRequest.Kind);
                Assert.Empty(firstResponse.Incidents!);
            }

            using (NamedPipeServerStream secondServer =
                CreateServer(pipeName))
            {
                Task<RapUpSnapshotRequestWireMessage> secondServerTask =
                    ServeOneSnapshotAsync(
                        secondServer,
                        response);

                Task<RapUpSnapshotResponseWireMessage> secondClientTask =
                    client.RequestSnapshotAsync(
                        CancellationToken.None);

                RapUpSnapshotRequestWireMessage secondRequest =
                    await AwaitWithDeadlockGuard(
                        secondServerTask);

                RapUpSnapshotResponseWireMessage secondResponse =
                    await AwaitWithDeadlockGuard(
                        secondClientTask);

                Assert.Equal(
                    RapUpWireProtocol.SnapshotRequestKind,
                    secondRequest.Kind);
                Assert.Empty(secondResponse.Incidents!);
            }
        }

        private static NamedPipeServerStream CreateServer(
            string pipeName)
        {
            return new NamedPipeServerStream(
                pipeName,
                PipeDirection.InOut,
                1,
                PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous);
        }

        private static async Task<RapUpSnapshotRequestWireMessage>
            ServeOneSnapshotAsync(
                NamedPipeServerStream server,
                RapUpSnapshotResponseWireMessage response)
        {
            await server
                .WaitForConnectionAsync()
                .ConfigureAwait(false);

            byte[] requestPayload =
                await RapUpWireCodec
                    .ReadPayloadFrameAsync(
                        server,
                        CancellationToken.None)
                    .ConfigureAwait(false);

            RapUpSnapshotRequestWireMessage request =
                RapUpWireCodec.DeserializeSnapshotRequest(
                    requestPayload);

            byte[] responsePayload =
                RapUpWireCodec.SerializeSnapshotResponse(
                    response);

            byte[] responseFrame =
                RapUpWireCodec.FramePayload(
                    responsePayload);

            await server
                .WriteAsync(
                    responseFrame,
                    0,
                    responseFrame.Length)
                .ConfigureAwait(false);

            await server
                .FlushAsync()
                .ConfigureAwait(false);

            return request;
        }

        private static RapUpSnapshotResponseWireMessage
            CreateEmptyResponse()
        {
            return new RapUpSnapshotResponseWireMessage(
                RapUpWireProtocol.ProtocolVersion,
                RapUpWireProtocol.SnapshotResponseKind,
                Array.Empty<RapUpIncidentWireRecord>());
        }

        private static string CreatePipeName()
        {
            return
                "MTS3_ASCOM_CENTER_RAPUP_TEST_" +
                Guid.NewGuid().ToString("N");
        }

        private static async Task<T>
            AwaitWithDeadlockGuard<T>(
                Task<T> task)
        {
            Task completed =
                await Task.WhenAny(
                        task,
                        Task.Delay(
                            DeadlockGuardMilliseconds))
                    .ConfigureAwait(false);

            Assert.Same(task, completed);

            return await task.ConfigureAwait(false);
        }
    }
}
