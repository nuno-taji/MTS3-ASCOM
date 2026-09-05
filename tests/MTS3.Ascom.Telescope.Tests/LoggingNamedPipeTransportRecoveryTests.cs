using System;
using System.IO.Pipes;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using MTS3.Core.LoggingProtocol;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class LoggingNamedPipeTransportRecoveryTests
    {
        private const string TransportTypeName =
            "ASCOM.LocalServer.Logging.NamedPipeLoggingTransport";

        private static readonly Assembly DriverAssembly =
            typeof(
                ASCOM.MtsMTS3Telescope.Telescope.Telescope)
                .Assembly;

        [Fact]
        public async Task MalformedRequestDoesNotPreventNextValidGet()
        {
            int currentCalls = 0;
            int setterCalls = 0;
            int failureCalls = 0;

            string pipeName =
                "MTS3-ASCOM.Tests.Logging.Recovery." +
                Guid.NewGuid().ToString("N");

            object transport =
                CreateTransport(
                    pipeName,
                    () =>
                    {
                        Interlocked.Increment(
                            ref currentCalls);

                        return LoggingLevel.Troubleshooting;
                    },
                    level =>
                    {
                        Interlocked.Increment(
                            ref setterCalls);

                        return level;
                    },
                    exception =>
                    {
                        Interlocked.Increment(
                            ref failureCalls);
                    });

            try
            {
                StartTransport(
                    transport);

                await SendMalformedRequestAsync(
                    pipeName);

                LoggingStateResponseWireMessage response =
                    await SendValidGetAsync(
                        pipeName);

                Assert.Equal(
                    LoggingWireProtocol.ProtocolVersion,
                    response.Version);

                Assert.Equal(
                    LoggingWireProtocol.StateResponseKind,
                    response.Kind);

                Assert.Equal(
                    "Troubleshooting",
                    response.Level);

                Assert.Equal(
                    1,
                    Volatile.Read(
                        ref currentCalls));

                Assert.Equal(
                    0,
                    Volatile.Read(
                        ref setterCalls));

                Assert.True(
                    Volatile.Read(
                        ref failureCalls) >= 1,
                    "Malformed request should be reported diagnostically.");
            }
            finally
            {
                ((IDisposable)transport)
                    .Dispose();
            }
        }

        private static object CreateTransport(
            string pipeName,
            Func<LoggingLevel> currentLevelProvider,
            Func<LoggingLevel, LoggingLevel> setLevel,
            Action<Exception> reportFailure)
        {
            Type type =
                DriverAssembly.GetType(
                    TransportTypeName,
                    false);

            Assert.True(
                type != null,
                "Logging transport type is missing.");

            ConstructorInfo constructor =
                type.GetConstructor(
                    BindingFlags.Instance |
                    BindingFlags.NonPublic,
                    null,
                    new[]
                    {
                        typeof(string),
                        typeof(Func<LoggingLevel>),
                        typeof(
                            Func<
                                LoggingLevel,
                                LoggingLevel>),
                        typeof(Action<Exception>)
                    },
                    null);

            Assert.True(
                constructor != null,
                "Logging transport constructor is missing.");

            return constructor.Invoke(
                new object[]
                {
                    pipeName,
                    currentLevelProvider,
                    setLevel,
                    reportFailure
                });
        }

        private static void StartTransport(
            object transport)
        {
            MethodInfo start =
                transport.GetType().GetMethod(
                    "Start",
                    BindingFlags.Instance |
                    BindingFlags.NonPublic);

            Assert.True(
                start != null,
                "Logging transport Start() is missing.");

            start.Invoke(
                transport,
                null);
        }

        private static async Task SendMalformedRequestAsync(
            string pipeName)
        {
            byte[] malformedPayload =
                Encoding.UTF8.GetBytes(
                    "{}");

            byte[] frame =
                LoggingWireCodec.FramePayload(
                    malformedPayload);

            using (
                var cancellation =
                    new CancellationTokenSource(
                        TimeSpan.FromSeconds(3)))
            using (
                var client =
                    new NamedPipeClientStream(
                        ".",
                        pipeName,
                        PipeDirection.InOut,
                        PipeOptions.Asynchronous))
            {
                client.Connect(
                    3000);

                await client.WriteAsync(
                    frame,
                    0,
                    frame.Length,
                    cancellation.Token);

                client.Flush();

                var buffer =
                    new byte[1];

                int read =
                    await client.ReadAsync(
                        buffer,
                        0,
                        buffer.Length,
                        cancellation.Token);

                Assert.Equal(
                    0,
                    read);
            }
        }

        private static async Task<LoggingStateResponseWireMessage>
            SendValidGetAsync(
                string pipeName)
        {
            var request =
                new LoggingGetRequestWireMessage(
                    LoggingWireProtocol.ProtocolVersion,
                    LoggingWireProtocol.GetRequestKind);

            byte[] payload =
                LoggingWireCodec.SerializeGetRequest(
                    request);

            byte[] frame =
                LoggingWireCodec.FramePayload(
                    payload);

            using (
                var cancellation =
                    new CancellationTokenSource(
                        TimeSpan.FromSeconds(3)))
            using (
                var client =
                    new NamedPipeClientStream(
                        ".",
                        pipeName,
                        PipeDirection.InOut,
                        PipeOptions.Asynchronous))
            {
                client.Connect(
                    3000);

                await client.WriteAsync(
                    frame,
                    0,
                    frame.Length,
                    cancellation.Token);

                client.Flush();

                byte[] responsePayload =
                    await LoggingWireCodec
                        .ReadPayloadFrameAsync(
                            client,
                            cancellation.Token);

                return LoggingWireCodec
                    .DeserializeStateResponse(
                        responsePayload);
            }
        }
    }
}