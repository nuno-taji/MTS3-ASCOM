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
    public sealed class FramingLocalServerProgressTimerTests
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
        public void Factory_ReturnsDisabledWinFormsTimer_With500MillisecondInterval()
        {
            DriverReflection.Load();

            object bridge =
                CreateBridge();

            IDisposable bridgeDisposable =
                Assert.IsAssignableFrom<IDisposable>(
                    bridge);

object timer = null!;

            try
            {
                timer =
                    InvokeCreateProgressTimer(
                        bridge,
                        () => false);

                Assert.Equal(
                    500,
ReadRequiredProperty<int>(timer, "Interval"));

                Assert.False(
ReadRequiredProperty<bool>(timer, "Enabled"));
            }
            finally
            {
(timer as IDisposable)?.Dispose();
                bridgeDisposable.Dispose();
            }
        }

        [Fact]
        public void Idle_Tick_DoesNotInvokeProgressCallback()
        {
            DriverReflection.Load();

            int progressCallCount = 0;

            object bridge =
                CreateBridge();

            IDisposable bridgeDisposable =
                Assert.IsAssignableFrom<IDisposable>(
                    bridge);

object timer = null!;

            try
            {
                timer =
                    InvokeCreateProgressTimer(
                        bridge,
                        () =>
                        {
                            progressCallCount++;
                            return true;
                        });

                InvokeTimerTick(
                    timer);

                Assert.Equal(
                    0,
                    progressCallCount);

                Assert.Equal(
                    "Idle",
                    ReadSessionStateName(
                        bridge));
            }
            finally
            {
(timer as IDisposable)?.Dispose();
                bridgeDisposable.Dispose();
            }
        }

        [Fact]
        public void Stopping_TickWhenPhysicalStopNotConfirmed_RemainsStopping()
        {
            DriverReflection.Load();

            int progressCallCount = 0;

            object bridge =
                CreateBridge();

            IDisposable bridgeDisposable =
                Assert.IsAssignableFrom<IDisposable>(
                    bridge);

object timer = null!;

            try
            {
                SeedSuccessfulStopping(
                    bridge,
                    "FC-4C2F1-false");

                timer =
                    InvokeCreateProgressTimer(
                        bridge,
                        () =>
                        {
                            progressCallCount++;
                            return false;
                        });

                InvokeTimerTick(
                    timer);

                Assert.Equal(
                    1,
                    progressCallCount);

                Assert.Equal(
                    "Stopping",
                    ReadSessionStateName(
                        bridge));
            }
            finally
            {
(timer as IDisposable)?.Dispose();
                bridgeDisposable.Dispose();
            }
        }

        [Fact]
        public void Stopping_TickWhenPhysicalStopConfirmed_CompletesSession()
        {
            DriverReflection.Load();

            int progressCallCount = 0;

            object bridge =
                CreateBridge();

            IDisposable bridgeDisposable =
                Assert.IsAssignableFrom<IDisposable>(
                    bridge);

object timer = null!;

            try
            {
                SeedSuccessfulStopping(
                    bridge,
                    "FC-4C2F1-true");

                timer =
                    InvokeCreateProgressTimer(
                        bridge,
                        () =>
                        {
                            progressCallCount++;
                            return true;
                        });

                InvokeTimerTick(
                    timer);

                Assert.Equal(
                    1,
                    progressCallCount);

                Assert.Equal(
                    "Idle",
                    ReadSessionStateName(
                        bridge));

                Assert.Null(
                    ReadCurrentSessionId(
                        bridge));
            }
            finally
            {
(timer as IDisposable)?.Dispose();
                bridgeDisposable.Dispose();
            }
        }

        [Fact]
        public void Stopping_ProgressException_IsolatedAndPreservesStopping()
        {
            DriverReflection.Load();

            int progressCallCount = 0;

            object bridge =
                CreateBridge();

            IDisposable bridgeDisposable =
                Assert.IsAssignableFrom<IDisposable>(
                    bridge);

object timer = null!;

            try
            {
                SeedSuccessfulStopping(
                    bridge,
                    "FC-4C2F1-throw");

                timer =
                    InvokeCreateProgressTimer(
                        bridge,
                        () =>
                        {
                            progressCallCount++;

                            throw new InvalidOperationException(
                                "scripted FC-4C2F1 progress failure");
                        });

                Exception? exception =
                    Record.Exception(
                        () => InvokeTimerTick(
                            timer));

                Assert.Null(
                    exception);

                Assert.Equal(
                    1,
                    progressCallCount);

                Assert.Equal(
                    "Stopping",
                    ReadSessionStateName(
                        bridge));

                Assert.Equal(
                    "FC-4C2F1-throw",
                    ReadCurrentSessionId(
                        bridge));
            }
            finally
            {
(timer as IDisposable)?.Dispose();
                bridgeDisposable.Dispose();
            }
        }

private static object InvokeCreateProgressTimer(
            object bridge,
            Func<bool> progressFramingStop)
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
                    "Required side-effect-free production Timer factory " +
                    "'ASCOM.LocalServer.Server.CreateFramingStopProgressTimer(" +
                    "FramingControlBridge, Func<bool>)' was not found.");
            }

            try
            {
                object? result =
                    method.Invoke(
                        null,
                        new object[]
                        {
                            bridge,
                            progressFramingStop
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
timer.GetType().GetMethod(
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

        private static object CreateBridge()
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
                        "MTS3-ASCOM-FC-4C2F1-" +
                            Guid.NewGuid().ToString("N"),
                        new Func<FramingStartWireMessage, bool>(
                            _ => true),
                        new Action(
                            () => { }),
                        null!
                    });

            if (bridge == null)
            {
                throw new XunitException(
                    "FramingControlBridge construction returned null.");
            }

            return bridge;
        }

        private static void SeedSuccessfulStopping(
            object bridge,
            string sessionId)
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

            Assert.True(
                InvokeGateBoolMethod(
                    sessionGate,
                    "TryBeginStopping",
                    sessionId));

            WriteRequiredField(
                bridge,
                "stoppingStopSucceeded",
                true);

            WriteRequiredField(
                bridge,
                "stoppingStopFailure",
                null);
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
            object bridge)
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

        private static string? ReadCurrentSessionId(
            object bridge)
        {
            object sessionGate =
                ReadRequiredField<object>(
                    bridge,
                    "sessionGate");

            PropertyInfo? property =
                sessionGate
                    .GetType()
                    .GetProperty(
                        "CurrentSessionId",
                        InstanceMemberFlags);

            if (property == null)
            {
                throw new XunitException(
                    "FramingSessionGate.CurrentSessionId was not found.");
            }

            return
                property.GetValue(
                    sessionGate,
                    null) as string;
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
            object? value)
        {
            if (value == null)
            {
                throw new XunitException(
                    "Progress Timer factory returned null.");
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
