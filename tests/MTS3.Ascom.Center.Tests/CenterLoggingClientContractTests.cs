using System;
using System.IO.Pipes;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using MTS3.Ascom.Center;
using MTS3.Core.LoggingProtocol;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class CenterLoggingClientContractTests
    {
        private const int DeadlockGuardMilliseconds =
            10000;

        private const string ClientTypeName =
            "MTS3.Ascom.Center.CenterLoggingClient";

        [Fact]
        public void
            ClientHasMinimalDedicatedSurface()
        {
            Type type =
                RequireClientType();

            Assert.True(
                type.IsNotPublic,
                "CenterLoggingClient must remain internal.");

            Assert.True(
                type.IsSealed,
                "CenterLoggingClient must be sealed.");

            ConstructorInfo constructor =
                RequireConstructor(
                    type);

            Assert.False(
                constructor.IsPublic);

            MethodInfo getMethod =
                RequireGetMethod(
                    type);

            Assert.Equal(
                typeof(Task<LoggingLevel>),
                getMethod.ReturnType);

            MethodInfo setMethod =
                RequireSetMethod(
                    type);

            Assert.Equal(
                typeof(Task<LoggingLevel>),
                setMethod.ReturnType);
        }

        [Fact]
        public async Task
            GetAsyncSendsLoggingGetAndReturnsServerState()
        {
            Type type =
                RequireClientType();

            object client =
                CreateClient(
                    type,
                    CreatePipeName());

            string pipeName =
                GetPipeName(
                    client);

            using (NamedPipeServerStream server =
                CreateServer(
                    pipeName))
            {
                Task<LoggingGetRequestWireMessage>
                    serverTask =
                        ServeGetAsync(
                            server,
                            "Detailed");

                Task<LoggingLevel> clientTask =
                    InvokeGetAsync(
                        type,
                        client);

                LoggingGetRequestWireMessage request =
                    await AwaitWithDeadlockGuard(
                        serverTask);

                LoggingLevel actual =
                    await AwaitWithDeadlockGuard(
                        clientTask);

                Assert.Equal(
                    LoggingWireProtocol.ProtocolVersion,
                    request.Version);

                Assert.Equal(
                    LoggingWireProtocol.GetRequestKind,
                    request.Kind);

                Assert.Equal(
                    LoggingLevel.Detailed,
                    actual);
            }
        }

        [Fact]
        public async Task
            SetAsyncReturnsAuthorityAppliedServerState()
        {
            Type type =
                RequireClientType();

            object client =
                CreateClient(
                    type,
                    CreatePipeName());

            string pipeName =
                GetPipeName(
                    client);

            using (NamedPipeServerStream server =
                CreateServer(
                    pipeName))
            {
                Task<LoggingSetRequestWireMessage>
                    serverTask =
                        ServeSetAsync(
                            server,
                            "Troubleshooting");

                Task<LoggingLevel> clientTask =
                    InvokeSetAsync(
                        type,
                        client,
                        LoggingLevel.Detailed);

                LoggingSetRequestWireMessage request =
                    await AwaitWithDeadlockGuard(
                        serverTask);

                LoggingLevel actual =
                    await AwaitWithDeadlockGuard(
                        clientTask);

                Assert.Equal(
                    LoggingWireProtocol.ProtocolVersion,
                    request.Version);

                Assert.Equal(
                    LoggingWireProtocol.SetRequestKind,
                    request.Kind);

                Assert.Equal(
                    "Detailed",
                    request.Level);

                Assert.Equal(
                    LoggingLevel.Troubleshooting,
                    actual);
            }
        }

        private static Type RequireClientType()
        {
            Type? type =
                typeof(CenterRapUpClient)
                    .Assembly
                    .GetType(
                        ClientTypeName,
                        false);

            Assert.True(
                type != null,
                "CenterLoggingClient production type is missing.");

            return type!;
        }

        private static ConstructorInfo RequireConstructor(
            Type type)
        {
            ConstructorInfo? constructor =
                type.GetConstructor(
                    BindingFlags.Instance |
                    BindingFlags.NonPublic,
                    null,
                    new[]
                    {
                        typeof(string)
                    },
                    null);

            Assert.True(
                constructor != null,
                "CenterLoggingClient internal constructor is missing.");

            return constructor!;
        }

        private static MethodInfo RequireGetMethod(
            Type type)
        {
            MethodInfo? method =
                type.GetMethod(
                    "GetAsync",
                    BindingFlags.Instance |
                    BindingFlags.NonPublic,
                    null,
                    new[]
                    {
                        typeof(CancellationToken)
                    },
                    null);

            Assert.True(
                method != null,
                "CenterLoggingClient.GetAsync is missing.");

            return method!;
        }

        private static MethodInfo RequireSetMethod(
            Type type)
        {
            MethodInfo? method =
                type.GetMethod(
                    "SetAsync",
                    BindingFlags.Instance |
                    BindingFlags.NonPublic,
                    null,
                    new[]
                    {
                        typeof(LoggingLevel),
                        typeof(CancellationToken)
                    },
                    null);

            Assert.True(
                method != null,
                "CenterLoggingClient.SetAsync is missing.");

            return method!;
        }

        private static object CreateClient(
            Type type,
            string pipeName)
        {
            ConstructorInfo constructor =
                RequireConstructor(
                    type);

            return constructor.Invoke(
                new object[]
                {
                    pipeName
                });
        }

        private static string GetPipeName(
            object client)
        {
            FieldInfo? field =
                client.GetType().GetField(
                    "pipeName",
                    BindingFlags.Instance |
                    BindingFlags.NonPublic);

            Assert.True(
                field != null,
                "CenterLoggingClient pipeName field is missing.");

            string? pipeName =
                field!.GetValue(
                    client)
                    as string;

            Assert.False(
                string.IsNullOrEmpty(
                    pipeName));

            return pipeName!;
        }

        private static Task<LoggingLevel>
            InvokeGetAsync(
                Type type,
                object client)
        {
            MethodInfo method =
                RequireGetMethod(
                    type);

            object? result =
                method.Invoke(
                    client,
                    new object[]
                    {
                        CancellationToken.None
                    });

            Task<LoggingLevel>? task =
                result as Task<LoggingLevel>;

            Assert.True(
                task != null,
                "GetAsync did not return Task<LoggingLevel>.");

            return task!;
        }

        private static Task<LoggingLevel>
            InvokeSetAsync(
                Type type,
                object client,
                LoggingLevel level)
        {
            MethodInfo method =
                RequireSetMethod(
                    type);

            object? result =
                method.Invoke(
                    client,
                    new object[]
                    {
                        level,
                        CancellationToken.None
                    });

            Task<LoggingLevel>? task =
                result as Task<LoggingLevel>;

            Assert.True(
                task != null,
                "SetAsync did not return Task<LoggingLevel>.");

            return task!;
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
            ServeGetAsync(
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

            await WriteStateResponseAsync(
                server,
                responseLevel);

            return request;
        }

        private static async Task<LoggingSetRequestWireMessage>
            ServeSetAsync(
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

            LoggingSetRequestWireMessage request =
                LoggingWireCodec
                    .DeserializeSetRequest(
                        requestPayload);

            await WriteStateResponseAsync(
                server,
                responseLevel);

            return request;
        }

        private static async Task WriteStateResponseAsync(
            NamedPipeServerStream server,
            string responseLevel)
        {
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
        }

        private static string CreatePipeName()
        {
            return
                "MTS3_ASCOM_CENTER_LOGGING_TEST_" +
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