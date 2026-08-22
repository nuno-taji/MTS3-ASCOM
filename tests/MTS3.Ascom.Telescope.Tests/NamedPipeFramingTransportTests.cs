using System;
using System.Collections.Generic;
using System.IO.Pipes;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using MTS3.Core.FramingProtocol;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class NamedPipeFramingTransportTests
    {
        private const string TransportTypeName =
            "ASCOM.LocalServer.Support.NamedPipeFramingTransport";

        private const string SessionId =
            "01234567-89ab-cdef-0123-456789abcdef";

        [Fact]
        public async Task
            PersistentConnection_DispatchesStartHeartbeatStopInOrder()
        {
            string pipeName =
                CreateUniquePipeName();

            var calls =
                new List<string>();

            object callsLock =
                new object();

            var heartbeatSeen =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            var disconnected =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            object transport =
                CreateTransport(
                    pipeName,
                    start =>
                    {
                        lock (callsLock)
                        {
                            calls.Add("start");
                        }

                        return
                            new FramingStartResultWireMessage(
                                FramingWireProtocol.ProtocolVersion,
                                FramingWireProtocol.StartResultKind,
                                start.FramingSessionId,
                                true);
                    },
                    heartbeat =>
                    {
                        lock (callsLock)
                        {
                            calls.Add("heartbeat");
                        }

                        heartbeatSeen.TrySetResult(true);
                    },
                    stop =>
                    {
                        lock (callsLock)
                        {
                            calls.Add("stop");
                        }

                        return
                            new FramingStopResultWireMessage(
                                FramingWireProtocol.ProtocolVersion,
                                FramingWireProtocol.StopResultKind,
                                stop.FramingSessionId,
                                true);
                    },
                    () =>
                        disconnected.TrySetResult(true));

            try
            {
                StartTransport(transport);

                using (var client =
                       CreateClient(pipeName))
                {
                    await AwaitWithin(
                        client.ConnectAsync(),
                        "first client connect");

                    await WriteFrameAsync(
                        client,
                        FramingWireCodec.SerializeStart(
                            new FramingStartWireMessage(
                                FramingWireProtocol.ProtocolVersion,
                                FramingWireProtocol.StartKind,
                                SessionId,
                                FramingWireProtocol.AxisPrimary,
                                FramingWireProtocol.DirectionPositive,
                                FramingWireProtocol.SpeedFine)));

                    FramingStartResultWireMessage startResult =
                        FramingWireCodec.DeserializeStartResult(
                            await AwaitWithin(
                                FramingWireCodec.ReadPayloadFrameAsync(
                                    client,
                                    CancellationToken.None),
                                "StartResult"));

                    Assert.Equal(
                        SessionId,
                        startResult.FramingSessionId);

                    Assert.True(
                        startResult.Accepted);

                    await WriteFrameAsync(
                        client,
                        FramingWireCodec.SerializeHeartbeat(
                            new FramingHeartbeatWireMessage(
                                FramingWireProtocol.ProtocolVersion,
                                FramingWireProtocol.HeartbeatKind,
                                SessionId)));

                    await AwaitWithin(
                        heartbeatSeen.Task,
                        "Heartbeat dispatch");

                    await WriteFrameAsync(
                        client,
                        FramingWireCodec.SerializeStop(
                            new FramingStopWireMessage(
                                FramingWireProtocol.ProtocolVersion,
                                FramingWireProtocol.StopKind,
                                SessionId)));

                    // The next response must be StopResult.
                    // Therefore Heartbeat produced no response frame.
                    FramingStopResultWireMessage stopResult =
                        FramingWireCodec.DeserializeStopResult(
                            await AwaitWithin(
                                FramingWireCodec.ReadPayloadFrameAsync(
                                    client,
                                    CancellationToken.None),
                                "StopResult"));

                    Assert.Equal(
                        SessionId,
                        stopResult.FramingSessionId);

                    Assert.True(
                        stopResult.Accepted);
                }

                await AwaitWithin(
                    disconnected.Task,
                    "disconnect callback");
            }
            finally
            {
                DisposeTransport(transport);
            }

            lock (callsLock)
            {
                Assert.Equal(
                    new[]
                    {
                        "start",
                        "heartbeat",
                        "stop"
                    },
                    calls);
            }
        }

        [Fact]
        public async Task
            ActiveConnection_DoesNotAcceptSecondClient()
        {
            string pipeName =
                CreateUniquePipeName();

            object transport =
                CreatePassiveTransport(pipeName);

            try
            {
                StartTransport(transport);

                using (var first =
                       CreateClient(pipeName))
                using (var second =
                       CreateClient(pipeName))
                {
                    await AwaitWithin(
                        first.ConnectAsync(),
                        "first client connect");

                    Task secondConnect =
                        second.ConnectAsync();

                    await Task.Delay(200);

                    Assert.False(
                        secondConnect.IsCompleted);

                    first.Dispose();

                    await AwaitWithin(
                        secondConnect,
                        "second client connect after first disconnect");
                }
            }
            finally
            {
                DisposeTransport(transport);
            }
        }

        [Fact]
        public async Task
            DisconnectCallback_CompletesBeforeReplacementListenerIsPublished()
        {
            string pipeName =
                CreateUniquePipeName();

            var disconnectEntered =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            var releaseDisconnect =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            int disconnectCount =
                0;

            object transport =
                CreateTransport(
                    pipeName,
                    CreateStartResult,
                    heartbeat => { },
                    CreateStopResult,
                    () =>
                    {
                        if (Interlocked.Increment(
                                ref disconnectCount) == 1)
                        {
                            disconnectEntered
                                .TrySetResult(true);

                            releaseDisconnect
                                .Task
                                .GetAwaiter()
                                .GetResult();
                        }
                    });

            try
            {
                StartTransport(transport);

                using (var first =
                       CreateClient(pipeName))
                {
                    await AwaitWithin(
                        first.ConnectAsync(),
                        "first client connect");

                    first.Dispose();
                }

                await AwaitWithin(
                    disconnectEntered.Task,
                    "disconnect callback entry");

                using (var second =
                       CreateClient(pipeName))
                {
                    Task secondConnect =
                        second.ConnectAsync();

                    await Task.Delay(200);

                    Assert.False(
                        secondConnect.IsCompleted);

                    releaseDisconnect
                        .TrySetResult(true);

                    await AwaitWithin(
                        secondConnect,
                        "replacement client connect");
                }
            }
            finally
            {
                releaseDisconnect.TrySetResult(true);
                DisposeTransport(transport);
            }
        }

        [Theory]
        [InlineData(
            "{\"version\":1,\"kind\":\"futureFramingMessage\"}")]
        [InlineData(
            "{not-json")]
        public async Task
            InvalidPayload_ReportsFailureDisconnectsAndAllowsReconnect(
                string json)
        {
            string pipeName =
                CreateUniquePipeName();

            var failureSeen =
                new TaskCompletionSource<Exception>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            var disconnected =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            object transport =
                CreateTransport(
                    pipeName,
                    CreateStartResult,
                    heartbeat => { },
                    CreateStopResult,
                    () =>
                        disconnected.TrySetResult(true),
                    exception =>
                        failureSeen.TrySetResult(exception));

            try
            {
                StartTransport(
                    transport);

                using (var first =
                       CreateClient(pipeName))
                {
                    await AwaitWithin(
                        first.ConnectAsync(),
                        "first client connect");

                    await WriteFrameAsync(
                        first,
                        System.Text.Encoding.UTF8.GetBytes(
                            json));

                    Exception failure =
                        await AwaitWithin(
                            failureSeen.Task,
                            "failure report");

                    Assert.IsAssignableFrom<
                        System.IO.InvalidDataException>(
                            failure);

                    await AwaitWithin(
                        disconnected.Task,
                        "disconnect callback");
                }

                using (var second =
                       CreateClient(pipeName))
                {
                    await AwaitWithin(
                        second.ConnectAsync(),
                        "fresh client reconnect");
                }
            }
            finally
            {
                DisposeTransport(
                    transport);
            }
        }

        [Fact]
        public async Task
            StartHandlerFailure_DisconnectsBeforeReportingFailureAndAllowsReconnect()
        {
            string pipeName =
                CreateUniquePipeName();

            var expected =
                new InvalidOperationException(
                    "Expected Start handler failure.");

            var failureSeen =
                new TaskCompletionSource<Exception>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            var disconnected =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            var callbackOrder =
                new List<string>();

            object callbackLock =
                new object();

            object transport =
                CreateTransport(
                    pipeName,
                    start => throw expected,
                    heartbeat => { },
                    CreateStopResult,
                    () =>
                    {
                        lock (callbackLock)
                        {
                            callbackOrder.Add(
                                "disconnect");
                        }

                        disconnected.TrySetResult(true);
                    },
                    exception =>
                    {
                        lock (callbackLock)
                        {
                            callbackOrder.Add(
                                "failure");
                        }

                        failureSeen.TrySetResult(exception);
                    });

            try
            {
                StartTransport(
                    transport);

                using (var first =
                       CreateClient(pipeName))
                {
                    await AwaitWithin(
                        first.ConnectAsync(),
                        "first client connect");

                    await WriteFrameAsync(
                        first,
                        FramingWireCodec.SerializeStart(
                            new FramingStartWireMessage(
                                FramingWireProtocol.ProtocolVersion,
                                FramingWireProtocol.StartKind,
                                SessionId,
                                FramingWireProtocol.AxisPrimary,
                                FramingWireProtocol.DirectionPositive,
                                FramingWireProtocol.SpeedFine)));

                    await AwaitWithin(
                        disconnected.Task,
                        "disconnect callback");

                    Exception failure =
                        await AwaitWithin(
                            failureSeen.Task,
                            "Start handler failure report");

                    Assert.Same(
                        expected,
                        failure);
                }

                lock (callbackLock)
                {
                    Assert.Equal(
                        new[]
                        {
                            "disconnect",
                            "failure"
                        },
                        callbackOrder);
                }

                using (var second =
                       CreateClient(pipeName))
                {
                    await AwaitWithin(
                        second.ConnectAsync(),
                        "fresh client reconnect");
                }
            }
            finally
            {
                DisposeTransport(
                    transport);
            }
        }

        [Fact]
        public async Task
            DisconnectCallbackFailure_DoesNotPublishReplacementListener()
        {
            string pipeName =
                CreateUniquePipeName();

            var expected =
                new InvalidOperationException(
                    "Expected disconnect callback failure.");

            var failureSeen =
                new TaskCompletionSource<Exception>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            int disconnectCount =
                0;

            object transport =
                CreateTransport(
                    pipeName,
                    CreateStartResult,
                    heartbeat => { },
                    CreateStopResult,
                    () =>
                    {
                        if (Interlocked.Increment(
                                ref disconnectCount) == 1)
                        {
                            throw expected;
                        }
                    },
                    exception =>
                        failureSeen.TrySetResult(exception));

            try
            {
                StartTransport(
                    transport);

                using (var first =
                       CreateClient(pipeName))
                {
                    await AwaitWithin(
                        first.ConnectAsync(),
                        "first client connect");

                    first.Dispose();
                }

                Exception failure =
                    await AwaitWithin(
                        failureSeen.Task,
                        "disconnect callback failure report");

                Assert.Same(
                    expected,
                    failure);

                using (var second =
                       CreateClient(pipeName))
                {
                    Task secondConnect =
                        second.ConnectAsync();

                    await Task.Delay(200);

                    Assert.False(
                        secondConnect.IsCompleted);
                }
            }
            finally
            {
                DisposeTransport(
                    transport);
            }
        }
        [Fact]
        public async Task
            Dispose_IsIdempotentNonBlockingAndRejectsRestart()
        {
            string pipeName =
                CreateUniquePipeName();

            object transport =
                CreatePassiveTransport(
                    pipeName);

            StartTransport(
                transport);

            using (var client =
                   CreateClient(pipeName))
            {
                await AwaitWithin(
                    client.ConnectAsync(),
                    "client connect before Dispose");

                Task firstDispose =
                    Task.Run(
                        () => DisposeTransport(
                            transport));

                await AwaitWithin(
                    firstDispose,
                    "first Dispose");

                Task secondDispose =
                    Task.Run(
                        () => DisposeTransport(
                            transport));

                await AwaitWithin(
                    secondDispose,
                    "second Dispose");
            }

            TargetInvocationException thrown =
                Assert.Throws<TargetInvocationException>(
                    () => StartTransport(
                        transport));

            Assert.IsType<ObjectDisposedException>(
                thrown.InnerException);
        }

        [Fact]
        public void
            PipeSecurity_AllowsCurrentUserAndDeniesNetworkSid()
        {
            Type transportType =
                RequireTransportType();

            MethodInfo method =
                Assert.IsAssignableFrom<MethodInfo>(
                    transportType.GetMethod(
                        "CreatePipeSecurity",
                        BindingFlags.Static |
                        BindingFlags.NonPublic));

            var security =
                Assert.IsType<
                    System.IO.Pipes.PipeSecurity>(
                        method.Invoke(
                            null,
                            null));

            Assert.True(
                security.AreAccessRulesProtected);

            System.Security.Principal.SecurityIdentifier
                currentUser;

            using (System.Security.Principal.WindowsIdentity
                   identity =
                   System.Security.Principal.WindowsIdentity
                       .GetCurrent())
            {
                currentUser =
                    Assert.IsType<
                        System.Security.Principal.SecurityIdentifier>(
                            identity.User);
            }

            var networkSid =
                new System.Security.Principal.SecurityIdentifier(
                    System.Security.Principal.WellKnownSidType.NetworkSid,
                    null);

            bool currentUserAllowed =
                false;

            bool networkDenied =
                false;

            System.Security.AccessControl.AuthorizationRuleCollection
                rules =
                    security.GetAccessRules(
                        true,
                        false,
                        typeof(
                            System.Security.Principal.SecurityIdentifier));

            foreach (System.Security.AccessControl.AuthorizationRule
                     authorizationRule in rules)
            {
                var rule =
                    Assert.IsType<
                        System.IO.Pipes.PipeAccessRule>(
                            authorizationRule);

                var sid =
                    Assert.IsType<
                        System.Security.Principal.SecurityIdentifier>(
                            rule.IdentityReference);

                bool hasFullControl =
                    (rule.PipeAccessRights &
                     System.IO.Pipes.PipeAccessRights.FullControl) ==
                    System.IO.Pipes.PipeAccessRights.FullControl;

                if (sid.Equals(currentUser) &&
                    rule.AccessControlType ==
                        System.Security.AccessControl.AccessControlType.Allow &&
                    hasFullControl)
                {
                    currentUserAllowed =
                        true;
                }

                if (sid.Equals(networkSid) &&
                    rule.AccessControlType ==
                        System.Security.AccessControl.AccessControlType.Deny &&
                    hasFullControl)
                {
                    networkDenied =
                        true;
                }
            }

            Assert.True(
                currentUserAllowed,
                "Current Windows user must have FullControl Allow.");

            Assert.True(
                networkDenied,
                "Network SID must have FullControl Deny.");
        }
        private static object
            CreatePassiveTransport(
                string pipeName)
        {
            return
                CreateTransport(
                    pipeName,
                    CreateStartResult,
                    heartbeat => { },
                    CreateStopResult,
                    () => { });
        }

        private static object
            CreateTransport(
                string pipeName,
                Func<
                    FramingStartWireMessage,
                    FramingStartResultWireMessage> startHandler,
                Action<FramingHeartbeatWireMessage> heartbeatHandler,
                Func<
                    FramingStopWireMessage,
                    FramingStopResultWireMessage> stopHandler,
                Action clientDisconnected)
        {
            return
                CreateTransport(
                    pipeName,
                    startHandler,
                    heartbeatHandler,
                    stopHandler,
                    clientDisconnected,
                    _ => { });
        }

        private static object
            CreateTransport(
                string pipeName,
                Func<
                    FramingStartWireMessage,
                    FramingStartResultWireMessage> startHandler,
                Action<FramingHeartbeatWireMessage> heartbeatHandler,
                Func<
                    FramingStopWireMessage,
                    FramingStopResultWireMessage> stopHandler,
                Action clientDisconnected,
                Action<Exception> reportFailure)
        {
            Type transportType =
                RequireTransportType();

            ConstructorInfo constructor =
                Assert.IsAssignableFrom<ConstructorInfo>(
                    transportType.GetConstructor(
                        BindingFlags.Instance |
                        BindingFlags.Public |
                        BindingFlags.NonPublic,
                        null,
                        new[]
                        {
                            typeof(string),
                            typeof(Func<
                                FramingStartWireMessage,
                                FramingStartResultWireMessage>),
                            typeof(Action<
                                FramingHeartbeatWireMessage>),
                            typeof(Func<
                                FramingStopWireMessage,
                                FramingStopResultWireMessage>),
                            typeof(Action),
                            typeof(Action<Exception>)
                        },
                        null));

            object transport =
                Assert.IsAssignableFrom<object>(
                    constructor.Invoke(
                        new object[]
                        {
                            pipeName,
                            startHandler,
                            heartbeatHandler,
                            stopHandler,
                            clientDisconnected,
                            reportFailure
                        }));

            Assert.IsAssignableFrom<IDisposable>(
                transport);

            return transport;
        }

        private static void
            StartTransport(
                object transport)
        {
            MethodInfo start =
                Assert.IsAssignableFrom<MethodInfo>(
                    transport.GetType().GetMethod(
                        "Start",
                        BindingFlags.Instance |
                        BindingFlags.Public |
                        BindingFlags.NonPublic));

            start.Invoke(
                transport,
                null);
        }

        private static void
            DisposeTransport(
                object transport)
        {
            ((IDisposable)transport)
                .Dispose();
        }

        private static Type
            RequireTransportType()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            Type transportType =
                reflection.DriverAssembly.GetType(
                    TransportTypeName,
                    false);

            Assert.NotNull(
                transportType);

            return transportType;
        }

        private static FramingStartResultWireMessage
            CreateStartResult(
                FramingStartWireMessage message)
        {
            return
                new FramingStartResultWireMessage(
                    FramingWireProtocol.ProtocolVersion,
                    FramingWireProtocol.StartResultKind,
                    message.FramingSessionId,
                    true);
        }

        private static FramingStopResultWireMessage
            CreateStopResult(
                FramingStopWireMessage message)
        {
            return
                new FramingStopResultWireMessage(
                    FramingWireProtocol.ProtocolVersion,
                    FramingWireProtocol.StopResultKind,
                    message.FramingSessionId,
                    true);
        }

        private static NamedPipeClientStream
            CreateClient(
                string pipeName)
        {
            return
                new NamedPipeClientStream(
                    ".",
                    pipeName,
                    PipeDirection.InOut,
                    PipeOptions.Asynchronous);
        }

        private static async Task
            WriteFrameAsync(
                NamedPipeClientStream client,
                byte[] payload)
        {
            byte[] frame =
                FramingWireCodec.FramePayload(
                    payload);

            await client
                .WriteAsync(
                    frame,
                    0,
                    frame.Length)
                .ConfigureAwait(false);

            await client
                .FlushAsync()
                .ConfigureAwait(false);
        }

        private static string
            CreateUniquePipeName()
        {
            return
                "MTS3-ASCOM-Framing-Test-" +
                Guid.NewGuid().ToString("N");
        }

        private static async Task
            AwaitWithin(
                Task task,
                string operation)
        {
            Task completed =
                await Task
                    .WhenAny(
                        task,
                        Task.Delay(3000))
                    .ConfigureAwait(false);

            Assert.True(
                ReferenceEquals(
                    completed,
                    task),
                "Timed out waiting for " +
                operation +
                ".");

            await task
                .ConfigureAwait(false);
        }

        private static async Task<T>
            AwaitWithin<T>(
                Task<T> task,
                string operation)
        {
            Task completed =
                await Task
                    .WhenAny(
                        task,
                        Task.Delay(3000))
                    .ConfigureAwait(false);

            Assert.True(
                ReferenceEquals(
                    completed,
                    task),
                "Timed out waiting for " +
                operation +
                ".");

            return
                await task
                    .ConfigureAwait(false);
        }
    }
}
