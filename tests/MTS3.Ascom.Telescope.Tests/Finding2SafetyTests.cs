using System;
using System.Linq;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using MTS3.Core.Protocol;
using MTS3.Core.Safety;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class Finding2SafetyTests
    {
        private const double CurrentRightAscension = 12.0;
        private const double CurrentDeclination = 10.0;
        private const double TargetRightAscension = 13.0;
        private const double TargetDeclination = 20.0;

        private const string GotoStartTimeoutPath = "GotoStartTimeout";
        private const string GotoTargetMismatchPath = "GotoTargetMismatch";
        private const string MoveAxisDirectionalRecoveryPath =
            "MoveAxisDirectionalRecovery";
        private const string MoveAxisStartTimeoutPath = "MoveAxisStartTimeout";

        [Fact]
        public void GotoStartTimeout_StopFails_RetainsStarting()
        {
            using (var context = new DriverTestContext())
            {
                DateTime nowUtc = DateTime.UtcNow;
                SeedGotoStarting(context.Scope, nowUtc);

                var stopFailure = new InvalidOperationException(
                    "scripted GOTO start-timeout stop failure");

                context.Fake.EnqueueException(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion,
                    stopFailure);

                Exception thrown = Record.Exception(() =>
                    context.Reflection
                        .InvokeUpdateSlewTrackingStateFromCoordinates(
                            CurrentRightAscension,
                            CurrentDeclination,
                            nowUtc));

                Assert.Same(stopFailure, thrown);
                Assert.Equal("Starting", context.Scope.SlewTrackingStateName);
                Assert.NotEqual("Stopping", context.Scope.SlewTrackingStateName);
                Assert.NotEqual("Idle", context.Scope.SlewTrackingStateName);
                Assert.Equal(
                    new[] { Lx200Commands.StopAllMotion },
                    context.Fake.Commands);
            }
        }

        [Fact]
        public void GotoTargetMismatch_StopFails_RetainsSettling()
        {
            using (var context = new DriverTestContext())
            {
                DateTime nowUtc = DateTime.UtcNow;
                SeedGotoSettling(context.Scope, nowUtc);

                var stopFailure = new InvalidOperationException(
                    "scripted GOTO target-mismatch stop failure");

                context.Fake.EnqueueException(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion,
                    stopFailure);

                Exception thrown = Record.Exception(() =>
                    context.Reflection
                        .InvokeUpdateSlewTrackingStateFromCoordinates(
                            CurrentRightAscension,
                            CurrentDeclination,
                            nowUtc));

                Assert.Same(stopFailure, thrown);
                Assert.Equal("Settling", context.Scope.SlewTrackingStateName);
                Assert.NotEqual("Stopping", context.Scope.SlewTrackingStateName);
                Assert.NotEqual("Idle", context.Scope.SlewTrackingStateName);
                Assert.Equal(
                    new[] { Lx200Commands.StopAllMotion },
                    context.Fake.Commands);
            }
        }

        [Fact]
        public void MoveAxisDirectionalStartFailure_StopFails_RetainsStateAndOwner()
        {
            using (var context = new DriverTestContext())
            {
                Guid ownerUniqueId = Guid.NewGuid();
                context.ConnectFake();

                var startFailure = new InvalidOperationException(
                    "scripted MoveAxis directional start failure");

                var stopFailure = new InvalidOperationException(
                    "scripted MoveAxis recovery stop failure");

                EnqueueMoveAxisStartPrefix(context.Fake);

                context.Fake.EnqueueException(
                    TransportOperationKind.Send,
                    Lx200Commands.MoveEast,
                    startFailure);

                context.Fake.EnqueueException(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion,
                    stopFailure);

                Exception thrown = Record.Exception(() =>
                    context.Reflection.InvokeMoveAxis(
                        ownerUniqueId,
                        "axisPrimary",
                        MoveAxisRatePolicy.SupportedRateDegreesPerSecond));

                Assert.Same(startFailure, thrown);
                Assert.Equal(
                    MoveAxisState.PrimaryPositive,
                    context.Scope.MoveAxisState);
                Assert.Equal(ownerUniqueId, context.Scope.MoveAxisOwnerUniqueId);
                Assert.NotEqual(
                    MoveAxisState.PrimaryStopping,
                    context.Scope.MoveAxisState);
                Assert.NotEqual(
                    MoveAxisState.SecondaryStopping,
                    context.Scope.MoveAxisState);
                Assert.Equal(
                    new[]
                    {
                        Lx200Commands.GetRightAscension,
                        Lx200Commands.GetDeclination,
                        Lx200Commands.SelectFindSpeed,
                        Lx200Commands.MoveEast,
                        Lx200Commands.StopAllMotion
                    },
                    context.Fake.Commands);
            }
        }

        [Fact]
        public void MoveAxisStartTimeout_StopFails_RetainsDirectionalState()
        {
            using (var context = new DriverTestContext())
            {
                DateTime nowUtc = DateTime.UtcNow;
                Guid ownerUniqueId = Guid.NewGuid();

                SeedMoveAxisActive(
                    context.Scope,
                    MoveAxisState.PrimaryNegative,
                    ownerUniqueId,
                    nowUtc);

                var stopFailure = new InvalidOperationException(
                    "scripted MoveAxis start-timeout stop failure");

                context.Fake.EnqueueException(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion,
                    stopFailure);

                Exception thrown = Record.Exception(() =>
                    context.Reflection
                        .InvokeUpdateMoveAxisStateFromCoordinates(
                            CurrentRightAscension,
                            CurrentDeclination,
                            nowUtc));

                Assert.Same(stopFailure, thrown);
                Assert.Equal(
                    MoveAxisState.PrimaryNegative,
                    context.Scope.MoveAxisState);
                Assert.Equal(ownerUniqueId, context.Scope.MoveAxisOwnerUniqueId);
                Assert.NotEqual(
                    MoveAxisState.PrimaryStopping,
                    context.Scope.MoveAxisState);
                Assert.NotEqual(
                    MoveAxisState.SecondaryStopping,
                    context.Scope.MoveAxisState);
                Assert.Equal(
                    new[] { Lx200Commands.StopAllMotion },
                    context.Fake.Commands);
            }
        }

        [Theory]
        [InlineData(GotoStartTimeoutPath)]
        [InlineData(GotoTargetMismatchPath)]
        [InlineData(MoveAxisDirectionalRecoveryPath)]
        [InlineData(MoveAxisStartTimeoutPath)]
        public void SafetyStopSucceeds_EntersExpectedStoppingState(
            string recoveryPath)
        {
            using (var context = new DriverTestContext())
            {
                DateTime nowUtc = DateTime.UtcNow;

                switch (recoveryPath)
                {
                    case GotoStartTimeoutPath:
                        SeedGotoStarting(context.Scope, nowUtc);
                        context.Fake.EnqueueResult(
                            TransportOperationKind.Send,
                            Lx200Commands.StopAllMotion);

                        AssertExpectedSafetyTimeoutException(
                            Record.Exception(() =>
                                context.Reflection
                                    .InvokeUpdateSlewTrackingStateFromCoordinates(
                                        CurrentRightAscension,
                                        CurrentDeclination,
                                        nowUtc)),
                            "MTS-3 accepted the GOTO start command, but the " +
                            "telescope did not begin moving within the allowed " +
                            "time. A stop-all-motion command was sent.");

                        AssertGotoStopping(context.Scope, nowUtc);
                        break;

                    case GotoTargetMismatchPath:
                        SeedGotoSettling(context.Scope, nowUtc);
                        context.Fake.EnqueueResult(
                            TransportOperationKind.Send,
                            Lx200Commands.StopAllMotion);

                        AssertExpectedSafetyTimeoutException(
                            Record.Exception(() =>
                                context.Reflection
                                    .InvokeUpdateSlewTrackingStateFromCoordinates(
                                        CurrentRightAscension,
                                        CurrentDeclination,
                                        nowUtc)),
                            "The telescope stopped moving before reaching the " +
                            "requested GOTO target. A stop-all-motion command " +
                            "was sent.");

                        AssertGotoStopping(context.Scope, nowUtc);
                        break;

                    case MoveAxisDirectionalRecoveryPath:
                        AssertDirectionalRecoveryStopSucceeds(
                            context,
                            nowUtc);
                        break;

                    case MoveAxisStartTimeoutPath:
                        Guid ownerUniqueId = Guid.NewGuid();
                        SeedMoveAxisActive(
                            context.Scope,
                            MoveAxisState.SecondaryNegative,
                            ownerUniqueId,
                            nowUtc);

                        context.Fake.EnqueueResult(
                            TransportOperationKind.Send,
                            Lx200Commands.StopAllMotion);

                        AssertExpectedSafetyTimeoutException(
                            Record.Exception(() =>
                                context.Reflection
                                    .InvokeUpdateMoveAxisStateFromCoordinates(
                                        CurrentRightAscension,
                                        CurrentDeclination,
                                        nowUtc)),
                            "The MoveAxis commands were sent to the MTS-3, but " +
                            "coordinate movement was not detected within the " +
                            "allowed time. A stop-all-motion command was sent.");

                        AssertMoveAxisStopping(
                            context.Scope,
                            MoveAxisState.SecondaryStopping,
                            nowUtc);
                        Assert.Equal(
                            ownerUniqueId,
                            context.Scope.MoveAxisOwnerUniqueId);
                        break;

                    default:
                        throw new InvalidOperationException(
                            $"Unknown Finding 2 recovery path: {recoveryPath}");
                }

                Assert.Equal(
                    1,
                    context.Fake.Commands.Count(command =>
                        command == Lx200Commands.StopAllMotion));
            }
        }

        [Fact]
        public void AbortSlew_AfterFailedSafetyStop_RetriesQ()
        {
            using (var context = new DriverTestContext())
            {
                DateTime nowUtc = DateTime.UtcNow;
                context.ConnectFake();
                SeedGotoStarting(context.Scope, nowUtc);

                var firstStopFailure = new InvalidOperationException(
                    "scripted first safety-stop failure");

                context.Fake.EnqueueException(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion,
                    firstStopFailure);

                Exception firstThrown = Record.Exception(() =>
                    context.Reflection
                        .InvokeUpdateSlewTrackingStateFromCoordinates(
                            CurrentRightAscension,
                            CurrentDeclination,
                            nowUtc));

                Assert.Same(firstStopFailure, firstThrown);
                Assert.Equal("Starting", context.Scope.SlewTrackingStateName);

                context.Fake.EnqueueResult(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion);

                context.Reflection.InvokeAbortSlew();

                Assert.Equal("Stopping", context.Scope.SlewTrackingStateName);
                Assert.Equal(
                    2,
                    context.Fake.Commands.Count(command =>
                        command == Lx200Commands.StopAllMotion));
                Assert.Collection(
                    context.Fake.Operations,
                    operation => AssertOperation(
                        operation,
                        TransportOperationKind.Connect,
                        null),
                    operation => AssertOperation(
                        operation,
                        TransportOperationKind.Send,
                        Lx200Commands.StopAllMotion),
                    operation => AssertOperation(
                        operation,
                        TransportOperationKind.Send,
                        Lx200Commands.StopAllMotion));
            }
        }

        [Fact]
        public void FinalDisconnect_AfterFailedSafetyStop_RetriesQBeforeDisconnect()
        {
            using (var context = new DriverTestContext())
            {
                DateTime nowUtc = DateTime.UtcNow;
                Guid uniqueId = Guid.NewGuid();

                context.ConnectFake();
                context.Scope.SeedUniqueIds(uniqueId);
                Assert.Equal(1, context.Scope.UniqueIdCount);
                SeedGotoStarting(context.Scope, nowUtc);

                var firstStopFailure = new InvalidOperationException(
                    "scripted pre-disconnect safety-stop failure");

                context.Fake.EnqueueException(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion,
                    firstStopFailure);

                Exception firstThrown = Record.Exception(() =>
                    context.Reflection
                        .InvokeUpdateSlewTrackingStateFromCoordinates(
                            CurrentRightAscension,
                            CurrentDeclination,
                            nowUtc));

                Assert.Same(firstStopFailure, firstThrown);
                Assert.Equal("Starting", context.Scope.SlewTrackingStateName);

                context.Fake.EnqueueResult(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion);

                context.Fake.EnqueueResult(
                    TransportOperationKind.Disconnect,
                    null);

                context.Reflection.InvokeFinalDisconnect(uniqueId);

                Assert.Equal(0, context.Scope.UniqueIdCount);
                Assert.Equal("Idle", context.Scope.SlewTrackingStateName);
                Assert.False(context.Fake.IsConnected);
                Assert.Equal(1, context.Fake.DisconnectCallCount);
                Assert.Equal(
                    2,
                    context.Fake.Commands.Count(command =>
                        command == Lx200Commands.StopAllMotion));
                Assert.Null(context.Scope.SerialTransport);
                Assert.Collection(
                    context.Fake.Operations,
                    operation => AssertOperation(
                        operation,
                        TransportOperationKind.Connect,
                        null),
                    operation => AssertOperation(
                        operation,
                        TransportOperationKind.Send,
                        Lx200Commands.StopAllMotion),
                    operation => AssertOperation(
                        operation,
                        TransportOperationKind.Send,
                        Lx200Commands.StopAllMotion),
                    operation => AssertOperation(
                        operation,
                        TransportOperationKind.Disconnect,
                        null));
            }
        }

        private static void SeedGotoStarting(
            TelescopeHardwareStateScope scope,
            DateTime nowUtc)
        {
            scope.WriteSlewTrackingState("Starting");
            scope.WriteHardwareField(
                TelescopeHardwareMembers.HasPreviousSlewCoordinates,
                true);
            scope.WriteHardwareField(
                TelescopeHardwareMembers.PreviousSlewRightAscension,
                CurrentRightAscension);
            scope.WriteHardwareField(
                TelescopeHardwareMembers.PreviousSlewDeclination,
                CurrentDeclination);
            scope.WriteHardwareField(
                TelescopeHardwareMembers.SlewStartedUtc,
                nowUtc - TimeSpan.FromMinutes(1.0));
        }

        private static void SeedGotoSettling(
            TelescopeHardwareStateScope scope,
            DateTime nowUtc)
        {
            scope.WriteSlewTrackingState("Settling");
            scope.WriteHardwareField(
                TelescopeHardwareMembers.HasPreviousSlewCoordinates,
                true);
            scope.WriteHardwareField(
                TelescopeHardwareMembers.PreviousSlewRightAscension,
                CurrentRightAscension);
            scope.WriteHardwareField(
                TelescopeHardwareMembers.PreviousSlewDeclination,
                CurrentDeclination);
            scope.WriteHardwareField(
                TelescopeHardwareMembers.SlewTargetRightAscension,
                TargetRightAscension);
            scope.WriteHardwareField(
                TelescopeHardwareMembers.SlewTargetDeclination,
                TargetDeclination);
            scope.WriteHardwareField(
                TelescopeHardwareMembers.LastSlewMotionUtc,
                nowUtc - TimeSpan.FromMinutes(1.0));
        }

        private static void SeedMoveAxisActive(
            TelescopeHardwareStateScope scope,
            MoveAxisState state,
            Guid ownerUniqueId,
            DateTime nowUtc)
        {
            scope.WriteMoveAxisState(state);
            scope.WriteHardwareField(
                TelescopeHardwareMembers.MoveAxisOwnerUniqueId,
                (Guid?)ownerUniqueId);
            scope.WriteHardwareField(
                TelescopeHardwareMembers.HasPreviousMoveAxisCoordinates,
                true);
            scope.WriteHardwareField(
                TelescopeHardwareMembers.PreviousMoveAxisRightAscension,
                CurrentRightAscension);
            scope.WriteHardwareField(
                TelescopeHardwareMembers.PreviousMoveAxisDeclination,
                CurrentDeclination);
            scope.WriteHardwareField(
                TelescopeHardwareMembers.MoveAxisStartedUtc,
                nowUtc - TimeSpan.FromMinutes(1.0));
            scope.WriteHardwareField(
                TelescopeHardwareMembers.HasMoveAxisMotionStarted,
                false);
            scope.WriteHardwareField(
                TelescopeHardwareMembers.LastMoveAxisMotionUtc,
                nowUtc - TimeSpan.FromMinutes(1.0));
            scope.WriteHardwareField(
                TelescopeHardwareMembers.MoveAxisStoppingStartedUtc,
                DateTime.MinValue);
        }

        private static void EnqueueMoveAxisStartPrefix(
            ScriptedMountTransport fake)
        {
            fake.EnqueueResult(
                TransportOperationKind.SendAndReadTerminated,
                Lx200Commands.GetRightAscension,
                "12:00:00");

            fake.EnqueueResult(
                TransportOperationKind.SendAndReadTerminated,
                Lx200Commands.GetDeclination,
                "+10*00:00");

            fake.EnqueueResult(
                TransportOperationKind.Send,
                Lx200Commands.SelectFindSpeed);
        }

        private static void AssertDirectionalRecoveryStopSucceeds(
            DriverTestContext context,
            DateTime assertionStartedUtc)
        {
            Guid ownerUniqueId = Guid.NewGuid();
            context.ConnectFake();

            var startFailure = new InvalidOperationException(
                "scripted MoveAxis start failure before successful recovery");

            EnqueueMoveAxisStartPrefix(context.Fake);

            context.Fake.EnqueueException(
                TransportOperationKind.Send,
                Lx200Commands.MoveEast,
                startFailure);

            context.Fake.EnqueueResult(
                TransportOperationKind.Send,
                Lx200Commands.StopAllMotion);

            Exception thrown = Record.Exception(() =>
                context.Reflection.InvokeMoveAxis(
                    ownerUniqueId,
                    "axisPrimary",
                    MoveAxisRatePolicy.SupportedRateDegreesPerSecond));

            DateTime assertionFinishedUtc = DateTime.UtcNow;

            Assert.Same(startFailure, thrown);
            Assert.Equal(
                MoveAxisState.PrimaryStopping,
                context.Scope.MoveAxisState);
            Assert.Equal(ownerUniqueId, context.Scope.MoveAxisOwnerUniqueId);

            DateTime stoppingStartedUtc =
                context.Scope.ReadHardwareField<DateTime>(
                    TelescopeHardwareMembers.MoveAxisStoppingStartedUtc);

            DateTime lastMotionUtc =
                context.Scope.ReadHardwareField<DateTime>(
                    TelescopeHardwareMembers.LastMoveAxisMotionUtc);

            Assert.InRange(
                stoppingStartedUtc,
                assertionStartedUtc,
                assertionFinishedUtc);
            Assert.Equal(stoppingStartedUtc, lastMotionUtc);
        }

        private static void AssertGotoStopping(
            TelescopeHardwareStateScope scope,
            DateTime expectedTimestamp)
        {
            Assert.Equal("Stopping", scope.SlewTrackingStateName);
            Assert.Equal(
                expectedTimestamp,
                scope.ReadHardwareField<DateTime>(
                    TelescopeHardwareMembers.SlewStoppingStartedUtc));
            Assert.Equal(
                expectedTimestamp,
                scope.ReadHardwareField<DateTime>(
                    TelescopeHardwareMembers.LastSlewMotionUtc));
        }

        private static void AssertMoveAxisStopping(
            TelescopeHardwareStateScope scope,
            MoveAxisState expectedState,
            DateTime expectedTimestamp)
        {
            Assert.Equal(expectedState, scope.MoveAxisState);
            Assert.Equal(
                expectedTimestamp,
                scope.ReadHardwareField<DateTime>(
                    TelescopeHardwareMembers.MoveAxisStoppingStartedUtc));
            Assert.Equal(
                expectedTimestamp,
                scope.ReadHardwareField<DateTime>(
                    TelescopeHardwareMembers.LastMoveAxisMotionUtc));
        }

        private static void AssertExpectedSafetyTimeoutException(
            Exception exception,
            string expectedMessage)
        {
            Assert.NotNull(exception);
            Assert.Equal(
                "ASCOM.InvalidOperationException",
                exception.GetType().FullName);
            Assert.Equal(expectedMessage, exception.Message);
        }

        private static void AssertOperation(
            TransportOperation operation,
            TransportOperationKind expectedKind,
            string? expectedCommand)
        {
            Assert.Equal(expectedKind, operation.Kind);
            Assert.Equal(expectedCommand, operation.Command);
        }

        private sealed class DriverTestContext : IDisposable
        {
            internal DriverTestContext()
            {
                Reflection = DriverReflection.Load();
                Scope = TelescopeHardwareStateScope.Create(Reflection);
                Fake = new ScriptedMountTransport();
                Protocol = new Lx200Protocol(Fake);
                Scope.InjectProtocol(Protocol);
            }

            internal DriverReflection Reflection { get; }

            internal TelescopeHardwareStateScope Scope { get; }

            internal ScriptedMountTransport Fake { get; }

            private Lx200Protocol Protocol { get; }

            internal void ConnectFake()
            {
                Fake.EnqueueResult(
                    TransportOperationKind.Connect,
                    null);

                Protocol.Connect();
                Scope.SetFakeConnectedState(true);
            }

            public void Dispose()
            {
                try
                {
                    Scope.Dispose();
                }
                finally
                {
                    Fake.Dispose();
                }
            }
        }
    }
}
