using System;
using System.Diagnostics;
using System.IO.Pipes;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using MTS3.Core.RapUpProtocol;
using Xunit;
using Xunit.Sdk;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class SupportBridgeRapUpIntegrationTests
    {
        private const string SupportBridgeTypeName =
            "ASCOM.LocalServer.Support.SupportBridge";

        private const string RapUpTransportTypeName =
            "ASCOM.LocalServer.Support.NamedPipeRapUpTransport";

        private const int ConnectTimeoutMilliseconds = 3000;
        private const int ReadTimeoutMilliseconds = 5000;

        [Fact]
        public void DefaultRapUpPipeName_UsesCurrentWindowsSession()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            Type bridgeType =
                RequireSupportBridgeType(
                    reflection);

            MethodInfo method =
                bridgeType.GetMethod(
                    "CreateDefaultRapUpPipeName",
                    BindingFlags.Static |
                    BindingFlags.NonPublic) ??
                throw new XunitException(
                    "Required CreateDefaultRapUpPipeName method was not found.");

            string actual =
                Assert.IsType<string>(
                    method.Invoke(
                        null,
                        null));

            int sessionId;

            using (Process currentProcess =
                Process.GetCurrentProcess())
            {
                sessionId =
                    currentProcess.SessionId;
            }

            Assert.Equal(
                RapUpWireProtocol.CreateRapUpPipeName(
                    sessionId),
                actual);
        }

        [Fact]
        public async Task RapUpRequest_UsesFreshCurrentIncidentHistoryAndDisposeOwnsTransport()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            string statusPipeName =
                CreatePipeName(
                    "Status");

            string rapUpPipeName =
                CreatePipeName(
                    "RapUp");

            object bridge =
                CreateSupportBridge(
                    reflection,
                    statusPipeName,
                    rapUpPipeName);

            object rapUpTransport =
                GetInstanceField(
                    reflection,
                    "rapUpTransport")
                    .GetValue(bridge) ??
                throw new XunitException(
                    "SupportBridge rapUpTransport was null.");

            try
            {
                RaiseIncidentOccurred(
                    reflection,
                    "GotoStartFailedOrUncertain",
                    "SafetyStopCommandSent");

                RapUpSnapshotResponseWireMessage first =
                    await RequestRapUpAsync(
                        rapUpPipeName);

                Assert.NotNull(
                    first.Incidents);

                Assert.Single(
                    first.Incidents!);

                Assert.Equal(
                    "GotoStartFailedOrUncertain",
                    first.Incidents![0].IssueCode);

                RaiseIncidentOccurred(
                    reflection,
                    "MoveAxisStartFailedOrUncertain",
                    "SafetyStopCommandFailed");

                RapUpSnapshotResponseWireMessage second =
                    await RequestRapUpAsync(
                        rapUpPipeName);

                Assert.NotNull(
                    second.Incidents);

                Assert.Equal(
                    2,
                    second.Incidents!.Length);

                Assert.Equal(
                    "GotoStartFailedOrUncertain",
                    second.Incidents[0].IssueCode);

                Assert.Equal(
                    "MoveAxisStartFailedOrUncertain",
                    second.Incidents[1].IssueCode);

                DisposeSupportBridge(
                    bridge);

                AssertTransportDisposed(
                    rapUpTransport);
            }
            finally
            {
                DisposeSupportBridge(
                    bridge);
            }
        }

        [Fact]
        public void RapUpStartupFailure_DoesNotDisableStatusOrDiagnosticHistory()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            string statusPipeName =
                CreatePipeName(
                    "Status");

            string rapUpPipeName =
                CreatePipeName(
                    "RapUp");

            using (var blocker =
                new NamedPipeServerStream(
                    rapUpPipeName,
                    PipeDirection.InOut,
                    1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous))
            {
                object bridge =
                    CreateSupportBridge(
                        reflection,
                        statusPipeName,
                        rapUpPipeName);

                try
                {
                    Assert.NotNull(
                        GetInstanceField(
                            reflection,
                            "statusTransport")
                            .GetValue(bridge));

                    Assert.Null(
                        GetInstanceField(
                            reflection,
                            "rapUpTransport")
                            .GetValue(bridge));

                    using (var statusClient =
                        CreateClient(
                            statusPipeName))
                    {
                        statusClient.Connect(
                            ConnectTimeoutMilliseconds);

                        Assert.True(
                            statusClient.IsConnected);
                    }

                    object history =
                        GetInstanceField(
                            reflection,
                            "eventHistory")
                            .GetValue(bridge) ??
                        throw new XunitException(
                            "SupportBridge eventHistory was null.");

                    RaiseIncidentOccurred(
                        reflection,
                        "MoveAxisStartFailedOrUncertain",
                        "SafetyStopCommandSent");

                    Array records =
                        SnapshotEventHistory(
                            history);

                    Assert.Single(
                        records.Cast<object>());
                }
                finally
                {
                    DisposeSupportBridge(
                        bridge);
                }
            }
        }

        private static Type RequireSupportBridgeType(
            DriverReflection reflection)
        {
            Type type =
                reflection.DriverAssembly.GetType(
                    SupportBridgeTypeName,
                    false);

            if (type == null)
            {
                throw new XunitException(
                    "Required SupportBridge type was not found.");
            }

            return type;
        }

        private static object CreateSupportBridge(
            DriverReflection reflection,
            string statusPipeName,
            string rapUpPipeName)
        {
            Type bridgeType =
                RequireSupportBridgeType(
                    reflection);

            ConstructorInfo constructor =
                bridgeType.GetConstructor(
                    BindingFlags.Instance |
                    BindingFlags.NonPublic,
                    null,
                    new[]
                    {
                        typeof(string),
                        typeof(string)
                    },
                    null);

            if (constructor == null)
            {
                throw new XunitException(
                    "Required SupportBridge(string, string) constructor was not found.");
            }

            return constructor.Invoke(
                new object[]
                {
                    statusPipeName,
                    rapUpPipeName
                });
        }

        private static FieldInfo GetInstanceField(
            DriverReflection reflection,
            string fieldName)
        {
            Type bridgeType =
                RequireSupportBridgeType(
                    reflection);

            FieldInfo field =
                bridgeType.GetField(
                    fieldName,
                    BindingFlags.Instance |
                    BindingFlags.NonPublic);

            if (field == null)
            {
                throw new XunitException(
                    "Required SupportBridge field '" +
                    fieldName +
                    "' was not found.");
            }

            return field;
        }

        private static void RaiseIncidentOccurred(
            DriverReflection reflection,
            string code,
            string detail)
        {
            Type eventType =
                reflection.DriverAssembly.GetType(
                    "ASCOM.LocalServer.Support.HardwareSupportDiagnosticEvents",
                    true);

            MethodInfo raise =
                eventType.GetMethod(
                    "RaiseIncidentOccurred",
                    BindingFlags.Static |
                    BindingFlags.NonPublic);

            if (raise == null)
            {
                throw new XunitException(
                    "Required RaiseIncidentOccurred method was not found.");
            }

            raise.Invoke(
                null,
                new object[]
                {
                    code,
                    detail
                });
        }

        private static Array SnapshotEventHistory(
            object history)
        {
            MethodInfo method =
                history.GetType().GetMethod(
                    "Snapshot",
                    BindingFlags.Instance |
                    BindingFlags.NonPublic);

            if (method == null)
            {
                throw new XunitException(
                    "Required SupportEventHistory.Snapshot method was not found.");
            }

            return Assert.IsAssignableFrom<Array>(
                method.Invoke(
                    history,
                    null));
        }

        private static async Task<RapUpSnapshotResponseWireMessage>
            RequestRapUpAsync(
                string pipeName)
        {
            using (NamedPipeClientStream client =
                CreateClient(
                    pipeName))
            {
                client.Connect(
                    ConnectTimeoutMilliseconds);

                var request =
                    new RapUpSnapshotRequestWireMessage(
                        RapUpWireProtocol.ProtocolVersion,
                        RapUpWireProtocol.SnapshotRequestKind);

                byte[] requestPayload =
                    RapUpWireCodec.SerializeSnapshotRequest(
                        request);

                byte[] requestFrame =
                    RapUpWireCodec.FramePayload(
                        requestPayload);

                using (var cancellation =
                    new CancellationTokenSource(
                        ReadTimeoutMilliseconds))
                {
                    await client
                        .WriteAsync(
                            requestFrame,
                            0,
                            requestFrame.Length,
                            cancellation.Token)
                        .ConfigureAwait(false);

                    await client
                        .FlushAsync(
                            cancellation.Token)
                        .ConfigureAwait(false);

                    byte[] responsePayload =
                        await RapUpWireCodec
                            .ReadPayloadFrameAsync(
                                client,
                                cancellation.Token)
                            .ConfigureAwait(false);

                    return RapUpWireCodec
                        .DeserializeSnapshotResponse(
                            responsePayload);
                }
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

        private static void AssertTransportDisposed(
            object transport)
        {
            Assert.Equal(
                RapUpTransportTypeName,
                transport.GetType().FullName);

            MethodInfo start =
                transport.GetType().GetMethod(
                    "Start",
                    BindingFlags.Instance |
                    BindingFlags.NonPublic);

            if (start == null)
            {
                throw new XunitException(
                    "Required Rap-up transport Start method was not found.");
            }

            TargetInvocationException exception =
                Assert.Throws<TargetInvocationException>(
                    () =>
                        start.Invoke(
                            transport,
                            null));

            Assert.IsType<ObjectDisposedException>(
                exception.InnerException);
        }

        private static void DisposeSupportBridge(
            object bridge)
        {
            Assert.IsAssignableFrom<IDisposable>(
                bridge)
                .Dispose();
        }

        private static string CreatePipeName(
            string channel)
        {
            return
                "MTS3_ASCOM_SUPPORT_BRIDGE_" +
                channel +
                "_TEST_" +
                Guid.NewGuid().ToString("N");
        }
    }
}