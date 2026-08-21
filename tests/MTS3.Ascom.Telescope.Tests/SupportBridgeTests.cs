using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using MTS3.Core.Protocol;
using MTS3.Core.Safety;
using SharedStatusWireCodec =
    MTS3.Core.StatusProtocol.StatusWireCodec;
using SharedStatusWireMessage =
    MTS3.Core.StatusProtocol.StatusWireMessage;
using SharedStatusWireProtocol =
    MTS3.Core.StatusProtocol.StatusWireProtocol;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class SupportBridgeTests
    {
        private const string SupportBridgeTypeName =
            "ASCOM.LocalServer.Support.SupportBridge";

        private const string HardwareSupportStatusEventsTypeName =
            "ASCOM.LocalServer.Support.HardwareSupportStatusEvents";

        private const string HardwareSupportDiagnosticEventsTypeName =
            "ASCOM.LocalServer.Support.HardwareSupportDiagnosticEvents";

        private const int ConnectTimeoutMilliseconds = 5000;
        private const int ReadTimeoutMilliseconds = 5000;
        private const int MaximumStatusPayloadLength = 65536;

        [Fact]
        public void StatusChanged_RaiseReachesSubscribedHandler()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            int callCount = 0;
            Action handler = () => callCount++;

            AddStatusChangedHandler(
                reflection,
                handler);

            try
            {
                RaiseStatusChanged(
                    reflection);

                Assert.Equal(
                    1,
                    callCount);
            }
            finally
            {
                RemoveStatusChangedHandler(
                    reflection,
                    handler);
            }
        }

        [Fact]
        public void StatusChanged_UnsubscribedHandlerIsNotCalled()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            int callCount = 0;
            Action handler = () => callCount++;

            bool subscribed = false;

            try
            {
                AddStatusChangedHandler(
                    reflection,
                    handler);

                subscribed = true;

                RemoveStatusChangedHandler(
                    reflection,
                    handler);

                subscribed = false;

                RaiseStatusChanged(
                    reflection);

                Assert.Equal(
                    0,
                    callCount);
            }
            finally
            {
                if (subscribed)
                {
                    RemoveStatusChangedHandler(
                        reflection,
                        handler);
                }
            }
        }

        [Fact]
        public void StatusChanged_ThrowingHandlerDoesNotEscapeRaise()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            Action handler =
                () => throw new InvalidOperationException(
                    "Expected test failure.");

            AddStatusChangedHandler(
                reflection,
                handler);

            try
            {
                Exception exception =
                    Record.Exception(
                        () => RaiseStatusChanged(
                            reflection));

                Assert.Null(
                    exception);
            }
            finally
            {
                RemoveStatusChangedHandler(
                    reflection,
                    handler);
            }
        }

        [Fact]
        public void StatusChanged_ThrowingHandlerDoesNotPreventNextHandler()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            int callCount = 0;

            Action throwingHandler =
                () => throw new InvalidOperationException(
                    "Expected test failure.");

            Action succeedingHandler =
                () => callCount++;

            AddStatusChangedHandler(
                reflection,
                throwingHandler);

            AddStatusChangedHandler(
                reflection,
                succeedingHandler);

            try
            {
                RaiseStatusChanged(
                    reflection);

                Assert.Equal(
                    1,
                    callCount);
            }
            finally
            {
                RemoveStatusChangedHandler(
                    reflection,
                    succeedingHandler);

                RemoveStatusChangedHandler(
                    reflection,
                    throwingHandler);
            }
        }

        [Fact]
        public void Constructor_WhenPipelineStarts_SubscribesToStatusChanged()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            object bridge =
                CreateSupportBridge(
                    reflection,
                    CreatePipeName());

            try
            {
                Assert.Equal(
                    1,
                    CountStatusChangedSubscriptions(
                        reflection,
                        bridge));
            }
            finally
            {
                DisposeSupportBridge(
                    bridge);
            }
        }

        [Fact]
        public void Dispose_UnsubscribesFromStatusChanged()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            object bridge =
                CreateSupportBridge(
                    reflection,
                    CreatePipeName());

            try
            {
                Assert.Equal(
                    1,
                    CountStatusChangedSubscriptions(
                        reflection,
                        bridge));

                DisposeSupportBridge(
                    bridge);

                Assert.Equal(
                    0,
                    CountStatusChangedSubscriptions(
                        reflection,
                        bridge));

                DisposeSupportBridge(
                    bridge);
            }
            finally
            {
                DisposeSupportBridge(
                    bridge);
            }
        }

        [Fact]
        public void Constructor_WhenPipelineStartupFails_DoesNotSubscribe()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            string pipeName =
                CreatePipeName();

            using (var blocker =
                new NamedPipeServerStream(
                    pipeName,
                    PipeDirection.InOut,
                    1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous))
            {
                object bridge =
                    CreateSupportBridge(
                        reflection,
                        pipeName);

                try
                {
                    Assert.Equal(
                        0,
                        CountStatusChangedSubscriptions(
                            reflection,
                            bridge));
                }
                finally
                {
                    DisposeSupportBridge(
                        bridge);
                }
            }
        }

        [Fact]
        public void DefaultPipeName_UsesCurrentWindowsSession()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            Type bridgeType =
                GetSupportBridgeType(
                    reflection);

            MethodInfo? method =
                bridgeType.GetMethod(
                    "CreateDefaultStatusPipeName",
                    BindingFlags.Static |
                    BindingFlags.NonPublic);

            Assert.NotNull(method);

            string actual =
                Assert.IsType<string>(
                    method!.Invoke(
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
                SharedStatusWireProtocol.CreateStatusPipeName(
                    sessionId),
                actual);
        }

        [Fact]
        public async Task ClientConnect_SendsCurrentCachedStatus()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            string pipeName =
                CreatePipeName();

            int objectCountBefore =
                reflection.ReadServerObjectCount();

            object bridge =
                CreateSupportBridge(
                    reflection,
                    pipeName);

            try
            {
                using (NamedPipeClientStream client =
                    CreateClient(pipeName))
                {
                    client.Connect(
                        ConnectTimeoutMilliseconds);

                    string payload =
                        await ReadStatusPayloadAsync(
                            client);

                    Assert.Contains(
                        "\"version\":1",
                        payload);

                    Assert.Contains(
                        "\"kind\":\"status\"",
                        payload);

                    DateTime capturedUtc =
                        ExtractCapturedUtc(
                            payload);

                    Assert.Equal(
                        DateTimeKind.Utc,
                        capturedUtc.Kind);
                }

                Assert.Equal(
                    objectCountBefore,
                    reflection.ReadServerObjectCount());
            }
            finally
            {
                DisposeSupportBridge(
                    bridge);
            }

            Assert.Equal(
                objectCountBefore,
                reflection.ReadServerObjectCount());
        }

        [Fact]
        public async Task SetConnected_NonFinalDisconnect_PublishesChangedStatusThroughPipeline()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            using (TelescopeHardwareStateScope scope =
                TelescopeHardwareStateScope.Create(reflection))
            using (var fake = new ScriptedMountTransport())
            {
                var protocol = new Lx200Protocol(fake);
                fake.EnqueueResult(TransportOperationKind.Connect, null);
                protocol.Connect();
                scope.InjectProtocol(protocol);

                Guid disconnectingId = Guid.NewGuid();
                Guid remainingId = Guid.NewGuid();

                scope.SeedUniqueIds(disconnectingId, remainingId);
                scope.SetFakeConnectedState(true);
                scope.SetConfiguredComPort("COM_PIPELINE_INTEGRATION");
                scope.WriteSlewTrackingState("Moving");
                scope.WriteMoveAxisState(MoveAxisState.Idle);
                scope.WriteHardwareField(
                    TelescopeHardwareMembers.MoveAxisOwnerUniqueId,
                    null);

                string pipeName =
                    CreatePipeName();

                object bridge =
                    CreateSupportBridge(
                        reflection,
                        pipeName);

                try
                {
                    using (NamedPipeClientStream client =
                        CreateClient(pipeName))
                    {
                        client.Connect(
                            ConnectTimeoutMilliseconds);

                        SharedStatusWireMessage initialMessage;

                        using (var cancellation =
                            new CancellationTokenSource(
                                ReadTimeoutMilliseconds))
                        {
                            initialMessage =
                                await SharedStatusWireCodec.ReadFrameAsync(
                                    client,
                                    cancellation.Token);
                        }

                        Assert.Equal(
                            2,
                            initialMessage.ConnectedAscomClientCount);
                        Assert.Equal(
                            "COM_PIPELINE_INTEGRATION",
                            initialMessage.ConfiguredComPort);
                        Assert.True(
                            initialMessage.CachedHardwareConnected);
                        Assert.Equal(
                            "moving",
                            initialMessage.GotoState);
                        Assert.Equal(
                            "idle",
                            initialMessage.MoveAxisState);

                        Task<SharedStatusWireMessage> changedMessageTask;

                        using (var cancellation =
                            new CancellationTokenSource(
                                ReadTimeoutMilliseconds))
                        {
                            changedMessageTask =
                                SharedStatusWireCodec.ReadFrameAsync(
                                    client,
                                    cancellation.Token);

                            reflection.InvokeFinalDisconnect(
                                disconnectingId);

                            SharedStatusWireMessage changedMessage =
                                await changedMessageTask;

                            Assert.Equal(
                                1,
                                changedMessage.ConnectedAscomClientCount);
                            Assert.Equal(
                                "COM_PIPELINE_INTEGRATION",
                                changedMessage.ConfiguredComPort);
                            Assert.True(
                                changedMessage.CachedHardwareConnected);
                            Assert.Equal(
                                "moving",
                                changedMessage.GotoState);
                            Assert.Equal(
                                "idle",
                                changedMessage.MoveAxisState);
                        }

                        Assert.Equal(1, scope.UniqueIdCount);
                        Assert.True(scope.ConnectedState);
                        Assert.Equal("Moving", scope.SlewTrackingStateName);
                        Assert.Equal(MoveAxisState.Idle, scope.MoveAxisState);
                        Assert.Equal(1, fake.ConnectCallCount);
                        Assert.Equal(0, fake.DisconnectCallCount);
                        Assert.Empty(fake.Commands);
                        Assert.Collection(
                            fake.Operations,
                            operation => Assert.Equal(
                                TransportOperationKind.Connect,
                                operation.Kind));
                    }
                }
                finally
                {
                    DisposeSupportBridge(
                        bridge);
                }
            }
        }

        [Fact]
        public async Task Reconnect_SendsFreshCurrentCachedStatus()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            string pipeName =
                CreatePipeName();

            object bridge =
                CreateSupportBridge(
                    reflection,
                    pipeName);

            try
            {
                DateTime firstCapturedUtc;

                using (NamedPipeClientStream firstClient =
                    CreateClient(pipeName))
                {
                    firstClient.Connect(
                        ConnectTimeoutMilliseconds);

                    string firstPayload =
                        await ReadStatusPayloadAsync(
                            firstClient);

                    firstCapturedUtc =
                        ExtractCapturedUtc(
                            firstPayload);
                }

                await Task.Delay(50);

                DateTime secondCapturedUtc;

                using (NamedPipeClientStream secondClient =
                    CreateClient(pipeName))
                {
                    secondClient.Connect(
                        ConnectTimeoutMilliseconds);

                    string secondPayload =
                        await ReadStatusPayloadAsync(
                            secondClient);

                    secondCapturedUtc =
                        ExtractCapturedUtc(
                            secondPayload);
                }

                Assert.True(
                    secondCapturedUtc > firstCapturedUtc,
                    "Reconnect must capture a fresh current snapshot.");
            }
            finally
            {
                DisposeSupportBridge(
                    bridge);
            }
        }

        [Fact]
        public void Constructor_StartsListenerWithoutChangingObjectCount()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            string pipeName =
                CreatePipeName();

            int objectCountBefore =
                reflection.ReadServerObjectCount();

            object bridge =
                CreateSupportBridge(
                    reflection,
                    pipeName);

            try
            {
                using (NamedPipeClientStream client =
                    CreateClient(pipeName))
                {
                    client.Connect(
                        ConnectTimeoutMilliseconds);

                    Assert.True(
                        client.IsConnected);
                }

                Assert.Equal(
                    objectCountBefore,
                    reflection.ReadServerObjectCount());
            }
            finally
            {
                DisposeSupportBridge(
                    bridge);
            }

            Assert.Equal(
                objectCountBefore,
                reflection.ReadServerObjectCount());
        }

        [Fact]
        public void Constructor_WhenPipeStartupFails_FailsOpen()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            string pipeName =
                CreatePipeName();

            int objectCountBefore =
                reflection.ReadServerObjectCount();

            using (var blocker =
                new NamedPipeServerStream(
                    pipeName,
                    PipeDirection.InOut,
                    1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous))
            {
                object bridge =
                    CreateSupportBridge(
                        reflection,
                        pipeName);

                try
                {
                    Assert.Null(
                        GetInstanceField(
                            reflection,
                            "statusProvider")
                            .GetValue(bridge));

                    Assert.Null(
                        GetInstanceField(
                            reflection,
                            "statusPublisher")
                            .GetValue(bridge));

                    Assert.Null(
                        GetInstanceField(
                            reflection,
                            "statusTransport")
                            .GetValue(bridge));

                    Assert.Equal(
                        objectCountBefore,
                        reflection.ReadServerObjectCount());
                }
                finally
                {
                    DisposeSupportBridge(
                        bridge);
                }
            }

            object recoveredBridge =
                CreateSupportBridge(
                    reflection,
                    pipeName);

            try
            {
                using (NamedPipeClientStream client =
                    CreateClient(pipeName))
                {
                    client.Connect(
                        ConnectTimeoutMilliseconds);

                    Assert.True(
                        client.IsConnected);
                }
            }
            finally
            {
                DisposeSupportBridge(
                    recoveredBridge);
            }

            Assert.Equal(
                objectCountBefore,
                reflection.ReadServerObjectCount());
        }

        [Fact]
        public void Dispose_IsIdempotentAndReleasesListener()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            string pipeName =
                CreatePipeName();

            object firstBridge =
                CreateSupportBridge(
                    reflection,
                    pipeName);

            DisposeSupportBridge(
                firstBridge);

            DisposeSupportBridge(
                firstBridge);

            object secondBridge =
                CreateSupportBridge(
                    reflection,
                    pipeName);

            try
            {
                using (NamedPipeClientStream client =
                    CreateClient(pipeName))
                {
                    client.Connect(
                        ConnectTimeoutMilliseconds);

                    Assert.True(
                        client.IsConnected);
                }
            }
            finally
            {
                DisposeSupportBridge(
                    secondBridge);
            }
        }

        [Fact]
        public void PipelineStartupFailure_DiagnosticHistoryStillRecordsConnectionEventsAndDisposeUnsubscribes()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            string pipeName =
                CreatePipeName();

            using (var blocker =
                new NamedPipeServerStream(
                    pipeName,
                    PipeDirection.InOut,
                    1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous))
            {
                object bridge =
                    CreateSupportBridge(
                        reflection,
                        pipeName);

                object history =
                    GetInstanceField(
                        reflection,
                        "eventHistory")
                        .GetValue(bridge) ??
                    throw new InvalidOperationException(
                        "SupportBridge event history was null.");

                try
                {
                    Assert.Equal(
                        0,
                        CountStatusChangedSubscriptions(
                            reflection,
                            bridge));

                    Assert.Empty(
                        SnapshotEventHistory(
                            history)
                            .Cast<object>());

                    RaiseHardwareConnectionChanged(
                        reflection,
                        true);

                    RaiseHardwareConnectionChanged(
                        reflection,
                        false);

                    object[] records =
                        SnapshotEventHistory(
                            history)
                            .Cast<object>()
                            .ToArray();

                    Assert.Equal(
                        2,
                        records.Length);

                    Assert.Equal(
                        "Connection",
                        ReadEventRecordProperty<string>(
                            records[0],
                            "Category"));

                    Assert.Equal(
                        "Connected",
                        ReadEventRecordProperty<string>(
                            records[0],
                            "Code"));

                    Assert.Null(
                        ReadEventRecordProperty<object>(
                            records[0],
                            "Detail"));

                    Assert.Equal(
                        "Connection",
                        ReadEventRecordProperty<string>(
                            records[1],
                            "Category"));

                    Assert.Equal(
                        "Disconnected",
                        ReadEventRecordProperty<string>(
                            records[1],
                            "Code"));

                    Assert.Null(
                        ReadEventRecordProperty<object>(
                            records[1],
                            "Detail"));

                    DisposeSupportBridge(
                        bridge);

                    RaiseHardwareConnectionChanged(
                        reflection,
                        true);

                    Assert.Equal(
                        2,
                        SnapshotEventHistory(
                            history)
                            .Length);
                }
                finally
                {
                    DisposeSupportBridge(
                        bridge);
                }
            }
        }

        [Fact]
        public void PipelineStartupFailure_DiagnosticHistoryStillRecordsGotoEventsAndDisposeUnsubscribes()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            string pipeName =
                CreatePipeName();

            using (var blocker =
                new NamedPipeServerStream(
                    pipeName,
                    PipeDirection.InOut,
                    1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous))
            {
                object bridge =
                    CreateSupportBridge(
                        reflection,
                        pipeName);

                object history =
                    GetInstanceField(
                        reflection,
                        "eventHistory")
                        .GetValue(bridge) ??
                    throw new InvalidOperationException(
                        "SupportBridge event history was null.");

                try
                {
                    Assert.Equal(
                        0,
                        CountStatusChangedSubscriptions(
                            reflection,
                            bridge));

                    Assert.Empty(
                        SnapshotEventHistory(
                            history)
                            .Cast<object>());

                    RaiseGotoStateChanged(
                        reflection,
                        "Starting");

                    object[] records =
                        SnapshotEventHistory(
                            history)
                            .Cast<object>()
                            .ToArray();

                    Assert.Equal(
                        1,
                        records.Length);

                    Assert.Equal(
                        "GOTO",
                        ReadEventRecordProperty<string>(
                            records[0],
                            "Category"));

                    Assert.Equal(
                        "Starting",
                        ReadEventRecordProperty<string>(
                            records[0],
                            "Code"));

                    Assert.Null(
                        ReadEventRecordProperty<object>(
                            records[0],
                            "Detail"));

                    DisposeSupportBridge(
                        bridge);

                    RaiseGotoStateChanged(
                        reflection,
                        "Moving");

                    Assert.Equal(
                        1,
                        SnapshotEventHistory(
                            history)
                            .Length);
                }
                finally
                {
                    DisposeSupportBridge(
                        bridge);
                }
            }
        }

        [Fact]
        public void PipelineStartupFailure_DiagnosticHistoryStillRecordsMoveAxisEventsAndDisposeUnsubscribes()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            string pipeName =
                CreatePipeName();

            using (var blocker =
                new NamedPipeServerStream(
                    pipeName,
                    PipeDirection.InOut,
                    1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous))
            {
                object bridge =
                    CreateSupportBridge(
                        reflection,
                        pipeName);

                object history =
                    GetInstanceField(
                        reflection,
                        "eventHistory")
                        .GetValue(bridge) ??
                    throw new InvalidOperationException(
                        "SupportBridge event history was null.");

                try
                {
                    Assert.Equal(
                        0,
                        CountStatusChangedSubscriptions(
                            reflection,
                            bridge));

                    Assert.Empty(
                        SnapshotEventHistory(
                            history)
                            .Cast<object>());

                    RaiseMoveAxisStateChanged(
                        reflection,
                        "PrimaryPositive");

                    object[] records =
                        SnapshotEventHistory(
                            history)
                            .Cast<object>()
                            .ToArray();

                    Assert.Equal(
                        1,
                        records.Length);

                    Assert.Equal(
                        "MoveAxis",
                        ReadEventRecordProperty<string>(
                            records[0],
                            "Category"));

                    Assert.Equal(
                        "PrimaryPositive",
                        ReadEventRecordProperty<string>(
                            records[0],
                            "Code"));

                    Assert.Null(
                        ReadEventRecordProperty<object>(
                            records[0],
                            "Detail"));

                    DisposeSupportBridge(
                        bridge);

                    RaiseMoveAxisStateChanged(
                        reflection,
                        "PrimaryStopping");

                    Assert.Equal(
                        1,
                        SnapshotEventHistory(
                            history)
                            .Length);
                }
                finally
                {
                    DisposeSupportBridge(
                        bridge);
                }
            }
        }

        [Fact]
        public void PipelineStartupFailure_DiagnosticHistoryStillRecordsIncidentEventsAndDisposeUnsubscribes()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            string pipeName =
                CreatePipeName();

            using (var blocker =
                new NamedPipeServerStream(
                    pipeName,
                    PipeDirection.InOut,
                    1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous))
            {
                object bridge =
                    CreateSupportBridge(
                        reflection,
                        pipeName);

                object history =
                    GetInstanceField(
                        reflection,
                        "eventHistory")
                        .GetValue(bridge) ??
                    throw new InvalidOperationException(
                        "SupportBridge event history was null.");

                try
                {
                    Assert.Equal(
                        0,
                        CountStatusChangedSubscriptions(
                            reflection,
                            bridge));

                    Assert.Empty(
                        SnapshotEventHistory(
                            history)
                            .Cast<object>());

                    RaiseIncidentOccurred(
                        reflection,
                        "MoveAxisStartFailedOrUncertain",
                        "SafetyStopCommandSent");

                    object[] records =
                        SnapshotEventHistory(
                            history)
                            .Cast<object>()
                            .ToArray();

                    Assert.Single(
                        records);

                    Assert.Equal(
                        "Incident",
                        ReadEventRecordProperty<string>(
                            records[0],
                            "Category"));

                    Assert.Equal(
                        "MoveAxisStartFailedOrUncertain",
                        ReadEventRecordProperty<string>(
                            records[0],
                            "Code"));

                    Assert.Equal(
                        "SafetyStopCommandSent",
                        ReadEventRecordProperty<string>(
                            records[0],
                            "Detail"));

                    PropertyInfo statusAtIncidentProperty =
                        records[0].GetType().GetProperty(
                            "StatusAtIncident",
                            BindingFlags.Instance |
                            BindingFlags.Public |
                            BindingFlags.NonPublic) ??
                        throw new InvalidOperationException(
                            "StatusAtIncident property was not found.");

                    Assert.NotNull(
                        statusAtIncidentProperty.GetValue(
                            records[0]));

                    PropertyInfo beforeIncidentProperty =
                        records[0].GetType().GetProperty(
                            "BeforeIncident",
                            BindingFlags.Instance |
                            BindingFlags.Public |
                            BindingFlags.NonPublic) ??
                        throw new InvalidOperationException(
                            "BeforeIncident property was not found.");

                    Array beforeIncident =
                        Assert.IsAssignableFrom<Array>(
                            beforeIncidentProperty.GetValue(
                                records[0]));

                    Assert.Empty(beforeIncident);

                    DisposeSupportBridge(
                        bridge);

                    RaiseIncidentOccurred(
                        reflection,
                        "GotoStartFailedOrUncertain",
                        "SafetyStopCommandFailed");

                    Assert.Single(
                        SnapshotEventHistory(
                            history)
                            .Cast<object>());
                }
                finally
                {
                    DisposeSupportBridge(
                        bridge);
                }
            }
        }

        [Fact]
        public void Bridge_OwnsStatusPipelineAndEventHistory()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            Type bridgeType =
                GetSupportBridgeType(
                    reflection);

            FieldInfo[] fields =
                bridgeType.GetFields(
                    BindingFlags.Instance |
                    BindingFlags.NonPublic);

            string[] actualNames =
                fields
                    .Select(field => field.Name)
                    .OrderBy(name => name)
                    .ToArray();

            string[] expectedNames =
            {
                "diagnosticRecordLock",
                "eventHistory",
                "incidentPersistenceQueue",
                "rapUpTransport",
                "statusProvider",
                "statusPublisher",
                "statusTransport"
            };

            Array.Sort(
                expectedNames);

            Assert.Equal(
                expectedNames,
                actualNames);

            Assert.Equal(
                "ASCOM.LocalServer.Support.SupportStateProvider",
                GetInstanceField(
                    reflection,
                    "statusProvider")
                    .FieldType.FullName);

            Assert.Equal(
                reflection.LatestWinsStatusPublisherType,
                GetInstanceField(
                    reflection,
                    "statusPublisher")
                    .FieldType);

            Assert.Equal(
                reflection.NamedPipeStatusTransportType,
                GetInstanceField(
                    reflection,
                    "statusTransport")
                    .FieldType);

            Assert.Equal(
                "ASCOM.LocalServer.Support.SupportEventHistory",
                GetInstanceField(
                    reflection,
                    "eventHistory")
                    .FieldType.FullName);
        }

        private static Type GetSupportBridgeType(
            DriverReflection reflection)
        {
            Type? bridgeType =
                reflection.DriverAssembly.GetType(
                    SupportBridgeTypeName,
                    false);

            Assert.NotNull(
                bridgeType);

            return bridgeType!;
        }

        private static Type GetHardwareSupportStatusEventsType(
            DriverReflection reflection)
        {
            Type? eventsType =
                reflection.DriverAssembly.GetType(
                    HardwareSupportStatusEventsTypeName,
                    false);

            Assert.NotNull(
                eventsType);

            return eventsType!;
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
            EventInfo? statusChanged =
                GetHardwareSupportStatusEventsType(
                    reflection)
                    .GetEvent(
                        "StatusChanged",
                        BindingFlags.Static |
                        BindingFlags.NonPublic);

            Assert.NotNull(
                statusChanged);

            MethodInfo? accessor =
                add
                    ? statusChanged!.GetAddMethod(true)
                    : statusChanged!.GetRemoveMethod(true);

            Assert.NotNull(
                accessor);

            return accessor!;
        }

        private static void RaiseStatusChanged(
            DriverReflection reflection)
        {
            MethodInfo? raise =
                GetHardwareSupportStatusEventsType(
                    reflection)
                    .GetMethod(
                        "Raise",
                        BindingFlags.Static |
                        BindingFlags.NonPublic);

            Assert.NotNull(
                raise);

            raise!.Invoke(
                null,
                null);
        }

        private static int CountStatusChangedSubscriptions(
            DriverReflection reflection,
            object target)
        {
            FieldInfo? statusChanged =
                GetHardwareSupportStatusEventsType(
                    reflection)
                    .GetField(
                        "StatusChanged",
                        BindingFlags.Static |
                        BindingFlags.NonPublic);

            Assert.NotNull(
                statusChanged);

            Delegate? handlers =
                statusChanged!.GetValue(null) as Delegate;

            if (handlers == null)
            {
                return 0;
            }

            return handlers
                .GetInvocationList()
                .Count(handler =>
                    ReferenceEquals(
                        handler.Target,
                        target));
        }

        private static object CreateSupportBridge(
            DriverReflection reflection,
            string pipeName)
        {
            Type bridgeType =
                GetSupportBridgeType(
                    reflection);

            ConstructorInfo? constructor =
                bridgeType.GetConstructor(
                    BindingFlags.Instance |
                    BindingFlags.NonPublic,
                    null,
                    new[] { typeof(string) },
                    null);

            Assert.NotNull(
                constructor);

            object? bridge =
                constructor!.Invoke(
                    new object?[]
                    {
                        pipeName
                    });

            Assert.NotNull(
                bridge);

            return bridge!;
        }

        private static FieldInfo GetInstanceField(
            DriverReflection reflection,
            string fieldName)
        {
            Type bridgeType =
                GetSupportBridgeType(
                    reflection);

            FieldInfo? field =
                bridgeType.GetField(
                    fieldName,
                    BindingFlags.Instance |
                    BindingFlags.NonPublic);

            Assert.NotNull(
                field);

            return field!;
        }

        private static void RaiseGotoStateChanged(
            DriverReflection reflection,
            string state)
        {
            Type eventType =
                reflection.DriverAssembly.GetType(
                    HardwareSupportDiagnosticEventsTypeName,
                    true);

            MethodInfo raise =
                eventType.GetMethod(
                    "RaiseGotoStateChanged",
                    BindingFlags.Static |
                    BindingFlags.NonPublic);

            Assert.NotNull(
                raise);

            raise.Invoke(
                null,
                new object[] { state });
        }

        private static void RaiseHardwareConnectionChanged(
            DriverReflection reflection,
            bool connected)
        {
            Type eventType =
                reflection.DriverAssembly.GetType(
                    HardwareSupportDiagnosticEventsTypeName,
                    true);

            MethodInfo raise =
                eventType.GetMethod(
                    "RaiseHardwareConnectionChanged",
                    BindingFlags.Static |
                    BindingFlags.NonPublic);

            Assert.NotNull(
                raise);

            raise.Invoke(
                null,
                new object[] { connected });
        }

        private static void RaiseMoveAxisStateChanged(
            DriverReflection reflection,
            string state)
        {
            Type eventType =
                reflection.DriverAssembly.GetType(
                    HardwareSupportDiagnosticEventsTypeName,
                    true);

            MethodInfo raise =
                eventType.GetMethod(
                    "RaiseMoveAxisStateChanged",
                    BindingFlags.Static |
                    BindingFlags.NonPublic);

            Assert.NotNull(
                raise);

            raise.Invoke(
                null,
                new object[] { state });
        }

        private static void RaiseIncidentOccurred(
            DriverReflection reflection,
            string code,
            string detail)
        {
            Type eventType =
                reflection.DriverAssembly.GetType(
                    HardwareSupportDiagnosticEventsTypeName,
                    true);

            MethodInfo raise =
                eventType.GetMethod(
                    "RaiseIncidentOccurred",
                    BindingFlags.Static |
                    BindingFlags.NonPublic);

            Assert.NotNull(
                raise);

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

            Assert.NotNull(
                method);

            return Assert.IsAssignableFrom<Array>(
                method.Invoke(
                    history,
                    null));
        }

        private static T ReadEventRecordProperty<T>(
            object record,
            string propertyName)
        {
            PropertyInfo property =
                record.GetType().GetProperty(
                    propertyName,
                    BindingFlags.Instance |
                    BindingFlags.NonPublic);

            Assert.NotNull(
                property);

            object value =
                property.GetValue(
                    record);

            if (value == null)
            {
                return default(T);
            }

            return Assert.IsType<T>(
                value);
        }
        private static void DisposeSupportBridge(
            object bridge)
        {
            ((IDisposable)bridge)
                .Dispose();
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

        private static async Task<string>
            ReadStatusPayloadAsync(
                Stream stream)
        {
            byte[] prefix =
                await ReadExactlyAsync(
                    stream,
                    4);

            int payloadLength =
                (prefix[0] << 24) |
                (prefix[1] << 16) |
                (prefix[2] << 8) |
                prefix[3];

            Assert.InRange(
                payloadLength,
                1,
                MaximumStatusPayloadLength);

            byte[] payload =
                await ReadExactlyAsync(
                    stream,
                    payloadLength);

            return new UTF8Encoding(
                false,
                true)
                .GetString(payload);
        }

        private static async Task<byte[]>
            ReadExactlyAsync(
                Stream stream,
                int count)
        {
            byte[] buffer =
                new byte[count];

            int offset = 0;

            while (offset < count)
            {
                Task<int> readTask =
                    stream.ReadAsync(
                        buffer,
                        offset,
                        count - offset);

                Task completed =
                    await Task.WhenAny(
                        readTask,
                        Task.Delay(
                            ReadTimeoutMilliseconds));

                Assert.Same(
                    readTask,
                    completed);

                int read =
                    await readTask;

                Assert.True(
                    read > 0,
                    "Unexpected EOF while reading status frame.");

                offset += read;
            }

            return buffer;
        }

        private static DateTime ExtractCapturedUtc(
            string payload)
        {
            Match match =
                Regex.Match(
                    payload,
                    "\"capturedUtc\":\"([^\"]+)\"",
                    RegexOptions.CultureInvariant);

            Assert.True(
                match.Success,
                "capturedUtc was not present in the status payload.");

            DateTime capturedUtc;

            bool parsed =
                DateTime.TryParseExact(
                    match.Groups[1].Value,
                    "O",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind,
                    out capturedUtc);

            Assert.True(
                parsed,
                "capturedUtc was not a valid round-trip timestamp.");

            return capturedUtc;
        }

        private static string CreatePipeName()
        {
            return
                "MTS3_ASCOM_SUPPORT_BRIDGE_TEST_" +
                Guid.NewGuid().ToString("N");
        }
    }
}
