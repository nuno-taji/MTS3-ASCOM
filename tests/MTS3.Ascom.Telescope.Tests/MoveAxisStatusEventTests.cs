using System;
using System.Reflection;
using System.Threading;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using MTS3.Core.Protocol;
using MTS3.Core.Safety;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class MoveAxisStatusEventTests
    {
        private const string HardwareSupportStatusEventsTypeName =
            "ASCOM.LocalServer.Support.HardwareSupportStatusEvents";

        private const string HardwareSupportDiagnosticEventsTypeName =
            "ASCOM.LocalServer.Support.HardwareSupportDiagnosticEvents";

        [Fact]
        public void NoOperation_WhenMoveAxisStateIsUnchanged_DoesNotRaise()
        {
            using (var context = new DriverTestContext())
            {
                int callCount = 0;
                Action handler = () => callCount++;

                AddStatusChangedHandler(context.Reflection, handler);

                try
                {
                    context.Reflection.InvokeMoveAxis(
                        Guid.NewGuid(),
                        "axisPrimary",
                        0.0);

                    Assert.Equal(0, callCount);
                    Assert.Equal(MoveAxisState.Idle, context.Scope.MoveAxisState);
                }
                finally
                {
                    RemoveStatusChangedHandler(context.Reflection, handler);
                }
            }
        }

        [Fact]
        public void SuccessfulStart_WhenStateChanges_RaisesOnceOutsideLock()
        {
            using (var context = new DriverTestContext())
            {
                EnqueueStartPrefix(context.Fake);
                context.Fake.EnqueueResult(
                    TransportOperationKind.Send,
                    Lx200Commands.MoveEast);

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
                    context.Reflection.InvokeMoveAxis(
                        Guid.NewGuid(),
                        "axisPrimary",
                        MoveAxisRatePolicy.SupportedRateDegreesPerSecond);

                    Assert.Equal(1, callCount);
                    Assert.False(lockHeld);
                    Assert.Equal(
                        MoveAxisState.PrimaryPositive,
                        context.Scope.MoveAxisState);
                }
                finally
                {
                    RemoveStatusChangedHandler(context.Reflection, handler);
                }
            }
        }

        [Fact]
        public void SuccessfulStart_WhenStateChanges_RaisesMoveAxisDiagnosticOnceOutsideLock()
        {
            using (var context = new DriverTestContext())
            {
                EnqueueStartPrefix(context.Fake);
                context.Fake.EnqueueResult(
                    TransportOperationKind.Send,
                    Lx200Commands.MoveEast);

                object connectionLock =
                    context.Reflection.ReadHardwareField<object>(
                        "connectionLock");

                int callCount = 0;
                bool lockHeld = true;
                string observedState = null;

                Action<string> handler = state =>
                {
                    callCount++;
                    lockHeld = Monitor.IsEntered(connectionLock);
                    observedState = state;
                };

                AddMoveAxisStateChangedHandler(
                    context.Reflection,
                    handler);

                try
                {
                    context.Reflection.InvokeMoveAxis(
                        Guid.NewGuid(),
                        "axisPrimary",
                        MoveAxisRatePolicy.SupportedRateDegreesPerSecond);

                    Assert.Equal(1, callCount);
                    Assert.False(lockHeld);
                    Assert.Equal(
                        "PrimaryPositive",
                        observedState);
                    Assert.Equal(
                        MoveAxisState.PrimaryPositive,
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
        public void SuccessfulStop_WhenStateChanges_RaisesOnce()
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
                    context.Reflection.InvokeMoveAxis(
                        Guid.NewGuid(),
                        "axisPrimary",
                        0.0);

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
        public void DirectionalStartFailure_WhenSafetyStopSucceeds_RaisesFinalStoppingStateOnce()
        {
            using (var context = new DriverTestContext())
            {
                EnqueueStartPrefix(context.Fake);

                var expected = new InvalidOperationException(
                    "scripted MoveAxis directional start failure");

                context.Fake.EnqueueException(
                    TransportOperationKind.Send,
                    Lx200Commands.MoveEast,
                    expected);

                context.Fake.EnqueueResult(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion);

                int callCount = 0;
                Action handler = () => callCount++;

                AddStatusChangedHandler(context.Reflection, handler);

                try
                {
                    Exception actual = Record.Exception(
                        () => context.Reflection.InvokeMoveAxis(
                            Guid.NewGuid(),
                            "axisPrimary",
                            MoveAxisRatePolicy.SupportedRateDegreesPerSecond));

                    Assert.Same(expected, actual);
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
        public void DirectionalStartFailure_WhenSafetyStopFails_RaisesFinalActiveStateOnce()
        {
            using (var context = new DriverTestContext())
            {
                EnqueueStartPrefix(context.Fake);

                var expected = new InvalidOperationException(
                    "scripted MoveAxis directional start failure");

                var stopFailure = new InvalidOperationException(
                    "scripted MoveAxis safety stop failure");

                context.Fake.EnqueueException(
                    TransportOperationKind.Send,
                    Lx200Commands.MoveEast,
                    expected);

                context.Fake.EnqueueException(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion,
                    stopFailure);

                int callCount = 0;
                Action handler = () => callCount++;

                AddStatusChangedHandler(context.Reflection, handler);

                try
                {
                    Exception actual = Record.Exception(
                        () => context.Reflection.InvokeMoveAxis(
                            Guid.NewGuid(),
                            "axisPrimary",
                            MoveAxisRatePolicy.SupportedRateDegreesPerSecond));

                    Assert.Same(expected, actual);
                    Assert.Equal(1, callCount);
                    Assert.Equal(
                        MoveAxisState.PrimaryPositive,
                        context.Scope.MoveAxisState);
                }
                finally
                {
                    RemoveStatusChangedHandler(context.Reflection, handler);
                }
            }
        }

        [Theory]
        [InlineData(
            true,
            "SafetyStopCommandSent",
            "PrimaryStopping")]
        [InlineData(
            false,
            "SafetyStopCommandFailed",
            "PrimaryPositive")]
        public void DirectionalStartFailure_RaisesIncidentOnceOutsideLockBeforeMoveAxisStateAndIsolatesSubscriberFailure(
            bool safetyStopSucceeds,
            string expectedDetail,
            string expectedState)
        {
            using (var context = new DriverTestContext())
            {
                EnqueueStartPrefix(context.Fake);

                var startFailure =
                    new InvalidOperationException(
                        "scripted MoveAxis directional start failure");

                context.Fake.EnqueueException(
                    TransportOperationKind.Send,
                    Lx200Commands.MoveEast,
                    startFailure);

                if (safetyStopSucceeds)
                {
                    context.Fake.EnqueueResult(
                        TransportOperationKind.Send,
                        Lx200Commands.StopAllMotion);
                }
                else
                {
                    context.Fake.EnqueueException(
                        TransportOperationKind.Send,
                        Lx200Commands.StopAllMotion,
                        new InvalidOperationException(
                            "scripted MoveAxis safety stop failure"));
                }

                object connectionLock =
                    context.Reflection.ReadHardwareField<object>(
                        "connectionLock");

                int incidentCallCount = 0;
                int moveAxisStateCallCount = 0;
                int nextOrder = 0;
                int incidentOrder = 0;
                int moveAxisStateOrder = 0;
                bool incidentLockHeld = true;
                string? observedCode = null;
                string? observedDetail = null;
                string? observedState = null;

                Action<string, string> failingIncidentHandler =
                    (code, detail) =>
                    {
                        throw new InvalidOperationException(
                            "scripted Incident subscriber failure");
                    };

                Action<string, string> incidentHandler =
                    (code, detail) =>
                    {
                        incidentCallCount++;
                        incidentLockHeld =
                            Monitor.IsEntered(
                                connectionLock);
                        incidentOrder =
                            ++nextOrder;
                        observedCode =
                            code;
                        observedDetail =
                            detail;
                    };

                Action<string> moveAxisStateHandler =
                    state =>
                    {
                        moveAxisStateCallCount++;
                        moveAxisStateOrder =
                            ++nextOrder;
                        observedState =
                            state;
                    };

                AddIncidentOccurredHandler(
                    context.Reflection,
                    failingIncidentHandler);

                AddIncidentOccurredHandler(
                    context.Reflection,
                    incidentHandler);

                AddMoveAxisStateChangedHandler(
                    context.Reflection,
                    moveAxisStateHandler);

                try
                {
                    Exception actual =
                        Record.Exception(
                            () => context.Reflection.InvokeMoveAxis(
                                Guid.NewGuid(),
                                "axisPrimary",
                                MoveAxisRatePolicy
                                    .SupportedRateDegreesPerSecond));

                    Assert.Same(
                        startFailure,
                        actual);

                    Assert.Equal(
                        1,
                        incidentCallCount);

                    Assert.Equal(
                        1,
                        moveAxisStateCallCount);

                    Assert.False(
                        incidentLockHeld);

                    Assert.Equal(
                        1,
                        incidentOrder);

                    Assert.Equal(
                        2,
                        moveAxisStateOrder);

                    Assert.Equal(
                        "MoveAxisStartFailedOrUncertain",
                        observedCode);

                    Assert.Equal(
                        expectedDetail,
                        observedDetail);

                    Assert.Equal(
                        expectedState,
                        observedState);

                    Assert.Equal(
                        expectedState,
                        context.Scope.MoveAxisState.ToString());
                }
                finally
                {
                    RemoveMoveAxisStateChangedHandler(
                        context.Reflection,
                        moveAxisStateHandler);

                    RemoveIncidentOccurredHandler(
                        context.Reflection,
                        incidentHandler);

                    RemoveIncidentOccurredHandler(
                        context.Reflection,
                        failingIncidentHandler);
                }
            }
        }

        [Fact]
        public void CoordinateReadFailure_BeforeStateMutation_DoesNotRaise()
        {
            using (var context = new DriverTestContext())
            {
                var expected = new InvalidOperationException(
                    "scripted MoveAxis coordinate read failure");

                context.Fake.EnqueueException(
                    TransportOperationKind.SendAndReadTerminated,
                    Lx200Commands.GetRightAscension,
                    expected);

                int callCount = 0;
                Action handler = () => callCount++;

                AddStatusChangedHandler(context.Reflection, handler);

                try
                {
                    Exception actual = Record.Exception(
                        () => context.Reflection.InvokeMoveAxis(
                            Guid.NewGuid(),
                            "axisPrimary",
                            MoveAxisRatePolicy.SupportedRateDegreesPerSecond));

                    Assert.Same(expected, actual);
                    Assert.Equal(0, callCount);
                    Assert.Equal(MoveAxisState.Idle, context.Scope.MoveAxisState);
                }
                finally
                {
                    RemoveStatusChangedHandler(context.Reflection, handler);
                }
            }
        }

        private static void EnqueueStartPrefix(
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

        private static void AddIncidentOccurredHandler(
            DriverReflection reflection,
            Action<string, string> handler)
        {
            GetIncidentOccurredAccessor(
                    reflection,
                    true)
                .Invoke(
                    null,
                    new object[] { handler });
        }

        private static void RemoveIncidentOccurredHandler(
            DriverReflection reflection,
            Action<string, string> handler)
        {
            GetIncidentOccurredAccessor(
                    reflection,
                    false)
                .Invoke(
                    null,
                    new object[] { handler });
        }

        private static MethodInfo GetIncidentOccurredAccessor(
            DriverReflection reflection,
            bool add)
        {
            Type eventType =
                reflection.DriverAssembly.GetType(
                    HardwareSupportDiagnosticEventsTypeName,
                    true);

            EventInfo incidentOccurred =
                eventType.GetEvent(
                    "IncidentOccurred",
                    BindingFlags.NonPublic |
                    BindingFlags.Static);

            Assert.NotNull(
                incidentOccurred);

            MethodInfo accessor =
                add
                    ? incidentOccurred.GetAddMethod(true)
                    : incidentOccurred.GetRemoveMethod(true);

            Assert.NotNull(
                accessor);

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
