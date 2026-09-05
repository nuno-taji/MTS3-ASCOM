using System;
using System.IO.Pipes;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using MTS3.Core.LoggingProtocol;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class LoggingNamedPipeTransportContractTests
    {
        private const string TransportTypeName =
            "ASCOM.LocalServer.Logging.NamedPipeLoggingTransport";

        private static readonly Assembly DriverAssembly =
            typeof(
                ASCOM.MtsMTS3Telescope.Telescope.Telescope)
                .Assembly;

        [Fact]
        public void TransportHasDedicatedMinimalSurface()
        {
            Type type =
                RequireTransportType();

            Assert.True(
                type.IsNotPublic,
                "Logging transport must remain internal.");

            Assert.True(
                type.IsSealed,
                "Logging transport must be sealed.");

            Assert.True(
                typeof(IDisposable).IsAssignableFrom(type),
                "Logging transport must implement IDisposable.");

            ConstructorInfo constructor =
                RequireConstructor(type);

            Assert.True(
                constructor.IsAssembly,
                "Logging transport constructor must be internal.");

            MethodInfo start =
                type.GetMethod(
                    "Start",
                    BindingFlags.Instance |
                    BindingFlags.NonPublic);

            Assert.True(
                start != null,
                "Logging transport must expose internal Start().");

            Assert.True(
                start.IsAssembly,
                "Logging transport Start() must be internal.");

            Assert.Equal(
                typeof(void),
                start.ReturnType);

            Assert.Empty(
                start.GetParameters());
        }

        [Fact]
        public async Task GetRequestReturnsCurrentLevelWithoutCallingSetter()
        {
            int currentCalls = 0;
            int setterCalls = 0;

            string pipeName =
                "MTS3-ASCOM.Tests.Logging.Get." +
                Guid.NewGuid().ToString("N");

            object transport =
                CreateTransport(
                    pipeName,
                    () =>
                    {
                        Interlocked.Increment(
                            ref currentCalls);

                        return LoggingLevel.Detailed;
                    },
                    level =>
                    {
                        Interlocked.Increment(
                            ref setterCalls);

                        return level;
                    });

            try
            {
                StartTransport(
                    transport);

                var request =
                    new LoggingGetRequestWireMessage(
                        LoggingWireProtocol.ProtocolVersion,
                        LoggingWireProtocol.GetRequestKind);

                byte[] payload =
                    LoggingWireCodec.SerializeGetRequest(
                        request);

                LoggingStateResponseWireMessage response =
                    await SendRequestAsync(
                        pipeName,
                        payload);

                Assert.Equal(
                    LoggingWireProtocol.ProtocolVersion,
                    response.Version);

                Assert.Equal(
                    LoggingWireProtocol.StateResponseKind,
                    response.Kind);

                Assert.Equal(
                    "Detailed",
                    response.Level);

                Assert.Equal(
                    1,
                    Volatile.Read(
                        ref currentCalls));

                Assert.Equal(
                    0,
                    Volatile.Read(
                        ref setterCalls));
            }
            finally
            {
                ((IDisposable)transport)
                    .Dispose();
            }
        }

        [Fact]
        public async Task SetRequestUsesAuthorityReturnValueForResponse()
        {
            int currentCalls = 0;
            int setterCalls = 0;
            LoggingLevel received =
                LoggingLevel.Off;

            string pipeName =
                "MTS3-ASCOM.Tests.Logging.Set." +
                Guid.NewGuid().ToString("N");

            object transport =
                CreateTransport(
                    pipeName,
                    () =>
                    {
                        Interlocked.Increment(
                            ref currentCalls);

                        return LoggingLevel.Off;
                    },
                    level =>
                    {
                        received = level;

                        Interlocked.Increment(
                            ref setterCalls);

                        // Deliberately return a value different
                        // from the requested value. The wire response
                        // must report the actually applied authority value.
                        return LoggingLevel.Troubleshooting;
                    });

            try
            {
                StartTransport(
                    transport);

                var request =
                    new LoggingSetRequestWireMessage(
                        LoggingWireProtocol.ProtocolVersion,
                        LoggingWireProtocol.SetRequestKind,
                        "Detailed");

                byte[] payload =
                    LoggingWireCodec.SerializeSetRequest(
                        request);

                LoggingStateResponseWireMessage response =
                    await SendRequestAsync(
                        pipeName,
                        payload);

                Assert.Equal(
                    LoggingLevel.Detailed,
                    received);

                Assert.Equal(
                    1,
                    Volatile.Read(
                        ref setterCalls));

                Assert.Equal(
                    0,
                    Volatile.Read(
                        ref currentCalls));

                Assert.Equal(
                    LoggingWireProtocol.ProtocolVersion,
                    response.Version);

                Assert.Equal(
                    LoggingWireProtocol.StateResponseKind,
                    response.Kind);

                Assert.Equal(
                    "Troubleshooting",
                    response.Level);
            }
            finally
            {
                ((IDisposable)transport)
                    .Dispose();
            }
        }

        private static Type RequireTransportType()
        {
            Type type =
                DriverAssembly.GetType(
                    TransportTypeName,
                    false);

            Assert.True(
                type != null,
                "Dedicated ASCOM.LocalServer.Logging." +
                "NamedPipeLoggingTransport must exist.");

            return type;
        }

        private static ConstructorInfo RequireConstructor(
            Type type)
        {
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
                "Logging transport must have the exact internal " +
                "constructor: string, Func<LoggingLevel>, " +
                "Func<LoggingLevel, LoggingLevel>, Action<Exception>.");

            return constructor;
        }

        private static object CreateTransport(
            string pipeName,
            Func<LoggingLevel> currentLevelProvider,
            Func<LoggingLevel, LoggingLevel> setLevel)
        {
            Type type =
                RequireTransportType();

            ConstructorInfo constructor =
                RequireConstructor(type);

            return constructor.Invoke(
                new object[]
                {
                    pipeName,
                    currentLevelProvider,
                    setLevel,
                    null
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

        private static async Task<LoggingStateResponseWireMessage>
            SendRequestAsync(
                string pipeName,
                byte[] payload)
        {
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