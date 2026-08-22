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
    public sealed class FramingControlBridgeTests
    {
        private const string BridgeTypeName =
            "ASCOM.LocalServer.FramingControl.FramingControlBridge";

        private const string SessionA =
            "01234567-89ab-cdef-0123-456789abcdef";

        private const string SessionB =
            "fedcba98-7654-3210-fedc-ba9876543210";

        [Fact]
        public async Task
            StartStopAndCompletion_BlockNextSessionUntilStopCompletes()
        {
            string pipeName =
                CreateUniquePipeName();

            var startedSessions =
                new List<string>();

            int stopCount =
                0;

            object bridge =
                CreateBridge(
                    pipeName,
                    message =>
                    {
                        startedSessions.Add(
                            message.FramingSessionId);

                        return true;
                    },
                    () =>
                    {
                        stopCount++;
                    });

            try
            {
                StartBridge(
                    bridge);

                using (NamedPipeClientStream client =
                       CreateClient(pipeName))
                {
                    await AwaitWithin(
                        client.ConnectAsync(),
                        "client connect");

                    FramingStartResultWireMessage
                        firstStart =
                            await SendStartAsync(
                                client,
                                SessionA);

                    Assert.True(
                        firstStart.Accepted);

                    Assert.Equal(
                        SessionA,
                        firstStart.FramingSessionId);

                    FramingStopResultWireMessage
                        stop =
                            await SendStopAsync(
                                client,
                                SessionA);

                    Assert.True(
                        stop.Accepted);

                    Assert.Equal(
                        1,
                        stopCount);

                    FramingStartResultWireMessage
                        blockedStart =
                            await SendStartAsync(
                                client,
                                SessionB);

                    Assert.False(
                        blockedStart.Accepted);

                    Assert.Single(
                        startedSessions);

                    Assert.True(
                        TryCompleteStop(
                            bridge,
                            SessionA));

                    FramingStartResultWireMessage
                        secondStart =
                            await SendStartAsync(
                                client,
                                SessionB);

                    Assert.True(
                        secondStart.Accepted);

                    Assert.Equal(
                        new[]
                        {
                            SessionA,
                            SessionB
                        },
                        startedSessions);
                }
            }
            finally
            {
                DisposeBridge(
                    bridge);
            }
        }

        [Fact]
        public async Task
            RejectedStart_DoesNotReserveSession()
        {
            string pipeName =
                CreateUniquePipeName();

            int startCount =
                0;

            object bridge =
                CreateBridge(
                    pipeName,
                    message =>
                    {
                        startCount++;

                        return
                            message.FramingSessionId ==
                            SessionB;
                    },
                    () => { });

            try
            {
                StartBridge(
                    bridge);

                using (NamedPipeClientStream client =
                       CreateClient(pipeName))
                {
                    await AwaitWithin(
                        client.ConnectAsync(),
                        "client connect");

                    FramingStartResultWireMessage
                        rejected =
                            await SendStartAsync(
                                client,
                                SessionA);

                    Assert.False(
                        rejected.Accepted);

                    FramingStartResultWireMessage
                        accepted =
                            await SendStartAsync(
                                client,
                                SessionB);

                    Assert.True(
                        accepted.Accepted);

                    Assert.Equal(
                        2,
                        startCount);
                }
            }
            finally
            {
                DisposeBridge(
                    bridge);
            }
        }

        [Fact]
        public async Task
            StaleStop_IsRejectedWithoutHardwareStop()
        {
            string pipeName =
                CreateUniquePipeName();

            int stopCount =
                0;

            object bridge =
                CreateBridge(
                    pipeName,
                    message => true,
                    () =>
                    {
                        stopCount++;
                    });

            try
            {
                StartBridge(
                    bridge);

                using (NamedPipeClientStream client =
                       CreateClient(pipeName))
                {
                    await AwaitWithin(
                        client.ConnectAsync(),
                        "client connect");

                    Assert.True(
                        (await SendStartAsync(
                            client,
                            SessionA))
                        .Accepted);

                    FramingStopResultWireMessage
                        staleStop =
                            await SendStopAsync(
                                client,
                                SessionB);

                    Assert.False(
                        staleStop.Accepted);

                    Assert.Equal(
                        0,
                        stopCount);

                    FramingStopResultWireMessage
                        currentStop =
                            await SendStopAsync(
                                client,
                                SessionA);

                    Assert.True(
                        currentStop.Accepted);

                    Assert.Equal(
                        1,
                        stopCount);
                }
            }
            finally
            {
                DisposeBridge(
                    bridge);
            }
        }

        [Fact]
        public async Task
            UncertainStart_RequestsSafetyStopAndRemainsStoppingUntilCompletion()
        {
            string pipeName =
                CreateUniquePipeName();

            var expected =
                new InvalidOperationException(
                    "Expected uncertain Start failure.");

            int stopCount =
                0;

            var failureSeen =
                new TaskCompletionSource<Exception>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            object bridge =
                CreateBridge(
                    pipeName,
                    message =>
                    {
                        throw expected;
                    },
                    () =>
                    {
                        stopCount++;
                    },
                    exception =>
                        failureSeen.TrySetResult(
                            exception));

            try
            {
                StartBridge(
                    bridge);

                using (NamedPipeClientStream first =
                       CreateClient(pipeName))
                {
                    await AwaitWithin(
                        first.ConnectAsync(),
                        "first client connect");

                    await WritePayloadAsync(
                        first,
                        FramingWireCodec.SerializeStart(
                            CreateStartMessage(
                                SessionA)));

                    Exception failure =
                        await AwaitWithin(
                            failureSeen.Task,
                            "uncertain Start failure report");

                    Assert.Same(
                        expected,
                        failure);
                }

                Assert.Equal(
                    1,
                    stopCount);

                using (NamedPipeClientStream second =
                       CreateClient(pipeName))
                {
                    await AwaitWithin(
                        second.ConnectAsync(),
                        "replacement client connect");

                    FramingStartResultWireMessage
                        blocked =
                            await SendStartAsync(
                                second,
                                SessionB);

                    Assert.False(
                        blocked.Accepted);

                    Assert.True(
                        TryCompleteStop(
                            bridge,
                            SessionA));
                }
            }
            finally
            {
                DisposeBridge(
                    bridge);
            }
        }

        [Fact]
        public async Task
            ActiveDisconnect_CompletesSafetyStopBeforeReplacementListener()
        {
            string pipeName =
                CreateUniquePipeName();

            var stopEntered =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            var releaseStop =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            object bridge =
                CreateBridge(
                    pipeName,
                    message => true,
                    () =>
                    {
                        stopEntered.TrySetResult(
                            true);

                        releaseStop.Task
                            .GetAwaiter()
                            .GetResult();
                    });

            try
            {
                StartBridge(
                    bridge);

                var first =
                    CreateClient(
                        pipeName);

                await AwaitWithin(
                    first.ConnectAsync(),
                    "first client connect");

                Assert.True(
                    (await SendStartAsync(
                        first,
                        SessionA))
                    .Accepted);

                first.Dispose();

                await AwaitWithin(
                    stopEntered.Task,
                    "disconnect safety stop");

                using (NamedPipeClientStream second =
                       CreateClient(pipeName))
                {
                    Task secondConnect =
                        second.ConnectAsync();

                    await AssertStillIncomplete(
                        secondConnect,
                        "replacement connect before safety stop completion");

                    releaseStop.TrySetResult(
                        true);

                    await AwaitWithin(
                        secondConnect,
                        "replacement connect after safety stop completion");
                }
            }
            finally
            {
                releaseStop.TrySetResult(
                    true);

                DisposeBridge(
                    bridge);
            }
        }

        [Fact]
        public async Task
            DisconnectSafetyStopFailure_PreventsReplacementListener()
        {
            string pipeName =
                CreateUniquePipeName();

            var expected =
                new InvalidOperationException(
                    "Expected disconnect safety-stop failure.");

            var failureSeen =
                new TaskCompletionSource<Exception>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            object bridge =
                CreateBridge(
                    pipeName,
                    message => true,
                    () =>
                    {
                        throw expected;
                    },
                    exception =>
                        failureSeen.TrySetResult(
                            exception));

            try
            {
                StartBridge(
                    bridge);

                var first =
                    CreateClient(
                        pipeName);

                await AwaitWithin(
                    first.ConnectAsync(),
                    "first client connect");

                Assert.True(
                    (await SendStartAsync(
                        first,
                        SessionA))
                    .Accepted);

                first.Dispose();

                Exception failure =
                    await AwaitWithin(
                        failureSeen.Task,
                        "disconnect safety-stop failure report");

                Assert.Same(
                    expected,
                    failure);

                using (NamedPipeClientStream second =
                       CreateClient(pipeName))
                {
                    Task secondConnect =
                        second.ConnectAsync();

                    await AssertStillIncomplete(
                        secondConnect,
                        "replacement connect after failed safety stop");
                }
            }
            finally
            {
                DisposeBridge(
                    bridge);
            }
        }

        [Fact]
        public async Task
            DisposeActive_WaitsForSafetyStopBeforeTransportShutdown()
        {
            string pipeName =
                CreateUniquePipeName();

            var stopEntered =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            var releaseStop =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            object bridge =
                CreateBridge(
                    pipeName,
                    message => true,
                    () =>
                    {
                        stopEntered.TrySetResult(
                            true);

                        releaseStop.Task
                            .GetAwaiter()
                            .GetResult();
                    });

            bool disposed =
                false;

            try
            {
                StartBridge(
                    bridge);

                using (NamedPipeClientStream client =
                       CreateClient(pipeName))
                {
                    await AwaitWithin(
                        client.ConnectAsync(),
                        "client connect");

                    Assert.True(
                        (await SendStartAsync(
                            client,
                            SessionA))
                        .Accepted);

                    Task disposeTask =
                        Task.Run(
                            () =>
                            {
                                DisposeBridge(
                                    bridge);

                                disposed =
                                    true;
                            });

                    await AwaitWithin(
                        stopEntered.Task,
                        "Dispose safety stop");

                    await AssertStillIncomplete(
                        disposeTask,
                        "Dispose while safety stop is blocked");

                    releaseStop.TrySetResult(
                        true);

                    await AwaitWithin(
                        disposeTask,
                        "Dispose after safety stop completion");

                    Assert.True(
                        disposed);
                }
            }
            finally
            {
                releaseStop.TrySetResult(
                    true);

                if (!disposed)
                {
                    DisposeBridge(
                        bridge);
                }
            }
        }

        private static object
            CreateBridge(
                string pipeName,
                Func<FramingStartWireMessage, bool> startFraming,
                Action stopFraming,
                Action<Exception>? reportFailure = null)
        {
            Type type =
                RequireBridgeType();

            ConstructorInfo constructor =
                Assert.IsAssignableFrom<ConstructorInfo>(
                    type.GetConstructor(
                        BindingFlags.Instance |
                        BindingFlags.Public |
                        BindingFlags.NonPublic,
                        null,
                        new[]
                        {
                            typeof(string),
                            typeof(
                                Func<
                                    FramingStartWireMessage,
                                    bool>),
                            typeof(Action),
                            typeof(Action<Exception>)
                        },
                        null));

            return
                Assert.IsAssignableFrom<object>(
                    constructor.Invoke(
                        new object[]
                        {
                            pipeName,
                            startFraming,
                            stopFraming,
                            reportFailure!
                        }));
        }

        private static Type
            RequireBridgeType()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            Type type =
                reflection.DriverAssembly.GetType(
                    BridgeTypeName,
                    false);

            Assert.NotNull(
                type);

            return type;
        }

        private static void
            StartBridge(
                object bridge)
        {
            InvokeVoid(
                bridge,
                "Start");
        }

        private static void
            DisposeBridge(
                object bridge)
        {
            ((IDisposable)bridge).Dispose();
        }

        private static bool
            TryCompleteStop(
                object bridge,
                string sessionId)
        {
            MethodInfo method =
                Assert.IsAssignableFrom<MethodInfo>(
                    bridge.GetType().GetMethod(
                        "TryCompleteStop",
                        BindingFlags.Instance |
                        BindingFlags.Public |
                        BindingFlags.NonPublic));

            object result =
                method.Invoke(
                    bridge,
                    new object[]
                    {
                        sessionId
                    });

            return
                Assert.IsType<bool>(
                    result);
        }

        private static void
            InvokeVoid(
                object target,
                string methodName)
        {
            MethodInfo method =
                Assert.IsAssignableFrom<MethodInfo>(
                    target.GetType().GetMethod(
                        methodName,
                        BindingFlags.Instance |
                        BindingFlags.Public |
                        BindingFlags.NonPublic));

            method.Invoke(
                target,
                null);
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

        private static string
            CreateUniquePipeName()
        {
            return
                "MTS3-ASCOM-FramingControlBridge-Test-" +
                Guid.NewGuid().ToString("N");
        }

        private static FramingStartWireMessage
            CreateStartMessage(
                string sessionId)
        {
            return
                new FramingStartWireMessage(
                    FramingWireProtocol.ProtocolVersion,
                    FramingWireProtocol.StartKind,
                    sessionId,
                    FramingWireProtocol.AxisPrimary,
                    FramingWireProtocol.DirectionPositive,
                    FramingWireProtocol.SpeedFine);
        }

        private static async Task<
            FramingStartResultWireMessage>
            SendStartAsync(
                NamedPipeClientStream client,
                string sessionId)
        {
            await WritePayloadAsync(
                client,
                FramingWireCodec.SerializeStart(
                    CreateStartMessage(
                        sessionId)));

            byte[] payload =
                await ReadPayloadAsync(
                    client);

            return
                FramingWireCodec.DeserializeStartResult(
                    payload);
        }

        private static async Task<
            FramingStopResultWireMessage>
            SendStopAsync(
                NamedPipeClientStream client,
                string sessionId)
        {
            await WritePayloadAsync(
                client,
                FramingWireCodec.SerializeStop(
                    new FramingStopWireMessage(
                        FramingWireProtocol.ProtocolVersion,
                        FramingWireProtocol.StopKind,
                        sessionId)));

            byte[] payload =
                await ReadPayloadAsync(
                    client);

            return
                FramingWireCodec.DeserializeStopResult(
                    payload);
        }

        private static async Task
            WritePayloadAsync(
                NamedPipeClientStream client,
                byte[] payload)
        {
            byte[] frame =
                FramingWireCodec.FramePayload(
                    payload);

            await client.WriteAsync(
                frame,
                0,
                frame.Length);

            await client.FlushAsync();
        }

        private static async Task<byte[]>
            ReadPayloadAsync(
                NamedPipeClientStream client)
        {
            return
                await AwaitWithin(
                    FramingWireCodec
                        .ReadPayloadFrameAsync(
                            client,
                            CancellationToken.None),
                    "Framing response");
        }

        private static async Task
            AwaitWithin(
                Task task,
                string operation)
        {
            Task winner =
                await Task.WhenAny(
                    task,
                    Task.Delay(
                        TimeSpan.FromSeconds(3)));

            if (!ReferenceEquals(
                    winner,
                    task))
            {
                throw new TimeoutException(
                    "Timed out waiting for " +
                    operation +
                    ".");
            }

            await task;
        }

        private static async Task<T>
            AwaitWithin<T>(
                Task<T> task,
                string operation)
        {
            await AwaitWithin(
                (Task)task,
                operation);

            return
                await task;
        }

        private static async Task
            AssertStillIncomplete(
                Task task,
                string operation)
        {
            Task delay =
                Task.Delay(
                    TimeSpan.FromMilliseconds(200));

            Task winner =
                await Task.WhenAny(
                    task,
                    delay);

            Assert.Same(
                delay,
                winner);

            Assert.False(
                task.IsCompleted,
                operation + " completed unexpectedly.");
        }
    }
}
