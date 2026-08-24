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
    public sealed class FramingLocalServerLifecycleTests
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
        public void Activate_UnstartedBridge_LeavesTimerDisabledAndReturnsTrue()
        {
            DriverReflection.Load();

            object bridge =
                CreateBridge(
                    () => { });

            object timer =
                CreateProgressTimer(
                    bridge);

            try
            {
                bool activated =
                    InvokeTryActivate(
                        bridge,
                        timer);

                Assert.True(
                    activated);

                Assert.False(
                    ReadRequiredProperty<bool>(
                        timer,
                        "Enabled"));
            }
            finally
            {
                DisposeDirectly(
                    timer,
                    bridge);
            }
        }

        [Fact]
        public void Activate_DisposedBridge_FailsSoftAndLeavesTimerDisabled()
        {
            DriverReflection.Load();

            object bridge =
                CreateBridge(
                    () => { });

            object timer =
                CreateProgressTimer(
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
                                    timer);
                        });

                Assert.Null(
                    exception);

                Assert.False(
                    activated);

                Assert.False(
                    ReadRequiredProperty<bool>(
                        timer,
                        "Enabled"));
            }
            finally
            {
                DisposeDirectly(
                    timer,
                    bridge);
            }
        }

        [Fact]
        public void DisposeResources_StopsTimerBeforeBridgeSafetyStop()
        {
            DriverReflection.Load();

            object? timer = null;

            int stopCallCount = 0;
            bool? timerEnabledDuringStop = null;

            object bridge =
                CreateBridge(
                    () =>
                    {
                        stopCallCount++;

                        timerEnabledDuringStop =
                            ReadRequiredProperty<bool>(
                                timer!,
                                "Enabled");
                    });

            timer =
                CreateProgressTimer(
                    bridge);

            try
            {
                InvokeInstanceVoid(
                    timer,
                    "Start");

                Assert.True(
                    ReadRequiredProperty<bool>(
                        timer,
                        "Enabled"));

                SeedActiveSession(
                    bridge,
                    "FC-4C2G2A-order");

                InvokeDisposeResources(
                    bridge,
                    timer);

                Assert.Equal(
                    1,
                    stopCallCount);

                Assert.False(
                    Assert.IsType<bool>(
                        timerEnabledDuringStop));

                Assert.False(
                    ReadRequiredProperty<bool>(
                        timer,
                        "Enabled"));

                Assert.True(
                    ReadRequiredField<bool>(
                        bridge,
                        "disposed"));
            }
            finally
            {
                DisposeDirectly(
                    timer,
                    bridge);
            }
        }

        [Fact]
        public void DisposeResources_Idle_DoesNotRequestHardwareStop()
        {
            DriverReflection.Load();

            int stopCallCount = 0;

            object bridge =
                CreateBridge(
                    () =>
                    {
                        stopCallCount++;
                    });

            object timer =
                CreateProgressTimer(
                    bridge);

            try
            {
                InvokeInstanceVoid(
                    timer,
                    "Start");

                InvokeDisposeResources(
                    bridge,
                    timer);

                Assert.Equal(
                    0,
                    stopCallCount);

                Assert.False(
                    ReadRequiredProperty<bool>(
                        timer,
                        "Enabled"));

                Assert.True(
                    ReadRequiredField<bool>(
                        bridge,
                        "disposed"));
            }
            finally
            {
                DisposeDirectly(
                    timer,
                    bridge);
            }
        }

        private static bool InvokeTryActivate(
            object bridge,
            object timer)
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
                        timer.GetType()
                    },
                    null);

            if (method == null)
            {
                throw new XunitException(
                    "Required production lifecycle method " +
                    "'ASCOM.LocalServer.Server.TryActivateFramingControlBridge(" +
                    "FramingControlBridge, Timer)' was not found.");
            }

            object? result =
                InvokeStatic(
                    method,
                    new[]
                    {
                        bridge,
                        timer
                    });

            return
                Assert.IsType<bool>(
                    result);
        }

        private static void InvokeDisposeResources(
            object bridge,
            object timer)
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
                        timer.GetType()
                    },
                    null);

            if (method == null)
            {
                throw new XunitException(
                    "Required production lifecycle method " +
                    "'ASCOM.LocalServer.Server.DisposeFramingControlResources(" +
                    "FramingControlBridge, Timer)' was not found.");
            }

            InvokeStatic(
                method,
                new[]
                {
                    bridge,
                    timer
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

            if (result == null)
            {
                throw new XunitException(
                    "CreateFramingStopProgressTimer returned null.");
            }

            Assert.Equal(
                "System.Windows.Forms.Timer",
                result.GetType().FullName);

            return result;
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
                        "MTS3-ASCOM-FC-4C2G2A-" +
                            Guid.NewGuid().ToString("N"),
                        new Func<FramingStartWireMessage, bool>(
                            _ => true),
                        stopFraming,
                        null!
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
                sessionGate.GetType().GetMethod(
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
                    "FramingSessionGate.TryActivate was not found.");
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

        private static void InvokeInstanceVoid(
            object instance,
            string methodName)
        {
            MethodInfo? method =
                instance.GetType().GetMethod(
                    methodName,
                    InstanceMemberFlags,
                    null,
                    Type.EmptyTypes,
                    null);

            if (method == null)
            {
                throw new XunitException(
                    $"Required method '{instance.GetType().FullName}.{methodName}()' " +
                    "was not found.");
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

        private static T ReadRequiredProperty<T>(
            object instance,
            string propertyName)
        {
            PropertyInfo? property =
                instance.GetType().GetProperty(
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
                instance.GetType().GetField(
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
            object timer,
            object bridge)
        {
            try
            {
                (timer as IDisposable)?.Dispose();
            }
            finally
            {
                (bridge as IDisposable)?.Dispose();
            }
        }
    }
}
