using System;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Threading;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using MTS3.Core.FramingProtocol;
using Xunit;
using Xunit.Sdk;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class FramingControlBridgeStopProgressTests
    {
        private const string BridgeTypeName =
            "ASCOM.LocalServer.FramingControl.FramingControlBridge";

        private static readonly BindingFlags InstanceMemberFlags =
            BindingFlags.Instance |
            BindingFlags.Public |
            BindingFlags.NonPublic;

        [Fact]
        public void Idle_Progress_DoesNotInvokeHardwareCallback()
        {
            int progressCallCount = 0;

            using (IDisposable bridge =
                CreateBridge(
                    () =>
                    {
                        progressCallCount++;
                        return true;
                    }))
            {
                bool completed =
                    InvokeTryProgressStop(
                        bridge);

                Assert.False(completed);
                Assert.Equal(
                    0,
                    progressCallCount);

                Assert.Equal(
                    "Idle",
                    ReadSessionStateName(
                        bridge));
            }
        }

        [Fact]
        public void Stopping_NotYetPhysicallyStopped_RemainsStopping()
        {
            int progressCallCount = 0;

            using (IDisposable bridge =
                CreateBridge(
                    () =>
                    {
                        progressCallCount++;
                        return false;
                    }))
            {
                SeedSuccessfulStopping(
                    bridge,
                    "FC-4C2D1-false");

                bool completed =
                    InvokeTryProgressStop(
                        bridge);

                Assert.False(completed);

                Assert.Equal(
                    1,
                    progressCallCount);

                Assert.Equal(
                    "Stopping",
                    ReadSessionStateName(
                        bridge));

                Assert.True(
                    ReadBridgeField<bool>(
                        bridge,
                        "stoppingStopSucceeded"));
            }
        }

        [Fact]
        public void Stopping_PhysicalStopConfirmed_CompletesSameSession()
        {
            int progressCallCount = 0;

            using (IDisposable bridge =
                CreateBridge(
                    () =>
                    {
                        progressCallCount++;
                        return true;
                    }))
            {
                SeedSuccessfulStopping(
                    bridge,
                    "FC-4C2D1-true");

                bool completed =
                    InvokeTryProgressStop(
                        bridge);

                Assert.True(completed);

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

                Assert.False(
                    ReadBridgeField<bool>(
                        bridge,
                        "stoppingStopSucceeded"));

                Assert.Null(
                    ReadBridgeField<Exception>(
                        bridge,
                        "stoppingStopFailure"));
            }
        }

        [Fact]
        public void Stopping_ProgressFailure_PreservesStoppingAndRethrows()
        {
            var expected =
                new InvalidOperationException(
                    "scripted FC-4C2D1 progress failure");

            using (IDisposable bridge =
                CreateBridge(
                    () => throw expected))
            {
                SeedSuccessfulStopping(
                    bridge,
                    "FC-4C2D1-throw");

                Exception actual =
                    Record.Exception(
                        () => InvokeTryProgressStop(
                            bridge));

                Assert.Same(
                    expected,
                    actual);

                Assert.Equal(
                    "Stopping",
                    ReadSessionStateName(
                        bridge));

                Assert.Equal(
                    "FC-4C2D1-throw",
                    ReadCurrentSessionId(
                        bridge));

                Assert.True(
                    ReadBridgeField<bool>(
                        bridge,
                        "stoppingStopSucceeded"));
            }
        }

        [Fact]
        public void Stopping_ProgressCallbackRunsOutsideControlLock()
        {
            object controlLock = new object();
            bool? lockWasEnteredDuringCallback = null;

            IDisposable bridge =
                CreateBridge(
                    () =>
                    {
                        Assert.NotNull(
                            controlLock);

                        lockWasEnteredDuringCallback =
                            Monitor.IsEntered(
                                controlLock);

                        return false;
                    });

            try
            {
                controlLock =
                    ReadBridgeField<object>(
                        bridge,
                        "controlLock");

                SeedSuccessfulStopping(
                    bridge,
                    "FC-4C2D1-lock");

                bool completed =
                    InvokeTryProgressStop(
                        bridge);

                Assert.False(completed);

                Assert.True(
                    lockWasEnteredDuringCallback.HasValue);

                Assert.False(
                    lockWasEnteredDuringCallback.Value);

                Assert.Equal(
                    "Stopping",
                    ReadSessionStateName(
                        bridge));
            }
            finally
            {
                bridge.Dispose();
            }
        }

        private static IDisposable CreateBridge(
            Func<bool> progressFramingStop)
        {
            if (progressFramingStop == null)
            {
                throw new ArgumentNullException(
                    nameof(progressFramingStop));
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
                        typeof(Action<Exception>)
                    },
                    null);

            if (constructor == null)
            {
                throw new XunitException(
                    $"Required constructor '{BridgeTypeName}(string, start, stop, reportFailure)' was not found.");
            }

            object bridge =
                constructor.Invoke(
                    new object[]
                    {
                        "MTS3-ASCOM-FC-4C2D1-" +
                            Guid.NewGuid().ToString("N"),
                        new Func<FramingStartWireMessage, bool>(
                            _ => true),
                        new Action(
                            () => { }),
                        null!
                    });

            ProgressCallbackRegistry.Set(
                bridge,
                progressFramingStop);

            return
                Assert.IsAssignableFrom<IDisposable>(
                    bridge);
        }

        private static bool InvokeTryProgressStop(
            IDisposable bridge)
        {
            Type bridgeType =
                bridge.GetType();

            MethodInfo method =
                bridgeType.GetMethod(
                    "TryProgressStop",
                    InstanceMemberFlags,
                    null,
                    new[]
                    {
                        typeof(Func<bool>)
                    },
                    null);

            if (method == null)
            {
                throw new XunitException(
                    $"Required method '{BridgeTypeName}.TryProgressStop(Func<bool>)' was not found.");
            }

            Func<bool> progressFramingStop =
                ProgressCallbackRegistry.Get(
                    bridge);

            try
            {
                object result =
                    method.Invoke(
                        bridge,
                        new object[]
                        {
                            progressFramingStop
                        });

                return
                    Assert.IsType<bool>(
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

        private static void SeedSuccessfulStopping(
            IDisposable bridge,
            string sessionId)
        {
            object sessionGate =
                ReadBridgeField<object>(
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

            WriteBridgeField(
                bridge,
                "stoppingStopSucceeded",
                true);

            WriteBridgeField(
                bridge,
                "stoppingStopFailure",
                null!);
        }

        private static string? ReadSessionStateName(
            IDisposable bridge)
        {
            object sessionGate =
                ReadBridgeField<object>(
                    bridge,
                    "sessionGate");

            PropertyInfo property =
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

            object value =
                property.GetValue(
                    sessionGate,
                    null);

            return
                value?.ToString();
        }

        private static string? ReadCurrentSessionId(
            IDisposable bridge)
        {
            object sessionGate =
                ReadBridgeField<object>(
                    bridge,
                    "sessionGate");

            PropertyInfo property =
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

        private static bool InvokeGateBoolMethod(
            object sessionGate,
            string methodName,
            string sessionId)
        {
            MethodInfo method =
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
                    $"Required FramingSessionGate method '{methodName}' was not found.");
            }

            object result =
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

        private static T ReadBridgeField<T>(
            IDisposable bridge,
            string fieldName)
        {
            FieldInfo field =
                bridge
                    .GetType()
                    .GetField(
                        fieldName,
                        InstanceMemberFlags);

            if (field == null)
            {
                throw new XunitException(
                    $"Required FramingControlBridge field '{fieldName}' was not found.");
            }

            object value =
                field.GetValue(
                    bridge);

            if (value == null)
            {
                return default!;
            }

            return
                Assert.IsAssignableFrom<T>(
                    value);
        }

        private static void WriteBridgeField(
            IDisposable bridge,
            string fieldName,
            object value)
        {
            FieldInfo field =
                bridge
                    .GetType()
                    .GetField(
                        fieldName,
                        InstanceMemberFlags);

            if (field == null)
            {
                throw new XunitException(
                    $"Required FramingControlBridge field '{fieldName}' was not found.");
            }

            field.SetValue(
                bridge,
                value);
        }

        private static Type LoadBridgeType()
        {
            DriverReflection.Load();

            Type bridgeType =
                AppDomain
                    .CurrentDomain
                    .GetAssemblies()
                    .Select(
                        assembly =>
                            assembly.GetType(
                                BridgeTypeName,
                                false))
                    .FirstOrDefault(
                        type => type != null);

            if (bridgeType == null)
            {
                throw new XunitException(
                    $"Required type '{BridgeTypeName}' was not loaded.");
            }

            return bridgeType;
        }

        private static class ProgressCallbackRegistry
        {
            private static readonly object SyncRoot =
                new object();

            private static readonly
                System.Collections.Generic.Dictionary<object, Func<bool>>
                    Callbacks =
                        new System.Collections.Generic.Dictionary<object, Func<bool>>();

            internal static void Set(
                object bridge,
                Func<bool> callback)
            {
                lock (SyncRoot)
                {
                    Callbacks[bridge] =
                        callback;
                }
            }

            internal static Func<bool> Get(
                object bridge)
            {
                lock (SyncRoot)
                {
                    Func<bool> callback;

                    if (!Callbacks.TryGetValue(
                            bridge,
                            out callback))
                    {
                        throw new XunitException(
                            "Progress callback was not registered.");
                    }

                    return callback;
                }
            }
        }
    }
}
