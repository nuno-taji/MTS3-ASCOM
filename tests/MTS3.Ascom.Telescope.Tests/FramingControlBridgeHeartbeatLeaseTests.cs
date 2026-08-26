using System;
using System.Reflection;
using System.Runtime.ExceptionServices;
using MTS3.Core.FramingProtocol;
using Xunit;
using Xunit.Sdk;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class FramingControlBridgeHeartbeatLeaseTests
    {
        private const string BridgeTypeName =
            "ASCOM.LocalServer.FramingControl.FramingControlBridge";

        private const string SessionA =
            "01234567-89ab-cdef-0123-456789abcdef";

        private const string SessionB =
            "fedcba98-7654-3210-fedc-ba9876543210";

        private static readonly BindingFlags InstanceMemberFlags =
            BindingFlags.Instance |
            BindingFlags.Public |
            BindingFlags.NonPublic;

        [Fact]
        public void
            SixArgumentConstructor_ExistsForInjectedMonotonicElapsedSource()
        {
            Type bridgeType =
                LoadBridgeType();

            ConstructorInfo constructor =
                FindLeaseConstructor(
                    bridgeType);

            Assert.True(
                constructor != null,
                "Required six-argument FramingControlBridge constructor " +
                "(string, Func<FramingStartWireMessage,bool>, Action, " +
                "Action requestStopProgress, Action<Exception>, " +
                "Func<TimeSpan> getMonotonicElapsed) was not found.");
        }

        [Fact]
        public void
            Idle_WatchdogCheckDoesNotReadElapsedOrStop()
        {
            int elapsedReadCount =
                0;

            int stopCallCount =
                0;

            int progressRequestCount =
                0;

            using (IDisposable bridge =
                CreateBridge(
                    () =>
                    {
                        elapsedReadCount++;
                        return TimeSpan.Zero;
                    },
                    () => stopCallCount++,
                    () => progressRequestCount++))
            {
                bool expired =
                    InvokeTryHandleHeartbeatTimeout(
                        bridge,
                        TimeSpan.FromSeconds(10));

                Assert.False(
                    expired);

                Assert.Equal(
                    0,
                    elapsedReadCount);

                Assert.Equal(
                    0,
                    stopCallCount);

                Assert.Equal(
                    0,
                    progressRequestCount);

                Assert.Equal(
                    "Idle",
                    ReadSessionStateName(
                        bridge));
            }
        }

        [Fact]
        public void
            SuccessfulStart_SeedsLeaseAndExpiresAtSuppliedBoundary()
        {
            TimeSpan now =
                TimeSpan.FromSeconds(100);

            int elapsedReadCount =
                0;

            int stopCallCount =
                0;

            int progressRequestCount =
                0;

            using (IDisposable bridge =
                CreateBridge(
                    () =>
                    {
                        elapsedReadCount++;
                        return now;
                    },
                    () => stopCallCount++,
                    () => progressRequestCount++))
            {
                InvokeStart(
                    bridge,
                    SessionA);

                Assert.Equal(
                    "Active",
                    ReadSessionStateName(
                        bridge));

                Assert.Equal(
                    1,
                    elapsedReadCount);

                now =
                    TimeSpan.FromSeconds(110);

                bool expired =
                    InvokeTryHandleHeartbeatTimeout(
                        bridge,
                        TimeSpan.FromSeconds(10));

                Assert.True(
                    expired);

                Assert.Equal(
                    2,
                    elapsedReadCount);

                Assert.Equal(
                    1,
                    stopCallCount);

                Assert.Equal(
                    1,
                    progressRequestCount);

                Assert.Equal(
                    "Stopping",
                    ReadSessionStateName(
                        bridge));
            }
        }

        [Fact]
        public void
            CurrentActiveHeartbeat_RefreshesLease()
        {
            TimeSpan now =
                TimeSpan.FromSeconds(100);

            int elapsedReadCount =
                0;

            int stopCallCount =
                0;

            int progressRequestCount =
                0;

            using (IDisposable bridge =
                CreateBridge(
                    () =>
                    {
                        elapsedReadCount++;
                        return now;
                    },
                    () => stopCallCount++,
                    () => progressRequestCount++))
            {
                InvokeStart(
                    bridge,
                    SessionA);

                Assert.Equal(
                    1,
                    elapsedReadCount);

                now =
                    TimeSpan.FromSeconds(109);

                InvokeHeartbeat(
                    bridge,
                    SessionA);

                Assert.Equal(
                    2,
                    elapsedReadCount);

                now =
                    TimeSpan.FromSeconds(110);

                Assert.False(
                    InvokeTryHandleHeartbeatTimeout(
                        bridge,
                        TimeSpan.FromSeconds(10)));

                Assert.Equal(
                    0,
                    stopCallCount);

                Assert.Equal(
                    0,
                    progressRequestCount);

                Assert.Equal(
                    "Active",
                    ReadSessionStateName(
                        bridge));

                now =
                    TimeSpan.FromSeconds(119);

                Assert.True(
                    InvokeTryHandleHeartbeatTimeout(
                        bridge,
                        TimeSpan.FromSeconds(10)));

                Assert.Equal(
                    1,
                    stopCallCount);

                Assert.Equal(
                    1,
                    progressRequestCount);

                Assert.Equal(
                    "Stopping",
                    ReadSessionStateName(
                        bridge));
            }
        }

        [Fact]
        public void
            StaleHeartbeat_DoesNotRefreshLease()
        {
            TimeSpan now =
                TimeSpan.FromSeconds(100);

            int elapsedReadCount =
                0;

            int stopCallCount =
                0;

            int progressRequestCount =
                0;

            using (IDisposable bridge =
                CreateBridge(
                    () =>
                    {
                        elapsedReadCount++;
                        return now;
                    },
                    () => stopCallCount++,
                    () => progressRequestCount++))
            {
                InvokeStart(
                    bridge,
                    SessionA);

                Assert.Equal(
                    1,
                    elapsedReadCount);

                now =
                    TimeSpan.FromSeconds(109);

                InvokeHeartbeat(
                    bridge,
                    SessionB);

                Assert.Equal(
                    1,
                    elapsedReadCount);

                now =
                    TimeSpan.FromSeconds(110);

                Assert.True(
                    InvokeTryHandleHeartbeatTimeout(
                        bridge,
                        TimeSpan.FromSeconds(10)));

                Assert.Equal(
                    1,
                    stopCallCount);

                Assert.Equal(
                    1,
                    progressRequestCount);

                Assert.Equal(
                    "Stopping",
                    ReadSessionStateName(
                        bridge));
            }
        }

        [Fact]
        public void
            Stopping_HeartbeatAndWatchdogAreInert()
        {
            TimeSpan now =
                TimeSpan.Zero;

            int elapsedReadCount =
                0;

            int stopCallCount =
                0;

            int progressRequestCount =
                0;

            using (IDisposable bridge =
                CreateBridge(
                    () =>
                    {
                        elapsedReadCount++;
                        return now;
                    },
                    () => stopCallCount++,
                    () => progressRequestCount++))
            {
                InvokeStart(
                    bridge,
                    SessionA);

                Assert.Equal(
                    1,
                    elapsedReadCount);

                TransitionSessionToStopping(
                    bridge,
                    SessionA);

                now =
                    TimeSpan.FromSeconds(100);

                InvokeHeartbeat(
                    bridge,
                    SessionA);

                Assert.Equal(
                    1,
                    elapsedReadCount);

                bool expired =
                    InvokeTryHandleHeartbeatTimeout(
                        bridge,
                        TimeSpan.FromSeconds(10));

                Assert.False(
                    expired);

                Assert.Equal(
                    1,
                    elapsedReadCount);

                Assert.Equal(
                    0,
                    stopCallCount);

                Assert.Equal(
                    0,
                    progressRequestCount);

                Assert.Equal(
                    "Stopping",
                    ReadSessionStateName(
                        bridge));
            }
        }

        [Fact]
        public void
            ExpiredLease_StopFailureLeavesStoppingAndDoesNotArmProgress()
        {
            TimeSpan now =
                TimeSpan.Zero;

            InvalidOperationException expected =
                new InvalidOperationException(
                    "Simulated heartbeat-timeout stop failure.");

            int progressRequestCount =
                0;

            using (IDisposable bridge =
                CreateBridge(
                    () => now,
                    () => throw expected,
                    () => progressRequestCount++))
            {
                InvokeStart(
                    bridge,
                    SessionA);

                now =
                    TimeSpan.FromSeconds(10);

                InvalidOperationException actual =
                    Assert.Throws<InvalidOperationException>(
                        () =>
                            InvokeTryHandleHeartbeatTimeout(
                                bridge,
                                TimeSpan.FromSeconds(10)));

                Assert.Same(
                    expected,
                    actual);

                Assert.Equal(
                    0,
                    progressRequestCount);

                Assert.Equal(
                    "Stopping",
                    ReadSessionStateName(
                        bridge));
            }
        }

        [Fact]
        public void
            UncertainStart_StopFailure_RequestsWatchdogForRetry()
        {
            InvalidOperationException startFailure =
                new InvalidOperationException(
                    "Simulated uncertain START failure.");

            InvalidOperationException stopFailure =
                new InvalidOperationException(
                    "Simulated uncertain START safety-stop failure.");

            int stopCallCount =
                0;

            int progressRequestCount =
                0;

            int watchdogStartRequestCount =
                0;

            int watchdogStopRequestCount =
                0;

            using (IDisposable bridge =
                CreateBridgeWithWatchdogLifecycle(
                    message => throw startFailure,
                    () =>
                    {
                        stopCallCount++;
                        throw stopFailure;
                    },
                    () => progressRequestCount++,
                    () => watchdogStartRequestCount++,
                    () => watchdogStopRequestCount++))
            {
                InvalidOperationException actual =
                    Assert.Throws<InvalidOperationException>(
                        () =>
                            InvokeStart(
                                bridge,
                                SessionA));

                Assert.Same(
                    startFailure,
                    actual);

                Assert.Equal(
                    1,
                    stopCallCount);

                // The START result is uncertain and its safety STOP failed.
                // Even though normal Active arming was never reached, the
                // server-owned watchdog must now own retry progression.
                Assert.Equal(
                    1,
                    watchdogStartRequestCount);

                Assert.Equal(
                    0,
                    watchdogStopRequestCount);

                Assert.Equal(
                    0,
                    progressRequestCount);

                Assert.Equal(
                    "Stopping",
                    ReadSessionStateName(
                        bridge));
            }
        }
        [Fact]
        public void
            Start_MonotonicSourceFailureUsesExistingUncertainStartSafetyStop()
        {
            InvalidOperationException expected =
                new InvalidOperationException(
                    "Simulated START monotonic-source failure.");

            int stopCallCount =
                0;

            int progressRequestCount =
                0;

            using (IDisposable bridge =
                CreateBridge(
                    () => throw expected,
                    () => stopCallCount++,
                    () => progressRequestCount++))
            {
                InvalidOperationException actual =
                    Assert.Throws<InvalidOperationException>(
                        () =>
                            InvokeStart(
                                bridge,
                                SessionA));

                Assert.Same(
                    expected,
                    actual);

                Assert.Equal(
                    1,
                    stopCallCount);

                Assert.Equal(
                    1,
                    progressRequestCount);

                Assert.Equal(
                    "Stopping",
                    ReadSessionStateName(
                        bridge));
            }
        }
        private static IDisposable CreateBridgeWithWatchdogLifecycle(
            Func<FramingStartWireMessage, bool> startFraming,
            Action stopFraming,
            Action requestStopProgress,
            Action requestWatchdogStart,
            Action requestWatchdogStop)
        {
            if (startFraming == null)
            {
                throw new ArgumentNullException(
                    nameof(startFraming));
            }

            if (stopFraming == null)
            {
                throw new ArgumentNullException(
                    nameof(stopFraming));
            }

            if (requestStopProgress == null)
            {
                throw new ArgumentNullException(
                    nameof(requestStopProgress));
            }

            if (requestWatchdogStart == null)
            {
                throw new ArgumentNullException(
                    nameof(requestWatchdogStart));
            }

            if (requestWatchdogStop == null)
            {
                throw new ArgumentNullException(
                    nameof(requestWatchdogStop));
            }

            Type bridgeType =
                LoadBridgeType();

            ConstructorInfo constructor =
                bridgeType.GetConstructor(
                    InstanceMemberFlags,
                    null,
                    new[]
                    {
                        typeof(string),
                        typeof(Func<FramingStartWireMessage, bool>),
                        typeof(Action),
                        typeof(Action),
                        typeof(Action),
                        typeof(Action),
                        typeof(Action<Exception>)
                    },
                    null);

            if (constructor == null)
            {
                throw new XunitException(
                    "Required watchdog-lifecycle FramingControlBridge " +
                    "constructor was not found.");
            }

            object instance =
                constructor.Invoke(
                    new object[]
                    {
                        "MTS3-ASCOM-FC-4E5K-" +
                            Guid.NewGuid().ToString("N"),
                        startFraming,
                        stopFraming,
                        requestStopProgress,
                        requestWatchdogStart,
                        requestWatchdogStop,
                        new Action<Exception>(
                            _ => { })
                    });

            return
                Assert.IsAssignableFrom<IDisposable>(
                    instance);
        }
        private static IDisposable CreateBridge(
            Func<TimeSpan> getMonotonicElapsed,
            Action stopFraming,
            Action requestStopProgress)
        {
            if (getMonotonicElapsed == null)
            {
                throw new ArgumentNullException(
                    nameof(getMonotonicElapsed));
            }

            if (stopFraming == null)
            {
                throw new ArgumentNullException(
                    nameof(stopFraming));
            }

            if (requestStopProgress == null)
            {
                throw new ArgumentNullException(
                    nameof(requestStopProgress));
            }

            Type bridgeType =
                LoadBridgeType();

            ConstructorInfo constructor =
                FindLeaseConstructor(
                    bridgeType);

            if (constructor == null)
            {
                throw new XunitException(
                    "Required six-argument FramingControlBridge constructor " +
                    "(string, Func<FramingStartWireMessage,bool>, Action, " +
                    "Action requestStopProgress, Action<Exception>, " +
                    "Func<TimeSpan> getMonotonicElapsed) was not found.");
            }

            object instance =
                constructor.Invoke(
                    new object[]
                    {
                        "MTS3-ASCOM-FC-4D1B-" +
                            Guid.NewGuid().ToString("N"),
                        new Func<FramingStartWireMessage, bool>(
                            _ => true),
                        stopFraming,
                        requestStopProgress,
                        null!,
                        getMonotonicElapsed
                    });

            return
                Assert.IsAssignableFrom<IDisposable>(
                    instance);
        }

        private static ConstructorInfo FindLeaseConstructor(
            Type bridgeType)
        {
            return
                bridgeType.GetConstructor(
                    InstanceMemberFlags,
                    null,
                    new[]
                    {
                        typeof(string),
                        typeof(Func<FramingStartWireMessage, bool>),
                        typeof(Action),
                        typeof(Action),
                        typeof(Action<Exception>),
                        typeof(Func<TimeSpan>)
                    },
                    null);
        }

        private static Type LoadBridgeType()
        {
            Type bridgeType =
                typeof(ASCOM.LocalServer.Server)
                    .Assembly
                    .GetType(
                        BridgeTypeName,
                        true);

            return
                Assert.IsAssignableFrom<Type>(
                    bridgeType);
        }

        private static void InvokeStart(
            IDisposable bridge,
            string sessionId)
        {
            InvokePrivateVoidOrResult(
                bridge,
                "HandleStart",
                typeof(FramingStartWireMessage),
                new FramingStartWireMessage(
                    FramingWireProtocol.ProtocolVersion,
                    FramingWireProtocol.StartKind,
                    sessionId,
                    FramingWireProtocol.AxisPrimary,
                    FramingWireProtocol.DirectionPositive,
                    FramingWireProtocol.SpeedFine));
        }

        private static void InvokeHeartbeat(
            IDisposable bridge,
            string sessionId)
        {
            InvokePrivateVoidOrResult(
                bridge,
                "HandleHeartbeat",
                typeof(FramingHeartbeatWireMessage),
                new FramingHeartbeatWireMessage(
                    FramingWireProtocol.ProtocolVersion,
                    FramingWireProtocol.HeartbeatKind,
                    sessionId));
        }

        private static bool InvokeTryHandleHeartbeatTimeout(
            IDisposable bridge,
            TimeSpan timeout)
        {
            MethodInfo method =
                bridge
                    .GetType()
                    .GetMethod(
                        "TryHandleHeartbeatTimeout",
                        InstanceMemberFlags,
                        null,
                        new[]
                        {
                            typeof(TimeSpan)
                        },
                        null);

            if (method == null)
            {
                throw new XunitException(
                    "Required FramingControlBridge method " +
                    "'TryHandleHeartbeatTimeout(TimeSpan)' was not found.");
            }

            try
            {
                object result =
                    method.Invoke(
                        bridge,
                        new object[]
                        {
                            timeout
                        });

                return
                    Assert.IsType<bool>(
                        result);
            }
            catch (TargetInvocationException ex)
                when (ex.InnerException != null)
            {
                ExceptionDispatchInfo
                    .Capture(
                        ex.InnerException)
                    .Throw();

                throw;
            }
        }

        private static void TransitionSessionToStopping(
            IDisposable bridge,
            string sessionId)
        {
            object sessionGate =
                ReadSessionGate(
                    bridge);

            MethodInfo method =
                sessionGate
                    .GetType()
                    .GetMethod(
                        "TryBeginStopping",
                        InstanceMemberFlags,
                        null,
                        new[]
                        {
                            typeof(string)
                        },
                        null);

            if (method == null)
            {
                throw new XunitException(
                    "Required FramingSessionGate.TryBeginStopping(string) " +
                    "was not found.");
            }

            object result =
                method.Invoke(
                    sessionGate,
                    new object[]
                    {
                        sessionId
                    });

            Assert.True(
                Assert.IsType<bool>(
                    result));
        }

        private static string ReadSessionStateName(
            IDisposable bridge)
        {
            object sessionGate =
                ReadSessionGate(
                    bridge);

            PropertyInfo stateProperty =
                sessionGate
                    .GetType()
                    .GetProperty(
                        "State",
                        InstanceMemberFlags);

            if (stateProperty == null)
            {
                throw new XunitException(
                    "Required FramingSessionGate.State property was not found.");
            }

            object value =
                stateProperty.GetValue(
                    sessionGate);

            if (value == null)
            {
                throw new XunitException(
                    "FramingSessionGate.State returned null.");
            }

            return
                value.ToString();
        }

        private static object ReadSessionGate(
            IDisposable bridge)
        {
            FieldInfo field =
                bridge
                    .GetType()
                    .GetField(
                        "sessionGate",
                        InstanceMemberFlags);

            if (field == null)
            {
                throw new XunitException(
                    "Required FramingControlBridge field 'sessionGate' " +
                    "was not found.");
            }

            object value =
                field.GetValue(
                    bridge);

            if (value == null)
            {
                throw new XunitException(
                    "FramingControlBridge.sessionGate was null.");
            }

            return value;
        }

        private static void InvokePrivateVoidOrResult(
            IDisposable bridge,
            string methodName,
            Type parameterType,
            object argument)
        {
            MethodInfo method =
                bridge
                    .GetType()
                    .GetMethod(
                        methodName,
                        InstanceMemberFlags,
                        null,
                        new[]
                        {
                            parameterType
                        },
                        null);

            if (method == null)
            {
                throw new XunitException(
                    $"Required FramingControlBridge method " +
                    $"'{methodName}({parameterType.Name})' was not found.");
            }

            try
            {
                method.Invoke(
                    bridge,
                    new[]
                    {
                        argument
                    });
            }
            catch (TargetInvocationException ex)
                when (ex.InnerException != null)
            {
                ExceptionDispatchInfo
                    .Capture(
                        ex.InnerException)
                    .Throw();

                throw;
            }
        }
    }
}
