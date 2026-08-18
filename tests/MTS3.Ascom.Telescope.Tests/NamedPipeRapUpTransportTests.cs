using System;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using MTS3.Core.RapUpProtocol;
using Xunit;
using Xunit.Sdk;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class NamedPipeRapUpTransportTests
    {
        private const string TransportTypeName =
            "ASCOM.LocalServer.Support.NamedPipeRapUpTransport";

        private const int ConnectTimeoutMilliseconds = 3000;
        private const int DeadlockGuardMilliseconds = 5000;

        private static readonly BindingFlags InstanceMemberFlags =
            BindingFlags.Instance |
            BindingFlags.Public |
            BindingFlags.NonPublic;

        [Fact]
        public async Task Start_RequestResponse_RoundTripsAndClosesConnection()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            string pipeName =
                CreatePipeName();

            int providerCallCount = 0;

            object transport =
                CreateTransport(
                    reflection,
                    pipeName,
                    () =>
                    {
                        Interlocked.Increment(
                            ref providerCallCount);

                        return CreateResponse(
                            "Issue-1");
                    });

            try
            {
                StartTransport(
                    transport);

                using (NamedPipeClientStream client =
                    CreateClient(pipeName))
                {
                    client.Connect(
                        ConnectTimeoutMilliseconds);

                    RapUpSnapshotResponseWireMessage response =
                        await SendRequestAndReadResponseAsync(
                            client);

                    RapUpIncidentWireRecord incident =
                        Assert.Single(
                            response.Incidents!);

                    Assert.Equal(
                        "Issue-1",
                        incident.IssueCode);

                    Assert.Equal(
                        1,
                        Volatile.Read(
                            ref providerCallCount));

                    int bytesRead =
                        await AwaitWithDeadlockGuard(
                            ReadOneByteAsync(
                                client));

                    Assert.Equal(
                        0,
                        bytesRead);
                }
            }
            finally
            {
                DisposeTransport(
                    transport);
            }
        }

        [Fact]
        public async Task SequentialConnections_UseFreshResponseEachTime()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            string pipeName =
                CreatePipeName();

            int providerCallCount = 0;

            object transport =
                CreateTransport(
                    reflection,
                    pipeName,
                    () =>
                    {
                        int call =
                            Interlocked.Increment(
                                ref providerCallCount);

                        return CreateResponse(
                            "Issue-" +
                            call.ToString(
                                CultureInfo.InvariantCulture));
                    });

            try
            {
                StartTransport(
                    transport);

                RapUpSnapshotResponseWireMessage first =
                    await RoundTripAsync(
                        pipeName);

                RapUpSnapshotResponseWireMessage second =
                    await RoundTripAsync(
                        pipeName);

                Assert.Equal(
                    "Issue-1",
                    Assert.Single(
                        first.Incidents!)
                        .IssueCode);

                Assert.Equal(
                    "Issue-2",
                    Assert.Single(
                        second.Incidents!)
                        .IssueCode);

                Assert.Equal(
                    2,
                    Volatile.Read(
                        ref providerCallCount));
            }
            finally
            {
                DisposeTransport(
                    transport);
            }
        }

        [Fact]
        public async Task MalformedRequest_ClosesOnlyThatRequestAndAllowsReconnect()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            string pipeName =
                CreatePipeName();

            int providerCallCount = 0;

            object transport =
                CreateTransport(
                    reflection,
                    pipeName,
                    () =>
                    {
                        Interlocked.Increment(
                            ref providerCallCount);

                        return CreateResponse(
                            "Recovered");
                    });

            try
            {
                StartTransport(
                    transport);

                using (NamedPipeClientStream client =
                    CreateClient(pipeName))
                {
                    client.Connect(
                        ConnectTimeoutMilliseconds);

                    byte[] invalidPayload =
                        Encoding.UTF8.GetBytes(
                            "{\"version\":1,\"kind\":\"wrongKind\"}");

                    byte[] invalidFrame =
                        RapUpWireCodec.FramePayload(
                            invalidPayload);

                    await client.WriteAsync(
                        invalidFrame,
                        0,
                        invalidFrame.Length,
                        CancellationToken.None);

                    await client.FlushAsync(
                        CancellationToken.None);

                    int bytesRead =
                        await AwaitWithDeadlockGuard(
                            ReadOneByteAsync(
                                client));

                    Assert.Equal(
                        0,
                        bytesRead);
                }

                Assert.Equal(
                    0,
                    Volatile.Read(
                        ref providerCallCount));

                RapUpSnapshotResponseWireMessage recovered =
                    await RoundTripAsync(
                        pipeName);

                Assert.Equal(
                    "Recovered",
                    Assert.Single(
                        recovered.Incidents!)
                        .IssueCode);

                Assert.Equal(
                    1,
                    Volatile.Read(
                        ref providerCallCount));
            }
            finally
            {
                DisposeTransport(
                    transport);
            }
        }

        [Fact]
        public async Task TruncatedRequest_ClosesOnlyThatRequestAndAllowsReconnect()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            string pipeName =
                CreatePipeName();

            int providerCallCount = 0;

            object transport =
                CreateTransport(
                    reflection,
                    pipeName,
                    () =>
                    {
                        Interlocked.Increment(
                            ref providerCallCount);

                        return CreateResponse(
                            "Recovered");
                    });

            try
            {
                StartTransport(
                    transport);

                using (NamedPipeClientStream client =
                    CreateClient(pipeName))
                {
                    client.Connect(
                        ConnectTimeoutMilliseconds);

                    byte[] truncatedFrame =
                    {
                        0,
                        0,
                        0,
                        10,
                        (byte)'{',
                        (byte)'}'
                    };

                    await client.WriteAsync(
                        truncatedFrame,
                        0,
                        truncatedFrame.Length,
                        CancellationToken.None);

                    await client.FlushAsync(
                        CancellationToken.None);
                }

                Assert.Equal(
                    0,
                    Volatile.Read(
                        ref providerCallCount));

                RapUpSnapshotResponseWireMessage recovered =
                    await RoundTripAsync(
                        pipeName);

                Assert.Equal(
                    "Recovered",
                    Assert.Single(
                        recovered.Incidents!)
                        .IssueCode);

                Assert.Equal(
                    1,
                    Volatile.Read(
                        ref providerCallCount));
            }
            finally
            {
                DisposeTransport(
                    transport);
            }
        }

        [Fact]
        public async Task ResponseProviderFailure_ClosesOnlyThatRequestAndAllowsReconnect()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            string pipeName =
                CreatePipeName();

            int providerCallCount = 0;

            object transport =
                CreateTransport(
                    reflection,
                    pipeName,
                    () =>
                    {
                        int call =
                            Interlocked.Increment(
                                ref providerCallCount);

                        if (call == 1)
                        {
                            throw new InvalidOperationException(
                                "Synthetic Rap-up provider failure.");
                        }

                        return CreateResponse(
                            "Recovered");
                    });

            try
            {
                StartTransport(
                    transport);

                using (NamedPipeClientStream client =
                    CreateClient(pipeName))
                {
                    client.Connect(
                        ConnectTimeoutMilliseconds);

                    await SendValidRequestAsync(
                        client);

                    int bytesRead =
                        await AwaitWithDeadlockGuard(
                            ReadOneByteAsync(
                                client));

                    Assert.Equal(
                        0,
                        bytesRead);
                }

                RapUpSnapshotResponseWireMessage recovered =
                    await RoundTripAsync(
                        pipeName);

                Assert.Equal(
                    "Recovered",
                    Assert.Single(
                        recovered.Incidents!)
                        .IssueCode);

                Assert.Equal(
                    2,
                    Volatile.Read(
                        ref providerCallCount));
            }
            finally
            {
                DisposeTransport(
                    transport);
            }
        }

        [Fact]
        public async Task Dispose_IsIdempotentNonBlockingAndRejectsRestart()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            object transport =
                CreateTransport(
                    reflection,
                    CreatePipeName(),
                    () => CreateResponse(
                        "Unused"));

            StartTransport(
                transport);

            Task disposeTask =
                Task.Run(
                    () =>
                        DisposeTransport(
                            transport));

            await AwaitWithDeadlockGuard(
                disposeTask);

            DisposeTransport(
                transport);

            Assert.Throws<ObjectDisposedException>(
                () =>
                    StartTransport(
                        transport));
        }

        [Fact]
        public void Constructor_HasNoHardwareOrAscomLifetimeDependency()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            Type transportType =
                RequireTransportType(
                    reflection);

            ConstructorInfo constructor =
                Assert.Single(
                    transportType.GetConstructors(
                        InstanceMemberFlags));

            ParameterInfo[] parameters =
                constructor.GetParameters();

            Assert.Equal(
                3,
                parameters.Length);

            Assert.Equal(
                typeof(string),
                parameters[0].ParameterType);

            Assert.Equal(
                typeof(Func<RapUpSnapshotResponseWireMessage>),
                parameters[1].ParameterType);

            Assert.Equal(
                typeof(Action<Exception>),
                parameters[2].ParameterType);
        }

        [Fact]
        public async Task UnexpectedListenerFailure_AllowsExplicitRestart()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            string pipeName =
                CreatePipeName();

            var reportedFailure =
                new TaskCompletionSource<Exception>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            object transport =
                CreateTransport(
                    reflection,
                    pipeName,
                    () => CreateResponse(
                        "Recovered"),
                    failure =>
                        reportedFailure.TrySetResult(
                            failure));

            try
            {
                StartTransport(
                    transport);

                FieldInfo listeningServerField =
                    transport.GetType().GetField(
                        "listeningServer",
                        BindingFlags.Instance |
                        BindingFlags.NonPublic) ??
                    throw new XunitException(
                        "Required listeningServer field was not found.");

                NamedPipeServerStream listeningServer =
                    Assert.IsType<NamedPipeServerStream>(
                        listeningServerField.GetValue(
                            transport));

                listeningServer.Dispose();

                await AwaitWithDeadlockGuard(
                    reportedFailure.Task);

                StartTransport(
                    transport);

                RapUpSnapshotResponseWireMessage response =
                    await RoundTripAsync(
                        pipeName);

                Assert.Equal(
                    "Recovered",
                    Assert.Single(
                        response.Incidents!)
                        .IssueCode);
            }
            finally
            {
                DisposeTransport(
                    transport);
            }
        }
        [Fact]
        public void PipeSecurity_AllowsCurrentUserAndDeniesNetworkSid()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            Type transportType =
                RequireTransportType(
                    reflection);

            MethodInfo method =
                transportType.GetMethod(
                    "CreatePipeSecurity",
                    BindingFlags.Static |
                    BindingFlags.NonPublic) ??
                throw new XunitException(
                    $"Required method '{TransportTypeName}.CreatePipeSecurity' was not found.");

            PipeSecurity security =
                Assert.IsType<PipeSecurity>(
                    InvokeUnwrapped(
                        method,
                        null,
                        Array.Empty<object>()));

            Assert.True(
                security.AreAccessRulesProtected);

            SecurityIdentifier currentUser;

            using (WindowsIdentity identity =
                WindowsIdentity.GetCurrent())
            {
                currentUser =
                    identity.User ??
                    throw new XunitException(
                        "Current Windows user SID was not available.");
            }

            var networkSid =
                new SecurityIdentifier(
                    WellKnownSidType.NetworkSid,
                    null);

            PipeAccessRule[] rules =
                security
                    .GetAccessRules(
                        true,
                        true,
                        typeof(SecurityIdentifier))
                    .Cast<PipeAccessRule>()
                    .ToArray();

            Assert.Contains(
                rules,
                rule =>
                    Equals(
                        rule.IdentityReference,
                        currentUser) &&
                    rule.AccessControlType ==
                        AccessControlType.Allow &&
                    (rule.PipeAccessRights &
                        PipeAccessRights.FullControl) ==
                        PipeAccessRights.FullControl);

            Assert.Contains(
                rules,
                rule =>
                    Equals(
                        rule.IdentityReference,
                        networkSid) &&
                    rule.AccessControlType ==
                        AccessControlType.Deny &&
                    (rule.PipeAccessRights &
                        PipeAccessRights.FullControl) ==
                        PipeAccessRights.FullControl);
        }

        private static object CreateTransport(
            DriverReflection reflection,
            string pipeName,
            Func<RapUpSnapshotResponseWireMessage>
                responseProvider,
            Action<Exception>? reportFailure = null)
        {
            Type transportType =
                RequireTransportType(
                    reflection);

            ConstructorInfo constructor =
                transportType.GetConstructor(
                    InstanceMemberFlags,
                    null,
                    new[]
                    {
                        typeof(string),
                        typeof(Func<RapUpSnapshotResponseWireMessage>),
                        typeof(Action<Exception>)
                    },
                    null) ??
                throw new XunitException(
                    $"Required constructor for '{TransportTypeName}' was not found.");

            return InvokeUnwrapped(
                constructor,
                new object?[]
                {
                    pipeName,
                    responseProvider,
                    reportFailure
                });
        }

        private static void StartTransport(
            object transport)
        {
            MethodInfo method =
                transport.GetType().GetMethod(
                    "Start",
                    BindingFlags.Instance |
                    BindingFlags.NonPublic) ??
                throw new XunitException(
                    $"Required method '{TransportTypeName}.Start' was not found.");

            InvokeUnwrapped(
                method,
                transport,
                Array.Empty<object>());
        }

        private static void DisposeTransport(
            object transport)
        {
            Assert.IsAssignableFrom<IDisposable>(
                transport)
                .Dispose();
        }

        private static Type RequireTransportType(
            DriverReflection reflection)
        {
            return reflection.DriverAssembly.GetType(
                       TransportTypeName,
                       throwOnError: false) ??
                   throw new XunitException(
                       $"Required type '{TransportTypeName}' was not found.");
        }

        private static async Task<RapUpSnapshotResponseWireMessage>
            RoundTripAsync(
                string pipeName)
        {
            using (NamedPipeClientStream client =
                CreateClient(pipeName))
            {
                client.Connect(
                    ConnectTimeoutMilliseconds);

                return await SendRequestAndReadResponseAsync(
                    client);
            }
        }

        private static async Task<RapUpSnapshotResponseWireMessage>
            SendRequestAndReadResponseAsync(
                NamedPipeClientStream client)
        {
            await SendValidRequestAsync(
                client);

            byte[] payload =
                await AwaitWithDeadlockGuard(
                    RapUpWireCodec.ReadPayloadFrameAsync(
                        client,
                        CancellationToken.None));

            return RapUpWireCodec.DeserializeSnapshotResponse(
                payload);
        }

        private static async Task SendValidRequestAsync(
            NamedPipeClientStream client)
        {
            var request =
                new RapUpSnapshotRequestWireMessage(
                    RapUpWireProtocol.ProtocolVersion,
                    RapUpWireProtocol.SnapshotRequestKind);

            byte[] payload =
                RapUpWireCodec.SerializeSnapshotRequest(
                    request);

            byte[] frame =
                RapUpWireCodec.FramePayload(
                    payload);

            await client.WriteAsync(
                frame,
                0,
                frame.Length,
                CancellationToken.None);

            await client.FlushAsync(
                CancellationToken.None);
        }

        private static Task<int> ReadOneByteAsync(
            NamedPipeClientStream client)
        {
            var buffer =
                new byte[1];

            return client.ReadAsync(
                buffer,
                0,
                buffer.Length,
                CancellationToken.None);
        }

        private static RapUpSnapshotResponseWireMessage
            CreateResponse(
                string issueCode)
        {
            var incident =
                new RapUpIncidentWireRecord(
                    DateTime.UtcNow
                        .ToString(
                            "O",
                            CultureInfo.InvariantCulture),
                    issueCode,
                    null,
                    null,
                    Array.Empty<RapUpEventContextWireRecord>(),
                    Array.Empty<RapUpEventContextWireRecord>());

            return new RapUpSnapshotResponseWireMessage(
                RapUpWireProtocol.ProtocolVersion,
                RapUpWireProtocol.SnapshotResponseKind,
                new[]
                {
                    incident
                });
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
                "MTS3-RapUp-Transport-Test-" +
                Guid.NewGuid().ToString("N");
        }

        private static async Task AwaitWithDeadlockGuard(
            Task task)
        {
            Task completed =
                await Task.WhenAny(
                    task,
                    Task.Delay(
                        DeadlockGuardMilliseconds));

            if (!ReferenceEquals(
                    completed,
                    task))
            {
                throw new XunitException(
                    "The asynchronous operation did not complete before the deadlock guard expired.");
            }

            await task;
        }

        private static async Task<T> AwaitWithDeadlockGuard<T>(
            Task<T> task)
        {
            Task completed =
                await Task.WhenAny(
                    task,
                    Task.Delay(
                        DeadlockGuardMilliseconds));

            if (!ReferenceEquals(
                    completed,
                    task))
            {
                throw new XunitException(
                    "The asynchronous operation did not complete before the deadlock guard expired.");
            }

            return await task;
        }

        private static object InvokeUnwrapped(
            ConstructorInfo constructor,
            object?[] arguments)
        {
            try
            {
                return constructor.Invoke(
                    arguments);
            }
            catch (TargetInvocationException ex)
                when (ex.InnerException != null)
            {
                System.Runtime.ExceptionServices
                    .ExceptionDispatchInfo
                    .Capture(ex.InnerException)
                    .Throw();

                throw;
            }
        }

        private static object? InvokeUnwrapped(
            MethodInfo method,
            object? instance,
            object?[] arguments)
        {
            try
            {
                return method.Invoke(
                    instance,
                    arguments);
            }
            catch (TargetInvocationException ex)
                when (ex.InnerException != null)
            {
                System.Runtime.ExceptionServices
                    .ExceptionDispatchInfo
                    .Capture(ex.InnerException)
                    .Throw();

                throw;
            }
        }
    }
}