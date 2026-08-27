using System;
using System.Reflection;
using System.Threading;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using MTS3.Core.Communication;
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
        [Fact]
        public void ResponseStreamSynchronizationChanged_CurrentTransport_RaisesForLossAndRecoveryOutsideConnectionLockAndPreservesSerialFailure()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            using (TelescopeHardwareStateScope scope =
                TelescopeHardwareStateScope.Create(reflection))
            using (var adapter =
                new CommunicationStatusSerialPortAdapter())
            using (var serialTransport =
                new SerialTransport(adapter))
            {
                serialTransport.Connect();

                scope.WriteHardwareField(
                    "transport",
                    serialTransport);

                scope.SetFakeConnectedState(
                    true);

                SubscribeHardwareToResponseStreamSynchronizationChanges(
                    reflection,
                    serialTransport);

                object connectionLock =
                    reflection.ReadHardwareField<object>(
                        "connectionLock");

                int callCount = 0;
                bool lockHeld = false;

                Action throwingHandler =
                    () => throw new InvalidOperationException(
                        "scripted support subscriber failure");

                Action countingHandler =
                    () =>
                    {
                        callCount++;

                        if (Monitor.IsEntered(connectionLock))
                        {
                            lockHeld = true;
                        }
                    };

                AddStatusChangedHandler(
                    reflection,
                    throwingHandler);

                AddStatusChangedHandler(
                    reflection,
                    countingHandler);

                try
                {
                    TimeoutException timeout =
                        Assert.Throws<TimeoutException>(
                            () => serialTransport.Send(
                                ":GR#"));

                    Assert.Equal(
                        CommunicationStatusSerialPortAdapter
                            .WriteTimeoutMessage,
                        timeout.Message);

                    Assert.False(
                        serialTransport.IsResponseStreamSynchronized);

                    Assert.Equal(
                        1,
                        callCount);

                    Assert.False(
                        lockHeld);

                    // No second false transition exists here. An ordinary
                    // command is blocked before another adapter write.
                    Assert.Throws<InvalidOperationException>(
                        () => serialTransport.Send(
                            ":GD#"));

                    Assert.Equal(
                        1,
                        callCount);

                    serialTransport.Disconnect();
                    serialTransport.Connect();

                    Assert.True(
                        serialTransport.IsResponseStreamSynchronized);

                    Assert.Equal(
                        2,
                        callCount);

                    Assert.False(
                        lockHeld);
                }
                finally
                {
                    UnsubscribeHardwareFromResponseStreamSynchronizationChanges(
                        reflection);

                    RemoveStatusChangedHandler(
                        reflection,
                        countingHandler);

                    RemoveStatusChangedHandler(
                        reflection,
                        throwingHandler);

                    scope.WriteHardwareField(
                        "transport",
                        null);
                }
            }
        }

        [Fact]
        public void ResponseStreamSynchronizationChanged_StaleTransport_DoesNotRaise()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            using (TelescopeHardwareStateScope scope =
                TelescopeHardwareStateScope.Create(reflection))
            using (var staleAdapter =
                new CommunicationStatusSerialPortAdapter())
            using (var staleTransport =
                new SerialTransport(staleAdapter))
            using (var currentAdapter =
                new CommunicationStatusSerialPortAdapter())
            using (var currentTransport =
                new SerialTransport(currentAdapter))
            {
                staleTransport.Connect();
                currentTransport.Connect();

                scope.WriteHardwareField(
                    "transport",
                    currentTransport);

                scope.SetFakeConnectedState(
                    true);

                // The old source can still have an already-captured callback
                // during a race. It must not publish current hardware status.
                SubscribeHardwareToResponseStreamSynchronizationChanges(
                    reflection,
                    staleTransport);

                int callCount = 0;

                Action handler =
                    () => callCount++;

                AddStatusChangedHandler(
                    reflection,
                    handler);

                try
                {
                    Assert.Throws<TimeoutException>(
                        () => staleTransport.Send(
                            ":GR#"));

                    Assert.False(
                        staleTransport.IsResponseStreamSynchronized);

                    Assert.Equal(
                        0,
                        callCount);
                }
                finally
                {
                    UnsubscribeHardwareFromResponseStreamSynchronizationChanges(
                        reflection);

                    RemoveStatusChangedHandler(
                        reflection,
                        handler);

                    scope.WriteHardwareField(
                        "transport",
                        null);
                }
            }
        }

        private static void
            SubscribeHardwareToResponseStreamSynchronizationChanges(
                DriverReflection reflection,
                SerialTransport source)
        {
            reflection.InvokeHardwareMethod(
                "SubscribeToResponseStreamSynchronizationChanges",
                new[]
                {
                    typeof(SerialTransport)
                },
                source);
        }

        private sealed class CommunicationStatusSerialPortAdapter :
            ISerialPortAdapter
        {
            internal const string WriteTimeoutMessage =
                "scripted communication write timeout";

            public bool IsOpen { get; private set; }

            public int ReadTimeout { get; set; } = 2000;

            public void Open()
            {
                IsOpen = true;
            }

            public void Close()
            {
                IsOpen = false;
            }

            public void Write(string text)
            {
                if (!IsOpen)
                {
                    throw new InvalidOperationException(
                        "Serial port is not open.");
                }

                throw new TimeoutException(
                    WriteTimeoutMessage);
            }

            public string ReadTo(string value)
            {
                throw new InvalidOperationException(
                    "Unexpected ReadTo in communication status test.");
            }

            public int ReadChar()
            {
                throw new InvalidOperationException(
                    "Unexpected ReadChar in communication status test.");
            }

            public void DiscardInBuffer()
            {
            }

            public void Dispose()
            {
                IsOpen = false;
            }
        }
        private static void
            UnsubscribeHardwareFromResponseStreamSynchronizationChanges(
                DriverReflection reflection)
        {
            reflection.InvokeHardwareMethod(
                "UnsubscribeFromResponseStreamSynchronizationChanges",
                Type.EmptyTypes);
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
