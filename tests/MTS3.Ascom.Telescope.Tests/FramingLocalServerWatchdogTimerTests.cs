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
