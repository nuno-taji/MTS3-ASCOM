using System;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using MTS3.Core.FramingProtocol;
using Xunit;
using Xunit.Sdk;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class FramingLocalServerWatchdogTimerTests
    {
        private const string ServerTypeName =
            "ASCOM.LocalServer.Server";

        private const string BridgeTypeName =
            "ASCOM.LocalServer.FramingControl.FramingControlBridge";

        private static readonly BindingFlags StaticMemberFlags =
            BindingFlags.Static |
            BindingFlags.Public |
            BindingFlags.NonPublic;

        private static readonly BindingFlags InstanceMemberFlags =
            BindingFlags.Instance |
            BindingFlags.Public |
            BindingFlags.NonPublic;

        [Fact]
        public void Factory_ReturnsDisabledWinFormsTimer_With250MillisecondInterval()
        {
            DriverReflection.Load();

            TimeSpan now =
                TimeSpan.Zero;

            using (IDisposable bridge =
                CreateBridge(
                    () => now,
                    () => { },
                    () => { }))
            {
                object timer =
                    InvokeCreateWatchdogTimer(
                        bridge);

                try
                {
                    Assert.Equal(
                        250,
                        ReadRequiredProperty<int>(
                            timer,
                            "Interval"));

                    Assert.False(
                        ReadRequiredProperty<bool>(
                            timer,
                            "Enabled"));
                }
                finally
                {
                    (timer as IDisposable)?.Dispose();
                }
            }
        }

        [Fact]
        public void Active_TickBefore2000Milliseconds_DoesNotStop()
        {
            DriverReflection.Load();

            TimeSpan now =
                TimeSpan.FromSeconds(100);

            int stopCallCount =
                0;

            int progressRequestCount =
                0;

            using (IDisposable bridge =
                CreateBridge(
                    () => now,
                    () => stopCallCount++,
                    () => progressRequestCount++))
            {
                object timer =
                    InvokeCreateWatchdogTimer(
                        bridge);

                try
                {
                    SeedActiveLease(
                        bridge,
                        "FC-4E5B-before",
                        now);

                    now =
                        TimeSpan.FromMilliseconds(
                            101999);

                    InvokeTimerTick(
                        timer);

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
                }
                finally
                {
                    (timer as IDisposable)?.Dispose();
                }
            }
        }

        [Fact]
        public void Active_TickAt2000Milliseconds_BeginsStopping()
        {
            DriverReflection.Load();

            TimeSpan now =
                TimeSpan.FromSeconds(100);

            int stopCallCount =
                0;

            int progressRequestCount =
                0;

            using (IDisposable bridge =
                CreateBridge(
                    () => now,
                    () => stopCallCount++,
                    () => progressRequestCount++))
            {
                object timer =
                    InvokeCreateWatchdogTimer(
                        bridge);

                try
                {
                    SeedActiveLease(
                        bridge,
                        "FC-4E5B-at",
                        now);

                    now =
                        TimeSpan.FromSeconds(
                            102);

                    InvokeTimerTick(
                        timer);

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
                finally
                {
                    (timer as IDisposable)?.Dispose();
                }
            }
        }

        [Fact]
        public void ExpiredLease_StopException_IsolatedAndPreservesStopping()
        {
            DriverReflection.Load();

            TimeSpan now =
                TimeSpan.FromSeconds(100);

            int stopCallCount =
                0;

            int progressRequestCount =
                0;

            using (IDisposable bridge =
                CreateBridge(
                    () => now,
                    () =>
                    {
                        stopCallCount++;

                        throw new InvalidOperationException(
                            "scripted FC-4E5B watchdog stop failure");
                    },
                    () => progressRequestCount++))
            {
                object timer =
                    InvokeCreateWatchdogTimer(
                        bridge);

                try
                {
                    SeedActiveLease(
                        bridge,
                        "FC-4E5B-throw",
                        now);

                    now =
                        TimeSpan.FromSeconds(
                            102);

                    Exception? exception =
                        Record.Exception(
                            () => InvokeTimerTick(
                                timer));

                    Assert.Null(
                        exception);

                    Assert.Equal(
                        1,
                        stopCallCount);

                    Assert.Equal(
                        0,
                        progressRequestCount);

                    Assert.Equal(
                        "Stopping",
                        ReadSessionStateName(
                            bridge));
                }
                finally
                {
                    (timer as IDisposable)?.Dispose();
                }
            }
        }

        [Fact]
        public void StopFailure_RepeatedWatchdogTicksRetryUntilStopSucceeds()
        {
            DriverReflection.Load();

            int stopCallCount =
                0;

            int progressRequestCount =
                0;

            int watchdogStopRequestCount =
                0;

            using (IDisposable bridge =
                CreateBridgeWithWatchdogLifecycle(
                    () =>
                    {
                        stopCallCount++;

                        if (stopCallCount <= 2)
                        {
                            throw new InvalidOperationException(
                                "scripted unresolved safety-stop failure");
                        }
                    },
                    () => progressRequestCount++,
                    () => watchdogStopRequestCount++))
            {
                object timer =
                    InvokeCreateWatchdogTimer(
                        bridge);

                try
                {
                    // The production constructor uses a monotonic Stopwatch.
                    // A negative lease baseline makes the first Tick
                    // deterministically expired without waiting.
                    SeedActiveLease(
                        bridge,
                        "FC-4E5K-unresolved-stop",
                        TimeSpan.FromHours(-1));

                    Exception? firstTick =
                        Record.Exception(
                            () => InvokeTimerTick(
                                timer));

                    Assert.Null(
                        firstTick);

                    Assert.Equal(
                        1,
                        stopCallCount);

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

                    Exception? secondTick =
                        Record.Exception(
                            () => InvokeTimerTick(
                                timer));

                    Assert.Null(
                        secondTick);

                    // While STOP remains unresolved, the server-owned
                    // watchdog must retry the same idempotent safety STOP.
                    Assert.Equal(
                        2,
                        stopCallCount);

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

                    Exception? thirdTick =
                        Record.Exception(
                            () => InvokeTimerTick(
                                timer));

                    Assert.Null(
                        thirdTick);

                    // Third :Q# succeeds. Only now may the watchdog turn
                    // off and physical-stop progression begin.
                    Assert.Equal(
                        3,
                        stopCallCount);

                    Assert.Equal(
                        1,
                        watchdogStopRequestCount);

                    Assert.Equal(
                        1,
                        progressRequestCount);

                    Assert.Equal(
                        "Stopping",
                        ReadSessionStateName(
                            bridge));

                    // Once the hardware STOP request has succeeded,
                    // further evaluations must not resend :Q#.
                    InvokeTimerTick(
                        timer);

                    Assert.Equal(
                        3,
                        stopCallCount);

                    Assert.Equal(
                        1,
                        watchdogStopRequestCount);

                    Assert.Equal(
                        1,
                        progressRequestCount);
                }
                finally
                {
                    (timer as IDisposable)?.Dispose();
                }
            }
        }
        [Fact]
        public void
            Active_RetainedFinalDisconnectResolverFailure_IsolatedRetriedThenClosesBridgeAndStopsWatchdogBeforeExitRecheck()
        {
            DriverReflection.Load();

            TimeSpan now =
                TimeSpan.FromSeconds(
                    100);

            int stopCallCount =
                0;

            int progressRequestCount =
                0;

            int resolverCallCount =
                0;

            int exitRecheckCount =
                0;

            bool? watchdogEnabledDuringExitRecheck =
                null;

            string? bridgeStateDuringExitRecheck =
                null;

            using (IDisposable bridge =
                CreateBridge(
                    () => now,
                    () => stopCallCount++,
                    () => progressRequestCount++))
            {
                object? timer =
                    null;

                timer =
                    InvokeCreateWatchdogTimer(
                        bridge,
                        () =>
                        {
                            resolverCallCount++;

                            if (resolverCallCount <= 2)
                            {
                                throw new InvalidOperationException(
                                    "scripted retained final-disconnect resolver failure");
                            }

                            return
                                true;
                        },
                        () =>
                        {
                            exitRecheckCount++;

                            watchdogEnabledDuringExitRecheck =
                                ReadRequiredProperty<bool>(
                                    timer!,
                                    "Enabled");

                            bridgeStateDuringExitRecheck =
                                ReadSessionStateName(
                                    bridge);
                        });

                try
                {
                    MethodInfo? start =
                        timer
                            .GetType()
                            .GetMethod(
                                "Start",
                                InstanceMemberFlags,
                                null,
                                Type.EmptyTypes,
                                null);

                    Assert.NotNull(
                        start);

                    start.Invoke(
                        timer,
                        null);

                    Assert.True(
                        ReadRequiredProperty<bool>(
                            timer,
                            "Enabled"));

                    // Deliberately make the normal heartbeat lease expired.
                    // Retained final-disconnect safety ownership must take
                    // precedence over the ordinary Bridge heartbeat watchdog;
                    // otherwise Bridge STOP could start physical progression
                    // while final-disconnect STOP is still unresolved.
                    SeedActiveLease(
                        bridge,
                        "FC-4E5K-retained-final-disconnect",
                        TimeSpan.FromHours(-1));

                    Assert.Equal(
                        "Active",
                        ReadSessionStateName(
                            bridge));

                    Exception firstTick =
                        Record.Exception(
                            () => InvokeTimerTick(
                                timer));

                    Assert.Null(
                        firstTick);

                    Assert.Equal(
                        1,
                        resolverCallCount);

                    Assert.Equal(
                        0,
                        exitRecheckCount);

                    // Even though the ordinary heartbeat lease is already
                    // expired, retained final-disconnect safety owns this
                    // Tick. Bridge STOP and physical progression are forbidden
                    // until that retained safety condition resolves.
                    Assert.Equal(
                        0,
                        stopCallCount);

                    Assert.Equal(
                        0,
                        progressRequestCount);

                    // Failed retained STOP resolution keeps both the old
                    // Framing session and watchdog ownership intact.
                    Assert.Equal(
                        "Active",
                        ReadSessionStateName(
                            bridge));

                    Assert.True(
                        ReadRequiredProperty<bool>(
                            timer,
                            "Enabled"));

                    Exception secondTick =
                        Record.Exception(
                            () => InvokeTimerTick(
                                timer));

                    Assert.Null(
                        secondTick);

                    Assert.Equal(
                        2,
                        resolverCallCount);

                    Assert.Equal(
                        0,
                        exitRecheckCount);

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

                    Assert.True(
                        ReadRequiredProperty<bool>(
                            timer,
                            "Enabled"));

                    Exception thirdTick =
                        Record.Exception(
                            () => InvokeTimerTick(
                                timer));

                    Assert.Null(
                        thirdTick);

                    Assert.Equal(
                        3,
                        resolverCallCount);

                    // The retained hardware STOP is now resolved and final
                    // hardware teardown has completed. The obsolete Framing
                    // session must therefore no longer remain Active.
                    Assert.Equal(
                        "Idle",
                        ReadSessionStateName(
                            bridge));

                    // No Active Framing session remains, so the existing
                    // 250 ms watchdog must be disabled.
                    Assert.False(
                        ReadRequiredProperty<bool>(
                            timer,
                            "Enabled"));

                    Assert.Equal(
                        1,
                        exitRecheckCount);

                    // Both cleanup facts must already be true when Local
                    // Server lifetime is re-evaluated.
                    Assert.False(
                        Assert.IsType<bool>(
                            watchdogEnabledDuringExitRecheck));

                    Assert.Equal(
                        "Idle",
                        bridgeStateDuringExitRecheck);

                    // Retained-final-disconnect completion must not send an
                    // additional Bridge STOP or arm physical-stop polling.
                    Assert.Equal(
                        0,
                        stopCallCount);

                    Assert.Equal(
                        0,
                        progressRequestCount);
                }
                finally
                {
                    (timer as IDisposable)?.Dispose();
                }
            }
        }
        [Fact]
        public void
            RetainedResolver_ConcurrentStopCannotCreatePhysicalProgressionAfterTeardown()
        {
            DriverReflection.Load();

            object simulatedConnectionLock =
                new object();

            bool retainedHardwareResolved =
                false;

            int bridgeStopCallCount =
                0;

            int progressRequestCount =
                0;

            int exitRecheckCount =
                0;

            using (var resolverEntered =
                new System.Threading.ManualResetEventSlim(false))
            using (var stopAttemptStarted =
                new System.Threading.ManualResetEventSlim(false))
            using (var stopDelegateEntered =
                new System.Threading.ManualResetEventSlim(false))
            using (IDisposable bridge =
                CreateBridge(
                    () => TimeSpan.FromSeconds(100),
                    () =>
                    {
                        bridgeStopCallCount++;

                        // HandleStop owns Bridge.controlLock before this
                        // callback is entered. Signal that the competing
                        // STOP has crossed the Bridge serialization boundary.
                        stopDelegateEntered.Set();

                        // Simulate TelescopeHardware.StopFraming waiting for
                        // connectionLock while the retained resolver owns it.
                        lock (simulatedConnectionLock)
                        {
                            Assert.True(
                                retainedHardwareResolved,
                                "Competing Bridge STOP resumed before retained hardware teardown completed.");
                        }
                    },
                    () => progressRequestCount++))
            {
                string sessionId =
                    "FC-4E5K2D-concurrent-stop";

                SeedActiveLease(
                    bridge,
                    sessionId,
                    TimeSpan.FromHours(-1));

                FieldInfo controlLockField =
                    bridge
                        .GetType()
                        .GetField(
                            "controlLock",
                            InstanceMemberFlags);

                Assert.NotNull(
                    controlLockField);

                object bridgeControlLock =
                    controlLockField.GetValue(
                        bridge);

                Assert.NotNull(
                    bridgeControlLock);

                object timer =
                    InvokeCreateWatchdogTimer(
                        bridge,
                        () =>
                        {
                            lock (simulatedConnectionLock)
                            {
                                resolverEntered.Set();

                                Assert.True(
                                    stopAttemptStarted.Wait(
                                        TimeSpan.FromSeconds(5)),
                                    "Concurrent STOP task did not start.");

                                // Current broken wiring invokes this resolver
                                // outside Bridge.controlLock. Force HandleStop
                                // to own controlLock before resolution returns.
                                //
                                // After the intended fix, resolver execution
                                // itself owns controlLock, so waiting for the
                                // STOP delegate here would deadlock the test.
                                if (!System.Threading.Monitor.IsEntered(
                                        bridgeControlLock))
                                {
                                    Assert.True(
                                        stopDelegateEntered.Wait(
                                            TimeSpan.FromSeconds(5)),
                                        "Competing STOP did not enter while retained resolver was active.");
                                }

                                // Simulate successful retained :Q#, disconnect,
                                // and hardware teardown while the competing
                                // StopFraming call is waiting for connectionLock.
                                retainedHardwareResolved =
                                    true;

                                return true;
                            }
                        },
                        () => exitRecheckCount++);

                try
                {
                    MethodInfo handleStop =
                        bridge
                            .GetType()
                            .GetMethod(
                                "HandleStop",
                                InstanceMemberFlags,
                                null,
                                new[]
                                {
                                    typeof(FramingStopWireMessage)
                                },
                                null);

                    Assert.NotNull(
                        handleStop);

                    object stopResult =
                        null;

                    System.Threading.Tasks.Task watchdogTask =
                        System.Threading.Tasks.Task.Run(
                            () => InvokeTimerTick(
                                timer));

                    Assert.True(
                        resolverEntered.Wait(
                            TimeSpan.FromSeconds(5)),
                        "Retained resolver did not enter.");

                    System.Threading.Tasks.Task stopTask =
                        System.Threading.Tasks.Task.Run(
                            () =>
                            {
                                stopAttemptStarted.Set();

                                try
                                {
                                    stopResult =
                                        handleStop.Invoke(
                                            bridge,
                                            new object[]
                                            {
                                                new FramingStopWireMessage(
                                                    FramingWireProtocol.ProtocolVersion,
                                                    FramingWireProtocol.StopKind,
                                                    sessionId)
                                            });
                                }
                                catch (TargetInvocationException ex)
                                    when (ex.InnerException != null)
                                {
                                    ExceptionDispatchInfo
                                        .Capture(ex.InnerException)
                                        .Throw();

                                    throw;
                                }
                            });

                    bool completed =
                        System.Threading.Tasks.Task.WaitAll(
                            new[]
                            {
                                watchdogTask,
                                stopTask
                            },
                            TimeSpan.FromSeconds(10));

                    Assert.True(
                        completed,
                        "Concurrent retained resolver / STOP scenario did not complete.");

                    Assert.NotNull(
                        stopResult);

                    bool stopAccepted =
                        ReadRequiredProperty<bool>(
                            stopResult,
                            "Accepted");

                    // Once retained final-disconnect resolution owns this
                    // interval, a concurrent ordinary Bridge STOP must not
                    // become a second successful STOP after hardware teardown.
                    Assert.False(
                        stopAccepted,
                        "Concurrent Center STOP was incorrectly accepted after retained final-disconnect teardown.");

                    Assert.Equal(
                        0,
                        bridgeStopCallCount);

                    // Most importantly, retained completion must never arm
                    // the physical-stop progression timer.
                    Assert.Equal(
                        0,
                        progressRequestCount);

                    Assert.Equal(
                        1,
                        exitRecheckCount);

                    Assert.Equal(
                        "Idle",
                        ReadSessionStateName(
                            bridge));
                }
                finally
                {
                    (timer as IDisposable)?.Dispose();
                }
            }
        }
        private static object InvokeCreateWatchdogTimer(
            IDisposable bridge,
            Func<bool> resolveRetainedFinalDisconnectSafetyStop,
            Action recheckServerExit)
        {
            Type serverType =
                RequireLoadedType(
                    ServerTypeName);

            MethodInfo? method =
                serverType.GetMethod(
                    "CreateFramingHeartbeatWatchdogTimer",
                    StaticMemberFlags,
                    null,
                    new[]
                    {
                        bridge.GetType(),
                        typeof(Func<bool>),
                        typeof(Action)
                    },
                    null);

            Assert.NotNull(
                method);

            try
            {
                object? result =
                    method.Invoke(
                        null,
                        new object[]
                        {
                            bridge,
                            resolveRetainedFinalDisconnectSafetyStop,
                            recheckServerExit
                        });

                return
                    RequireWinFormsTimer(
                        result);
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
        private static object InvokeCreateWatchdogTimer(
            IDisposable bridge)
        {
            Type serverType =
                RequireLoadedType(
                    ServerTypeName);

            MethodInfo? method =
                serverType.GetMethod(
                    "CreateFramingHeartbeatWatchdogTimer",
                    StaticMemberFlags,
                    null,
                    new[]
                    {
                        bridge.GetType()
                    },
                    null);

            if (method == null)
            {
                throw new XunitException(
                    "Required side-effect-free production Watchdog Timer factory " +
                    "'ASCOM.LocalServer.Server.CreateFramingHeartbeatWatchdogTimer(" +
                    "FramingControlBridge)' was not found.");
            }

            try
            {
                object? result =
                    method.Invoke(
                        null,
                        new object[]
                        {
                            bridge
                        });

                return
                    RequireWinFormsTimer(
                        result);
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

        private static void InvokeTimerTick(
            object timer)
        {
            MethodInfo? onTick =
                timer
                    .GetType()
                    .GetMethod(
                        "OnTick",
                        InstanceMemberFlags,
                        null,
                        new[]
                        {
                            typeof(EventArgs)
                        },
                        null);

            if (onTick == null)
            {
                throw new XunitException(
                    "System.Windows.Forms.Timer.OnTick(EventArgs) was not found.");
            }

            try
            {
                onTick.Invoke(
                    timer,
                    new object[]
                    {
                        EventArgs.Empty
                    });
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

        private static IDisposable CreateBridgeWithWatchdogLifecycle(
            Action stopFraming,
            Action requestStopProgress,
            Action requestWatchdogStop)
        {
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

            if (requestWatchdogStop == null)
            {
                throw new ArgumentNullException(
                    nameof(requestWatchdogStop));
            }

            Type bridgeType =
                RequireLoadedType(
                    BridgeTypeName);

            ConstructorInfo? constructor =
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

            object? bridge =
                constructor.Invoke(
                    new object[]
                    {
                        "MTS3-ASCOM-FC-4E5K-" +
                            Guid.NewGuid().ToString("N"),
                        new Func<FramingStartWireMessage, bool>(
                            _ => true),
                        stopFraming,
                        requestStopProgress,
                        new Action(
                            () => { }),
                        requestWatchdogStop,
                        new Action<Exception>(
                            _ => { })
                    });

            return
                Assert.IsAssignableFrom<IDisposable>(
                    bridge);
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
                RequireLoadedType(
                    BridgeTypeName);

            ConstructorInfo? constructor =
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

            if (constructor == null)
            {
                throw new XunitException(
                    "Required FramingControlBridge constructor " +
                    "(string, Func<FramingStartWireMessage, bool>, Action, " +
                    "Action, Action<Exception>, Func<TimeSpan>) was not found.");
            }

            object? bridge =
                constructor.Invoke(
                    new object[]
                    {
                        "MTS3-ASCOM-FC-4E5B-" +
                            Guid.NewGuid().ToString("N"),
                        new Func<FramingStartWireMessage, bool>(
                            _ => true),
                        stopFraming,
                        requestStopProgress,
                        new Action<Exception>(
                            _ => { }),
                        getMonotonicElapsed
                    });

            return
                Assert.IsAssignableFrom<IDisposable>(
                    bridge);
        }

        private static void SeedActiveLease(
            IDisposable bridge,
            string sessionId,
            TimeSpan leaseElapsed)
        {
            object sessionGate =
                ReadRequiredField<object>(
                    bridge,
                    "sessionGate");

            Assert.True(
                InvokeGateBoolMethod(
                    sessionGate,
                    "TryActivate",
                    sessionId));

            WriteRequiredField(
                bridge,
                "heartbeatLeaseElapsed",
                leaseElapsed);
        }

        private static bool InvokeGateBoolMethod(
            object sessionGate,
            string methodName,
            string sessionId)
        {
            MethodInfo? method =
                sessionGate
                    .GetType()
                    .GetMethod(
                        methodName,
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
                    $"Required FramingSessionGate method '{methodName}' " +
                    "was not found.");
            }

            object? result =
                method.Invoke(
                    sessionGate,
                    new object[]
                    {
                        sessionId
                    });

            return
                Assert.IsType<bool>(
                    result);
        }

        private static string? ReadSessionStateName(
            IDisposable bridge)
        {
            object sessionGate =
                ReadRequiredField<object>(
                    bridge,
                    "sessionGate");

            PropertyInfo? property =
                sessionGate
                    .GetType()
                    .GetProperty(
                        "State",
                        InstanceMemberFlags);

            if (property == null)
            {
                throw new XunitException(
                    "FramingSessionGate.State was not found.");
            }

            object? value =
                property.GetValue(
                    sessionGate,
                    null);

            return
                value?.ToString();
        }

        private static T ReadRequiredField<T>(
            object instance,
            string fieldName)
        {
            FieldInfo? field =
                instance
                    .GetType()
                    .GetField(
                        fieldName,
                        InstanceMemberFlags);

            if (field == null)
            {
                throw new XunitException(
                    $"Required field '{instance.GetType().FullName}.{fieldName}' " +
                    "was not found.");
            }

            object? value =
                field.GetValue(
                    instance);

            if (value == null)
            {
                throw new XunitException(
                    $"Required field '{instance.GetType().FullName}.{fieldName}' " +
                    "was unexpectedly null.");
            }

            return
                Assert.IsAssignableFrom<T>(
                    value);
        }

        private static void WriteRequiredField(
            object instance,
            string fieldName,
            object? value)
        {
            FieldInfo? field =
                instance
                    .GetType()
                    .GetField(
                        fieldName,
                        InstanceMemberFlags);

            if (field == null)
            {
                throw new XunitException(
                    $"Required field '{instance.GetType().FullName}.{fieldName}' " +
                    "was not found.");
            }

            field.SetValue(
                instance,
                value);
        }

        private static object RequireWinFormsTimer(
            object? value)
        {
            if (value == null)
            {
                throw new XunitException(
                    "Watchdog Timer factory returned null.");
            }

            Assert.Equal(
                "System.Windows.Forms.Timer",
                value.GetType().FullName);

            return value;
        }

        private static T ReadRequiredProperty<T>(
            object instance,
            string propertyName)
        {
            PropertyInfo? property =
                instance
                    .GetType()
                    .GetProperty(
                        propertyName,
                        InstanceMemberFlags);

            if (property == null)
            {
                throw new XunitException(
                    $"Required property '{instance.GetType().FullName}.{propertyName}' " +
                    "was not found.");
            }

            object? value =
                property.GetValue(
                    instance,
                    null);

            return
                Assert.IsType<T>(
                    value);
        }

        private static Type RequireLoadedType(
            string fullName)
        {
            Type? type =
                AppDomain
                    .CurrentDomain
                    .GetAssemblies()
                    .Select(
                        assembly =>
                            assembly.GetType(
                                fullName,
                                false))
                    .FirstOrDefault(
                        candidate =>
                            candidate != null);

            if (type == null)
            {
                throw new XunitException(
                    $"Required type '{fullName}' was not loaded.");
            }

            return type;
        }
    }
}
