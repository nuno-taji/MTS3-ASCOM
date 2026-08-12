using System;
using System.Linq;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using MTS3.Core.Protocol;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class Finding1SafetyTests
    {
        private const double BaselineRightAscension = 12.0;
        private const double BaselineDeclination = 10.0;
        private const double TargetRightAscension = 13.0;
        private const double TargetDeclination = 20.0;

        private static readonly string SetTargetRightAscensionCommand =
            Lx200Commands.SetTargetRightAscension(TargetRightAscension);

        private static readonly string SetTargetDeclinationCommand =
            Lx200Commands.SetTargetDeclination(TargetDeclination);

        [Fact]
        public void StartSlewException_AttemptsQAndSuccessfulQEntersStopping()
        {
            using (var context = new DriverTestContext())
            {
                context.ConnectFake();
                Assert.Equal("Idle", context.Scope.SlewTrackingStateName);
                EnqueueGotoPreparation(context.Fake);

                var startFailure = new InvalidOperationException(
                    "scripted uncertain StartSlew failure");

                context.Fake.EnqueueException(
                    TransportOperationKind.SendAndReadSingleCharacterOrTerminated,
                    Lx200Commands.StartSlew,
                    startFailure);

                context.Fake.EnqueueResult(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion);

                DateTime invocationStartedUtc = DateTime.UtcNow;

                Exception thrown = Record.Exception(() =>
                    context.Reflection.InvokeSlewToCoordinatesAsync(
                        TargetRightAscension,
                        TargetDeclination));

                DateTime invocationFinishedUtc = DateTime.UtcNow;

                Assert.Same(startFailure, thrown);
                Assert.Equal("Stopping", context.Scope.SlewTrackingStateName);
                AssertGotoTrackingDataRetained(context.Scope);

                DateTime stoppingStartedUtc =
                    context.Scope.ReadHardwareField<DateTime>(
                        TelescopeHardwareMembers.SlewStoppingStartedUtc);

                DateTime lastMotionUtc =
                    context.Scope.ReadHardwareField<DateTime>(
                        TelescopeHardwareMembers.LastSlewMotionUtc);

                Assert.InRange(
                    stoppingStartedUtc,
                    invocationStartedUtc,
                    invocationFinishedUtc);
                Assert.Equal(stoppingStartedUtc, lastMotionUtc);

                AssertOperations(
                    context.Fake,
                    (TransportOperationKind.Connect, null),
                    (TransportOperationKind.SendAndReadSingleCharacter,
                        SetTargetRightAscensionCommand),
                    (TransportOperationKind.SendAndReadSingleCharacter,
                        SetTargetDeclinationCommand),
                    (TransportOperationKind.SendAndReadTerminated,
                        Lx200Commands.GetRightAscension),
                    (TransportOperationKind.SendAndReadTerminated,
                        Lx200Commands.GetDeclination),
                    (TransportOperationKind.SendAndReadSingleCharacterOrTerminated,
                        Lx200Commands.StartSlew),
                    (TransportOperationKind.Send,
                        Lx200Commands.StopAllMotion));
            }
        }

        [Fact]
        public void StartSlewException_WhenQFails_RetainsStarting()
        {
            using (var context = new DriverTestContext())
            {
                context.ConnectFake();
                Assert.Equal("Idle", context.Scope.SlewTrackingStateName);
                EnqueueGotoPreparation(context.Fake);

                var startFailure = new InvalidOperationException(
                    "scripted uncertain StartSlew failure before failed stop");

                var stopFailure = new InvalidOperationException(
                    "scripted uncertain-start safety-stop failure");

                context.Fake.EnqueueException(
                    TransportOperationKind.SendAndReadSingleCharacterOrTerminated,
                    Lx200Commands.StartSlew,
                    startFailure);

                context.Fake.EnqueueException(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion,
                    stopFailure);

                Exception thrown = Record.Exception(() =>
                    context.Reflection.InvokeSlewToCoordinatesAsync(
                        TargetRightAscension,
                        TargetDeclination));

                Assert.Same(startFailure, thrown);
                Assert.NotSame(stopFailure, thrown);
                Assert.Equal("Starting", context.Scope.SlewTrackingStateName);
                Assert.NotEqual("Stopping", context.Scope.SlewTrackingStateName);
                Assert.NotEqual("Idle", context.Scope.SlewTrackingStateName);
                AssertGotoTrackingDataRetained(context.Scope);
                Assert.Equal(
                    DateTime.MinValue,
                    context.Scope.ReadHardwareField<DateTime>(
                        TelescopeHardwareMembers.SlewStoppingStartedUtc));

                AssertOperations(
                    context.Fake,
                    (TransportOperationKind.Connect, null),
                    (TransportOperationKind.SendAndReadSingleCharacter,
                        SetTargetRightAscensionCommand),
                    (TransportOperationKind.SendAndReadSingleCharacter,
                        SetTargetDeclinationCommand),
                    (TransportOperationKind.SendAndReadTerminated,
                        Lx200Commands.GetRightAscension),
                    (TransportOperationKind.SendAndReadTerminated,
                        Lx200Commands.GetDeclination),
                    (TransportOperationKind.SendAndReadSingleCharacterOrTerminated,
                        Lx200Commands.StartSlew),
                    (TransportOperationKind.Send,
                        Lx200Commands.StopAllMotion));
            }
        }

        [Fact]
        public void AbortSlew_AfterUncertainStartAndFailedQ_RetriesQ()
        {
            using (var context = new DriverTestContext())
            {
                context.ConnectFake();
                Assert.Equal("Idle", context.Scope.SlewTrackingStateName);
                EnqueueGotoPreparation(context.Fake);

                var startFailure = new InvalidOperationException(
                    "scripted uncertain StartSlew failure before AbortSlew retry");

                var firstStopFailure = new InvalidOperationException(
                    "scripted first uncertain-start stop failure");

                context.Fake.EnqueueException(
                    TransportOperationKind.SendAndReadSingleCharacterOrTerminated,
                    Lx200Commands.StartSlew,
                    startFailure);

                context.Fake.EnqueueException(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion,
                    firstStopFailure);

                Exception firstThrown = Record.Exception(() =>
                    context.Reflection.InvokeSlewToCoordinatesAsync(
                        TargetRightAscension,
                        TargetDeclination));

                Assert.Same(startFailure, firstThrown);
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

                AssertOperations(
                    context.Fake,
                    (TransportOperationKind.Connect, null),
                    (TransportOperationKind.SendAndReadSingleCharacter,
                        SetTargetRightAscensionCommand),
                    (TransportOperationKind.SendAndReadSingleCharacter,
                        SetTargetDeclinationCommand),
                    (TransportOperationKind.SendAndReadTerminated,
                        Lx200Commands.GetRightAscension),
                    (TransportOperationKind.SendAndReadTerminated,
                        Lx200Commands.GetDeclination),
                    (TransportOperationKind.SendAndReadSingleCharacterOrTerminated,
                        Lx200Commands.StartSlew),
                    (TransportOperationKind.Send,
                        Lx200Commands.StopAllMotion),
                    (TransportOperationKind.Send,
                        Lx200Commands.StopAllMotion));
            }
        }

        [Fact]
        public void FinalDisconnect_AfterUncertainStartAndFailedQ_RetriesQ()
        {
            using (var context = new DriverTestContext())
            {
                Guid uniqueId = Guid.NewGuid();

                context.ConnectFake();
                context.Scope.SeedUniqueIds(uniqueId);
                Assert.Equal(1, context.Scope.UniqueIdCount);
                Assert.Equal("Idle", context.Scope.SlewTrackingStateName);
                EnqueueGotoPreparation(context.Fake);

                var startFailure = new InvalidOperationException(
                    "scripted uncertain StartSlew failure before disconnect retry");

                var firstStopFailure = new InvalidOperationException(
                    "scripted first uncertain-start disconnect stop failure");

                context.Fake.EnqueueException(
                    TransportOperationKind.SendAndReadSingleCharacterOrTerminated,
                    Lx200Commands.StartSlew,
                    startFailure);

                context.Fake.EnqueueException(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion,
                    firstStopFailure);

                Exception firstThrown = Record.Exception(() =>
                    context.Reflection.InvokeSlewToCoordinatesAsync(
                        TargetRightAscension,
                        TargetDeclination));

                Assert.Same(startFailure, firstThrown);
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
                Assert.Null(context.Scope.SerialTransport);
                Assert.Equal(
                    2,
                    context.Fake.Commands.Count(command =>
                        command == Lx200Commands.StopAllMotion));

                AssertOperations(
                    context.Fake,
                    (TransportOperationKind.Connect, null),
                    (TransportOperationKind.SendAndReadSingleCharacter,
                        SetTargetRightAscensionCommand),
                    (TransportOperationKind.SendAndReadSingleCharacter,
                        SetTargetDeclinationCommand),
                    (TransportOperationKind.SendAndReadTerminated,
                        Lx200Commands.GetRightAscension),
                    (TransportOperationKind.SendAndReadTerminated,
                        Lx200Commands.GetDeclination),
                    (TransportOperationKind.SendAndReadSingleCharacterOrTerminated,
                        Lx200Commands.StartSlew),
                    (TransportOperationKind.Send,
                        Lx200Commands.StopAllMotion),
                    (TransportOperationKind.Send,
                        Lx200Commands.StopAllMotion),
                    (TransportOperationKind.Disconnect, null));
            }
        }

        [Theory]
        [InlineData(
            "1#",
            "MTS-3 rejected the GOTO because the target is below the horizon.")]
        [InlineData(
            "2#",
            "MTS-3 rejected the GOTO because the target is above the elevation limit.")]
        public void StartSlew_KnownRejection_RemainsIdleWithoutQ(
            string startResponse,
            string expectedMessage)
        {
            using (var context = new DriverTestContext())
            {
                context.ConnectFake();
                Assert.Equal("Idle", context.Scope.SlewTrackingStateName);
                EnqueueGotoPreparation(context.Fake);

                context.Fake.EnqueueResult(
                    TransportOperationKind.SendAndReadSingleCharacterOrTerminated,
                    Lx200Commands.StartSlew,
                    startResponse);

                Exception thrown = Record.Exception(() =>
                    context.Reflection.InvokeSlewToCoordinatesAsync(
                        TargetRightAscension,
                        TargetDeclination));

                AssertExpectedAscomInvalidOperation(
                    thrown,
                    expectedMessage);
                AssertGotoTrackingDataCleared(context.Scope);
                Assert.Equal(
                    0,
                    context.Fake.Commands.Count(command =>
                        command == Lx200Commands.StopAllMotion));

                AssertOperations(
                    context.Fake,
                    (TransportOperationKind.Connect, null),
                    (TransportOperationKind.SendAndReadSingleCharacter,
                        SetTargetRightAscensionCommand),
                    (TransportOperationKind.SendAndReadSingleCharacter,
                        SetTargetDeclinationCommand),
                    (TransportOperationKind.SendAndReadTerminated,
                        Lx200Commands.GetRightAscension),
                    (TransportOperationKind.SendAndReadTerminated,
                        Lx200Commands.GetDeclination),
                    (TransportOperationKind.SendAndReadSingleCharacterOrTerminated,
                        Lx200Commands.StartSlew));
            }
        }

        [Fact]
        public void StartSlew_StartedResponse_UsesNormalStartingPath()
        {
            using (var context = new DriverTestContext())
            {
                context.ConnectFake();
                Assert.Equal("Idle", context.Scope.SlewTrackingStateName);
                EnqueueGotoPreparation(context.Fake);

                context.Fake.EnqueueResult(
                    TransportOperationKind.SendAndReadSingleCharacterOrTerminated,
                    Lx200Commands.StartSlew,
                    "0");

                DateTime invocationStartedUtc = DateTime.UtcNow;

                Exception thrown = Record.Exception(() =>
                    context.Reflection.InvokeSlewToCoordinatesAsync(
                        TargetRightAscension,
                        TargetDeclination));

                DateTime invocationFinishedUtc = DateTime.UtcNow;

                Assert.Null(thrown);
                Assert.Equal("Starting", context.Scope.SlewTrackingStateName);
                AssertGotoTrackingDataRetained(context.Scope);
                Assert.Equal(
                    DateTime.MinValue,
                    context.Scope.ReadHardwareField<DateTime>(
                        TelescopeHardwareMembers.SlewStoppingStartedUtc));

                DateTime slewStartedUtc =
                    context.Scope.ReadHardwareField<DateTime>(
                        TelescopeHardwareMembers.SlewStartedUtc);

                Assert.InRange(
                    slewStartedUtc,
                    invocationStartedUtc,
                    invocationFinishedUtc);
                Assert.Equal(
                    0,
                    context.Fake.Commands.Count(command =>
                        command == Lx200Commands.StopAllMotion));

                AssertOperations(
                    context.Fake,
                    (TransportOperationKind.Connect, null),
                    (TransportOperationKind.SendAndReadSingleCharacter,
                        SetTargetRightAscensionCommand),
                    (TransportOperationKind.SendAndReadSingleCharacter,
                        SetTargetDeclinationCommand),
                    (TransportOperationKind.SendAndReadTerminated,
                        Lx200Commands.GetRightAscension),
                    (TransportOperationKind.SendAndReadTerminated,
                        Lx200Commands.GetDeclination),
                    (TransportOperationKind.SendAndReadSingleCharacterOrTerminated,
                        Lx200Commands.StartSlew));
            }
        }

        [Fact]
        public void StartSlew_BaselineFailure_RemainsIdleWithoutMsOrQ()
        {
            using (var context = new DriverTestContext())
            {
                context.ConnectFake();
                Assert.Equal("Idle", context.Scope.SlewTrackingStateName);
                EnqueueTargetSetup(context.Fake);

                var baselineFailure = new InvalidOperationException(
                    "scripted baseline right-ascension read failure");

                context.Fake.EnqueueException(
                    TransportOperationKind.SendAndReadTerminated,
                    Lx200Commands.GetRightAscension,
                    baselineFailure);

                Exception thrown = Record.Exception(() =>
                    context.Reflection.InvokeSlewToCoordinatesAsync(
                        TargetRightAscension,
                        TargetDeclination));

                Assert.Same(baselineFailure, thrown);
                AssertGotoTrackingDataCleared(context.Scope);
                Assert.DoesNotContain(
                    Lx200Commands.StartSlew,
                    context.Fake.Commands);
                Assert.DoesNotContain(
                    Lx200Commands.StopAllMotion,
                    context.Fake.Commands);

                AssertOperations(
                    context.Fake,
                    (TransportOperationKind.Connect, null),
                    (TransportOperationKind.SendAndReadSingleCharacter,
                        SetTargetRightAscensionCommand),
                    (TransportOperationKind.SendAndReadSingleCharacter,
                        SetTargetDeclinationCommand),
                    (TransportOperationKind.SendAndReadTerminated,
                        Lx200Commands.GetRightAscension));
            }
        }

        private static void EnqueueGotoPreparation(
            ScriptedMountTransport fake)
        {
            EnqueueTargetSetup(fake);

            fake.EnqueueResult(
                TransportOperationKind.SendAndReadTerminated,
                Lx200Commands.GetRightAscension,
                "12:00:00");

            fake.EnqueueResult(
                TransportOperationKind.SendAndReadTerminated,
                Lx200Commands.GetDeclination,
                "+10*00:00");
        }

        private static void EnqueueTargetSetup(
            ScriptedMountTransport fake)
        {
            fake.EnqueueResult(
                TransportOperationKind.SendAndReadSingleCharacter,
                SetTargetRightAscensionCommand,
                '1');

            fake.EnqueueResult(
                TransportOperationKind.SendAndReadSingleCharacter,
                SetTargetDeclinationCommand,
                '1');
        }

        private static void AssertGotoTrackingDataRetained(
            TelescopeHardwareStateScope scope)
        {
            Assert.True(
                scope.ReadHardwareField<bool>(
                    TelescopeHardwareMembers.HasPreviousSlewCoordinates));
            Assert.Equal(
                BaselineRightAscension,
                scope.ReadHardwareField<double>(
                    TelescopeHardwareMembers.PreviousSlewRightAscension));
            Assert.Equal(
                BaselineDeclination,
                scope.ReadHardwareField<double>(
                    TelescopeHardwareMembers.PreviousSlewDeclination));
            Assert.Equal(
                TargetRightAscension,
                scope.ReadHardwareField<double>(
                    TelescopeHardwareMembers.SlewTargetRightAscension));
            Assert.Equal(
                TargetDeclination,
                scope.ReadHardwareField<double>(
                    TelescopeHardwareMembers.SlewTargetDeclination));
            Assert.NotEqual(
                DateTime.MinValue,
                scope.ReadHardwareField<DateTime>(
                    TelescopeHardwareMembers.SlewStartedUtc));
            Assert.NotEqual(
                DateTime.MinValue,
                scope.ReadHardwareField<DateTime>(
                    TelescopeHardwareMembers.LastSlewMotionUtc));
        }

        private static void AssertGotoTrackingDataCleared(
            TelescopeHardwareStateScope scope)
        {
            Assert.Equal("Idle", scope.SlewTrackingStateName);
            Assert.False(
                scope.ReadHardwareField<bool>(
                    TelescopeHardwareMembers.HasPreviousSlewCoordinates));
            Assert.Equal(
                0.0,
                scope.ReadHardwareField<double>(
                    TelescopeHardwareMembers.PreviousSlewRightAscension));
            Assert.Equal(
                0.0,
                scope.ReadHardwareField<double>(
                    TelescopeHardwareMembers.PreviousSlewDeclination));
            Assert.Equal(
                0.0,
                scope.ReadHardwareField<double>(
                    TelescopeHardwareMembers.SlewTargetRightAscension));
            Assert.Equal(
                0.0,
                scope.ReadHardwareField<double>(
                    TelescopeHardwareMembers.SlewTargetDeclination));
            Assert.Equal(
                DateTime.MinValue,
                scope.ReadHardwareField<DateTime>(
                    TelescopeHardwareMembers.SlewStartedUtc));
            Assert.Equal(
                DateTime.MinValue,
                scope.ReadHardwareField<DateTime>(
                    TelescopeHardwareMembers.LastSlewMotionUtc));
            Assert.Equal(
                DateTime.MinValue,
                scope.ReadHardwareField<DateTime>(
                    TelescopeHardwareMembers.SlewStoppingStartedUtc));
        }

        private static void AssertExpectedAscomInvalidOperation(
            Exception exception,
            string expectedMessage)
        {
            Assert.NotNull(exception);
            Assert.Equal(
                "ASCOM.InvalidOperationException",
                exception.GetType().FullName);
            Assert.Equal(expectedMessage, exception.Message);
        }

        private static void AssertOperations(
            ScriptedMountTransport fake,
            params (TransportOperationKind Kind, string? Command)[] expected)
        {
            Assert.Equal(expected.Length, fake.Operations.Count);

            for (int index = 0; index < expected.Length; index++)
            {
                Assert.Equal(expected[index].Kind, fake.Operations[index].Kind);
                Assert.Equal(
                    expected[index].Command,
                    fake.Operations[index].Command);
            }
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
