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
    public sealed class FramingLocalServerWatchdogLifecycleTests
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
        public void Activate_HealthyBridge_LeavesBothTimersDisabled()
        {
            DriverReflection.Load();

            object bridge =
                CreateBridge(
                    () => { });

            object progressTimer =
                CreateProgressTimer(
                    bridge);

            object watchdogTimer =
                CreateWatchdogTimer(
                    bridge);

            try
            {
                bool activated =
                    InvokeTryActivate(
                        bridge,
                        progressTimer,
                        watchdogTimer);

                Assert.True(
                    activated);

                Assert.False(
                    ReadRequiredProperty<bool>(
                        progressTimer,
                        "Enabled"));

                Assert.False(
                    ReadRequiredProperty<bool>(
                        watchdogTimer,
                        "Enabled"));
            }
            finally
            {
                DisposeDirectly(
                    watchdogTimer,
                    progressTimer,
                    bridge);
            }
        }

        [Fact]
        public void
            AcceptedStartAndSuccessfulStop_ControlWatchdogOnlyWhileNeeded()
        {
            DriverReflection.Load();

            object? progressTimer =
                null;

            object? watchdogTimer =
                null;

            object bridge =
                CreateBridgeWithWatchdogRequests(
                    () => { },
                    () =>
                    {
                        InvokeInstanceVoid(
                            progressTimer!,
                            "Start");
                    },
                    () =>
                    {
                        InvokeInstanceVoid(
                            watchdogTimer!,
                            "Start");
                    },
                    () =>
                    {
                        InvokeInstanceVoid(
                            watchdogTimer!,
                            "Stop");
                    });

            progressTimer =
                CreateProgressTimer(
                    bridge);

            watchdogTimer =
                CreateWatchdogTimer(
                    bridge);

            try
            {
                Assert.True(
                    InvokeTryActivate(
                        bridge,
                        progressTimer,
                        watchdogTimer));

                Assert.False(
                    ReadRequiredProperty<bool>(
                        progressTimer,
                        "Enabled"));

                Assert.False(
                    ReadRequiredProperty<bool>(
                        watchdogTimer,
                        "Enabled"));

                string sessionId =
                    Guid.NewGuid().ToString("D");

                FramingStartResultWireMessage startResult =
                    InvokeStart(
                        bridge,
                        sessionId);

                Assert.True(
                    startResult.Accepted);

                Assert.False(
                    ReadRequiredProperty<bool>(
                        progressTimer,
                        "Enabled"));

                Assert.True(
                    ReadRequiredProperty<bool>(
                        watchdogTimer,
                        "Enabled"));

                FramingStopResultWireMessage stopResult =
                    InvokeStop(
                        bridge,
                        sessionId);

                Assert.True(
                    stopResult.Accepted);

                Assert.False(
                    ReadRequiredProperty<bool>(
                        watchdogTimer,
                        "Enabled"));

                Assert.True(
                    ReadRequiredProperty<bool>(
                        progressTimer,
                        "Enabled"));
            }
            finally
            {
                DisposeDirectly(
                    watchdogTimer!,
                    progressTimer!,
                    bridge);
            }
        }
        [Fact]
        public void Activate_DisposedBridge_FailsSoftAndLeavesBothTimersDisabled()
        {
            DriverReflection.Load();

            object bridge =
                CreateBridge(
                    () => { });

            object progressTimer =
                CreateProgressTimer(
                    bridge);

            object watchdogTimer =
                CreateWatchdogTimer(
                    bridge);

            ((IDisposable)bridge).Dispose();

            try
            {
                Exception? exception = null;
                bool activated = true;

                exception =
                    Record.Exception(
                        () =>
                        {
                            activated =
                                InvokeTryActivate(
                                    bridge,
                                    progressTimer,
                                    watchdogTimer);
                        });

                Assert.Null(
                    exception);

                Assert.False(
                    activated);

                Assert.False(
                    ReadRequiredProperty<bool>(
                        progressTimer,
                        "Enabled"));

                Assert.False(
                    ReadRequiredProperty<bool>(
                        watchdogTimer,
                        "Enabled"));
            }
            finally
            {
                DisposeDirectly(
                    watchdogTimer,
                    progressTimer,
                    bridge);
            }
        }

        [Fact]
        public void DisposeResources_StopsBothTimersBeforeBridgeSafetyStop()
        {
            DriverReflection.Load();

            object? progressTimer =
                null;

            object? watchdogTimer =
                null;

            int stopCallCount =
                0;

            bool? progressEnabledDuringStop =
                null;

            bool? watchdogEnabledDuringStop =
                null;

            object bridge =
                CreateBridge(
                    () =>
                    {
                        stopCallCount++;

                        progressEnabledDuringStop =
                            ReadRequiredProperty<bool>(
                                progressTimer!,
                                "Enabled");

                        watchdogEnabledDuringStop =
                            ReadRequiredProperty<bool>(
                                watchdogTimer!,
                                "Enabled");
                    });

            progressTimer =
                CreateProgressTimer(
                    bridge);

            watchdogTimer =
                CreateWatchdogTimer(
                    bridge);

            try
            {
                InvokeInstanceVoid(
                    progressTimer,
                    "Start");

                InvokeInstanceVoid(
                    watchdogTimer,
                    "Start");

                Assert.True(
                    ReadRequiredProperty<bool>(
                        progressTimer,
                        "Enabled"));

                Assert.True(
                    ReadRequiredProperty<bool>(
                        watchdogTimer,
                        "Enabled"));

                SeedActiveSession(
                    bridge,
                    "FC-4E5C1-order");

                InvokeDisposeResources(
                    bridge,
                    progressTimer,
                    watchdogTimer);

                Assert.Equal(
                    1,
                    stopCallCount);

                Assert.False(
                    Assert.IsType<bool>(
                        progressEnabledDuringStop));

                Assert.False(
                    Assert.IsType<bool>(
                        watchdogEnabledDuringStop));

                Assert.False(
                    ReadRequiredProperty<bool>(
                        progressTimer,
                        "Enabled"));

                Assert.False(
                    ReadRequiredProperty<bool>(
                        watchdogTimer,
                        "Enabled"));

                Assert.True(
                    ReadRequiredField<bool>(
                        bridge,
                        "disposed"));
            }
            finally
            {
                DisposeDirectly(
                    watchdogTimer,
                    progressTimer,
                    bridge);
            }
        }

        [Fact]
        public void DisposeResources_Idle_StopsBothTimersWithoutHardwareStop()
        {
            DriverReflection.Load();

            int stopCallCount =
                0;

            object bridge =
                CreateBridge(
                    () => stopCallCount++);

            object progressTimer =
                CreateProgressTimer(
                    bridge);

            object watchdogTimer =
                CreateWatchdogTimer(
                    bridge);

            try
            {
                InvokeInstanceVoid(
                    progressTimer,
                    "Start");

                InvokeInstanceVoid(
                    watchdogTimer,
                    "Start");

                InvokeDisposeResources(
                    bridge,
                    progressTimer,
                    watchdogTimer);

                Assert.Equal(
                    0,
                    stopCallCount);

                Assert.False(
                    ReadRequiredProperty<bool>(
                        progressTimer,
                        "Enabled"));

                Assert.False(
                    ReadRequiredProperty<bool>(
                        watchdogTimer,
                        "Enabled"));

                Assert.True(
                    ReadRequiredField<bool>(
                        bridge,
                        "disposed"));
            }
            finally
            {
                DisposeDirectly(
                    watchdogTimer,
                    progressTimer,
                    bridge);
            }
        }

        private static object CreateBridgeWithWatchdogRequests(
            Action stopFraming,
            Action requestStopProgress,
            Action requestWatchdogStart,
            Action requestWatchdogStop)
        {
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
                    "Required FramingControlBridge watchdog-lifecycle " +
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
                        requestWatchdogStart,
                        requestWatchdogStop,
                        new Action<Exception>(
                            _ => { })
                    });

            if (bridge == null)
            {
                throw new XunitException(
                    "FramingControlBridge construction returned null.");
            }

            return bridge;
        }

        private static FramingStartResultWireMessage InvokeStart(
            object bridge,
            string sessionId)
        {
            return
                InvokePrivateResult<FramingStartResultWireMessage>(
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

        private static FramingStopResultWireMessage InvokeStop(
            object bridge,
            string sessionId)
        {
            return
                InvokePrivateResult<FramingStopResultWireMessage>(
                    bridge,
                    "HandleStop",
                    typeof(FramingStopWireMessage),
                    new FramingStopWireMessage(
                        FramingWireProtocol.ProtocolVersion,
                        FramingWireProtocol.StopKind,
                        sessionId));
        }

        private static T InvokePrivateResult<T>(
            object instance,
            string methodName,
            Type parameterType,
            object argument)
        {
            MethodInfo? method =
                instance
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
                    $"Required method '{methodName}' was not found.");
            }

            try
            {
                object? result =
                    method.Invoke(
                        instance,
                        new[]
                        {
                            argument
                        });

                return
                    Assert.IsType<T>(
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
        private static bool InvokeTryActivate(
            object bridge,
            object progressTimer,
            object watchdogTimer)
        {
            Type serverType =
                RequireLoadedType(
                    ServerTypeName);

            MethodInfo? method =
                serverType.GetMethod(
                    "TryActivateFramingControlBridge",
                    StaticMemberFlags,
                    null,
                    new[]
                    {
                        bridge.GetType(),
                        progressTimer.GetType(),
                        watchdogTimer.GetType()
                    },
                    null);

            if (method == null)
            {
                throw new XunitException(
                    "Required watchdog lifecycle method " +
                    "'ASCOM.LocalServer.Server.TryActivateFramingControlBridge(" +
                    "FramingControlBridge, Timer, Timer)' was not found.");
            }

            object? result =
                InvokeStatic(
                    method,
                    new[]
                    {
                        bridge,
                        progressTimer,
                        watchdogTimer
                    });

            return
                Assert.IsType<bool>(
                    result);
        }

        private static void InvokeDisposeResources(
            object bridge,
            object progressTimer,
            object watchdogTimer)
        {
            Type serverType =
                RequireLoadedType(
                    ServerTypeName);

            MethodInfo? method =
                serverType.GetMethod(
                    "DisposeFramingControlResources",
                    StaticMemberFlags,
                    null,
                    new[]
                    {
                        bridge.GetType(),
                        progressTimer.GetType(),
                        watchdogTimer.GetType()
                    },
                    null);

            if (method == null)
            {
                throw new XunitException(
                    "Required watchdog lifecycle method " +
                    "'ASCOM.LocalServer.Server.DisposeFramingControlResources(" +
                    "FramingControlBridge, Timer, Timer)' was not found.");
            }

            InvokeStatic(
                method,
                new[]
                {
                    bridge,
                    progressTimer,
                    watchdogTimer
                });
        }

        private static object CreateProgressTimer(
            object bridge)
        {
            Type serverType =
                RequireLoadedType(
                    ServerTypeName);

            MethodInfo? method =
                serverType.GetMethod(
                    "CreateFramingStopProgressTimer",
                    StaticMemberFlags,
                    null,
                    new[]
                    {
                        bridge.GetType(),
                        typeof(Func<bool>)
                    },
                    null);

            if (method == null)
            {
                throw new XunitException(
                    "Existing CreateFramingStopProgressTimer was not found.");
            }

            object? result =
                InvokeStatic(
                    method,
                    new object[]
                    {
                        bridge,
                        new Func<bool>(
                            () => false)
                    });

            return
                RequireWinFormsTimer(
                    result,
                    "Progress");
        }

        private static object CreateWatchdogTimer(
            object bridge)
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
                    "Established CreateFramingHeartbeatWatchdogTimer was not found.");
            }

            object? result =
                InvokeStatic(
                    method,
                    new object[]
                    {
                        bridge
                    });

            return
                RequireWinFormsTimer(
                    result,
                    "Watchdog");
        }

        private static object CreateBridge(
            Action stopFraming)
        {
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
                        typeof(Action<Exception>)
                    },
                    null);

            if (constructor == null)
            {
                throw new XunitException(
                    "Required FramingControlBridge constructor was not found.");
            }

            object? bridge =
                constructor.Invoke(
                    new object[]
                    {
                        "MTS3-ASCOM-FC-4E5C1-" +
                            Guid.NewGuid().ToString("N"),
                        new Func<FramingStartWireMessage, bool>(
                            _ => true),
                        stopFraming,
                        new Action<Exception>(
                            _ => { })
                    });

            if (bridge == null)
            {
                throw new XunitException(
                    "FramingControlBridge construction returned null.");
            }

            return bridge;
        }

        private static void SeedActiveSession(
            object bridge,
            string sessionId)
        {
            object sessionGate =
                ReadRequiredField<object>(
                    bridge,
                    "sessionGate");

            MethodInfo? method =
                sessionGate
                    .GetType()
                    .GetMethod(
                        "TryActivate",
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
                    "FramingSessionGate.TryActivate(string) was not found.");
            }

            object? result =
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

        private static object? InvokeStatic(
            MethodInfo method,
            object[] arguments)
        {
            try
            {
                return
                    method.Invoke(
                        null,
                        arguments);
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

        private static void InvokeInstanceVoid(
            object instance,
            string methodName)
        {
            MethodInfo? method =
                instance
                    .GetType()
                    .GetMethod(
                        methodName,
                        InstanceMemberFlags,
                        null,
                        Type.EmptyTypes,
                        null);

            if (method == null)
            {
                throw new XunitException(
                    $"Required instance method '{methodName}()' was not found.");
            }

            try
            {
                method.Invoke(
                    instance,
                    null);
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

        private static object RequireWinFormsTimer(
            object? value,
            string label)
        {
            if (value == null)
            {
                throw new XunitException(
                    $"{label} Timer factory returned null.");
            }

            Assert.Equal(
                "System.Windows.Forms.Timer",
                value.GetType().FullName);

            return value;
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

        private static void DisposeDirectly(
            object watchdogTimer,
            object progressTimer,
            object bridge)
        {
            try
            {
                (watchdogTimer as IDisposable)?.Dispose();
            }
            finally
            {
                try
                {
                    (progressTimer as IDisposable)?.Dispose();
                }
                finally
                {
                    (bridge as IDisposable)?.Dispose();
                }
            }
        }
    }
}
