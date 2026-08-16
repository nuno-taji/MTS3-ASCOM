using System;
using System.Reflection;
using System.Threading;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using MTS3.Core.Protocol;
using MTS3.Core.Safety;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class AbortSlewStatusEventTests
    {
        private const string HardwareSupportStatusEventsTypeName =
            "ASCOM.LocalServer.Support.HardwareSupportStatusEvents";

        private const string HardwareSupportDiagnosticEventsTypeName =
            "ASCOM.LocalServer.Support.HardwareSupportDiagnosticEvents";

        [Fact]
        public void IdleStates_WhenAbortSlewLeavesVisibleStateUnchanged_DoesNotRaise()
        {
            using (var context = new DriverTestContext())
            {
                context.Fake.EnqueueResult(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion);

                int callCount = 0;
                Action handler = () => callCount++;

                AddStatusChangedHandler(context.Reflection, handler);

                try
                {
                    context.Reflection.InvokeAbortSlew();

                    Assert.Equal(0, callCount);
                    Assert.Equal("Idle", context.Scope.SlewTrackingStateName);
                    Assert.Equal(MoveAxisState.Idle, context.Scope.MoveAxisState);
                }
                finally
                {
                    RemoveStatusChangedHandler(context.Reflection, handler);
                }
            }
        }

        [Fact]
        public void ActiveGoto_WhenAbortSlewChangesState_RaisesOnceOutsideLock()
        {
            using (var context = new DriverTestContext())
            {
                context.Scope.WriteSlewTrackingState("Moving");
                context.Fake.EnqueueResult(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion);

                object connectionLock =
                    context.Reflection.ReadHardwareField<object>(
                        "connectionLock");

                int callCount = 0;
                bool lockHeld = true;
                Action handler = () =>
                {
                    callCount++;
                    lockHeld = Monitor.IsEntered(connectionLock);
                };

                AddStatusChangedHandler(context.Reflection, handler);

                try
                {
                    context.Reflection.InvokeAbortSlew();

                    Assert.Equal(1, callCount);
                    Assert.False(lockHeld);
                    Assert.Equal(
                        "Stopping",
                        context.Scope.SlewTrackingStateName);
                }
                finally
                {
                    RemoveStatusChangedHandler(context.Reflection, handler);
                }
            }
        }

        [Fact]
        public void ActiveGoto_WhenAbortSlewChangesState_RaisesGotoDiagnosticOnceOutsideLock()
        {
            using (var context = new DriverTestContext())
            {
                context.Scope.WriteSlewTrackingState("Moving");
                context.Fake.EnqueueResult(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion);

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
                    context.Reflection.InvokeAbortSlew();

                    Assert.Equal(1, callCount);
                    Assert.False(lockHeld);
                    Assert.Equal("Stopping", observedState);
                    Assert.Equal(
                        "Stopping",
                        context.Scope.SlewTrackingStateName);
                }
                finally
                {
                    RemoveGotoStateChangedHandler(context.Reflection, handler);
                }
            }
        }

        [Fact]
        public void ActiveMoveAxis_WhenAbortSlewChangesState_RaisesOnce()
        {
            using (var context = new DriverTestContext())
            {
                context.Scope.WriteMoveAxisState(
                    MoveAxisState.PrimaryPositive);

                context.Fake.EnqueueResult(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion);

                int callCount = 0;
                Action handler = () => callCount++;

                AddStatusChangedHandler(context.Reflection, handler);

                try
                {
                    context.Reflection.InvokeAbortSlew();

                    Assert.Equal(1, callCount);
                    Assert.Equal(
                        MoveAxisState.PrimaryStopping,
                        context.Scope.MoveAxisState);
                }
                finally
                {
                    RemoveStatusChangedHandler(context.Reflection, handler);
                }
            }
        }

        [Fact]
        public void ActiveMoveAxis_WhenAbortSlewChangesState_RaisesMoveAxisDiagnosticOnceOutsideLock()
        {
            using (var context = new DriverTestContext())
            {
                context.Scope.WriteMoveAxisState(
                    MoveAxisState.PrimaryPositive);

                context.Fake.EnqueueResult(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion);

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
                    context.Reflection.InvokeAbortSlew();

                    Assert.Equal(1, callCount);
                    Assert.False(lockHeld);
                    Assert.Equal(
                        "PrimaryStopping",
                        observedState);
                    Assert.Equal(
                        MoveAxisState.PrimaryStopping,
                        context.Scope.MoveAxisState);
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
        public void ActiveGotoAndMoveAxis_WhenBothStatesChange_RaisesOnce()
        {
            using (var context = new DriverTestContext())
            {
                context.Scope.WriteSlewTrackingState("Moving");
                context.Scope.WriteMoveAxisState(
                    MoveAxisState.SecondaryNegative);

                context.Fake.EnqueueResult(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion);

                int callCount = 0;
                Action handler = () => callCount++;

                AddStatusChangedHandler(context.Reflection, handler);

                try
                {
                    context.Reflection.InvokeAbortSlew();

                    Assert.Equal(1, callCount);
                    Assert.Equal(
                        "Stopping",
                        context.Scope.SlewTrackingStateName);
                    Assert.Equal(
                        MoveAxisState.SecondaryStopping,
                        context.Scope.MoveAxisState);
                }
                finally
                {
                    RemoveStatusChangedHandler(context.Reflection, handler);
                }
            }
        }

        [Fact]
        public void StopAllMotionFailure_BeforeVisibleStateChanges_DoesNotRaise()
        {
            using (var context = new DriverTestContext())
            {
                context.Scope.WriteSlewTrackingState("Moving");

                var expected = new InvalidOperationException(
                    "scripted AbortSlew stop failure");

                context.Fake.EnqueueException(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion,
                    expected);

                int callCount = 0;
                Action handler = () => callCount++;

                AddStatusChangedHandler(context.Reflection, handler);

                try
                {
                    Exception actual = Record.Exception(
                        () => context.Reflection.InvokeAbortSlew());

                    Assert.Same(expected, actual);
                    Assert.Equal(0, callCount);
                    Assert.Equal("Moving", context.Scope.SlewTrackingStateName);
                }
                finally
                {
                    RemoveStatusChangedHandler(context.Reflection, handler);
                }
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
