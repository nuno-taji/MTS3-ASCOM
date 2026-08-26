using System;
using System.Reflection;
using System.Threading;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using MTS3.Core.FramingProtocol;
using MTS3.Core.Protocol;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class FramingStatusEventTests
    {
        private const string HardwareSupportStatusEventsTypeName =
            "ASCOM.LocalServer.Support.HardwareSupportStatusEvents";

        [Fact]
        public void RejectedStart_WhenStateRemainsIdle_DoesNotRaise()
        {
            using (var context = new DriverTestContext())
            {
                context.Scope.SetFakeConnectedState(false);

                int callCount = 0;
                Action handler = () => callCount++;

                AddStatusChangedHandler(
                    context.Reflection,
                    handler);

                try
                {
                    bool accepted =
                        InvokeTryStartFraming(
                            context.Reflection,
                            CreateFastStartMessage());

                    Assert.False(accepted);
                    Assert.Equal(0, callCount);
                    Assert.Equal(
                        "Idle",
                        ReadFramingStateName(context));
                    Assert.Empty(context.Fake.Commands);
                }
                finally
                {
                    RemoveStatusChangedHandler(
                        context.Reflection,
                        handler);
                }
            }
        }

        [Fact]
        public void SuccessfulStart_WhenStateChanges_RaisesOnceOutsideLock()
        {
            using (var context = new DriverTestContext())
            {
                context.Fake.EnqueueResult(
                    TransportOperationKind.Send,
                    Lx200Commands.SelectFindSpeed);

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
                    lockHeld =
                        Monitor.IsEntered(
                            connectionLock);
                };

                AddStatusChangedHandler(
                    context.Reflection,
                    handler);

                try
                {
                    bool accepted =
                        InvokeTryStartFraming(
                            context.Reflection,
                            CreateFastStartMessage());

                    Assert.True(accepted);
                    Assert.Equal(
                        "Active",
                        ReadFramingStateName(context));

                    Assert.Equal(1, callCount);
                    Assert.False(lockHeld);
                }
                finally
                {
                    RemoveStatusChangedHandler(
                        context.Reflection,
                        handler);
                }
            }
        }

        [Fact]
        public void MoveEastFailure_AfterActiveStateIsRetained_RaisesOnceOutsideLock()
        {
            using (var context = new DriverTestContext())
            {
                context.Fake.EnqueueResult(
                    TransportOperationKind.Send,
                    Lx200Commands.SelectFindSpeed);

                var expected =
                    new InvalidOperationException(
                        "scripted Framing MoveEast failure");

                context.Fake.EnqueueException(
                    TransportOperationKind.Send,
                    Lx200Commands.MoveEast,
                    expected);

                object connectionLock =
                    context.Reflection.ReadHardwareField<object>(
                        "connectionLock");

                int callCount = 0;
                bool lockHeld = true;

                Action handler = () =>
                {
                    callCount++;
                    lockHeld =
                        Monitor.IsEntered(
                            connectionLock);
                };

                AddStatusChangedHandler(
                    context.Reflection,
                    handler);

                try
                {
                    Exception actual =
                        Record.Exception(
                            () => InvokeTryStartFraming(
                                context.Reflection,
                                CreateFastStartMessage()));

                    Assert.Same(
                        expected,
                        actual);

                    // Current safety contract:
                    // once the directional start became uncertain,
                    // Active is intentionally retained.
                    Assert.Equal(
                        "Active",
                        ReadFramingStateName(context));

                    Assert.Equal(1, callCount);
                    Assert.False(lockHeld);
                }
                finally
                {
                    RemoveStatusChangedHandler(
                        context.Reflection,
                        handler);
                }
            }
        }

        [Fact]
        public void SuccessfulStop_WhenStateChanges_RaisesOnceOutsideLock()
        {
            using (var context = new DriverTestContext())
            {
                SetFramingState(
                    context,
                    "Active");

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
                    lockHeld =
                        Monitor.IsEntered(
                            connectionLock);
                };

                AddStatusChangedHandler(
                    context.Reflection,
                    handler);

                try
                {
                    InvokeStopFraming(
                        context.Reflection);

                    Assert.Equal(
                        "Stopping",
                        ReadFramingStateName(context));

                    Assert.Equal(1, callCount);
                    Assert.False(lockHeld);
                }
                finally
                {
                    RemoveStatusChangedHandler(
                        context.Reflection,
                        handler);
                }
            }
        }

        [Fact]
        public void StopFailure_BeforeStateMutation_DoesNotRaise()
        {
            using (var context = new DriverTestContext())
            {
                SetFramingState(
                    context,
                    "Active");

                var expected =
                    new InvalidOperationException(
                        "scripted Framing stop failure");

                context.Fake.EnqueueException(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion,
                    expected);

                int callCount = 0;
                Action handler = () => callCount++;

                AddStatusChangedHandler(
                    context.Reflection,
                    handler);

                try
                {
                    Exception actual =
                        Record.Exception(
                            () => InvokeStopFraming(
                                context.Reflection));

                    Assert.Same(
                        expected,
                        actual);

                    Assert.Equal(
                        "Active",
                        ReadFramingStateName(context));

                    Assert.Equal(0, callCount);
                }
                finally
                {
                    RemoveStatusChangedHandler(
                        context.Reflection,
                        handler);
                }
            }
        }

        private static FramingStartWireMessage
            CreateFastStartMessage()
        {
            return
                new FramingStartWireMessage(
                    FramingWireProtocol.ProtocolVersion,
                    FramingWireProtocol.StartKind,
                    "SPEC-06A-RED5A",
                    FramingWireProtocol.AxisPrimary,
                    FramingWireProtocol.DirectionPositive,
                    FramingWireProtocol.SpeedFast);
        }

        private static bool InvokeTryStartFraming(
            DriverReflection reflection,
            FramingStartWireMessage message)
        {
            object? result =
                reflection.InvokeHardwareMethod(
                    "TryStartFraming",
                    new[]
                    {
                        typeof(FramingStartWireMessage)
                    },
                    message);

            return Assert.IsType<bool>(
                result);
        }

        private static void InvokeStopFraming(
            DriverReflection reflection)
        {
            reflection.InvokeHardwareMethod(
                "StopFraming",
                Type.EmptyTypes);
        }

        private static void SetFramingState(
            DriverTestContext context,
            string stateName)
        {
            object state =
                context.Reflection.ReadPrivateEnumValue(
                    "FramingHardwareState",
                    stateName);

            context.Scope.WriteHardwareField(
                TelescopeHardwareMembers.FramingHardwareState,
                state);
        }

        private static string ReadFramingStateName(
            DriverTestContext context)
        {
            object state =
                context.Scope.ReadHardwareField<object>(
                    TelescopeHardwareMembers.FramingHardwareState);

            return state.ToString();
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
            Type eventType =
                reflection.DriverAssembly.GetType(
                    HardwareSupportStatusEventsTypeName,
                    true);

            EventInfo statusChanged =
                eventType.GetEvent(
                    "StatusChanged",
                    BindingFlags.NonPublic |
                    BindingFlags.Static);

            Assert.NotNull(
                statusChanged);

            MethodInfo accessor =
                add
                    ? statusChanged.GetAddMethod(true)
                    : statusChanged.GetRemoveMethod(true);

            Assert.NotNull(
                accessor);

            return accessor;
        }

        private sealed class DriverTestContext : IDisposable
        {
            internal DriverTestContext()
            {
                Reflection =
                    DriverReflection.Load();

                Scope =
                    TelescopeHardwareStateScope.Create(
                        Reflection);

                Fake =
                    new ScriptedMountTransport();

                Protocol =
                    new Lx200Protocol(
                        Fake);

                Scope.InjectProtocol(
                    Protocol);

                Fake.EnqueueResult(
                    TransportOperationKind.Connect,
                    null);

                Protocol.Connect();

                Scope.SetFakeConnectedState(
                    true);

                // This test context represents an ordinary connected ASCOM
                // hardware owner. Active + connected protocol + zero unique
                // IDs intentionally means retained final-disconnect authority.
                Scope.SeedUniqueIds(
                    Guid.NewGuid());
            }

            internal DriverReflection Reflection { get; }

            internal TelescopeHardwareStateScope Scope { get; }

            internal ScriptedMountTransport Fake { get; }

            private Lx200Protocol Protocol { get; }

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
