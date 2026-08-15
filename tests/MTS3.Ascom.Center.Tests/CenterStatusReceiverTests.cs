using System;
using System.Diagnostics;
using System.Globalization;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using MTS3.Ascom.Center;
using MTS3.Core.StatusProtocol;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class CenterStatusReceiverTests
    {
        private const int DeadlockGuardMilliseconds = 10000;

        [Fact]
        public void Constructor_NullPipeName_Throws()
        {
            Assert.Throws<ArgumentNullException>(
                () => new CenterStatusReceiver(null!));
        }

        [Theory]
        [InlineData("")]
        [InlineData(" ")]
        [InlineData("\t")]
        public void Constructor_EmptyOrWhitespacePipeName_Throws(
            string pipeName)
        {
            Assert.Throws<ArgumentException>(
                () => new CenterStatusReceiver(pipeName));
        }

        [Fact]
        public async Task ConnectsAndReceivesStatus()
        {
            string pipeName = CreatePipeName();
            var online = CreateSignal<bool>();
            var received = CreateSignal<StatusWireMessage>();

            using (NamedPipeServerStream server = CreateServer(pipeName))
            using (var receiver = new CenterStatusReceiver(pipeName))
            {
                receiver.ConnectionChanged += connected =>
                {
                    if (connected)
                    {
                        online.TrySetResult(true);
                    }
                };
                receiver.StatusReceived += message =>
                    received.TrySetResult(message);

                receiver.Start();

                await AwaitWithDeadlockGuard(
                    server.WaitForConnectionAsync());
                await AwaitWithDeadlockGuard(online.Task);

                StatusWireMessage expected = CreateMessage(17);
                await WriteMessageAsync(server, expected);

                StatusWireMessage actual =
                    await AwaitWithDeadlockGuard(received.Task);

                Assert.Equal(expected.Version, actual.Version);
                Assert.Equal(expected.Kind, actual.Kind);
                Assert.Equal(expected.CapturedUtc, actual.CapturedUtc);
                Assert.Equal(
                    expected.ConnectedAscomClientCount,
                    actual.ConnectedAscomClientCount);
                Assert.Equal(
                    expected.ConfiguredComPort,
                    actual.ConfiguredComPort);
                Assert.Equal(
                    expected.CachedHardwareConnected,
                    actual.CachedHardwareConnected);
                Assert.Equal(expected.GotoState, actual.GotoState);
                Assert.Equal(expected.MoveAxisState, actual.MoveAxisState);
                Assert.Equal(
                    expected.IsCachedMotionActive,
                    actual.IsCachedMotionActive);
            }
        }

        [Fact]
        public async Task ServerDisconnect_TransitionsOnlineToOffline()
        {
            string pipeName = CreatePipeName();
            var online = CreateSignal<bool>();
            var offline = CreateSignal<bool>();

            using (var receiver = new CenterStatusReceiver(pipeName))
            {
                receiver.ConnectionChanged += connected =>
                {
                    if (connected)
                    {
                        online.TrySetResult(true);
                    }
                    else
                    {
                        offline.TrySetResult(true);
                    }
                };

                using (NamedPipeServerStream server =
                    CreateServer(pipeName))
                {
                    receiver.Start();

                    await AwaitWithDeadlockGuard(
                        server.WaitForConnectionAsync());
                    await AwaitWithDeadlockGuard(online.Task);

                    server.Dispose();
                    await AwaitWithDeadlockGuard(offline.Task);
                }
            }
        }

        [Fact]
        public async Task ReconnectsToFreshServerAndReceivesNewStatus()
        {
            string pipeName = CreatePipeName();
            var firstOnline = CreateSignal<bool>();
            var firstOffline = CreateSignal<bool>();
            var secondOnline = CreateSignal<bool>();
            var firstStatus = CreateSignal<StatusWireMessage>();
            var secondStatus = CreateSignal<StatusWireMessage>();
            int onlineCount = 0;

            using (var receiver = new CenterStatusReceiver(pipeName))
            {
                receiver.ConnectionChanged += connected =>
                {
                    if (connected)
                    {
                        int count = Interlocked.Increment(
                            ref onlineCount);

                        if (count == 1)
                        {
                            firstOnline.TrySetResult(true);
                        }
                        else if (count == 2)
                        {
                            secondOnline.TrySetResult(true);
                        }
                    }
                    else
                    {
                        firstOffline.TrySetResult(true);
                    }
                };

                receiver.StatusReceived += message =>
                {
                    if (message.ConnectedAscomClientCount == 31)
                    {
                        firstStatus.TrySetResult(message);
                    }
                    else if (message.ConnectedAscomClientCount == 32)
                    {
                        secondStatus.TrySetResult(message);
                    }
                };

                using (NamedPipeServerStream firstServer =
                    CreateServer(pipeName))
                {
                    receiver.Start();

                    await AwaitWithDeadlockGuard(
                        firstServer.WaitForConnectionAsync());
                    await AwaitWithDeadlockGuard(firstOnline.Task);

                    await WriteMessageAsync(
                        firstServer,
                        CreateMessage(31));

                    StatusWireMessage first =
                        await AwaitWithDeadlockGuard(firstStatus.Task);

                    Assert.Equal(31, first.ConnectedAscomClientCount);

                    firstServer.Dispose();
                    await AwaitWithDeadlockGuard(firstOffline.Task);
                }

                using (NamedPipeServerStream secondServer =
                    CreateServer(pipeName))
                {
                    await AwaitWithDeadlockGuard(
                        secondServer.WaitForConnectionAsync());
                    await AwaitWithDeadlockGuard(secondOnline.Task);

                    await WriteMessageAsync(
                        secondServer,
                        CreateMessage(32));

                    StatusWireMessage second =
                        await AwaitWithDeadlockGuard(secondStatus.Task);

                    Assert.Equal(32, second.ConnectedAscomClientCount);
                    Assert.NotEqual(
                        (await firstStatus.Task).CapturedUtc,
                        second.CapturedUtc);
                }
            }
        }

        [Fact]
        public async Task DisposeWhileOffline_ReturnsPromptly()
        {
            var receiver =
                new CenterStatusReceiver(CreatePipeName());

            try
            {
                receiver.Start();
                await Task.Yield();

                var stopwatch = Stopwatch.StartNew();
                Task disposeTask = Task.Run(receiver.Dispose);

                await AwaitWithDeadlockGuard(disposeTask);
                stopwatch.Stop();

                Assert.True(
                    stopwatch.ElapsedMilliseconds <
                        DeadlockGuardMilliseconds);
            }
            finally
            {
                receiver.Dispose();
            }
        }

        [Fact]
        public async Task MalformedFrame_TransitionsOfflineWithoutCrashing()
        {
            string pipeName = CreatePipeName();
            var online = CreateSignal<bool>();
            var offline = CreateSignal<bool>();

            using (NamedPipeServerStream server = CreateServer(pipeName))
            using (var receiver = new CenterStatusReceiver(pipeName))
            {
                receiver.ConnectionChanged += connected =>
                {
                    if (connected)
                    {
                        online.TrySetResult(true);
                    }
                    else
                    {
                        offline.TrySetResult(true);
                    }
                };

                receiver.Start();

                await AwaitWithDeadlockGuard(
                    server.WaitForConnectionAsync());
                await AwaitWithDeadlockGuard(online.Task);

                byte[] invalidPayload =
                    Encoding.UTF8.GetBytes("{\"version\":1}");
                byte[] frame =
                    StatusWireCodec.FramePayload(invalidPayload);

                await server
                    .WriteAsync(frame, 0, frame.Length);
                await server.FlushAsync();

                await AwaitWithDeadlockGuard(offline.Task);
            }
        }

        [Fact]
        public async Task SubscriberFailure_DoesNotStopLaterDelivery()
        {
            string pipeName = CreatePipeName();
            var online = CreateSignal<bool>();
            var firstStatus = CreateSignal<StatusWireMessage>();
            var secondStatus = CreateSignal<StatusWireMessage>();

            using (NamedPipeServerStream server = CreateServer(pipeName))
            using (var receiver = new CenterStatusReceiver(pipeName))
            {
                receiver.ConnectionChanged += _ =>
                    throw new InvalidOperationException(
                        "Expected test subscriber failure.");
                receiver.ConnectionChanged += connected =>
                {
                    if (connected)
                    {
                        online.TrySetResult(true);
                    }
                };

                receiver.StatusReceived += _ =>
                    throw new InvalidOperationException(
                        "Expected test subscriber failure.");
                receiver.StatusReceived += message =>
                {
                    if (message.ConnectedAscomClientCount == 71)
                    {
                        firstStatus.TrySetResult(message);
                    }
                    else if (message.ConnectedAscomClientCount == 72)
                    {
                        secondStatus.TrySetResult(message);
                    }
                };

                receiver.Start();

                await AwaitWithDeadlockGuard(
                    server.WaitForConnectionAsync());
                await AwaitWithDeadlockGuard(online.Task);

                await WriteMessageAsync(server, CreateMessage(71));
                Assert.Equal(
                    71,
                    (await AwaitWithDeadlockGuard(firstStatus.Task))
                        .ConnectedAscomClientCount);

                await WriteMessageAsync(server, CreateMessage(72));
                Assert.Equal(
                    72,
                    (await AwaitWithDeadlockGuard(secondStatus.Task))
                        .ConnectedAscomClientCount);
            }
        }

        [Fact]
        public async Task StartAndDispose_AreIdempotent()
        {
            string pipeName = CreatePipeName();
            var online = CreateSignal<bool>();
            int onlineCount = 0;

            using (NamedPipeServerStream server = CreateServer(pipeName))
            {
                var receiver = new CenterStatusReceiver(pipeName);

                try
                {
                    receiver.ConnectionChanged += connected =>
                    {
                        if (connected)
                        {
                            Interlocked.Increment(ref onlineCount);
                            online.TrySetResult(true);
                        }
                    };

                    receiver.Start();
                    receiver.Start();
                    receiver.Start();

                    await AwaitWithDeadlockGuard(
                        server.WaitForConnectionAsync());
                    await AwaitWithDeadlockGuard(online.Task);

                    Assert.Equal(1, Volatile.Read(ref onlineCount));

                    receiver.Dispose();
                    receiver.Dispose();
                    receiver.Start();
                }
                finally
                {
                    receiver.Dispose();
                }
            }
        }

        private static NamedPipeServerStream CreateServer(
            string pipeName)
        {
            return new NamedPipeServerStream(
                pipeName,
                PipeDirection.Out,
                1,
                PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous);
        }

        private static StatusWireMessage CreateMessage(int marker)
        {
            return new StatusWireMessage(
                StatusWireProtocol.ProtocolVersion,
                StatusWireProtocol.StatusKind,
                new DateTime(
                        2026,
                        1,
                        1,
                        0,
                        0,
                        0,
                        DateTimeKind.Utc)
                    .AddSeconds(marker)
                    .ToString("O", CultureInfo.InvariantCulture),
                marker,
                "COM" + marker.ToString(CultureInfo.InvariantCulture),
                true,
                StatusWireProtocol.GotoIdle,
                StatusWireProtocol.MoveAxisIdle,
                false);
        }

        private static async Task WriteMessageAsync(
            NamedPipeServerStream server,
            StatusWireMessage message)
        {
            byte[] payload =
                StatusWireCodec.SerializeStatus(message);
            byte[] frame = StatusWireCodec.FramePayload(payload);

            await server
                .WriteAsync(frame, 0, frame.Length)
                .ConfigureAwait(false);
            await server.FlushAsync().ConfigureAwait(false);
        }

        private static string CreatePipeName()
        {
            return
                "MTS3_ASCOM_CENTER_RECEIVER_TEST_" +
                Guid.NewGuid().ToString("N");
        }

        private static TaskCompletionSource<T> CreateSignal<T>()
        {
            return new TaskCompletionSource<T>(
                TaskCreationOptions.RunContinuationsAsynchronously);
        }

        private static async Task AwaitWithDeadlockGuard(Task task)
        {
            Task completed = await Task.WhenAny(
                    task,
                    Task.Delay(DeadlockGuardMilliseconds))
                .ConfigureAwait(false);

            Assert.Same(task, completed);
            await task.ConfigureAwait(false);
        }

        private static async Task<T> AwaitWithDeadlockGuard<T>(
            Task<T> task)
        {
            Task completed = await Task.WhenAny(
                    task,
                    Task.Delay(DeadlockGuardMilliseconds))
                .ConfigureAwait(false);

            Assert.Same(task, completed);
            return await task.ConfigureAwait(false);
        }
    }
}
