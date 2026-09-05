using System;
using System.IO.Pipes;
using System.Threading;
using System.Threading.Tasks;
using MTS3.Ascom.Center;
using MTS3.Core.LoggingProtocol;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class CenterLoggingClientBehaviorTests
    {
        private const int DeadlockGuardMilliseconds =
            10000;

        [Fact]
        public void ConstructorRejectsNullAndWhitespacePipeNames()
        {
            Assert.Throws<ArgumentNullException>(
                () => new CenterLoggingClient(null!));

            Assert.Throws<ArgumentException>(
                () => new CenterLoggingClient(""));

            Assert.Throws<ArgumentException>(
                () => new CenterLoggingClient(" "));

            Assert.Throws<ArgumentException>(
                () => new CenterLoggingClient("\t"));
        }

        [Fact]
        public async Task SequentialGetsUseFreshPipeConnections()
        {
            string pipeName =
                CreatePipeName();

            var client =
                new CenterLoggingClient(
                    pipeName);

            using (NamedPipeServerStream firstServer =
                CreateServer(
                    pipeName))
            {
                Task<LoggingGetRequestWireMessage>
                    firstServerTask =
                        ServeOneGetAsync(
                            firstServer,
                            "Off");

                Task<LoggingLevel> firstClientTask =
                    client.GetAsync(
                        CancellationToken.None);

                LoggingGetRequestWireMessage firstRequest =
                    await AwaitWithDeadlockGuard(
                        firstServerTask);

                LoggingLevel firstLevel =
                    await AwaitWithDeadlockGuard(
                        firstClientTask);

                Assert.Equal(
                    LoggingWireProtocol.GetRequestKind,
                    firstRequest.Kind);

                Assert.Equal(
                    LoggingLevel.Off,
                    firstLevel);
            }

            using (NamedPipeServerStream secondServer =
                CreateServer(
                    pipeName))
            {
                Task<LoggingGetRequestWireMessage>
                    secondServerTask =
                        ServeOneGetAsync(
                            secondServer,
                            "Detailed");

                Task<LoggingLevel> secondClientTask =
                    client.GetAsync(
                        CancellationToken.None);

                LoggingGetRequestWireMessage secondRequest =
                    await AwaitWithDeadlockGuard(
                        secondServerTask);

                LoggingLevel secondLevel =
                    await AwaitWithDeadlockGuard(
                        secondClientTask);

                Assert.Equal(
                    LoggingWireProtocol.GetRequestKind,
                    secondRequest.Kind);

                Assert.Equal(
                    LoggingLevel.Detailed,
                    secondLevel);
            }
        }

        [Fact]
        public async Task InvalidSetLevelIsRejectedBeforePipeConnection()
        {
            string pipeName =
                CreatePipeName();

            var client =
                new CenterLoggingClient(
                    pipeName);

            Task<LoggingLevel> task =
                client.SetAsync(
                    (LoggingLevel)999,
                    CancellationToken.None);

            Task completed =
                await Task.WhenAny(
                        task,
                        Task.Delay(
                            2000))
                    .ConfigureAwait(false);

            Assert.Same(
                task,
                completed);

            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
                async () =>
                {
                    await task
                        .ConfigureAwait(false);
                });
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

        private static async Task<LoggingGetRequestWireMessage>
            ServeOneGetAsync(
                NamedPipeServerStream server,
                string responseLevel)
        {
            await server
                .WaitForConnectionAsync()
                .ConfigureAwait(false);

            byte[] requestPayload =
                await LoggingWireCodec
                    .ReadPayloadFrameAsync(
                        server,
                        CancellationToken.None)
                    .ConfigureAwait(false);

            LoggingGetRequestWireMessage request =
                LoggingWireCodec
                    .DeserializeGetRequest(
                        requestPayload);

            var response =
                new LoggingStateResponseWireMessage(
                    LoggingWireProtocol.ProtocolVersion,
                    LoggingWireProtocol.StateResponseKind,
                    responseLevel);

            byte[] responsePayload =
                LoggingWireCodec
                    .SerializeStateResponse(
                        response);

            byte[] responseFrame =
                LoggingWireCodec
                    .FramePayload(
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

        private static string CreatePipeName()
        {
            return
                "MTS3_ASCOM_CENTER_LOGGING_BEHAVIOR_TEST_" +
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

            Assert.Same(
                task,
                completed);

            return
                await task
                    .ConfigureAwait(false);
        }
    }
}
