using System;
using System.Reflection;
using System.Threading;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using MTS3.Core.Protocol;
using MTS3.Core.Safety;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class SetConnectedStatusEventTests
    {
        private const string HardwareSupportStatusEventsTypeName =
            "ASCOM.LocalServer.Support.HardwareSupportStatusEvents";

        private const string HardwareSupportDiagnosticEventsTypeName =
            "ASCOM.LocalServer.Support.HardwareSupportDiagnosticEvents";

        [Fact]
        public void DuplicateDisconnect_WhenVisibleStateIsUnchanged_DoesNotRaise()
        {
            DriverReflection reflection = DriverReflection.Load();

            using (TelescopeHardwareStateScope scope =
                TelescopeHardwareStateScope.Create(reflection))
            {
                int callCount = 0;
                Action handler = () => callCount++;

                AddStatusChangedHandler(reflection, handler);

                try
                {
                    reflection.InvokeFinalDisconnect(Guid.NewGuid());

                    Assert.Equal(0, callCount);
                }
                finally
                {
                    RemoveStatusChangedHandler(reflection, handler);
                }
            }
        }

        [Fact]
        public void NonFinalDisconnect_WhenClientCountChanges_RaisesOnceOutsideLock()
        {
            DriverReflection reflection = DriverReflection.Load();

            using (TelescopeHardwareStateScope scope =
                TelescopeHardwareStateScope.Create(reflection))
            {
                Guid disconnectingId = Guid.NewGuid();
                scope.SeedUniqueIds(disconnectingId, Guid.NewGuid());

                object connectionLock = reflection.ReadHardwareField<object>(
                    "connectionLock");

                int callCount = 0;
                bool lockHeld = true;
                Action handler = () =>
                {
                    callCount++;
                    lockHeld = Monitor.IsEntered(connectionLock);
                };

                AddStatusChangedHandler(reflection, handler);

                try
                {
                    reflection.InvokeFinalDisconnect(disconnectingId);

                    Assert.Equal(1, callCount);
                    Assert.False(lockHeld);
                    Assert.Equal(1, scope.UniqueIdCount);
                }
                finally
                {
                    RemoveStatusChangedHandler(reflection, handler);
                }
            }
        }

        [Fact]
        public void FinalDisconnect_WhenMultipleVisibleFieldsChange_RaisesOnce()
        {
            DriverReflection reflection = DriverReflection.Load();

            using (TelescopeHardwareStateScope scope =
                TelescopeHardwareStateScope.Create(reflection))
            {
                Guid uniqueId = Guid.NewGuid();
                scope.SeedUniqueIds(uniqueId);
                scope.SetFakeConnectedState(true);
                scope.WriteSlewTrackingState("Moving");
                scope.WriteMoveAxisState(MoveAxisState.PrimaryStopping);

                int callCount = 0;
                Action handler = () => callCount++;

                AddStatusChangedHandler(reflection, handler);

                try
                {
                    reflection.InvokeFinalDisconnect(uniqueId);

                    Assert.Equal(1, callCount);
                    Assert.Equal(0, scope.UniqueIdCount);
                    Assert.False(scope.ConnectedState);
                    Assert.Equal("Idle", scope.SlewTrackingStateName);
                    Assert.Equal(MoveAxisState.Idle, scope.MoveAxisState);
                }
                finally
                {
                    RemoveStatusChangedHandler(reflection, handler);
                }
            }
        }

        [Fact]
        public void FinalDisconnect_WhenStopFailsAfterClientRemoval_RaisesOnce()
        {
            DriverReflection reflection = DriverReflection.Load();

            using (TelescopeHardwareStateScope scope =
                TelescopeHardwareStateScope.Create(reflection))
            using (var fake = new ScriptedMountTransport())
            {
                var protocol = new Lx200Protocol(fake);
                fake.EnqueueResult(TransportOperationKind.Connect, null);
                protocol.Connect();
                scope.InjectProtocol(protocol);

                Guid uniqueId = Guid.NewGuid();
                scope.SeedUniqueIds(uniqueId);
                scope.SetFakeConnectedState(true);
                scope.WriteSlewTrackingState("Moving");

                var expected = new InvalidOperationException(
                    "scripted final-disconnect stop failure");

                fake.EnqueueException(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion,
                    expected);

                int callCount = 0;
                Action handler = () => callCount++;

                AddStatusChangedHandler(reflection, handler);

                try
                {
                    Exception actual = Record.Exception(
                        () => reflection.InvokeFinalDisconnect(uniqueId));

                    Assert.Same(expected, actual);
                    Assert.Equal(1, callCount);
                    Assert.Equal(0, scope.UniqueIdCount);
                    Assert.False(scope.ConnectedState);
                    Assert.Equal("Idle", scope.SlewTrackingStateName);
                }
                finally
                {
                    RemoveStatusChangedHandler(reflection, handler);
                }
            }
        }

        [Fact]
        public void HardwareConnectionChanged_NonFinalThenFinalDisconnect_RaisesOnlyForPhysicalDisconnectOutsideLockAndIsolatesSubscriberFailure()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            using (TelescopeHardwareStateScope scope =
                TelescopeHardwareStateScope.Create(reflection))
            {
                Guid firstId = Guid.NewGuid();
                Guid secondId = Guid.NewGuid();

                scope.SeedUniqueIds(
                    firstId,
                    secondId);
                scope.SetFakeConnectedState(true);

                object connectionLock =
                    reflection.ReadHardwareField<object>(
                        "connectionLock");

                Type eventType =
                    reflection.DriverAssembly.GetType(
                        HardwareSupportDiagnosticEventsTypeName,
                        true);

                EventInfo hardwareConnectionChanged =
                    eventType.GetEvent(
                        "HardwareConnectionChanged",
                        BindingFlags.NonPublic |
                        BindingFlags.Static);

                Assert.NotNull(
                    hardwareConnectionChanged);

                MethodInfo add =
                    hardwareConnectionChanged.GetAddMethod(true);

                MethodInfo remove =
                    hardwareConnectionChanged.GetRemoveMethod(true);

                Assert.NotNull(
                    add);
                Assert.NotNull(
                    remove);

                int callCount = 0;
                bool? observedConnected = null;
                bool lockHeld = true;

                Action<bool> throwingHandler =
                    _ => throw new InvalidOperationException(
                        "Expected test failure.");

                Action<bool> observingHandler = connected =>
                {
                    callCount++;
                    observedConnected = connected;
                    lockHeld =
                        Monitor.IsEntered(
                            connectionLock);
                };

                add.Invoke(
                    null,
                    new object[] { throwingHandler });

                add.Invoke(
                    null,
                    new object[] { observingHandler });

                try
                {
                    Exception nonFinalException =
                        Record.Exception(
                            () => reflection.InvokeFinalDisconnect(
                                firstId));

                    Assert.Null(
                        nonFinalException);
                    Assert.Equal(
                        0,
                        callCount);
                    Assert.Equal(
                        1,
                        scope.UniqueIdCount);
                    Assert.True(
                        scope.ConnectedState);

                    Exception finalException =
                        Record.Exception(
                            () => reflection.InvokeFinalDisconnect(
                                secondId));

                    Assert.Null(
                        finalException);
                    Assert.Equal(
                        1,
                        callCount);
                    Assert.True(
                        observedConnected.HasValue);
                    Assert.False(
                        observedConnected.Value);
                    Assert.False(
                        lockHeld);
                    Assert.Equal(
                        0,
                        scope.UniqueIdCount);
                    Assert.False(
                        scope.ConnectedState);
                }
                finally
                {
                    remove.Invoke(
                        null,
                        new object[] { observingHandler });

                    remove.Invoke(
                        null,
                        new object[] { throwingHandler });
                }
            }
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
    }
}
