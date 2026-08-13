using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class NamedPipeStatusTransportTests
    {
        private const int DeadlockGuardMilliseconds = 10000;
        private const int ConnectTimeoutMilliseconds = 5000;

        [Fact]
        public async Task Start_ConnectAndSendStatus_RoundTripsWithoutChangingObjectCount()
        {
            DriverReflection reflection = DriverReflection.Load();
            string pipeName = CreatePipeName();
            int objectCountBefore = reflection.ReadServerObjectCount();
            var connected = CreateSignal<bool>();

            object transport =
                reflection.CreateNamedPipeStatusTransport(
                    pipeName,
                    () => connected.TrySetResult(true));

            try
            {
                reflection.StartNamedPipeStatusTransport(transport);

                using (NamedPipeClientStream client =
                    CreateClient(pipeName))
                {
                    client.Connect(ConnectTimeoutMilliseconds);

                    await AwaitWithDeadlockGuard(
                        connected.Task);

                    object snapshot =
                        reflection.CreateStatusSnapshot(
                            new DateTime(
                                2026,
                                8,
                                13,
                                1,
                                2,
                                3,
                                DateTimeKind.Utc),
                            2,
                            "COM17",
                            true,
                            "Moving",
                            "SecondaryPositive");

                    Task<object> readTask =
                        reflection.ReadStatusWireFrameAsync(
                            client,
                            CancellationToken.None);

                    await AwaitWithDeadlockGuard(
                        reflection.SendNamedPipeStatusAsync(
                            transport,
                            snapshot));

                    object message =
                        await AwaitWithDeadlockGuard(readTask);

                    Assert.Equal(
                        1,
                        reflection.ReadStatusWireMessageProperty<int>(
                            message,
                            "Version"));

                    Assert.Equal(
                        "status",
                        reflection.ReadStatusWireMessageProperty<string>(
                            message,
                            "Kind"));

                    Assert.Equal(
                        2,
                        reflection.ReadStatusWireMessageProperty<int>(
                            message,
                            "ConnectedAscomClientCount"));

                    Assert.Equal(
                        "COM17",
                        reflection.ReadStatusWireMessageProperty<string>(
                            message,
                            "ConfiguredComPort"));

                    Assert.True(
                        reflection.ReadStatusWireMessageProperty<bool>(
                            message,
                            "CachedHardwareConnected"));

                    Assert.Equal(
                        "moving",
                        reflection.ReadStatusWireMessageProperty<string>(
                            message,
                            "GotoState"));

                    Assert.Equal(
                        "secondaryPositive",
                        reflection.ReadStatusWireMessageProperty<string>(
                            message,
                            "MoveAxisState"));

                    Assert.True(
                        reflection.ReadStatusWireMessageProperty<bool>(
                            message,
                            "IsCachedMotionActive"));
                }

                Assert.Equal(
                    objectCountBefore,
                    reflection.ReadServerObjectCount());
            }
            finally
            {
                reflection.DisposeNamedPipeStatusTransport(
                    transport);
            }
        }

        [Fact]
        public async Task SendStatusAsync_WithNoCenterConnected_IsImmediateNoOp()
        {
            DriverReflection reflection = DriverReflection.Load();
            string pipeName = CreatePipeName();
            int objectCountBefore = reflection.ReadServerObjectCount();

            object transport =
                reflection.CreateNamedPipeStatusTransport(
                    pipeName);

            try
            {
                reflection.StartNamedPipeStatusTransport(
                    transport);

                object snapshot =
                    reflection.CreateStatusSnapshot(10);

                await AwaitWithDeadlockGuard(
                    reflection.SendNamedPipeStatusAsync(
                        transport,
                        snapshot));

                Assert.Equal(
                    objectCountBefore,
                    reflection.ReadServerObjectCount());
            }
            finally
            {
                reflection.DisposeNamedPipeStatusTransport(
                    transport);
            }
        }

        [Fact]
        public async Task ClientDisconnect_AllowsFreshReconnectAndLaterStatus()
        {
            DriverReflection reflection = DriverReflection.Load();
            string pipeName = CreatePipeName();

            var firstConnected = CreateSignal<bool>();
            var secondConnected = CreateSignal<bool>();

            int connectionCount = 0;

            object transport =
                reflection.CreateNamedPipeStatusTransport(
                    pipeName,
                    () =>
                    {
                        int count =
                            Interlocked.Increment(
                                ref connectionCount);

                        if (count == 1)
                        {
                            firstConnected.TrySetResult(true);
                        }
                        else if (count == 2)
                        {
                            secondConnected.TrySetResult(true);
                        }
                    });

            try
            {
                reflection.StartNamedPipeStatusTransport(
                    transport);

                using (NamedPipeClientStream first =
                    CreateClient(pipeName))
                {
                    first.Connect(
                        ConnectTimeoutMilliseconds);

                    await AwaitWithDeadlockGuard(
                        firstConnected.Task);
                }

                using (NamedPipeClientStream second =
                    CreateClient(pipeName))
                {
                    second.Connect(
                        ConnectTimeoutMilliseconds);

                    await AwaitWithDeadlockGuard(
                        secondConnected.Task);

                    object snapshot =
                        reflection.CreateStatusSnapshot(22);

                    Task<object> readTask =
                        reflection.ReadStatusWireFrameAsync(
                            second,
                            CancellationToken.None);

                    await AwaitWithDeadlockGuard(
                        reflection.SendNamedPipeStatusAsync(
                            transport,
                            snapshot));

                    object message =
                        await AwaitWithDeadlockGuard(
                            readTask);

                    Assert.Equal(
                        22,
                        reflection.ReadStatusWireMessageProperty<int>(
                            message,
                            "ConnectedAscomClientCount"));
                }
            }
            finally
            {
                reflection.DisposeNamedPipeStatusTransport(
                    transport);
            }
        }

        [Fact]
        public async Task UnexpectedInboundByte_IsViolationAndConnectionRecovers()
        {
            DriverReflection reflection = DriverReflection.Load();
            string pipeName = CreatePipeName();

            var firstConnected = CreateSignal<bool>();
            var secondConnected = CreateSignal<bool>();
            var reportedFailure = CreateSignal<Exception>();

            int connectionCount = 0;

            object transport =
                reflection.CreateNamedPipeStatusTransport(
                    pipeName,
                    () =>
                    {
                        int count =
                            Interlocked.Increment(
                                ref connectionCount);

                        if (count == 1)
                        {
                            firstConnected.TrySetResult(true);
                        }
                        else if (count == 2)
                        {
                            secondConnected.TrySetResult(true);
                        }
                    },
                    failure =>
                        reportedFailure.TrySetResult(failure));

            try
            {
                reflection.StartNamedPipeStatusTransport(
                    transport);

                using (NamedPipeClientStream first =
                    CreateClient(pipeName))
                {
                    first.Connect(
                        ConnectTimeoutMilliseconds);

                    await AwaitWithDeadlockGuard(
                        firstConnected.Task);

                    await AwaitWithDeadlockGuard(
                        first.WriteAsync(
                            new byte[] { 0x7F },
                            0,
                            1));

                    Exception failure =
                        await AwaitWithDeadlockGuard(
                            reportedFailure.Task);

                    Assert.IsType<InvalidDataException>(
                        failure);
                }

                using (NamedPipeClientStream second =
                    CreateClient(pipeName))
                {
                    second.Connect(
                        ConnectTimeoutMilliseconds);

                    await AwaitWithDeadlockGuard(
                        secondConnected.Task);

                    object snapshot =
                        reflection.CreateStatusSnapshot(33);

                    Task<object> readTask =
                        reflection.ReadStatusWireFrameAsync(
                            second,
                            CancellationToken.None);

                    await AwaitWithDeadlockGuard(
                        reflection.SendNamedPipeStatusAsync(
                            transport,
                            snapshot));

                    object message =
                        await AwaitWithDeadlockGuard(
                            readTask);

                    Assert.Equal(
                        33,
                        reflection.ReadStatusWireMessageProperty<int>(
                            message,
                            "ConnectedAscomClientCount"));
                }
            }
            finally
            {
                reflection.DisposeNamedPipeStatusTransport(
                    transport);
            }
        }

        [Fact]
        public async Task Dispose_IsIdempotentNonBlockingAndRejectsRestart()
        {
            DriverReflection reflection = DriverReflection.Load();
            string pipeName = CreatePipeName();
            int objectCountBefore = reflection.ReadServerObjectCount();

            object transport =
                reflection.CreateNamedPipeStatusTransport(
                    pipeName);

            reflection.StartNamedPipeStatusTransport(
                transport);

            Task disposeTask = Task.Run(
                () =>
                    reflection.DisposeNamedPipeStatusTransport(
                        transport));

            await AwaitWithDeadlockGuard(disposeTask);

            reflection.DisposeNamedPipeStatusTransport(
                transport);

            Assert.Throws<ObjectDisposedException>(
                () =>
                    reflection.StartNamedPipeStatusTransport(
                        transport));

            Assert.Equal(
                objectCountBefore,
                reflection.ReadServerObjectCount());
        }

        [Fact]
        public void Transport_HasNoHardwareOrAscomLifetimeDependency()
        {
            DriverReflection reflection = DriverReflection.Load();
            Type transportType =
                reflection.NamedPipeStatusTransportType;

            Assert.False(transportType.IsPublic);
            Assert.True(transportType.IsSealed);
            Assert.Equal(
                typeof(object),
                transportType.BaseType);

            Assert.Equal(
                new[] { typeof(IDisposable) },
                transportType.GetInterfaces());

            FieldInfo[] fields =
                transportType.GetFields(
                    BindingFlags.Instance |
                    BindingFlags.NonPublic);

            Assert.DoesNotContain(
                fields.SelectMany(
                    field => RelatedTypes(field.FieldType)),
                type => IsForbiddenDependency(type));

            Assert.DoesNotContain(
                fields,
                field =>
                    field.FieldType != typeof(string) &&
                    typeof(System.Collections.IEnumerable)
                        .IsAssignableFrom(field.FieldType));

            int objectCountBefore =
                reflection.ReadServerObjectCount();

            object transport =
                reflection.CreateNamedPipeStatusTransport(
                    CreatePipeName());

            try
            {
                Assert.Equal(
                    objectCountBefore,
                    reflection.ReadServerObjectCount());
            }
            finally
            {
                reflection.DisposeNamedPipeStatusTransport(
                    transport);
            }

            Assert.Equal(
                objectCountBefore,
                reflection.ReadServerObjectCount());
        }

        [Fact]
        public async Task SecondClient_CannotConnectWhileFirstClientIsActive()
        {
            DriverReflection reflection = DriverReflection.Load();
            string pipeName = CreatePipeName();
            var firstConnected = CreateSignal<bool>();

            object transport =
                reflection.CreateNamedPipeStatusTransport(
                    pipeName,
                    () => firstConnected.TrySetResult(true));

            try
            {
                reflection.StartNamedPipeStatusTransport(
                    transport);

                using (NamedPipeClientStream first =
                    CreateClient(pipeName))
                {
                    first.Connect(
                        ConnectTimeoutMilliseconds);

                    await AwaitWithDeadlockGuard(
                        firstConnected.Task);

                    using (NamedPipeClientStream second =
                        CreateClient(pipeName))
                    {
                        Assert.Throws<IOException>(
                            () => second.Connect(250));
                    }

                    object snapshot =
                        reflection.CreateStatusSnapshot(41);

                    Task<object> readTask =
                        reflection.ReadStatusWireFrameAsync(
                            first,
                            CancellationToken.None);

                    await AwaitWithDeadlockGuard(
                        reflection.SendNamedPipeStatusAsync(
                            transport,
                            snapshot));

                    object message =
                        await AwaitWithDeadlockGuard(
                            readTask);

                    Assert.Equal(
                        41,
                        reflection.ReadStatusWireMessageProperty<int>(
                            message,
                            "ConnectedAscomClientCount"));
                }
            }
            finally
            {
                reflection.DisposeNamedPipeStatusTransport(
                    transport);
            }
        }

        [Fact]
        public void PipeSecurity_AllowsCurrentUserAndDeniesNetworkSid()
        {
            DriverReflection reflection = DriverReflection.Load();

            MethodInfo createSecurity =
                Assert.IsAssignableFrom<MethodInfo>(
                    reflection.NamedPipeStatusTransportType.GetMethod(
                        "CreatePipeSecurity",
                        BindingFlags.Static |
                        BindingFlags.NonPublic));

            PipeSecurity security =
                Assert.IsType<PipeSecurity>(
                    createSecurity.Invoke(
                        null,
                        null));

            SecurityIdentifier currentUser;

            using (WindowsIdentity identity =
                WindowsIdentity.GetCurrent())
            {
                currentUser = identity.User;
            }

            if (currentUser == null)
            {
                throw new InvalidOperationException(
                    "Current Windows user SID was unavailable.");
            }

            var networkSid =
                new SecurityIdentifier(
                    WellKnownSidType.NetworkSid,
                    null);

            PipeAccessRule[] rules =
                security
                    .GetAccessRules(
                        true,
                        false,
                        typeof(SecurityIdentifier))
                    .Cast<PipeAccessRule>()
                    .ToArray();

            Assert.True(
                security.AreAccessRulesProtected);

            Assert.Contains(
                rules,
                rule =>
                    rule.AccessControlType ==
                        AccessControlType.Allow &&
                    rule.IdentityReference.Equals(
                        currentUser) &&
                    (rule.PipeAccessRights &
                        PipeAccessRights.FullControl) ==
                        PipeAccessRights.FullControl);

            Assert.Contains(
                rules,
                rule =>
                    rule.AccessControlType ==
                        AccessControlType.Deny &&
                    rule.IdentityReference.Equals(
                        networkSid) &&
                    (rule.PipeAccessRights &
                        PipeAccessRights.FullControl) ==
                        PipeAccessRights.FullControl);
        }

        [Fact]
        public async Task WriteFailure_DetachesFailedPipeAndAllowsReconnect()
        {
            DriverReflection reflection = DriverReflection.Load();
            string pipeName = CreatePipeName();

            var firstConnected = CreateSignal<bool>();
            var secondConnected = CreateSignal<bool>();

            int connectionCount = 0;

            object transport =
                reflection.CreateNamedPipeStatusTransport(
                    pipeName,
                    () =>
                    {
                        int count =
                            Interlocked.Increment(
                                ref connectionCount);

                        if (count == 1)
                        {
                            firstConnected.TrySetResult(true);
                        }
                        else if (count == 2)
                        {
                            secondConnected.TrySetResult(true);
                        }
                    });

            try
            {
                reflection.StartNamedPipeStatusTransport(
                    transport);

                using (NamedPipeClientStream first =
                    CreateClient(pipeName))
                {
                    first.Connect(
                        ConnectTimeoutMilliseconds);

                    await AwaitWithDeadlockGuard(
                        firstConnected.Task);

                    Type transportType =
                        reflection.NamedPipeStatusTransportType;

                    FieldInfo syncRootField =
                        Assert.IsAssignableFrom<FieldInfo>(
                            transportType.GetField(
                                "syncRoot",
                                BindingFlags.Instance |
                                BindingFlags.NonPublic));

                    FieldInfo connectedServerField =
                        Assert.IsAssignableFrom<FieldInfo>(
                            transportType.GetField(
                                "connectedServer",
                                BindingFlags.Instance |
                                BindingFlags.NonPublic));

                    object syncRoot =
                        Assert.IsType<object>(
                            syncRootField.GetValue(
                                transport));

                    NamedPipeServerStream server =
                        Assert.IsType<NamedPipeServerStream>(
                            connectedServerField.GetValue(
                                transport));

                    Task failedSend;

                    lock (syncRoot)
                    {
                        server.Dispose();

                        failedSend =
                            reflection.SendNamedPipeStatusAsync(
                                transport,
                                reflection.CreateStatusSnapshot(51));
                    }

                    await Assert.ThrowsAnyAsync<Exception>(
                        async () =>
                            await failedSend.ConfigureAwait(false));
                }

                using (NamedPipeClientStream second =
                    CreateClient(pipeName))
                {
                    second.Connect(
                        ConnectTimeoutMilliseconds);

                    await AwaitWithDeadlockGuard(
                        secondConnected.Task);

                    object snapshot =
                        reflection.CreateStatusSnapshot(52);

                    Task<object> readTask =
                        reflection.ReadStatusWireFrameAsync(
                            second,
                            CancellationToken.None);

                    await AwaitWithDeadlockGuard(
                        reflection.SendNamedPipeStatusAsync(
                            transport,
                            snapshot));

                    object message =
                        await AwaitWithDeadlockGuard(
                            readTask);

                    Assert.Equal(
                        52,
                        reflection.ReadStatusWireMessageProperty<int>(
                            message,
                            "ConnectedAscomClientCount"));
                }
            }
            finally
            {
                reflection.DisposeNamedPipeStatusTransport(
                    transport);
            }
        }
        [Fact]
        public async Task UnexpectedListenerFailure_AllowsExplicitRestart()
        {
            DriverReflection reflection = DriverReflection.Load();
            string pipeName = CreatePipeName();

            var reportedFailure = CreateSignal<Exception>();
            var connected = CreateSignal<bool>();

            object transport =
                reflection.CreateNamedPipeStatusTransport(
                    pipeName,
                    () => connected.TrySetResult(true),
                    failure =>
                        reportedFailure.TrySetResult(failure));

            try
            {
                reflection.StartNamedPipeStatusTransport(
                    transport);

                FieldInfo listeningServerField =
                    Assert.IsAssignableFrom<FieldInfo>(
                        reflection.NamedPipeStatusTransportType.GetField(
                            "listeningServer",
                            BindingFlags.Instance |
                            BindingFlags.NonPublic));

                NamedPipeServerStream listeningServer =
                    Assert.IsType<NamedPipeServerStream>(
                        listeningServerField.GetValue(
                            transport));

                listeningServer.Dispose();

                await AwaitWithDeadlockGuard(
                    reportedFailure.Task);

                reflection.StartNamedPipeStatusTransport(
                    transport);

                using (NamedPipeClientStream client =
                    CreateClient(pipeName))
                {
                    client.Connect(
                        ConnectTimeoutMilliseconds);

                    await AwaitWithDeadlockGuard(
                        connected.Task);

                    object snapshot =
                        reflection.CreateStatusSnapshot(61);

                    Task<object> readTask =
                        reflection.ReadStatusWireFrameAsync(
                            client,
                            CancellationToken.None);

                    await AwaitWithDeadlockGuard(
                        reflection.SendNamedPipeStatusAsync(
                            transport,
                            snapshot));

                    object message =
                        await AwaitWithDeadlockGuard(
                            readTask);

                    Assert.Equal(
                        61,
                        reflection.ReadStatusWireMessageProperty<int>(
                            message,
                            "ConnectedAscomClientCount"));
                }
            }
            finally
            {
                reflection.DisposeNamedPipeStatusTransport(
                    transport);
            }
        }

        [Fact]
        public async Task ReplacementListenerCreationFailure_AllowsExplicitRestart()
        {
            DriverReflection reflection = DriverReflection.Load();
            string pipeName = CreatePipeName();

            var firstConnected = CreateSignal<bool>();
            var secondConnected = CreateSignal<bool>();
            var reportedFailure = CreateSignal<Exception>();

            int connectionCount = 0;

            object transport =
                reflection.CreateNamedPipeStatusTransport(
                    pipeName,
                    () =>
                    {
                        int count =
                            Interlocked.Increment(
                                ref connectionCount);

                        if (count == 1)
                        {
                            firstConnected.TrySetResult(true);
                        }
                        else if (count == 2)
                        {
                            secondConnected.TrySetResult(true);
                        }
                    },
                    failure =>
                        reportedFailure.TrySetResult(failure));

            FieldInfo pipeNameField =
                Assert.IsAssignableFrom<FieldInfo>(
                    reflection.NamedPipeStatusTransportType.GetField(
                        "pipeName",
                        BindingFlags.Instance |
                        BindingFlags.NonPublic));

            try
            {
                reflection.StartNamedPipeStatusTransport(
                    transport);

                using (NamedPipeClientStream first =
                    CreateClient(pipeName))
                {
                    first.Connect(
                        ConnectTimeoutMilliseconds);

                    await AwaitWithDeadlockGuard(
                        firstConnected.Task);

                    pipeNameField.SetValue(
                        transport,
                        string.Empty);
                }

                await AwaitWithDeadlockGuard(
                    reportedFailure.Task);

                pipeNameField.SetValue(
                    transport,
                    pipeName);

                reflection.StartNamedPipeStatusTransport(
                    transport);

                using (NamedPipeClientStream second =
                    CreateClient(pipeName))
                {
                    second.Connect(
                        ConnectTimeoutMilliseconds);

                    await AwaitWithDeadlockGuard(
                        secondConnected.Task);

                    object snapshot =
                        reflection.CreateStatusSnapshot(62);

                    Task<object> readTask =
                        reflection.ReadStatusWireFrameAsync(
                            second,
                            CancellationToken.None);

                    await AwaitWithDeadlockGuard(
                        reflection.SendNamedPipeStatusAsync(
                            transport,
                            snapshot));

                    object message =
                        await AwaitWithDeadlockGuard(
                            readTask);

                    Assert.Equal(
                        62,
                        reflection.ReadStatusWireMessageProperty<int>(
                            message,
                            "ConnectedAscomClientCount"));
                }
            }
            finally
            {
                reflection.DisposeNamedPipeStatusTransport(
                    transport);
            }
        }
        private static NamedPipeClientStream CreateClient(
            string pipeName)
        {
            return new NamedPipeClientStream(
                ".",
                pipeName,
                PipeDirection.InOut,
                PipeOptions.Asynchronous);
        }

        private static string CreatePipeName()
        {
            return
                "MTS3_ASCOM_CENTER_TEST_" +
                Guid.NewGuid().ToString("N");
        }

        private static TaskCompletionSource<T> CreateSignal<T>()
        {
            return new TaskCompletionSource<T>(
                TaskCreationOptions.RunContinuationsAsynchronously);
        }

        private static async Task AwaitWithDeadlockGuard(
            Task task)
        {
            Task completed =
                await Task.WhenAny(
                        task,
                        Task.Delay(
                            DeadlockGuardMilliseconds))
                    .ConfigureAwait(false);

            Assert.Same(
                task,
                completed);

            await task.ConfigureAwait(false);
        }

        private static async Task<T> AwaitWithDeadlockGuard<T>(
            Task<T> task)
        {
            Task completed =
                await Task.WhenAny(
                        task,
                        Task.Delay(
                            DeadlockGuardMilliseconds))
                    .ConfigureAwait(false);

            Assert.Same(
                task,
                completed);

            return await task.ConfigureAwait(false);
        }

        private static IEnumerable<Type> RelatedTypes(
            Type type)
        {
            yield return type;

            if (type.IsGenericType)
            {
                foreach (Type argument in
                    type.GetGenericArguments())
                {
                    yield return argument;
                }
            }
        }

        private static bool IsForbiddenDependency(
            Type type)
        {
            string name =
                type.FullName ??
                type.Name;

            return
                name.IndexOf(
                    "TelescopeHardware",
                    StringComparison.Ordinal) >= 0 ||
                name.IndexOf(
                    "SupportStateProvider",
                    StringComparison.Ordinal) >= 0 ||
                name.IndexOf(
                    "Lx200Protocol",
                    StringComparison.Ordinal) >= 0 ||
                name.IndexOf(
                    "SerialTransport",
                    StringComparison.Ordinal) >= 0 ||
                name.IndexOf(
                    "ASCOM.DeviceInterface",
                    StringComparison.Ordinal) >= 0;
        }
    }
}