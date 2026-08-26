using System;
using System.Reflection;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using MTS3.Core.Communication;
using MTS3.Core.Protocol;
using MTS3.Core.Safety;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class FramingHardwareFinalDisconnectTests
    {
        [Fact]
        public void FramingActive_FinalDisconnect_SendsStopBeforeDisconnect()
        {
            using (var context = new DriverTestContext())
            {
                Guid uniqueId = Guid.NewGuid();

                context.Scope.SeedUniqueIds(uniqueId);
                SetFramingActive(context);

                context.Fake.EnqueueResult(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion);

                context.Fake.EnqueueResult(
                    TransportOperationKind.Disconnect,
                    null);

                Exception actual =
                    Record.Exception(
                        () => context.Reflection
                            .InvokeFinalDisconnect(uniqueId));

                Assert.Null(actual);

                Assert.Collection(
                    context.Fake.Operations,
                    operation =>
                    {
                        Assert.Equal(
                            TransportOperationKind.Connect,
                            operation.Kind);
                        Assert.Null(operation.Command);
                    },
                    operation =>
                    {
                        Assert.Equal(
                            TransportOperationKind.Send,
                            operation.Kind);
                        Assert.Equal(
                            Lx200Commands.StopAllMotion,
                            operation.Command);
                    },
                    operation =>
                    {
                        Assert.Equal(
                            TransportOperationKind.Disconnect,
                            operation.Kind);
                        Assert.Null(operation.Command);
                    });
            }
        }

        [Fact]
        public void FramingActive_FinalDisconnect_ResetsFramingHardwareState()
        {
            using (var context = new DriverTestContext())
            {
                Guid uniqueId = Guid.NewGuid();

                context.Scope.SeedUniqueIds(uniqueId);

                // Existing GOTO activity guarantees that the current
                // final-disconnect path already sends :Q#.
                context.Scope.WriteSlewTrackingState(
                    "Moving");

                SetFramingActive(context);

                context.Fake.EnqueueResult(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion);

                context.Fake.EnqueueResult(
                    TransportOperationKind.Disconnect,
                    null);

                Exception actual =
                    Record.Exception(
                        () => context.Reflection
                            .InvokeFinalDisconnect(uniqueId));

                Assert.Null(actual);

                object framingState =
                    context.Scope.ReadHardwareField<object>(
                        TelescopeHardwareMembers.FramingHardwareState);

                Assert.Equal(
                    "Idle",
                    framingState.ToString());
            }
        }

        [Fact]
        public void
            FramingActive_FinalDisconnect_StopFailure_PreservesHardwareAuthority()
        {
            using (var context = new DriverTestContext())
            {
                Guid uniqueId =
                    Guid.NewGuid();

                context.Scope.SeedUniqueIds(
                    uniqueId);

                SetFramingActive(
                    context);

                var expected =
                    new InvalidOperationException(
                        "scripted Framing final-disconnect stop failure");

                context.Fake.EnqueueException(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion,
                    expected);

                Exception actual =
                    Record.Exception(
                        () => context.Reflection
                            .InvokeFinalDisconnect(
                                uniqueId));

                Assert.Same(
                    expected,
                    actual);

                // The departing ASCOM client is genuinely gone.
                Assert.Equal(
                    0,
                    context.Scope.UniqueIdCount);

                // But a failed safety STOP must not relinquish the
                // server's remaining hardware control path.
                Assert.True(
                    context.Scope.ConnectedState);

                Assert.NotNull(
                    context.Scope.Protocol);

                Assert.True(
                    context.Fake.IsConnected);

                Assert.Equal(
                    0,
                    context.Fake.DisconnectCallCount);

                object framingState =
                    context.Scope.ReadHardwareField<object>(
                        TelescopeHardwareMembers.FramingHardwareState);

                Assert.Equal(
                    "Active",
                    framingState.ToString());

                Assert.DoesNotContain(
                    context.Fake.Operations,
                    operation =>
                        operation.Kind ==
                            TransportOperationKind.Disconnect);
            }
        }
        [Fact]
        public void
            FramingActive_FinalDisconnect_StopFailure_HoldsLocalServerLifetimeUntilResolverSucceeds()
        {
            using (var context = new DriverTestContext())
            {
                Type serverType =
                    context.Reflection.DriverAssembly.GetType(
                        "ASCOM.LocalServer.Server",
                        true);

                PropertyInfo serverLockCountProperty =
                    serverType.GetProperty(
                        "ServerLockCount",
                        BindingFlags.Static |
                        BindingFlags.Public);

                MethodInfo decrementServerLock =
                    serverType.GetMethod(
                        "DecrementServerLockLock",
                        BindingFlags.Static |
                        BindingFlags.Public);

                Assert.NotNull(
                    serverLockCountProperty);

                Assert.NotNull(
                    decrementServerLock);

                int baselineServerLockCount =
                    Assert.IsType<int>(
                        serverLockCountProperty.GetValue(
                            null,
                            null));

                try
                {
                    Guid uniqueId =
                        Guid.NewGuid();

                    context.Scope.SeedUniqueIds(
                        uniqueId);

                    SetFramingActive(
                        context);

                    var expected =
                        new InvalidOperationException(
                            "scripted final-disconnect lifetime-hold STOP failure");

                    context.Fake.EnqueueException(
                        TransportOperationKind.Send,
                        Lx200Commands.StopAllMotion,
                        expected);

                    Exception actual =
                        Record.Exception(
                            () => context.Reflection
                                .InvokeFinalDisconnect(
                                    uniqueId));

                    Assert.Same(
                        expected,
                        actual);

                    // Before the last COM owner can disappear, the unresolved
                    // hardware safety state must hold the Local Server alive
                    // using the existing server-lock lifetime mechanism.
                    int retainedServerLockCount =
                        Assert.IsType<int>(
                            serverLockCountProperty.GetValue(
                                null,
                                null));

                    Assert.Equal(
                        baselineServerLockCount + 1,
                        retainedServerLockCount);

                    Type hardwareType =
                        context.Reflection.DriverAssembly.GetType(
                            "ASCOM.MtsMTS3Telescope.Telescope.TelescopeHardware",
                            true);

                    MethodInfo resolver =
                        hardwareType.GetMethod(
                            "TryResolveRetainedFramingFinalDisconnectSafetyStop",
                            BindingFlags.Static |
                            BindingFlags.NonPublic);

                    Assert.NotNull(
                        resolver);

                    var retryFailure =
                        new InvalidOperationException(
                            "scripted retained lifetime STOP retry failure");

                    context.Fake.EnqueueException(
                        TransportOperationKind.Send,
                        Lx200Commands.StopAllMotion,
                        retryFailure);

                    TargetInvocationException retryActual =
                        Assert.Throws<TargetInvocationException>(
                            () => resolver.Invoke(
                                null,
                                null));

                    Assert.Same(
                        retryFailure,
                        retryActual.InnerException);

                    // A repeated STOP failure must not release the lifetime
                    // hold. Otherwise the Local Server could exit while the
                    // mount STOP remains unresolved.
                    int retainedAfterRetryFailure =
                        Assert.IsType<int>(
                            serverLockCountProperty.GetValue(
                                null,
                                null));

                    Assert.Equal(
                        baselineServerLockCount + 1,
                        retainedAfterRetryFailure);

                    context.Fake.EnqueueResult(
                        TransportOperationKind.Send,
                        Lx200Commands.StopAllMotion);

                    context.Fake.EnqueueResult(
                        TransportOperationKind.Disconnect,
                        null);

                    bool resolved =
                        Assert.IsType<bool>(
                            resolver.Invoke(
                                null,
                                null));

                    Assert.True(
                        resolved);

                    // Successful safety resolution alone releases the process
                    // lifetime hold; Local Server may then re-evaluate exit.
                    int releasedServerLockCount =
                        Assert.IsType<int>(
                            serverLockCountProperty.GetValue(
                                null,
                                null));

                    Assert.Equal(
                        baselineServerLockCount,
                        releasedServerLockCount);
                }
                finally
                {
                    // Test-only hygiene: never leak a production lifetime
                    // hold into another driver test if an assertion fails.
                    int currentServerLockCount =
                        Assert.IsType<int>(
                            serverLockCountProperty.GetValue(
                                null,
                                null));

                    while (
                        currentServerLockCount >
                            baselineServerLockCount)
                    {
                        decrementServerLock.Invoke(
                            null,
                            null);

                        currentServerLockCount =
                            Assert.IsType<int>(
                                serverLockCountProperty.GetValue(
                                    null,
                                    null));
                    }
                }
            }
        }
        [Fact]
        public void
            SetConnected_RetainedHardwareAuthority_EnforcesGuardBeforeSerialConstruction()
        {
            using (var context = new DriverTestContext())
            {
                Type hardwareType =
                    context.Reflection.DriverAssembly.GetType(
                        "ASCOM.MtsMTS3Telescope.Telescope.TelescopeHardware",
                        true);

                MethodInfo guard =
                    hardwareType.GetMethod(
                        "EnsureNewConnectionAllowed",
                        BindingFlags.Static |
                        BindingFlags.NonPublic);

                Assert.NotNull(
                    guard);

                MethodInfo setConnected =
                    hardwareType.GetMethod(
                        "SetConnected",
                        BindingFlags.Static |
                        BindingFlags.Public,
                        null,
                        new[]
                        {
                            typeof(Guid),
                            typeof(bool)
                        },
                        null);

                Assert.NotNull(
                    setConnected);

                Guid existingClient =
                    Guid.NewGuid();

                context.Scope.SeedUniqueIds(
                    existingClient);

                SetFramingActive(
                    context);

                int operationsBefore =
                    context.Fake.Operations.Count;

                Exception normalGuardFailure =
                    Record.Exception(
                        () => guard.Invoke(
                            null,
                            null));

                Assert.Null(
                    normalGuardFailure);

                context.Scope.SeedUniqueIds();

                TargetInvocationException retainedAuthorityFailure =
                    Assert.Throws<TargetInvocationException>(
                        () => guard.Invoke(
                            null,
                            null));

                Assert.NotNull(
                    retainedAuthorityFailure.InnerException);

                Assert.Equal(
                    "ASCOM.InvalidOperationException",
                    retainedAuthorityFailure
                        .InnerException
                        .GetType()
                        .FullName);

                // Pure policy evaluation must not communicate with MTS-3.
                Assert.Equal(
                    operationsBefore,
                    context.Fake.Operations.Count);

                int guardCallOffset =
                    RequireMethodReferenceOffset(
                        setConnected,
                        0x28,
                        hardwareType.FullName,
                        guard.Name);

                int serialConstructorOffset =
                    RequireMethodReferenceOffset(
                        setConnected,
                        0x73,
                        "MTS3.Core.Communication.SerialTransport",
                        ".ctor");

                // The unresolved-authority decision must run before any
                // production path can construct/open a physical serial port.
                Assert.True(
                    guardCallOffset <
                        serialConstructorOffset);
            }
        }
        [Fact]
        public void
            FramingActive_FinalDisconnect_StopFailure_ServerRetryPersistsUntilDeferredTeardownSucceeds()
        {
            using (var context = new DriverTestContext())
            {
                Guid uniqueId =
                    Guid.NewGuid();

                context.Scope.SeedUniqueIds(
                    uniqueId);

                SetFramingActive(
                    context);

                var firstStopFailure =
                    new InvalidOperationException(
                        "scripted first final-disconnect STOP failure");

                context.Fake.EnqueueException(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion,
                    firstStopFailure);

                Exception firstActual =
                    Record.Exception(
                        () => context.Reflection
                            .InvokeFinalDisconnect(
                                uniqueId));

                Assert.Same(
                    firstStopFailure,
                    firstActual);

                Type hardwareType =
                    context.Reflection.DriverAssembly.GetType(
                        "ASCOM.MtsMTS3Telescope.Telescope.TelescopeHardware",
                        true);

                MethodInfo resolver =
                    hardwareType.GetMethod(
                        "TryResolveRetainedFramingFinalDisconnectSafetyStop",
                        BindingFlags.Static |
                        BindingFlags.NonPublic);

                Assert.NotNull(
                    resolver);

                var retryStopFailure =
                    new InvalidOperationException(
                        "scripted retained-authority STOP retry failure");

                context.Fake.EnqueueException(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion,
                    retryStopFailure);

                TargetInvocationException retryActual =
                    Assert.Throws<TargetInvocationException>(
                        () => resolver.Invoke(
                            null,
                            null));

                Assert.Same(
                    retryStopFailure,
                    retryActual.InnerException);

                // A failed server-owned retry must retain authority.
                Assert.Equal(
                    0,
                    context.Scope.UniqueIdCount);

                Assert.True(
                    context.Scope.ConnectedState);

                Assert.NotNull(
                    context.Scope.Protocol);

                Assert.True(
                    context.Fake.IsConnected);

                Assert.Equal(
                    0,
                    context.Fake.DisconnectCallCount);

                object retainedFramingState =
                    context.Scope.ReadHardwareField<object>(
                        TelescopeHardwareMembers.FramingHardwareState);

                Assert.Equal(
                    "Active",
                    retainedFramingState.ToString());

                // The next server-owned retry succeeds.
                context.Fake.EnqueueResult(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion);

                context.Fake.EnqueueResult(
                    TransportOperationKind.Disconnect,
                    null);

                bool resolved =
                    Assert.IsType<bool>(
                        resolver.Invoke(
                            null,
                            null));

                Assert.True(
                    resolved);

                Assert.Equal(
                    0,
                    context.Scope.UniqueIdCount);

                Assert.False(
                    context.Scope.ConnectedState);

                Assert.Null(
                    context.Scope.Protocol);

                Assert.False(
                    context.Fake.IsConnected);

                Assert.Equal(
                    1,
                    context.Fake.DisconnectCallCount);

                object completedFramingState =
                    context.Scope.ReadHardwareField<object>(
                        TelescopeHardwareMembers.FramingHardwareState);

                Assert.Equal(
                    "Idle",
                    completedFramingState.ToString());

                Assert.Equal(
                    5,
                    context.Fake.Operations.Count);

                Assert.Equal(
                    TransportOperationKind.Connect,
                    context.Fake.Operations[0].Kind);

                Assert.Equal(
                    TransportOperationKind.Send,
                    context.Fake.Operations[1].Kind);

                Assert.Equal(
                    Lx200Commands.StopAllMotion,
                    context.Fake.Operations[1].Command);

                Assert.Equal(
                    TransportOperationKind.Send,
                    context.Fake.Operations[2].Kind);

                Assert.Equal(
                    Lx200Commands.StopAllMotion,
                    context.Fake.Operations[2].Command);

                Assert.Equal(
                    TransportOperationKind.Send,
                    context.Fake.Operations[3].Kind);

                Assert.Equal(
                    Lx200Commands.StopAllMotion,
                    context.Fake.Operations[3].Command);

                Assert.Equal(
                    TransportOperationKind.Disconnect,
                    context.Fake.Operations[4].Kind);

                Assert.Null(
                    context.Fake.Operations[4].Command);

                Assert.Equal(
                    1,
                    context.Fake.DisconnectCallCount);

                int operationCountAfterResolution =
                    context.Fake.Operations.Count;

                int disconnectCountAfterResolution =
                    context.Fake.DisconnectCallCount;

                bool duplicateResolution =
                    Assert.IsType<bool>(
                        resolver.Invoke(
                            null,
                            null));

                Assert.False(
                    duplicateResolution);

                Assert.Equal(
                    operationCountAfterResolution,
                    context.Fake.Operations.Count);

                Assert.Equal(
                    disconnectCountAfterResolution,
                    context.Fake.DisconnectCallCount);
            }
        }
        private static void SetFramingActive(
            DriverTestContext context)
        {
            object active =
                context.Reflection.ReadPrivateEnumValue(
                    "FramingHardwareState",
                    "Active");

            context.Scope.WriteHardwareField(
                TelescopeHardwareMembers.FramingHardwareState,
                active);
        }

        private static int RequireMethodReferenceOffset(
            MethodInfo caller,
            int expectedOpCode,
            string declaringTypeName,
            string methodName)
        {
            MethodBody body =
                caller.GetMethodBody();

            Assert.NotNull(
                body);

            byte[] il =
                body.GetILAsByteArray();

            Assert.NotNull(
                il);

            int matchCount =
                0;

            int matchOffset =
                -1;

            for (int index = 0;
                 index + 4 < il.Length;
                 index++)
            {
                if (il[index] != expectedOpCode)
                {
                    continue;
                }

                int metadataToken =
                    BitConverter.ToInt32(
                        il,
                        index + 1);

                MethodBase referencedMethod;

                try
                {
                    referencedMethod =
                        caller.Module.ResolveMethod(
                            metadataToken);
                }
                catch
                {
                    continue;
                }

                if (referencedMethod == null)
                {
                    continue;
                }

                if (
                    string.Equals(
                        referencedMethod.DeclaringType?.FullName,
                        declaringTypeName,
                        StringComparison.Ordinal) &&
                    string.Equals(
                        referencedMethod.Name,
                        methodName,
                        StringComparison.Ordinal)
                )
                {
                    matchCount++;
                    matchOffset =
                        index;
                }
            }

            Assert.Equal(
                1,
                matchCount);

            return
                matchOffset;
        }
        private sealed class DriverTestContext : IDisposable
        {
            private readonly PropertyInfo serverLockCountProperty;
            private readonly MethodInfo decrementServerLock;
            private readonly FieldInfo serverTraceLoggerField;
            private readonly object? originalServerTraceLogger;
            private readonly int baselineServerLockCount;

            internal DriverTestContext()
            {
                Reflection =
                    DriverReflection.Load();

                Type serverType =
                    Reflection.DriverAssembly.GetType(
                        "ASCOM.LocalServer.Server",
                        true);

                serverLockCountProperty =
                    serverType.GetProperty(
                        "ServerLockCount",
                        BindingFlags.Static |
                        BindingFlags.Public);

                decrementServerLock =
                    serverType.GetMethod(
                        "DecrementServerLockLock",
                        BindingFlags.Static |
                        BindingFlags.Public);

                serverTraceLoggerField =
                    serverType.GetField(
                        "TL",
                        BindingFlags.Static |
                        BindingFlags.NonPublic);

                Assert.NotNull(
                    serverLockCountProperty);

                Assert.NotNull(
                    decrementServerLock);

                Assert.NotNull(
                    serverTraceLoggerField);

                originalServerTraceLogger =
                    serverTraceLoggerField.GetValue(
                        null);

                baselineServerLockCount =
                    Assert.IsType<int>(
                        serverLockCountProperty.GetValue(
                            null,
                            null));

                Scope =
                    TelescopeHardwareStateScope.Create(
                        Reflection);

                // Server.Main() normally creates Server.TL before any
                // lifetime-count API is used. Unit tests do not execute Main,
                // so temporarily provide the already-created hardware logger.
                // The logger remains owned by TelescopeHardware.
                object hardwareTraceLogger =
                    Scope.ReadHardwareField<object>(
                        TelescopeHardwareMembers.TraceLogger);

                serverTraceLoggerField.SetValue(
                    null,
                    hardwareTraceLogger);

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
            }

            internal DriverReflection Reflection { get; }

            internal TelescopeHardwareStateScope Scope { get; }

            internal ScriptedMountTransport Fake { get; }

            private Lx200Protocol Protocol { get; }

            public void Dispose()
            {
                try
                {
                    // Restore any lifetime hold while the temporary Server.TL
                    // is still valid. Do not let one failure-path test leak a
                    // server lock into another test process.
                    int currentServerLockCount =
                        Assert.IsType<int>(
                            serverLockCountProperty.GetValue(
                                null,
                                null));

                    while (currentServerLockCount >
                           baselineServerLockCount)
                    {
                        decrementServerLock.Invoke(
                            null,
                            null);

                        currentServerLockCount =
                            Assert.IsType<int>(
                                serverLockCountProperty.GetValue(
                                    null,
                                    null));
                    }
                }
                finally
                {
                    try
                    {
                        serverTraceLoggerField.SetValue(
                            null,
                            originalServerTraceLogger);
                    }
                    finally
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
    }
}
