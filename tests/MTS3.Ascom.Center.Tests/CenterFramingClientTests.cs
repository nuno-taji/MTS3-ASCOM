using System;
using System.IO.Pipes;
using System.Threading;
using System.Threading.Tasks;
using MTS3.Ascom.Center;
using MTS3.Core.FramingProtocol;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class CenterFramingClientTests
    {
        private const int DeadlockGuardMilliseconds = 10000;

        [Fact]
        public async Task
            SpecifiedWireDirectionAndFineSpeed_AreSerializedIntoStart()
        {
            System.Reflection.MethodInfo method =
                Assert.IsAssignableFrom<System.Reflection.MethodInfo>(
                    typeof(CenterFramingClient).GetMethod(
                        "TryStartSessionAsync",
                        System.Reflection.BindingFlags.Instance |
                        System.Reflection.BindingFlags.Public |
                        System.Reflection.BindingFlags.NonPublic,
                        null,
                        new[]
                        {
                            typeof(string),
                            typeof(string),
                            typeof(string),
                            typeof(CancellationToken)
                        },
                        null));

            string pipeName =
                CreatePipeName();

            using (NamedPipeServerStream server =
                CreateServer(pipeName))
            {
                Task<CapturedSession> serverTask =
                    ServeAcceptedSessionAsync(
                        server);

                using (var client =
                    new CenterFramingClient(
                        pipeName))
                {
                    object? invocationResult =
                        method.Invoke(
                            client,
                            new object[]
                            {
                                FramingWireProtocol.AxisSecondary,
                                FramingWireProtocol.DirectionNegative,
                                FramingWireProtocol.SpeedFine,
                                CancellationToken.None
                            });

                    Task<bool> startTask =
                        Assert.IsAssignableFrom<Task<bool>>(
                            invocationResult);

                    bool started =
                        await AwaitWithDeadlockGuard(
                            startTask);

                    Assert.True(
                        started);

                    bool heartbeatSent =
                        await AwaitWithDeadlockGuard(
                            client.TrySendHeartbeatAsync(
                                CancellationToken.None));

                    Assert.True(
                        heartbeatSent);

                    bool stopped =
                        await AwaitWithDeadlockGuard(
                            client.TryStopSessionAsync(
                                CancellationToken.None));

                    Assert.True(
                        stopped);
                }

                CapturedSession captured =
                    await AwaitWithDeadlockGuard(
                        serverTask);

                Assert.Equal(
                    FramingWireProtocol.AxisSecondary,
                    captured.Start.Axis);

                Assert.Equal(
                    FramingWireProtocol.DirectionNegative,
                    captured.Start.Direction);

                Assert.Equal(
                    FramingWireProtocol.SpeedFine,
                    captured.Start.Speed);
            }
        }

        [Fact]
        public async Task
            AcceptedSession_UsesOnePersistentConnectionAndOneSessionId()
        {
            string pipeName = CreatePipeName();

            using (NamedPipeServerStream server =
                CreateServer(pipeName))
            {
                Task<CapturedSession> serverTask =
                    ServeAcceptedSessionAsync(server);

                using (var client =
                    new CenterFramingClient(pipeName))
                {
                    bool started =
                        await AwaitWithDeadlockGuard(
                            client.TryStartSessionAsync(
                                CancellationToken.None));

                    Assert.True(started);

                    bool heartbeatSent =
                        await AwaitWithDeadlockGuard(
                            client.TrySendHeartbeatAsync(
                                CancellationToken.None));

                    Assert.True(heartbeatSent);

                    bool stopped =
                        await AwaitWithDeadlockGuard(
                            client.TryStopSessionAsync(
                                CancellationToken.None));

                    Assert.True(stopped);
                }

                CapturedSession captured =
                    await AwaitWithDeadlockGuard(serverTask);

                Assert.Equal(
                    FramingWireProtocol.StartKind,
                    captured.Start.Kind);

                Assert.Equal(
                    FramingWireProtocol.AxisPrimary,
                    captured.Start.Axis);

                Assert.Equal(
                    FramingWireProtocol.DirectionPositive,
                    captured.Start.Direction);

                Assert.Equal(
                    FramingWireProtocol.SpeedFast,
                    captured.Start.Speed);

                Assert.Equal(
                    FramingWireProtocol.HeartbeatKind,
                    captured.Heartbeat.Kind);

                Assert.Equal(
                    FramingWireProtocol.StopKind,
                    captured.Stop.Kind);

                Assert.Equal(
                    captured.Start.FramingSessionId,
                    captured.Heartbeat.FramingSessionId);

                Assert.Equal(
                    captured.Start.FramingSessionId,
                    captured.Stop.FramingSessionId);

                Assert.True(
                    Guid.TryParseExact(
                        captured.Start.FramingSessionId,
                        "D",
                        out Guid parsedSessionId));

                Assert.NotEqual(
                    Guid.Empty,
                    parsedSessionId);
            }
        }

        [Fact]
        public async Task
            DisposeDuringPendingStart_DoesNotAllowStartToSucceed()
        {
            string pipeName = CreatePipeName();

            var startReceived =
                new TaskCompletionSource<FramingStartWireMessage>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            var releaseStartResult =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            using (NamedPipeServerStream server =
                CreateServer(pipeName))
            {
                Task serverTask =
                    Task.Run(
                        async () =>
                        {
                            await server
                                .WaitForConnectionAsync()
                                .ConfigureAwait(false);

                            byte[] payload =
                                await FramingWireCodec
                                    .ReadPayloadFrameAsync(
                                        server,
                                        CancellationToken.None)
                                    .ConfigureAwait(false);

                            FramingStartWireMessage start =
                                FramingWireCodec.DeserializeStart(
                                    payload);

                            startReceived.TrySetResult(
                                start);

                            await releaseStartResult
                                .Task
                                .ConfigureAwait(false);

                            try
                            {
                                await WritePayloadAsync(
                                        server,
                                        FramingWireCodec.SerializeStartResult(
                                            new FramingStartResultWireMessage(
                                                FramingWireProtocol.ProtocolVersion,
                                                FramingWireProtocol.StartResultKind,
                                                start.FramingSessionId,
                                                true)))
                                    .ConfigureAwait(false);
                            }
                            catch (System.IO.IOException)
                            {
                                // A correct client may already have
                                // closed the pending connection.
                            }
                        });

                var client =
                    new CenterFramingClient(
                        pipeName);

                try
                {
                    Task<bool> startTask =
                        client.TryStartSessionAsync(
                            CancellationToken.None);

                    await AwaitWithDeadlockGuard(
                        startReceived.Task);

                    client.Dispose();

                    releaseStartResult.TrySetResult(
                        true);

                    await AwaitWithDeadlockGuard(
                        serverTask);

                    bool startSucceeded =
                        false;

                    try
                    {
                        startSucceeded =
                            await AwaitWithDeadlockGuard(
                                startTask);
                    }
                    catch (ObjectDisposedException)
                    {
                        // Acceptable terminal teardown outcome.
                    }
                    catch (System.IO.IOException)
                    {
                        // Acceptable pipe-close outcome.
                    }
                    catch (OperationCanceledException)
                    {
                        // Acceptable terminal teardown outcome.
                    }

                    Assert.False(
                        startSucceeded);
                }
                finally
                {
                    client.Dispose();

                    releaseStartResult.TrySetResult(
                        true);
                }
            }
        }
        [Fact]
        public async Task
            HeartbeatAfterStopBegins_IsRejectedLocally()
        {
            string pipeName = CreatePipeName();

            var stopReceived =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            var releaseStopResult =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            using (NamedPipeServerStream server =
                CreateServer(pipeName))
            {
                Task serverTask =
                    ServeStopWithDelayedResultAsync(
                        server,
                        stopReceived,
                        releaseStopResult);

                using (var client =
                    new CenterFramingClient(pipeName))
                {
                    bool started =
                        await AwaitWithDeadlockGuard(
                            client.TryStartSessionAsync(
                                CancellationToken.None));

                    Assert.True(
                        started);

                    Task<bool> stopTask =
                        client.TryStopSessionAsync(
                            CancellationToken.None);

                    await AwaitWithDeadlockGuard(
                        stopReceived.Task);

                    Task<bool> heartbeatTask =
                        client.TrySendHeartbeatAsync(
                            CancellationToken.None);

                    bool heartbeatCompletedLocally =
                        heartbeatTask.IsCompleted;

                    releaseStopResult.TrySetResult(
                        true);

                    bool stopped =
                        await AwaitWithDeadlockGuard(
                            stopTask);

                    bool heartbeatSent =
                        false;

                    try
                    {
                        heartbeatSent =
                            await AwaitWithDeadlockGuard(
                                heartbeatTask);
                    }
                    catch (ObjectDisposedException)
                    {
                        // Current unsafe implementation may lose
                        // the race against STOP connection cleanup.
                    }
                    catch (System.IO.IOException)
                    {
                        // Current unsafe implementation may lose
                        // the race against STOP connection cleanup.
                    }
                    catch (OperationCanceledException)
                    {
                        // .NET Framework Named Pipe async write may
                        // surface connection teardown this way.
                    }

                    await AwaitWithDeadlockGuard(
                        serverTask);

                    Assert.True(
                        heartbeatCompletedLocally);

                    Assert.False(
                        heartbeatSent);

                    Assert.True(
                        stopped);
                }
            }
        }

        [Fact]
        public async Task
            IdleSession_HeartbeatAndStopReturnFalse()
        {
            using (var client =
                new CenterFramingClient(
                    CreatePipeName()))
            {
                bool heartbeat =
                    await client.TrySendHeartbeatAsync(
                        CancellationToken.None);

                bool stop =
                    await client.TryStopSessionAsync(
                        CancellationToken.None);

                Assert.False(
                    heartbeat);

                Assert.False(
                    stop);
            }
        }

        [Fact]
        public async Task
            RejectedStart_DoesNotCreateActiveSession()
        {
            string pipeName = CreatePipeName();

            using (NamedPipeServerStream server =
                CreateServer(pipeName))
            using (var client =
                new CenterFramingClient(pipeName))
            {
                Task serverTask =
                    ServeRejectedStartAsync(
                        server);

                bool started =
                    await AwaitWithDeadlockGuard(
                        client.TryStartSessionAsync(
                            CancellationToken.None));

                await AwaitWithDeadlockGuard(
                    serverTask);

                bool heartbeat =
                    await client.TrySendHeartbeatAsync(
                        CancellationToken.None);

                bool stop =
                    await client.TryStopSessionAsync(
                        CancellationToken.None);

                Assert.False(
                    started);

                Assert.False(
                    heartbeat);

                Assert.False(
                    stop);
            }
        }

        [Fact]
        public async Task
            MismatchedStartResultSession_IsProtocolFailure()
        {
            string pipeName = CreatePipeName();

            using (NamedPipeServerStream server =
                CreateServer(pipeName))
            using (var client =
                new CenterFramingClient(pipeName))
            {
                Task serverTask =
                    ServeMismatchedStartResultAsync(
                        server);

                await Assert.ThrowsAsync<System.IO.InvalidDataException>(
                    async () =>
                    {
                        await client.TryStartSessionAsync(
                            CancellationToken.None);
                    });

                await AwaitWithDeadlockGuard(
                    serverTask);

                bool heartbeat =
                    await client.TrySendHeartbeatAsync(
                        CancellationToken.None);

                bool stop =
                    await client.TryStopSessionAsync(
                        CancellationToken.None);

                Assert.False(
                    heartbeat);

                Assert.False(
                    stop);
            }
        }

        [Fact]
        public async Task
            MismatchedStopResultSession_IsProtocolFailureAndClosesSession()
        {
            string pipeName = CreatePipeName();

            using (NamedPipeServerStream server =
                CreateServer(pipeName))
            using (var client =
                new CenterFramingClient(pipeName))
            {
                Task serverTask =
                    ServeAcceptedStartThenMismatchedStopResultAsync(
                        server);

                bool started =
                    await AwaitWithDeadlockGuard(
                        client.TryStartSessionAsync(
                            CancellationToken.None));

                Assert.True(
                    started);

                await Assert.ThrowsAsync<System.IO.InvalidDataException>(
                    async () =>
                    {
                        await client.TryStopSessionAsync(
                            CancellationToken.None);
                    });

                await AwaitWithDeadlockGuard(
                    serverTask);

                bool heartbeat =
                    await client.TrySendHeartbeatAsync(
                        CancellationToken.None);

                bool secondStop =
                    await client.TryStopSessionAsync(
                        CancellationToken.None);

                Assert.False(
                    heartbeat);

                Assert.False(
                    secondStop);
            }
        }

        private static async Task
            ServeRejectedStartAsync(
                NamedPipeServerStream server)
        {
            await server
                .WaitForConnectionAsync()
                .ConfigureAwait(false);

            byte[] payload =
                await FramingWireCodec
                    .ReadPayloadFrameAsync(
                        server,
                        CancellationToken.None)
                    .ConfigureAwait(false);

            FramingStartWireMessage start =
                FramingWireCodec.DeserializeStart(
                    payload);

            await WritePayloadAsync(
                    server,
                    FramingWireCodec.SerializeStartResult(
                        new FramingStartResultWireMessage(
                            FramingWireProtocol.ProtocolVersion,
                            FramingWireProtocol.StartResultKind,
                            start.FramingSessionId,
                            false)))
                .ConfigureAwait(false);
        }

        private static async Task
            ServeMismatchedStartResultAsync(
                NamedPipeServerStream server)
        {
            await server
                .WaitForConnectionAsync()
                .ConfigureAwait(false);

            byte[] payload =
                await FramingWireCodec
                    .ReadPayloadFrameAsync(
                        server,
                        CancellationToken.None)
                    .ConfigureAwait(false);

            FramingWireCodec.DeserializeStart(
                payload);

            string wrongSessionId =
                Guid.NewGuid().ToString("D");

            await WritePayloadAsync(
                    server,
                    FramingWireCodec.SerializeStartResult(
                        new FramingStartResultWireMessage(
                            FramingWireProtocol.ProtocolVersion,
                            FramingWireProtocol.StartResultKind,
                            wrongSessionId,
                            true)))
                .ConfigureAwait(false);
        }

        private static async Task
            ServeAcceptedStartThenMismatchedStopResultAsync(
                NamedPipeServerStream server)
        {
            await server
                .WaitForConnectionAsync()
                .ConfigureAwait(false);

            byte[] startPayload =
                await FramingWireCodec
                    .ReadPayloadFrameAsync(
                        server,
                        CancellationToken.None)
                    .ConfigureAwait(false);

            FramingStartWireMessage start =
                FramingWireCodec.DeserializeStart(
                    startPayload);

            await WritePayloadAsync(
                    server,
                    FramingWireCodec.SerializeStartResult(
                        new FramingStartResultWireMessage(
                            FramingWireProtocol.ProtocolVersion,
                            FramingWireProtocol.StartResultKind,
                            start.FramingSessionId,
                            true)))
                .ConfigureAwait(false);

            byte[] stopPayload =
                await FramingWireCodec
                    .ReadPayloadFrameAsync(
                        server,
                        CancellationToken.None)
                    .ConfigureAwait(false);

            FramingWireCodec.DeserializeStop(
                stopPayload);

            string wrongSessionId =
                Guid.NewGuid().ToString("D");

            await WritePayloadAsync(
                    server,
                    FramingWireCodec.SerializeStopResult(
                        new FramingStopResultWireMessage(
                            FramingWireProtocol.ProtocolVersion,
                            FramingWireProtocol.StopResultKind,
                            wrongSessionId,
                            true)))
                .ConfigureAwait(false);
        }
        [Fact]
        public async Task
            SequentialAcceptedSessions_UseFreshConnectionAndFreshSessionId()
        {
            string pipeName = CreatePipeName();

            using (var client =
                new CenterFramingClient(pipeName))
            {
                string firstSessionId;

                using (NamedPipeServerStream firstServer =
                    CreateServer(pipeName))
                {
                    Task<string> firstServerTask =
                        ServeAcceptedStartStopAndCaptureSessionAsync(
                            firstServer);

                    bool firstStarted =
                        await AwaitWithDeadlockGuard(
                            client.TryStartSessionAsync(
                                CancellationToken.None));

                    Assert.True(
                        firstStarted);

                    bool firstStopped =
                        await AwaitWithDeadlockGuard(
                            client.TryStopSessionAsync(
                                CancellationToken.None));

                    Assert.True(
                        firstStopped);

                    firstSessionId =
                        await AwaitWithDeadlockGuard(
                            firstServerTask);
                }

                string secondSessionId;

                using (NamedPipeServerStream secondServer =
                    CreateServer(pipeName))
                {
                    Task<string> secondServerTask =
                        ServeAcceptedStartStopAndCaptureSessionAsync(
                            secondServer);

                    bool secondStarted =
                        await AwaitWithDeadlockGuard(
                            client.TryStartSessionAsync(
                                CancellationToken.None));

                    Assert.True(
                        secondStarted);

                    bool secondStopped =
                        await AwaitWithDeadlockGuard(
                            client.TryStopSessionAsync(
                                CancellationToken.None));

                    Assert.True(
                        secondStopped);

                    secondSessionId =
                        await AwaitWithDeadlockGuard(
                            secondServerTask);
                }

                Assert.True(
                    Guid.TryParseExact(
                        firstSessionId,
                        "D",
                        out Guid firstGuid));

                Assert.True(
                    Guid.TryParseExact(
                        secondSessionId,
                        "D",
                        out Guid secondGuid));

                Assert.NotEqual(
                    Guid.Empty,
                    firstGuid);

                Assert.NotEqual(
                    Guid.Empty,
                    secondGuid);

                Assert.NotEqual(
                    firstGuid,
                    secondGuid);
            }
        }

        [Fact]
        public async Task
            Dispose_IsIdempotentAndPreventsLaterStart()
        {
            var client =
                new CenterFramingClient(
                    CreatePipeName());

            client.Dispose();
            client.Dispose();
            client.Dispose();

            await Assert.ThrowsAsync<ObjectDisposedException>(
                async () =>
                {
                    await client.TryStartSessionAsync(
                        CancellationToken.None);
                });
        }

        private static async Task<string>
            ServeAcceptedStartStopAndCaptureSessionAsync(
                NamedPipeServerStream server)
        {
            await server
                .WaitForConnectionAsync()
                .ConfigureAwait(false);

            byte[] startPayload =
                await FramingWireCodec
                    .ReadPayloadFrameAsync(
                        server,
                        CancellationToken.None)
                    .ConfigureAwait(false);

            FramingStartWireMessage start =
                FramingWireCodec.DeserializeStart(
                    startPayload);

            await WritePayloadAsync(
                    server,
                    FramingWireCodec.SerializeStartResult(
                        new FramingStartResultWireMessage(
                            FramingWireProtocol.ProtocolVersion,
                            FramingWireProtocol.StartResultKind,
                            start.FramingSessionId,
                            true)))
                .ConfigureAwait(false);

            byte[] stopPayload =
                await FramingWireCodec
                    .ReadPayloadFrameAsync(
                        server,
                        CancellationToken.None)
                    .ConfigureAwait(false);

            FramingStopWireMessage stop =
                FramingWireCodec.DeserializeStop(
                    stopPayload);

            Assert.Equal(
                start.FramingSessionId,
                stop.FramingSessionId);

            await WritePayloadAsync(
                    server,
                    FramingWireCodec.SerializeStopResult(
                        new FramingStopResultWireMessage(
                            FramingWireProtocol.ProtocolVersion,
                            FramingWireProtocol.StopResultKind,
                            stop.FramingSessionId,
                            true)))
                .ConfigureAwait(false);

            return start.FramingSessionId;
        }
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task
            StartResultVersionOrKindMismatch_IsProtocolFailure(
                bool mismatchVersion)
        {
            string pipeName = CreatePipeName();

            using (NamedPipeServerStream server =
                CreateServer(pipeName))
            using (var client =
                new CenterFramingClient(pipeName))
            {
                Task serverTask =
                    ServeStartResultWithProtocolMismatchAsync(
                        server,
                        mismatchVersion);

                await Assert.ThrowsAsync<System.IO.InvalidDataException>(
                    async () =>
                    {
                        await AwaitWithDeadlockGuard(
                            client.TryStartSessionAsync(
                                CancellationToken.None));
                    });

                await AwaitWithDeadlockGuard(
                    serverTask);

                bool heartbeat =
                    await client.TrySendHeartbeatAsync(
                        CancellationToken.None);

                bool stop =
                    await client.TryStopSessionAsync(
                        CancellationToken.None);

                Assert.False(
                    heartbeat);

                Assert.False(
                    stop);
            }
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task
            StopResultVersionOrKindMismatch_IsProtocolFailureAndClosesSession(
                bool mismatchVersion)
        {
            string pipeName = CreatePipeName();

            using (NamedPipeServerStream server =
                CreateServer(pipeName))
            using (var client =
                new CenterFramingClient(pipeName))
            {
                Task serverTask =
                    ServeStopResultWithProtocolMismatchAsync(
                        server,
                        mismatchVersion);

                bool started =
                    await AwaitWithDeadlockGuard(
                        client.TryStartSessionAsync(
                            CancellationToken.None));

                Assert.True(
                    started);

                await Assert.ThrowsAsync<System.IO.InvalidDataException>(
                    async () =>
                    {
                        await AwaitWithDeadlockGuard(
                            client.TryStopSessionAsync(
                                CancellationToken.None));
                    });

                await AwaitWithDeadlockGuard(
                    serverTask);

                bool heartbeat =
                    await client.TrySendHeartbeatAsync(
                        CancellationToken.None);

                bool secondStop =
                    await client.TryStopSessionAsync(
                        CancellationToken.None);

                Assert.False(
                    heartbeat);

                Assert.False(
                    secondStop);
            }
        }

        private static async Task
            ServeStartResultWithProtocolMismatchAsync(
                NamedPipeServerStream server,
                bool mismatchVersion)
        {
            await server
                .WaitForConnectionAsync()
                .ConfigureAwait(false);

            byte[] payload =
                await FramingWireCodec
                    .ReadPayloadFrameAsync(
                        server,
                        CancellationToken.None)
                    .ConfigureAwait(false);

            FramingStartWireMessage start =
                FramingWireCodec.DeserializeStart(
                    payload);

            byte[] validPayload =
                FramingWireCodec.SerializeStartResult(
                    new FramingStartResultWireMessage(
                        FramingWireProtocol.ProtocolVersion,
                        FramingWireProtocol.StartResultKind,
                        start.FramingSessionId,
                        true));

            byte[] malformedPayload =
                CorruptResultIdentityPayload(
                    validPayload,
                    mismatchVersion,
                    FramingWireProtocol.StartResultKind);

            await WritePayloadAsync(
                    server,
                    malformedPayload)
                .ConfigureAwait(false);
        }

        private static async Task
            ServeStopResultWithProtocolMismatchAsync(
                NamedPipeServerStream server,
                bool mismatchVersion)
        {
            await server
                .WaitForConnectionAsync()
                .ConfigureAwait(false);

            byte[] startPayload =
                await FramingWireCodec
                    .ReadPayloadFrameAsync(
                        server,
                        CancellationToken.None)
                    .ConfigureAwait(false);

            FramingStartWireMessage start =
                FramingWireCodec.DeserializeStart(
                    startPayload);

            await WritePayloadAsync(
                    server,
                    FramingWireCodec.SerializeStartResult(
                        new FramingStartResultWireMessage(
                            FramingWireProtocol.ProtocolVersion,
                            FramingWireProtocol.StartResultKind,
                            start.FramingSessionId,
                            true)))
                .ConfigureAwait(false);

            byte[] stopPayload =
                await FramingWireCodec
                    .ReadPayloadFrameAsync(
                        server,
                        CancellationToken.None)
                    .ConfigureAwait(false);

            FramingStopWireMessage stop =
                FramingWireCodec.DeserializeStop(
                    stopPayload);

            byte[] validPayload =
                FramingWireCodec.SerializeStopResult(
                    new FramingStopResultWireMessage(
                        FramingWireProtocol.ProtocolVersion,
                        FramingWireProtocol.StopResultKind,
                        stop.FramingSessionId,
                        true));

            byte[] malformedPayload =
                CorruptResultIdentityPayload(
                    validPayload,
                    mismatchVersion,
                    FramingWireProtocol.StopResultKind);

            await WritePayloadAsync(
                    server,
                    malformedPayload)
                .ConfigureAwait(false);
        }
        private static byte[]
            CorruptResultIdentityPayload(
                byte[] validPayload,
                bool mismatchVersion,
                string validKind)
        {
            string json =
                System.Text.Encoding.UTF8.GetString(
                    validPayload);

            string expectedToken;
            string replacementToken;

            if (mismatchVersion)
            {
                expectedToken =
                    "\"version\":" +
                    FramingWireProtocol.ProtocolVersion
                        .ToString(
                            System.Globalization.CultureInfo.InvariantCulture);

                replacementToken =
                    "\"version\":" +
                    (FramingWireProtocol.ProtocolVersion + 1)
                        .ToString(
                            System.Globalization.CultureInfo.InvariantCulture);
            }
            else
            {
                expectedToken =
                    "\"kind\":\"" +
                    validKind +
                    "\"";

                replacementToken =
                    "\"kind\":\"" +
                    validKind +
                    ".Unexpected\"";
            }

            int first =
                json.IndexOf(
                    expectedToken,
                    StringComparison.Ordinal);

            Assert.True(
                first >= 0);

            int last =
                json.LastIndexOf(
                    expectedToken,
                    StringComparison.Ordinal);

            Assert.Equal(
                first,
                last);

            string malformedJson =
                json.Substring(0, first) +
                replacementToken +
                json.Substring(
                    first + expectedToken.Length);

            return
                System.Text.Encoding.UTF8.GetBytes(
                    malformedJson);
        }
        [Fact]
        public async Task
            CancellationDuringPendingStart_TerminatesWithoutActiveSession()
        {
            string pipeName = CreatePipeName();

            using (NamedPipeServerStream server =
                CreateServer(pipeName))
            using (var cancellation =
                new CancellationTokenSource())
            using (var client =
                new CenterFramingClient(pipeName))
            {
                Task serverConnected =
                    server.WaitForConnectionAsync();

                Task<bool> startTask =
                    client.TryStartSessionAsync(
                        cancellation.Token);

                await AwaitWithDeadlockGuard(
                    serverConnected);

                byte[] startPayload =
                    await AwaitWithDeadlockGuard(
                        FramingWireCodec.ReadPayloadFrameAsync(
                            server,
                            CancellationToken.None));

                FramingStartWireMessage start =
                    FramingWireCodec.DeserializeStart(
                        startPayload);

                Assert.False(
                    string.IsNullOrWhiteSpace(
                        start.FramingSessionId));

                cancellation.Cancel();

                bool startSucceeded =
                    false;

                try
                {
                    startSucceeded =
                        await AwaitWithDeadlockGuard(
                            startTask);
                }
                catch (OperationCanceledException)
                {
                    // Expected cancellation outcome.
                }
                catch (ObjectDisposedException)
                {
                    // Closing the pending pipe is a safe cancellation outcome.
                }
                catch (System.IO.IOException)
                {
                    // Pipe teardown may surface as an I/O failure.
                }

                Assert.False(
                    startSucceeded);

                bool heartbeat =
                    await client.TrySendHeartbeatAsync(
                        CancellationToken.None);

                bool stop =
                    await client.TryStopSessionAsync(
                        CancellationToken.None);

                Assert.False(
                    heartbeat);

                Assert.False(
                    stop);
            }
        }
        private static async Task
            ServeStopWithDelayedResultAsync(
                NamedPipeServerStream server,
                TaskCompletionSource<bool> stopReceived,
                TaskCompletionSource<bool> releaseStopResult)
        {
            await server
                .WaitForConnectionAsync()
                .ConfigureAwait(false);

            byte[] startPayload =
                await FramingWireCodec
                    .ReadPayloadFrameAsync(
                        server,
                        CancellationToken.None)
                    .ConfigureAwait(false);

            FramingStartWireMessage start =
                FramingWireCodec.DeserializeStart(
                    startPayload);

            await WritePayloadAsync(
                    server,
                    FramingWireCodec.SerializeStartResult(
                        new FramingStartResultWireMessage(
                            FramingWireProtocol.ProtocolVersion,
                            FramingWireProtocol.StartResultKind,
                            start.FramingSessionId,
                            true)))
                .ConfigureAwait(false);

            byte[] stopPayload =
                await FramingWireCodec
                    .ReadPayloadFrameAsync(
                        server,
                        CancellationToken.None)
                    .ConfigureAwait(false);

            FramingStopWireMessage stop =
                FramingWireCodec.DeserializeStop(
                    stopPayload);

            Assert.Equal(
                start.FramingSessionId,
                stop.FramingSessionId);

            stopReceived.TrySetResult(
                true);

            await releaseStopResult
                .Task
                .ConfigureAwait(false);

            await WritePayloadAsync(
                    server,
                    FramingWireCodec.SerializeStopResult(
                        new FramingStopResultWireMessage(
                            FramingWireProtocol.ProtocolVersion,
                            FramingWireProtocol.StopResultKind,
                            stop.FramingSessionId,
                            true)))
                .ConfigureAwait(false);
        }
        private static async Task<CapturedSession>
            ServeAcceptedSessionAsync(
                NamedPipeServerStream server)
        {
            await server
                .WaitForConnectionAsync()
                .ConfigureAwait(false);

            byte[] startPayload =
                await FramingWireCodec
                    .ReadPayloadFrameAsync(
                        server,
                        CancellationToken.None)
                    .ConfigureAwait(false);

            FramingStartWireMessage start =
                FramingWireCodec.DeserializeStart(
                    startPayload);

            await WritePayloadAsync(
                    server,
                    FramingWireCodec.SerializeStartResult(
                        new FramingStartResultWireMessage(
                            FramingWireProtocol.ProtocolVersion,
                            FramingWireProtocol.StartResultKind,
                            start.FramingSessionId,
                            true)))
                .ConfigureAwait(false);

            byte[] heartbeatPayload =
                await FramingWireCodec
                    .ReadPayloadFrameAsync(
                        server,
                        CancellationToken.None)
                    .ConfigureAwait(false);

            FramingHeartbeatWireMessage heartbeat =
                FramingWireCodec.DeserializeHeartbeat(
                    heartbeatPayload);

            // Heartbeat intentionally has no response.
            // The next frame on this same connection must be STOP.
            byte[] stopPayload =
                await FramingWireCodec
                    .ReadPayloadFrameAsync(
                        server,
                        CancellationToken.None)
                    .ConfigureAwait(false);

            FramingStopWireMessage stop =
                FramingWireCodec.DeserializeStop(
                    stopPayload);

            await WritePayloadAsync(
                    server,
                    FramingWireCodec.SerializeStopResult(
                        new FramingStopResultWireMessage(
                            FramingWireProtocol.ProtocolVersion,
                            FramingWireProtocol.StopResultKind,
                            stop.FramingSessionId,
                            true)))
                .ConfigureAwait(false);

            return new CapturedSession(
                start,
                heartbeat,
                stop);
        }

        private static async Task WritePayloadAsync(
            NamedPipeServerStream server,
            byte[] payload)
        {
            byte[] frame =
                FramingWireCodec.FramePayload(
                    payload);

            await server
                .WriteAsync(
                    frame,
                    0,
                    frame.Length)
                .ConfigureAwait(false);

            await server
                .FlushAsync()
                .ConfigureAwait(false);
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

        private static string CreatePipeName()
        {
            return
                "MTS3_ASCOM_CENTER_FRAMING_TEST_" +
                Guid.NewGuid().ToString("N");
        }

        private static async Task
            AwaitWithDeadlockGuard(
                Task task)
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

            await task.ConfigureAwait(false);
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
                await task.ConfigureAwait(false);
        }

        private sealed class CapturedSession
        {
            internal CapturedSession(
                FramingStartWireMessage start,
                FramingHeartbeatWireMessage heartbeat,
                FramingStopWireMessage stop)
            {
                Start = start;
                Heartbeat = heartbeat;
                Stop = stop;
            }

            internal FramingStartWireMessage Start { get; }

            internal FramingHeartbeatWireMessage Heartbeat { get; }

            internal FramingStopWireMessage Stop { get; }
        }
    }
}
