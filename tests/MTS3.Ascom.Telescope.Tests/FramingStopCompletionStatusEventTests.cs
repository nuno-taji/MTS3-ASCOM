using System;
using System.Reflection;
using System.Threading;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using MTS3.Core.Protocol;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class FramingStopCompletionStatusEventTests
    {
        private const string HardwareSupportStatusEventsTypeName =
            "ASCOM.LocalServer.Support.HardwareSupportStatusEvents";

        private const double StableRightAscension =
            12.5;

        private const double StableDeclination =
            -11.791666666666666;

        [Fact]
        public void Idle_ProgressWithoutStateChange_DoesNotRaise()
        {
            using (var context = new DriverTestContext())
            {
                int callCount = 0;
                Action handler = () => callCount++;

                AddStatusChangedHandler(
                    context.Reflection,
                    handler);

                try
                {
                    bool confirmed =
                        InvokeProgressFramingStop(
                            context.Reflection);

                    Assert.False(confirmed);

                    Assert.Equal(
                        "Idle",
                        ReadFramingStateName(context));

                    Assert.Equal(
                        0,
                        callCount);

                    Assert.Empty(
                        context.Fake.Commands);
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
        public void Stopping_FirstProgressWithoutConfirmation_DoesNotRaise()
        {
            using (var context = new DriverTestContext())
            {
                SetFramingState(
                    context,
                    "Stopping");

                SeedMonitoringState(
                    context,
                    false,
                    0.0,
                    0.0,
                    DateTime.MinValue);

                EnqueueStableCoordinates(
                    context.Fake);

                int callCount = 0;
                Action handler = () => callCount++;

                AddStatusChangedHandler(
                    context.Reflection,
                    handler);

                try
                {
                    bool confirmed =
                        InvokeProgressFramingStop(
                            context.Reflection);

                    Assert.False(confirmed);

                    Assert.Equal(
                        "Stopping",
                        ReadFramingStateName(context));

                    Assert.Equal(
                        0,
                        callCount);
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
        public void Stopping_ConfirmedIdle_RaisesOnceOutsideLock()
        {
            using (var context = new DriverTestContext())
            {
                SetFramingState(
                    context,
                    "Stopping");

                SeedMonitoringState(
                    context,
                    true,
                    StableRightAscension,
                    StableDeclination,
                    DateTime.UtcNow.AddMinutes(-1));

                EnqueueStableCoordinates(
                    context.Fake);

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
                    bool confirmed =
                        InvokeProgressFramingStop(
                            context.Reflection);

                    Assert.True(confirmed);

                    Assert.Equal(
                        "Idle",
                        ReadFramingStateName(context));

                    Assert.Equal(
                        1,
                        callCount);

                    Assert.False(
                        lockHeld);
                }
                finally
                {
                    RemoveStatusChangedHandler(
                        context.Reflection,
                        handler);
                }
            }
        }

        private static void EnqueueStableCoordinates(
            ScriptedMountTransport fake)
        {
            fake.EnqueueResult(
                TransportOperationKind.SendAndReadTerminated,
                Lx200Commands.GetRightAscension,
                "12:30:00");

            fake.EnqueueResult(
                TransportOperationKind.SendAndReadTerminated,
                Lx200Commands.GetDeclination,
                "-11:47:30");
        }

        private static bool InvokeProgressFramingStop(
            DriverReflection reflection)
        {
            object? result =
                reflection.InvokeHardwareMethod(
                    "ProgressFramingStop",
                    Type.EmptyTypes);

            return Assert.IsType<bool>(
                result);
        }

        private static void SeedMonitoringState(
            DriverTestContext context,
            bool hasPreviousCoordinates,
            double previousRightAscension,
            double previousDeclination,
            DateTime lastMotionUtc)
        {
            context.Scope.WriteHardwareField(
                TelescopeHardwareMembers
                    .HasPreviousFramingCoordinates,
                hasPreviousCoordinates);

            context.Scope.WriteHardwareField(
                TelescopeHardwareMembers
                    .PreviousFramingRightAscension,
                previousRightAscension);

            context.Scope.WriteHardwareField(
                TelescopeHardwareMembers
                    .PreviousFramingDeclination,
                previousDeclination);

            context.Scope.WriteHardwareField(
                TelescopeHardwareMembers
                    .LastFramingMotionUtc,
                lastMotionUtc);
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
