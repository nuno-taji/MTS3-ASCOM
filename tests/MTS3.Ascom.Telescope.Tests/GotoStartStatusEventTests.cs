using System;
using System.Reflection;
using System.Threading;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using MTS3.Core.Protocol;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class GotoStartStatusEventTests
    {
        private const double TargetRightAscension = 13.0;
        private const double TargetDeclination = 20.0;

        private const string HardwareSupportStatusEventsTypeName =
            "ASCOM.LocalServer.Support.HardwareSupportStatusEvents";

        private const string HardwareSupportDiagnosticEventsTypeName =
            "ASCOM.LocalServer.Support.HardwareSupportDiagnosticEvents";

        [Fact]
        public void SlewToCoordinatesAsync_SuccessfulStart_RaisesOnceOutsideLock()
        {
            using (var context = new DriverTestContext())
            {
                EnqueueCoordinateStart(context.Fake, "0");

                object connectionLock =
                    context.Reflection.ReadHardwareField<object>(
                        "connectionLock");

                int callCount = 0;
                bool lockHeld = true;
                string? observedState = null;
                Action handler = () =>
                {
                    callCount++;
                    lockHeld = Monitor.IsEntered(connectionLock);
                    observedState = context.Scope.SlewTrackingStateName;
                };

                AddStatusChangedHandler(context.Reflection, handler);

                try
                {
                    InvokeSlewToCoordinatesAsync(context.Reflection);

                    Assert.Equal(1, callCount);
                    Assert.False(lockHeld);
                    Assert.Equal("Starting", observedState);
                    Assert.Equal("Starting", context.Scope.SlewTrackingStateName);
                }
                finally
                {
                    RemoveStatusChangedHandler(context.Reflection, handler);
                }
            }
        }

        [Fact]
        public void SlewToCoordinatesAsync_SuccessfulStart_RaisesGotoDiagnosticOnceOutsideLock()
        {
            using (var context = new DriverTestContext())
            {
                EnqueueCoordinateStart(context.Fake, "0");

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
                    InvokeSlewToCoordinatesAsync(context.Reflection);

                    Assert.Equal(1, callCount);
                    Assert.False(lockHeld);
                    Assert.Equal("Starting", observedState);
                    Assert.Equal("Starting", context.Scope.SlewTrackingStateName);
                }
                finally
                {
                    RemoveGotoStateChangedHandler(context.Reflection, handler);
                }
            }
        }

        [Fact]
        public void SlewToTargetAsync_SuccessfulStart_RaisesOnce()
        {
            using (var context = new DriverTestContext())
            {
                EnqueueStoredTargetRead(context.Fake);
                EnqueueCoordinateStart(context.Fake, "0");

                int callCount = 0;
                string? observedState = null;
                Action handler = () =>
                {
                    callCount++;
                    observedState = context.Scope.SlewTrackingStateName;
                };

                AddStatusChangedHandler(context.Reflection, handler);

                try
                {
                    InvokeSlewToTargetAsync(context.Reflection);

                    Assert.Equal(1, callCount);
                    Assert.Equal("Starting", observedState);
                    Assert.Equal("Starting", context.Scope.SlewTrackingStateName);
                }
                finally
                {
                    RemoveStatusChangedHandler(context.Reflection, handler);
                }
            }
        }

        [Fact]
        public void SlewToCoordinates_SuccessfulStart_NotifiesBeforeWaitCompletes()
        {
            using (var context = new DriverTestContext())
            {
                EnqueueCoordinateStart(context.Fake, "0");

                int callCount = 0;
                string? observedStartState = null;
                string? observedCompletionState = null;
                Action handler = () =>
                {
                    callCount++;

                    if (callCount == 1)
                    {
                        observedStartState = context.Scope.SlewTrackingStateName;
                        PrepareSynchronousCompletion(context);
                    }
                    else if (callCount == 2)
                    {
                        observedCompletionState = context.Scope.SlewTrackingStateName;
                    }
                };

                AddStatusChangedHandler(context.Reflection, handler);

                try
                {
                    InvokeSlewToCoordinates(context.Reflection);

                    Assert.Equal(2, callCount);
                    Assert.Equal("Starting", observedStartState);
                    Assert.Equal("Idle", observedCompletionState);
                    Assert.Equal("Idle", context.Scope.SlewTrackingStateName);
                }
                finally
                {
                    RemoveStatusChangedHandler(context.Reflection, handler);
                }
            }
        }

        [Fact]
        public void SlewToTarget_SuccessfulStart_NotifiesBeforeWaitCompletes()
        {
            using (var context = new DriverTestContext())
            {
                EnqueueStoredTargetRead(context.Fake);
                EnqueueCoordinateStart(context.Fake, "0");

                int callCount = 0;
                string? observedStartState = null;
                string? observedCompletionState = null;
                Action handler = () =>
                {
                    callCount++;

                    if (callCount == 1)
                    {
                        observedStartState = context.Scope.SlewTrackingStateName;
                        PrepareSynchronousCompletion(context);
                    }
                    else if (callCount == 2)
                    {
                        observedCompletionState = context.Scope.SlewTrackingStateName;
                    }
                };

                AddStatusChangedHandler(context.Reflection, handler);

                try
                {
                    InvokeSlewToTarget(context.Reflection);

                    Assert.Equal(2, callCount);
                    Assert.Equal("Starting", observedStartState);
                    Assert.Equal("Idle", observedCompletionState);
                    Assert.Equal("Idle", context.Scope.SlewTrackingStateName);
                }
                finally
                {
                    RemoveStatusChangedHandler(context.Reflection, handler);
                }
            }
        }

        [Fact]
        public void StartSlewFailure_WhenSafetyStopSucceeds_RaisesFinalStoppingStateOnce()
        {
            using (var context = new DriverTestContext())
            {
                var expected = new InvalidOperationException(
                    "scripted GOTO start failure");

                EnqueueCoordinateStartPrefix(context.Fake);
                context.Fake.EnqueueException(
                    TransportOperationKind.SendAndReadSingleCharacterOrTerminated,
                    Lx200Commands.StartSlew,
                    expected);
                context.Fake.EnqueueResult(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion);

                int callCount = 0;
                string? observedState = null;
                Action handler = () =>
                {
                    callCount++;
                    observedState = context.Scope.SlewTrackingStateName;
                };

                AddStatusChangedHandler(context.Reflection, handler);

                try
                {
                    Exception actual = Record.Exception(
                        () => InvokeSlewToCoordinatesAsync(context.Reflection));

                    Assert.Same(expected, actual);
                    Assert.Equal(1, callCount);
                    Assert.Equal("Stopping", observedState);
                    Assert.Equal("Stopping", context.Scope.SlewTrackingStateName);
                }
                finally
                {
                    RemoveStatusChangedHandler(context.Reflection, handler);
                }
            }
        }

        [Fact]
        public void StartSlewFailure_WhenSafetyStopFails_RaisesFinalStartingStateOnce()
        {
            using (var context = new DriverTestContext())
            {
                var expected = new InvalidOperationException(
                    "scripted GOTO start failure");

                var stopFailure = new InvalidOperationException(
                    "scripted GOTO safety stop failure");

                EnqueueCoordinateStartPrefix(context.Fake);
                context.Fake.EnqueueException(
                    TransportOperationKind.SendAndReadSingleCharacterOrTerminated,
                    Lx200Commands.StartSlew,
                    expected);
                context.Fake.EnqueueException(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion,
                    stopFailure);

                int callCount = 0;
                string? observedState = null;
                Action handler = () =>
                {
                    callCount++;
                    observedState = context.Scope.SlewTrackingStateName;
                };

                AddStatusChangedHandler(context.Reflection, handler);

                try
                {
                    Exception actual = Record.Exception(
                        () => InvokeSlewToCoordinatesAsync(context.Reflection));

                    Assert.Same(expected, actual);
                    Assert.Equal(1, callCount);
                    Assert.Equal("Starting", observedState);
                    Assert.Equal("Starting", context.Scope.SlewTrackingStateName);
                }
                finally
                {
                    RemoveStatusChangedHandler(context.Reflection, handler);
                }
            }
        }

        [Theory]
        [InlineData(
            "SlewToCoordinates",
            true,
            "SafetyStopCommandSent",
            "Stopping")]
        [InlineData(
            "SlewToCoordinates",
            false,
            "SafetyStopCommandFailed",
            "Starting")]
        [InlineData(
            "SlewToCoordinatesAsync",
            true,
            "SafetyStopCommandSent",
            "Stopping")]
        [InlineData(
            "SlewToCoordinatesAsync",
            false,
            "SafetyStopCommandFailed",
            "Starting")]
        [InlineData(
            "SlewToTarget",
            true,
            "SafetyStopCommandSent",
            "Stopping")]
        [InlineData(
            "SlewToTarget",
            false,
            "SafetyStopCommandFailed",
            "Starting")]
        [InlineData(
            "SlewToTargetAsync",
            true,
            "SafetyStopCommandSent",
            "Stopping")]
        [InlineData(
            "SlewToTargetAsync",
            false,
            "SafetyStopCommandFailed",
            "Starting")]
        public void StartSlewFailure_RaisesIncidentOnceOutsideLockBeforeGotoStateForEveryPublicBoundary(
            string operationName,
            bool safetyStopSucceeds,
            string expectedDetail,
            string expectedState)
        {
            using (var context = new DriverTestContext())
            {
                if (operationName == "SlewToTarget" ||
                    operationName == "SlewToTargetAsync")
                {
                    EnqueueStoredTargetRead(
                        context.Fake);
                }

                EnqueueCoordinateStartPrefix(
                    context.Fake);

                var startFailure =
                    new InvalidOperationException(
                        "scripted GOTO start failure");

                context.Fake.EnqueueException(
                    TransportOperationKind.SendAndReadSingleCharacterOrTerminated,
                    Lx200Commands.StartSlew,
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
                            "scripted GOTO safety stop failure"));
                }

                object connectionLock =
                    context.Reflection.ReadHardwareField<object>(
                        "connectionLock");

                int incidentCallCount = 0;
                int gotoStateCallCount = 0;
                int nextOrder = 0;
                int incidentOrder = 0;
                int gotoStateOrder = 0;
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

                Action<string> gotoStateHandler =
                    state =>
                    {
                        gotoStateCallCount++;

                        gotoStateOrder =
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

                AddGotoStateChangedHandler(
                    context.Reflection,
                    gotoStateHandler);

                try
                {
                    Exception actual =
                        Record.Exception(
                            () => InvokeGotoBoundary(
                                context.Reflection,
                                operationName));

                    Assert.Same(
                        startFailure,
                        actual);

                    Assert.Equal(
                        1,
                        incidentCallCount);

                    Assert.Equal(
                        1,
                        gotoStateCallCount);

                    Assert.False(
                        incidentLockHeld);

                    Assert.Equal(
                        1,
                        incidentOrder);

                    Assert.Equal(
                        2,
                        gotoStateOrder);

                    Assert.Equal(
                        "GotoStartFailedOrUncertain",
                        observedCode);

                    Assert.Equal(
                        expectedDetail,
                        observedDetail);

                    Assert.Equal(
                        expectedState,
                        observedState);

                    Assert.Equal(
                        expectedState,
                        context.Scope.SlewTrackingStateName);
                }
                finally
                {
                    RemoveGotoStateChangedHandler(
                        context.Reflection,
                        gotoStateHandler);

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
        public void KnownStartRejection_WhenStateRemainsIdle_DoesNotRaise()
        {
            using (var context = new DriverTestContext())
            {
                EnqueueCoordinateStart(context.Fake, "1#");

                int callCount = 0;
                Action handler = () => callCount++;

                AddStatusChangedHandler(context.Reflection, handler);

                try
                {
                    Exception actual = Record.Exception(
                        () => InvokeSlewToCoordinatesAsync(context.Reflection));

                    Assert.NotNull(actual);
                    Assert.Equal(0, callCount);
                    Assert.Equal("Idle", context.Scope.SlewTrackingStateName);
                }
                finally
                {
                    RemoveStatusChangedHandler(context.Reflection, handler);
                }
            }
        }

        [Fact]
        public void BaselineReadFailure_BeforeStateMutation_DoesNotRaise()
        {
            using (var context = new DriverTestContext())
            {
                var expected = new InvalidOperationException(
                    "scripted GOTO baseline read failure");

                EnqueueTargetSetup(context.Fake);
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
                        () => InvokeSlewToCoordinatesAsync(context.Reflection));

                    Assert.Same(expected, actual);
                    Assert.Equal(0, callCount);
                    Assert.Equal("Idle", context.Scope.SlewTrackingStateName);
                }
                finally
                {
                    RemoveStatusChangedHandler(context.Reflection, handler);
                }
            }
        }

        private static void InvokeGotoBoundary(
            DriverReflection reflection,
            string operationName)
        {
            switch (operationName)
            {
                case "SlewToCoordinates":
                    InvokeSlewToCoordinates(
                        reflection);
                    return;

                case "SlewToCoordinatesAsync":
                    InvokeSlewToCoordinatesAsync(
                        reflection);
                    return;

                case "SlewToTarget":
                    InvokeSlewToTarget(
                        reflection);
                    return;

                case "SlewToTargetAsync":
                    InvokeSlewToTargetAsync(
                        reflection);
                    return;

                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(operationName),
                        operationName,
                        "Unknown GOTO public boundary.");
            }
        }

        private static void InvokeSlewToCoordinates(
            DriverReflection reflection)
        {
            reflection.InvokeHardwareMethod(
                "SlewToCoordinates",
                new[] { typeof(double), typeof(double) },
                TargetRightAscension,
                TargetDeclination);
        }

        private static void InvokeSlewToCoordinatesAsync(
            DriverReflection reflection)
        {
            reflection.InvokeHardwareMethod(
                "SlewToCoordinatesAsync",
                new[] { typeof(double), typeof(double) },
                TargetRightAscension,
                TargetDeclination);
        }

        private static void InvokeSlewToTarget(
            DriverReflection reflection)
        {
            reflection.InvokeHardwareMethod(
                "SlewToTarget",
                Type.EmptyTypes);
        }

        private static void InvokeSlewToTargetAsync(
            DriverReflection reflection)
        {
            reflection.InvokeHardwareMethod(
                "SlewToTargetAsync",
                Type.EmptyTypes);
        }

        private static void EnqueueStoredTargetRead(
            ScriptedMountTransport fake)
        {
            fake.EnqueueResult(
                TransportOperationKind.SendAndReadTerminated,
                Lx200Commands.GetTargetRightAscension,
                "13:00:00");

            fake.EnqueueResult(
                TransportOperationKind.SendAndReadTerminated,
                Lx200Commands.GetTargetDeclination,
                "+20*00:00");
        }

        private static void EnqueueCoordinateStart(
            ScriptedMountTransport fake,
            string startResult)
        {
            EnqueueCoordinateStartPrefix(fake);

            fake.EnqueueResult(
                TransportOperationKind.SendAndReadSingleCharacterOrTerminated,
                Lx200Commands.StartSlew,
                startResult);
        }

        private static void EnqueueCoordinateStartPrefix(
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
                Lx200Commands.SetTargetRightAscension(TargetRightAscension),
                '1');

            fake.EnqueueResult(
                TransportOperationKind.SendAndReadSingleCharacter,
                Lx200Commands.SetTargetDeclination(TargetDeclination),
                '1');
        }

        private static void PrepareSynchronousCompletion(
            DriverTestContext context)
        {
            context.Scope.WriteSlewTrackingState("Settling");
            context.Scope.WriteHardwareField(
                TelescopeHardwareMembers.HasPreviousSlewCoordinates,
                true);
            context.Scope.WriteHardwareField(
                TelescopeHardwareMembers.PreviousSlewRightAscension,
                TargetRightAscension);
            context.Scope.WriteHardwareField(
                TelescopeHardwareMembers.PreviousSlewDeclination,
                TargetDeclination);
            context.Scope.WriteHardwareField(
                TelescopeHardwareMembers.LastSlewMotionUtc,
                DateTime.UtcNow - TimeSpan.FromSeconds(3.0));

            context.Fake.EnqueueResult(
                TransportOperationKind.SendAndReadTerminated,
                Lx200Commands.GetRightAscension,
                "13:00:00");

            context.Fake.EnqueueResult(
                TransportOperationKind.SendAndReadTerminated,
                Lx200Commands.GetDeclination,
                "+20*00:00");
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
