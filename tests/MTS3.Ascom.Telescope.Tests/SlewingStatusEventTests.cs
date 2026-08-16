using System;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Threading;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using MTS3.Core.Protocol;
using MTS3.Core.Safety;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class SlewingStatusEventTests
    {
        private const double CurrentRightAscension = 12.0;
        private const double CurrentDeclination = 10.0;
        private const double DifferentRightAscension = 11.0;
        private const double DifferentDeclination = 9.0;
        private const double TargetRightAscension = 13.0;
        private const double TargetDeclination = 20.0;

        private const string TelescopeHardwareTypeName =
            "ASCOM.MtsMTS3Telescope.Telescope.TelescopeHardware";

        private const string HardwareSupportStatusEventsTypeName =
            "ASCOM.LocalServer.Support.HardwareSupportStatusEvents";

        private const string HardwareSupportDiagnosticEventsTypeName =
            "ASCOM.LocalServer.Support.HardwareSupportDiagnosticEvents";

        [Fact]
        public void IdleStates_WhenSlewingIsFalse_DoesNotRaise()
        {
            using (var context = new DriverTestContext())
            {
                int callCount = 0;
                Action handler = () => callCount++;

                AddStatusChangedHandler(context.Reflection, handler);

                try
                {
                    bool slewing = ReadSlewing(context.Reflection);

                    Assert.False(slewing);
                    Assert.Equal("Idle", context.Scope.SlewTrackingStateName);
                    Assert.Equal(MoveAxisState.Idle, context.Scope.MoveAxisState);
                    Assert.Equal(0, callCount);
                    Assert.Empty(context.Fake.Commands);
                }
                finally
                {
                    RemoveStatusChangedHandler(context.Reflection, handler);
                }
            }
        }

        [Fact]
        public void GotoStarting_WhenMovementDetected_RaisesOnceOutsideLock()
        {
            using (var context = new DriverTestContext())
            {
                SeedGotoState(
                    context.Scope,
                    "Starting",
                    DifferentRightAscension,
                    DifferentDeclination);

                EnqueueCurrentCoordinates(context.Fake);

                object connectionLock =
                    context.Reflection.ReadHardwareField<object>(
                        "connectionLock");

                int callCount = 0;
                bool lockHeld = true;
                string? observedGotoState = null;
                Action handler = () =>
                {
                    callCount++;
                    lockHeld = Monitor.IsEntered(connectionLock);
                    observedGotoState = context.Scope.SlewTrackingStateName;
                };

                AddStatusChangedHandler(context.Reflection, handler);

                try
                {
                    bool slewing = ReadSlewing(context.Reflection);

                    Assert.True(slewing);
                    Assert.Equal(1, callCount);
                    Assert.False(lockHeld);
                    Assert.Equal("Moving", observedGotoState);
                    Assert.Equal("Moving", context.Scope.SlewTrackingStateName);
                    Assert.Equal(MoveAxisState.Idle, context.Scope.MoveAxisState);
                    Assert.Equal(
                        new[]
                        {
                            Lx200Commands.GetRightAscension,
                            Lx200Commands.GetDeclination
                        },
                        context.Fake.Commands);
                }
                finally
                {
                    RemoveStatusChangedHandler(context.Reflection, handler);
                }
            }
        }

        [Fact]
        public void GotoMoving_WhenMovementStops_RaisesOnce()
        {
            using (var context = new DriverTestContext())
            {
                SeedGotoState(
                    context.Scope,
                    "Moving",
                    CurrentRightAscension,
                    CurrentDeclination);

                context.Scope.WriteHardwareField(
                    TelescopeHardwareMembers.LastSlewMotionUtc,
                    DateTime.UtcNow);

                EnqueueCurrentCoordinates(context.Fake);

                int callCount = 0;
                string? observedGotoState = null;
                Action handler = () =>
                {
                    callCount++;
                    observedGotoState = context.Scope.SlewTrackingStateName;
                };

                AddStatusChangedHandler(context.Reflection, handler);

                try
                {
                    bool slewing = ReadSlewing(context.Reflection);

                    Assert.True(slewing);
                    Assert.Equal(1, callCount);
                    Assert.Equal("Settling", observedGotoState);
                    Assert.Equal("Settling", context.Scope.SlewTrackingStateName);
                    Assert.Equal(MoveAxisState.Idle, context.Scope.MoveAxisState);
                    AssertCoordinateCommands(context.Fake);
                }
                finally
                {
                    RemoveStatusChangedHandler(context.Reflection, handler);
                }
            }
        }

        [Fact]
        public void GotoSettling_WhenTargetReached_RaisesIdleOnce()
        {
            using (var context = new DriverTestContext())
            {
                DateTime nowUtc = DateTime.UtcNow;

                SeedGotoState(
                    context.Scope,
                    "Settling",
                    CurrentRightAscension,
                    CurrentDeclination);

                context.Scope.WriteHardwareField(
                    TelescopeHardwareMembers.SlewTargetRightAscension,
                    CurrentRightAscension);
                context.Scope.WriteHardwareField(
                    TelescopeHardwareMembers.SlewTargetDeclination,
                    CurrentDeclination);
                context.Scope.WriteHardwareField(
                    TelescopeHardwareMembers.LastSlewMotionUtc,
                    nowUtc - TimeSpan.FromMinutes(1.0));

                EnqueueCurrentCoordinates(context.Fake);

                int callCount = 0;
                string? observedGotoState = null;
                Action handler = () =>
                {
                    callCount++;
                    observedGotoState = context.Scope.SlewTrackingStateName;
                };

                AddStatusChangedHandler(context.Reflection, handler);

                try
                {
                    bool slewing = ReadSlewing(context.Reflection);

                    Assert.False(slewing);
                    Assert.Equal(1, callCount);
                    Assert.Equal("Idle", observedGotoState);
                    Assert.Equal("Idle", context.Scope.SlewTrackingStateName);
                    Assert.Equal(MoveAxisState.Idle, context.Scope.MoveAxisState);
                    AssertCoordinateCommands(context.Fake);
                }
                finally
                {
                    RemoveStatusChangedHandler(context.Reflection, handler);
                }
            }
        }

        [Fact]
        public void GotoStarting_WhenMovementDetected_RaisesGotoDiagnosticMovingOnceOutsideLock()
        {
            using (var context = new DriverTestContext())
            {
                SeedGotoState(
                    context.Scope,
                    "Starting",
                    DifferentRightAscension,
                    DifferentDeclination);

                EnqueueCurrentCoordinates(context.Fake);

                object connectionLock =
                    context.Reflection.ReadHardwareField<object>(
                        "connectionLock");

                int callCount = 0;
                bool lockHeld = true;
                string? observedState = null;
                Action<string> handler = state =>
                {
                    callCount++;
                    lockHeld = Monitor.IsEntered(connectionLock);
                    observedState = state;
                };

                AddGotoStateChangedHandler(context.Reflection, handler);

                try
                {
                    bool slewing = ReadSlewing(context.Reflection);

                    Assert.True(slewing);
                    Assert.Equal(1, callCount);
                    Assert.False(lockHeld);
                    Assert.Equal("Moving", observedState);
                    Assert.Equal("Moving", context.Scope.SlewTrackingStateName);
                }
                finally
                {
                    RemoveGotoStateChangedHandler(context.Reflection, handler);
                }
            }
        }

        [Fact]
        public void GotoMoving_WhenMovementStops_RaisesGotoDiagnosticSettlingOnce()
        {
            using (var context = new DriverTestContext())
            {
                SeedGotoState(
                    context.Scope,
                    "Moving",
                    CurrentRightAscension,
                    CurrentDeclination);

                context.Scope.WriteHardwareField(
                    TelescopeHardwareMembers.LastSlewMotionUtc,
                    DateTime.UtcNow);

                EnqueueCurrentCoordinates(context.Fake);

                int callCount = 0;
                string? observedState = null;
                Action<string> handler = state =>
                {
                    callCount++;
                    observedState = state;
                };

                AddGotoStateChangedHandler(context.Reflection, handler);

                try
                {
                    bool slewing = ReadSlewing(context.Reflection);

                    Assert.True(slewing);
                    Assert.Equal(1, callCount);
                    Assert.Equal("Settling", observedState);
                    Assert.Equal("Settling", context.Scope.SlewTrackingStateName);
                }
                finally
                {
                    RemoveGotoStateChangedHandler(context.Reflection, handler);
                }
            }
        }

        [Fact]
        public void GotoSettling_WhenTargetReached_RaisesGotoDiagnosticIdleOnce()
        {
            using (var context = new DriverTestContext())
            {
                DateTime nowUtc = DateTime.UtcNow;

                SeedGotoState(
                    context.Scope,
                    "Settling",
                    CurrentRightAscension,
                    CurrentDeclination);

                context.Scope.WriteHardwareField(
                    TelescopeHardwareMembers.SlewTargetRightAscension,
                    CurrentRightAscension);
                context.Scope.WriteHardwareField(
                    TelescopeHardwareMembers.SlewTargetDeclination,
                    CurrentDeclination);
                context.Scope.WriteHardwareField(
                    TelescopeHardwareMembers.LastSlewMotionUtc,
                    nowUtc - TimeSpan.FromMinutes(1.0));

                EnqueueCurrentCoordinates(context.Fake);

                int callCount = 0;
                string? observedState = null;
                Action<string> handler = state =>
                {
                    callCount++;
                    observedState = state;
                };

                AddGotoStateChangedHandler(context.Reflection, handler);

                try
                {
                    bool slewing = ReadSlewing(context.Reflection);

                    Assert.False(slewing);
                    Assert.Equal(1, callCount);
                    Assert.Equal("Idle", observedState);
                    Assert.Equal("Idle", context.Scope.SlewTrackingStateName);
                }
                finally
                {
                    RemoveGotoStateChangedHandler(context.Reflection, handler);
                }
            }
        }

        [Fact]
        public void GotoStartTimeout_WhenSafetyStopSucceeds_RaisesStoppingOnceBeforeException()
        {
            using (var context = new DriverTestContext())
            {
                SeedGotoStartTimeout(context.Scope);
                EnqueueCurrentCoordinates(context.Fake);
                context.Fake.EnqueueResult(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion);

                int callCount = 0;
                string? observedGotoState = null;
                Action handler = () =>
                {
                    callCount++;
                    observedGotoState = context.Scope.SlewTrackingStateName;
                };

                AddStatusChangedHandler(context.Reflection, handler);

                try
                {
                    Exception thrown = Record.Exception(() =>
                        ReadSlewing(context.Reflection));

                    AssertDriverInvalidOperation(
                        thrown,
                        "MTS-3 accepted the GOTO start command, but the " +
                        "telescope did not begin moving within the allowed " +
                        "time. A stop-all-motion command was sent.");
                    Assert.Equal(1, callCount);
                    Assert.Equal("Stopping", observedGotoState);
                    Assert.Equal("Stopping", context.Scope.SlewTrackingStateName);
                    Assert.Equal(MoveAxisState.Idle, context.Scope.MoveAxisState);
                    AssertCoordinateAndStopCommands(context.Fake);
                }
                finally
                {
                    RemoveStatusChangedHandler(context.Reflection, handler);
                }
            }
        }

        [Fact]
        public void GotoStartTimeout_WhenSafetyStopFails_DoesNotRaise()
        {
            using (var context = new DriverTestContext())
            {
                SeedGotoStartTimeout(context.Scope);
                EnqueueCurrentCoordinates(context.Fake);

                var stopFailure = new InvalidOperationException(
                    "scripted GOTO start-timeout stop failure");

                context.Fake.EnqueueException(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion,
                    stopFailure);

                int callCount = 0;
                Action handler = () => callCount++;

                AddStatusChangedHandler(context.Reflection, handler);

                try
                {
                    Exception thrown = Record.Exception(() =>
                        ReadSlewing(context.Reflection));

                    Assert.Same(stopFailure, thrown);
                    Assert.Equal(0, callCount);
                    Assert.Equal("Starting", context.Scope.SlewTrackingStateName);
                    Assert.Equal(MoveAxisState.Idle, context.Scope.MoveAxisState);
                    AssertCoordinateAndStopCommands(context.Fake);
                }
                finally
                {
                    RemoveStatusChangedHandler(context.Reflection, handler);
                }
            }
        }

        [Fact]
        public void GotoTargetMismatch_WhenSafetyStopSucceeds_RaisesStoppingOnceBeforeException()
        {
            using (var context = new DriverTestContext())
            {
                SeedGotoTargetMismatch(context.Scope);
                EnqueueCurrentCoordinates(context.Fake);
                context.Fake.EnqueueResult(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion);

                int callCount = 0;
                string? observedGotoState = null;
                Action handler = () =>
                {
                    callCount++;
                    observedGotoState = context.Scope.SlewTrackingStateName;
                };

                AddStatusChangedHandler(context.Reflection, handler);

                try
                {
                    Exception thrown = Record.Exception(() =>
                        ReadSlewing(context.Reflection));

                    AssertDriverInvalidOperation(
                        thrown,
                        "The telescope stopped moving before reaching the " +
                        "requested GOTO target. A stop-all-motion command was sent.");
                    Assert.Equal(1, callCount);
                    Assert.Equal("Stopping", observedGotoState);
                    Assert.Equal("Stopping", context.Scope.SlewTrackingStateName);
                    Assert.Equal(MoveAxisState.Idle, context.Scope.MoveAxisState);
                    AssertCoordinateAndStopCommands(context.Fake);
                }
                finally
                {
                    RemoveStatusChangedHandler(context.Reflection, handler);
                }
            }
        }

        [Fact]
        public void MoveAxisStartTimeout_WhenSafetyStopSucceeds_RaisesStoppingOnceBeforeException()
        {
            using (var context = new DriverTestContext())
            {
                SeedMoveAxisStartTimeout(
                    context.Scope,
                    MoveAxisState.PrimaryPositive);

                EnqueueCurrentCoordinates(context.Fake);
                context.Fake.EnqueueResult(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion);

                int callCount = 0;
                MoveAxisState? observedMoveAxisState = null;
                Action handler = () =>
                {
                    callCount++;
                    observedMoveAxisState = context.Scope.MoveAxisState;
                };

                AddStatusChangedHandler(context.Reflection, handler);

                try
                {
                    Exception thrown = Record.Exception(() =>
                        ReadSlewing(context.Reflection));

                    AssertDriverInvalidOperation(
                        thrown,
                        "The MoveAxis commands were sent to the MTS-3, but " +
                        "coordinate movement was not detected within the " +
                        "allowed time. A stop-all-motion command was sent.");
                    Assert.Equal(1, callCount);
                    Assert.Equal(
                        MoveAxisState.PrimaryStopping,
                        observedMoveAxisState);
                    Assert.Equal("Idle", context.Scope.SlewTrackingStateName);
                    Assert.Equal(
                        MoveAxisState.PrimaryStopping,
                        context.Scope.MoveAxisState);
                    AssertCoordinateAndStopCommands(context.Fake);
                }
                finally
                {
                    RemoveStatusChangedHandler(context.Reflection, handler);
                }
            }
        }

        [Fact]
        public void MoveAxisStopping_WhenMotionSettles_RaisesIdleOnce()
        {
            using (var context = new DriverTestContext())
            {
                SeedMoveAxisStopping(context.Scope);
                EnqueueCurrentCoordinates(context.Fake);

                int callCount = 0;
                MoveAxisState? observedMoveAxisState = null;
                Action handler = () =>
                {
                    callCount++;
                    observedMoveAxisState = context.Scope.MoveAxisState;
                };

                AddStatusChangedHandler(context.Reflection, handler);

                try
                {
                    bool slewing = ReadSlewing(context.Reflection);

                    Assert.False(slewing);
                    Assert.Equal(1, callCount);
                    Assert.Equal(MoveAxisState.Idle, observedMoveAxisState);
                    Assert.Equal("Idle", context.Scope.SlewTrackingStateName);
                    Assert.Equal(MoveAxisState.Idle, context.Scope.MoveAxisState);
                    AssertCoordinateCommands(context.Fake);
                }
                finally
                {
                    RemoveStatusChangedHandler(context.Reflection, handler);
                }
            }
        }

        [Fact]
        public void MoveAxisStopping_WhenMotionSettles_RaisesMoveAxisDiagnosticIdleOnceOutsideLock()
        {
            using (var context = new DriverTestContext())
            {
                SeedMoveAxisStopping(context.Scope);
                EnqueueCurrentCoordinates(context.Fake);

                object connectionLock =
                    context.Reflection.ReadHardwareField<object>(
                        "connectionLock");

                int callCount = 0;
                bool lockHeld = true;
                string? observedState = null;

                Action<string> handler = state =>
                {
                    callCount++;
                    lockHeld = Monitor.IsEntered(
                        connectionLock);
                    observedState = state;
                };

                AddMoveAxisStateChangedHandler(
                    context.Reflection,
                    handler);

                try
                {
                    bool slewing =
                        ReadSlewing(context.Reflection);

                    Assert.False(slewing);
                    Assert.Equal(1, callCount);
                    Assert.False(lockHeld);
                    Assert.Equal(
                        "Idle",
                        observedState);
                    Assert.Equal(
                        MoveAxisState.Idle,
                        context.Scope.MoveAxisState);
                    AssertCoordinateCommands(
                        context.Fake);
                }
                finally
                {
                    RemoveMoveAxisStateChangedHandler(
                        context.Reflection,
                        handler);
                }
            }
        }

        [Fact]
        public void MoveAxisStoppingTimeout_WhenStateIsUnchanged_DoesNotRaise()
        {
            using (var context = new DriverTestContext())
            {
                SeedMoveAxisStopping(context.Scope);
                context.Scope.WriteHardwareField(
                    TelescopeHardwareMembers.PreviousMoveAxisRightAscension,
                    DifferentRightAscension);
                context.Scope.WriteHardwareField(
                    TelescopeHardwareMembers.PreviousMoveAxisDeclination,
                    DifferentDeclination);

                EnqueueCurrentCoordinates(context.Fake);

                int callCount = 0;
                Action handler = () => callCount++;

                AddStatusChangedHandler(context.Reflection, handler);

                try
                {
                    Exception thrown = Record.Exception(() =>
                        ReadSlewing(context.Reflection));

                    AssertDriverInvalidOperation(
                        thrown,
                        "The telescope is still moving after the MoveAxis " +
                        "stop timeout. The driver will keep the MoveAxis " +
                        "state as Stopping.");
                    Assert.Equal(0, callCount);
                    Assert.Equal("Idle", context.Scope.SlewTrackingStateName);
                    Assert.Equal(
                        MoveAxisState.PrimaryStopping,
                        context.Scope.MoveAxisState);
                    AssertCoordinateCommands(context.Fake);
                }
                finally
                {
                    RemoveStatusChangedHandler(context.Reflection, handler);
                }
            }
        }

        private static void SeedGotoState(
            TelescopeHardwareStateScope scope,
            string state,
            double previousRightAscension,
            double previousDeclination)
        {
            scope.WriteSlewTrackingState(state);
            scope.WriteHardwareField(
                TelescopeHardwareMembers.HasPreviousSlewCoordinates,
                true);
            scope.WriteHardwareField(
                TelescopeHardwareMembers.PreviousSlewRightAscension,
                previousRightAscension);
            scope.WriteHardwareField(
                TelescopeHardwareMembers.PreviousSlewDeclination,
                previousDeclination);
        }

        private static void SeedGotoStartTimeout(
            TelescopeHardwareStateScope scope)
        {
            SeedGotoState(
                scope,
                "Starting",
                CurrentRightAscension,
                CurrentDeclination);

            scope.WriteHardwareField(
                TelescopeHardwareMembers.SlewStartedUtc,
                DateTime.UtcNow - TimeSpan.FromMinutes(1.0));
        }

        private static void SeedGotoTargetMismatch(
            TelescopeHardwareStateScope scope)
        {
            SeedGotoState(
                scope,
                "Settling",
                CurrentRightAscension,
                CurrentDeclination);

            scope.WriteHardwareField(
                TelescopeHardwareMembers.SlewTargetRightAscension,
                TargetRightAscension);
            scope.WriteHardwareField(
                TelescopeHardwareMembers.SlewTargetDeclination,
                TargetDeclination);
            scope.WriteHardwareField(
                TelescopeHardwareMembers.LastSlewMotionUtc,
                DateTime.UtcNow - TimeSpan.FromMinutes(1.0));
        }

        private static void SeedMoveAxisStartTimeout(
            TelescopeHardwareStateScope scope,
            MoveAxisState state)
        {
            scope.WriteMoveAxisState(state);
            scope.WriteHardwareField(
                TelescopeHardwareMembers.MoveAxisOwnerUniqueId,
                (Guid?)Guid.NewGuid());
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
                DateTime.UtcNow - TimeSpan.FromMinutes(1.0));
            scope.WriteHardwareField(
                TelescopeHardwareMembers.HasMoveAxisMotionStarted,
                false);
        }

        private static void SeedMoveAxisStopping(
            TelescopeHardwareStateScope scope)
        {
            scope.WriteMoveAxisState(MoveAxisState.PrimaryStopping);
            scope.WriteHardwareField(
                TelescopeHardwareMembers.MoveAxisOwnerUniqueId,
                (Guid?)Guid.NewGuid());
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
                TelescopeHardwareMembers.LastMoveAxisMotionUtc,
                DateTime.UtcNow - TimeSpan.FromMinutes(1.0));
            scope.WriteHardwareField(
                TelescopeHardwareMembers.MoveAxisStoppingStartedUtc,
                DateTime.UtcNow - TimeSpan.FromMinutes(1.0));
        }

        private static void EnqueueCurrentCoordinates(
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
        }

        private static void AssertCoordinateCommands(
            ScriptedMountTransport fake)
        {
            Assert.Equal(
                new[]
                {
                    Lx200Commands.GetRightAscension,
                    Lx200Commands.GetDeclination
                },
                fake.Commands);
        }

        private static void AssertCoordinateAndStopCommands(
            ScriptedMountTransport fake)
        {
            Assert.Equal(
                new[]
                {
                    Lx200Commands.GetRightAscension,
                    Lx200Commands.GetDeclination,
                    Lx200Commands.StopAllMotion
                },
                fake.Commands);
        }

        private static void AssertDriverInvalidOperation(
            Exception exception,
            string expectedMessage)
        {
            Assert.NotNull(exception);
            Assert.Equal(
                "ASCOM.InvalidOperationException",
                exception.GetType().FullName);
            Assert.Equal(expectedMessage, exception.Message);
        }

        private static bool ReadSlewing(DriverReflection reflection)
        {
            Type hardwareType = reflection.DriverAssembly.GetType(
                TelescopeHardwareTypeName,
                true);

            PropertyInfo slewing = hardwareType.GetProperty(
                "Slewing",
                BindingFlags.NonPublic | BindingFlags.Static);

            Assert.NotNull(slewing);

            try
            {
                object? value = slewing.GetValue(null);
                return Assert.IsType<bool>(value);
            }
            catch (TargetInvocationException ex)
                when (ex.InnerException != null)
            {
                ExceptionDispatchInfo
                    .Capture(ex.InnerException)
                    .Throw();

                throw;
            }
        }

        private static void AddGotoStateChangedHandler(
            DriverReflection reflection,
            Action<string> handler)
        {
            GetGotoStateChangedAccessor(
                reflection,
                true)
                .Invoke(
                    null,
                    new object[] { handler });
        }

        private static void RemoveGotoStateChangedHandler(
            DriverReflection reflection,
            Action<string> handler)
        {
            GetGotoStateChangedAccessor(
                reflection,
                false)
                .Invoke(
                    null,
                    new object[] { handler });
        }

        private static MethodInfo GetGotoStateChangedAccessor(
            DriverReflection reflection,
            bool add)
        {
            Type eventType = reflection.DriverAssembly.GetType(
                HardwareSupportDiagnosticEventsTypeName,
                true);

            EventInfo gotoStateChanged = eventType.GetEvent(
                "GotoStateChanged",
                BindingFlags.NonPublic | BindingFlags.Static);

            Assert.NotNull(gotoStateChanged);

            MethodInfo accessor =
                add
                    ? gotoStateChanged.GetAddMethod(true)
                    : gotoStateChanged.GetRemoveMethod(true);

            Assert.NotNull(accessor);

            return accessor;
        }

        private static void AddMoveAxisStateChangedHandler(
            DriverReflection reflection,
            Action<string> handler)
        {
            GetMoveAxisStateChangedAccessor(
                reflection,
                true)
                .Invoke(
                    null,
                    new object[] { handler });
        }

        private static void RemoveMoveAxisStateChangedHandler(
            DriverReflection reflection,
            Action<string> handler)
        {
            GetMoveAxisStateChangedAccessor(
                reflection,
                false)
                .Invoke(
                    null,
                    new object[] { handler });
        }

        private static MethodInfo GetMoveAxisStateChangedAccessor(
            DriverReflection reflection,
            bool add)
        {
            Type eventType = reflection.DriverAssembly.GetType(
                HardwareSupportDiagnosticEventsTypeName,
                true);

            EventInfo moveAxisStateChanged = eventType.GetEvent(
                "MoveAxisStateChanged",
                BindingFlags.NonPublic | BindingFlags.Static);

            Assert.NotNull(moveAxisStateChanged);

            MethodInfo accessor =
                add
                    ? moveAxisStateChanged.GetAddMethod(true)
                    : moveAxisStateChanged.GetRemoveMethod(true);

            Assert.NotNull(accessor);

            return accessor;
        }

        private static void AddStatusChangedHandler(
            DriverReflection reflection,
            Action handler)
        {
            GetStatusChangedAccessor(
                reflection,
                true)
                .Invoke(
                    null,
                    new object[] { handler });
        }

        private static void RemoveStatusChangedHandler(
            DriverReflection reflection,
            Action handler)
        {
            GetStatusChangedAccessor(
                reflection,
                false)
                .Invoke(
                    null,
                    new object[] { handler });
        }

        private static MethodInfo GetStatusChangedAccessor(
            DriverReflection reflection,
            bool add)
        {
            Type eventType = reflection.DriverAssembly.GetType(
                HardwareSupportStatusEventsTypeName,
                true);

            EventInfo statusChanged = eventType.GetEvent(
                "StatusChanged",
                BindingFlags.NonPublic | BindingFlags.Static);

            Assert.NotNull(statusChanged);

            MethodInfo accessor =
                add
                    ? statusChanged.GetAddMethod(true)
                    : statusChanged.GetRemoveMethod(true);

            Assert.NotNull(accessor);

            return accessor;
        }

        private sealed class DriverTestContext : IDisposable
        {
            internal DriverTestContext()
            {
                Reflection = DriverReflection.Load();
                Scope = TelescopeHardwareStateScope.Create(Reflection);
                Fake = new ScriptedMountTransport();

                var protocol = new Lx200Protocol(Fake);

                Fake.EnqueueResult(
                    TransportOperationKind.Connect,
                    null);

                protocol.Connect();
                Scope.InjectProtocol(protocol);
                Scope.SetFakeConnectedState(true);
            }

            internal DriverReflection Reflection { get; }

            internal TelescopeHardwareStateScope Scope { get; }

            internal ScriptedMountTransport Fake { get; }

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
