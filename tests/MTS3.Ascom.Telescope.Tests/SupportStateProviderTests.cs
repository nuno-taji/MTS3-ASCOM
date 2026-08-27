using System;
using System.Globalization;
using System.Linq;
using System.Reflection;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using MTS3.Core.Communication;
using MTS3.Core.Protocol;
using MTS3.Core.Safety;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class SupportStateProviderTests
    {
        private const string TestComPort = "COM_TEST_SUPPORT";

        [Fact]
        public void CaptureStatus_FirstUseBeforeTelescopeConstruction_SucceedsWithoutHardwareAccess()
        {
            AppDomain domain = AppDomain.CreateDomain(
                $"MTS3.SupportStateProvider.ColdStart.{Guid.NewGuid()}",
                null,
                new AppDomainSetup
                {
                    ApplicationBase = AppDomain.CurrentDomain.BaseDirectory,
                    ConfigurationFile =
                        AppDomain.CurrentDomain.SetupInformation.ConfigurationFile
                });

            try
            {
                var probe = (ColdSupportCaptureProbe)
                    domain.CreateInstanceAndUnwrap(
                        typeof(ColdSupportCaptureProbe).Assembly.FullName,
                        typeof(ColdSupportCaptureProbe).FullName);

                ColdSupportCaptureResult result =
                    probe.CaptureStatusBeforeTelescopeConstruction();

                Assert.True(result.TelescopeDriverProgIdWasNullBeforeCapture);
                Assert.True(result.TelescopeDriverProgIdRemainedNullAfterCapture);
                Assert.Equal(0, result.ObjectCountBeforeCapture);
                Assert.Equal(0, result.ObjectCountAfterCapture);
                Assert.Equal(
                    "ASCOM.LocalServer.Support.StatusSnapshot",
                    result.SnapshotTypeName);
                Assert.Equal(0, result.ConnectedAscomClientCount);
                Assert.False(result.CachedHardwareConnected);
                Assert.True(result.ProtocolWasNullAfterCapture);
                Assert.True(result.TransportWasNullAfterCapture);
            }
            finally
            {
                AppDomain.Unload(domain);
            }
        }

        [Fact]
        public void CaptureStatus_CopiesClientAndConnectionStateWithoutHardwareAccess()
        {
            using (var context = new SupportTestContext())
            {
                int objectCountBefore =
                    context.Reflection.ReadServerObjectCount();

                Guid firstId = Guid.NewGuid();
                Guid secondId = Guid.NewGuid();

                context.Scope.SeedUniqueIds(firstId, secondId);
                context.Scope.SetConfiguredComPort(TestComPort);
                context.Scope.SetFakeConnectedState(true);

                object snapshot =
                    context.Reflection.CaptureSupportStatus();

                Assert.Equal(
                    2,
                    ReadSnapshot<int>(
                        context,
                        snapshot,
                        StatusSnapshotMembers.ConnectedAscomClientCount));
                Assert.Equal(
                    TestComPort,
                    ReadSnapshot<string>(
                        context,
                        snapshot,
                        StatusSnapshotMembers.ConfiguredComPort));
                Assert.True(
                    ReadSnapshot<bool>(
                        context,
                        snapshot,
                        StatusSnapshotMembers.CachedHardwareConnected));

                context.Scope.SeedUniqueIds(
                    firstId,
                    secondId,
                    Guid.NewGuid());

                Assert.Equal(
                    2,
                    ReadSnapshot<int>(
                        context,
                        snapshot,
                        StatusSnapshotMembers.ConnectedAscomClientCount));

                AssertNoHardwareAccess(context, objectCountBefore);
            }
        }

        [Theory]
        [InlineData("Idle", "Idle", false)]
        [InlineData("Starting", "Starting", true)]
        [InlineData("Moving", "Moving", true)]
        [InlineData("Settling", "Settling", true)]
        [InlineData("Stopping", "Stopping", true)]
        public void CaptureStatus_MapsEveryGotoStateConservatively(
            string productionState,
            string expectedSupportState,
            bool expectedMotionActive)
        {
            using (var context = new SupportTestContext())
            {
                context.Scope.WriteSlewTrackingState(productionState);
                context.Scope.WriteMoveAxisState(MoveAxisState.Idle);

                object snapshot =
                    context.Reflection.CaptureSupportStatus();

                Assert.Equal(
                    expectedSupportState,
                    ReadSnapshot<object>(
                        context,
                        snapshot,
                        StatusSnapshotMembers.GotoState).ToString());
                Assert.Equal(
                    expectedMotionActive,
                    ReadSnapshot<bool>(
                        context,
                        snapshot,
                        StatusSnapshotMembers.IsCachedMotionActive));
                Assert.Empty(context.Fake.Commands);
                Assert.Empty(context.Fake.Operations);
                Assert.Equal(0, context.Fake.IsConnectedReadCount);
            }
        }

        [Theory]
        [InlineData(MoveAxisState.Idle, "Idle", false)]
        [InlineData(MoveAxisState.PrimaryPositive, "PrimaryPositive", true)]
        [InlineData(MoveAxisState.PrimaryNegative, "PrimaryNegative", true)]
        [InlineData(MoveAxisState.PrimaryStopping, "PrimaryStopping", true)]
        [InlineData(MoveAxisState.SecondaryPositive, "SecondaryPositive", true)]
        [InlineData(MoveAxisState.SecondaryNegative, "SecondaryNegative", true)]
        [InlineData(MoveAxisState.SecondaryStopping, "SecondaryStopping", true)]
        public void CaptureStatus_MapsEveryMoveAxisStateConservatively(
            MoveAxisState productionState,
            string expectedSupportState,
            bool expectedMotionActive)
        {
            using (var context = new SupportTestContext())
            {
                context.Scope.WriteSlewTrackingState("Idle");
                context.Scope.WriteMoveAxisState(productionState);

                object snapshot =
                    context.Reflection.CaptureSupportStatus();

                Assert.Equal(
                    expectedSupportState,
                    ReadSnapshot<object>(
                        context,
                        snapshot,
                        StatusSnapshotMembers.MoveAxisState).ToString());
                Assert.Equal(
                    expectedMotionActive,
                    ReadSnapshot<bool>(
                        context,
                        snapshot,
                        StatusSnapshotMembers.IsCachedMotionActive));
                Assert.Empty(context.Fake.Commands);
                Assert.Empty(context.Fake.Operations);
                Assert.Equal(0, context.Fake.IsConnectedReadCount);
            }
        }

        [Fact]
        public void CaptureStatus_PropagatesPassiveCommunicationSynchronizationWithoutSerialIo()
        {
            using (var context = new SupportTestContext())
            {
                PropertyInfo? communicationProperty =
                    context.Reflection.StatusSnapshotType.GetProperty(
                        "CommunicationSynchronized",
                        BindingFlags.Instance |
                        BindingFlags.Public |
                        BindingFlags.NonPublic);

                Assert.NotNull(
                    communicationProperty);

                Assert.Equal(
                    typeof(bool?),
                    communicationProperty!.PropertyType);

                int objectCountBefore =
                    context.Reflection.ReadServerObjectCount();

                // No physical hardware connection means that communication
                // synchronization has no authoritative current value.
                context.Scope.SetFakeConnectedState(false);

                object disconnectedSnapshot =
                    context.Reflection.CaptureSupportStatus();

                Assert.Null(
                    communicationProperty.GetValue(
                        disconnectedSnapshot));

                var serialPort =
                    new CommunicationTestSerialPortAdapter();

                var serialTransport =
                    new SerialTransport(
                        serialPort);

                try
                {
                    context.Scope.WriteHardwareField(
                        "transport",
                        serialTransport);

                    context.Scope.SetFakeConnectedState(true);

                    object synchronizedSnapshot =
                        context.Reflection.CaptureSupportStatus();

                    Assert.Equal(
                        true,
                        (bool?)communicationProperty.GetValue(
                            synchronizedSnapshot));

                    FieldInfo? synchronizationField =
                        typeof(SerialTransport).GetField(
                            "_responseStreamSynchronized",
                            BindingFlags.Instance |
                            BindingFlags.NonPublic);

                    Assert.NotNull(
                        synchronizationField);

                    synchronizationField!.SetValue(
                        serialTransport,
                        false);

                    object unsynchronizedSnapshot =
                        context.Reflection.CaptureSupportStatus();

                    Assert.Equal(
                        false,
                        (bool?)communicationProperty.GetValue(
                            unsynchronizedSnapshot));

                    // Connected state without the authoritative transport
                    // must remain unknown rather than being guessed.
                    context.Scope.WriteHardwareField(
                        "transport",
                        null);

                    object unavailableSnapshot =
                        context.Reflection.CaptureSupportStatus();

                    Assert.Null(
                        communicationProperty.GetValue(
                            unavailableSnapshot));

                    // Status capture is passive. It must not call the
                    // serial-port adapter at all.
                    Assert.Equal(
                        0,
                        serialPort.InvocationCount);

                    Assert.Empty(
                        context.Fake.Commands);

                    Assert.Empty(
                        context.Fake.Operations);

                    Assert.Equal(
                        0,
                        context.Fake.IsConnectedReadCount);

                    Assert.Equal(
                        objectCountBefore,
                        context.Reflection.ReadServerObjectCount());
                }
                finally
                {
                    context.Scope.WriteHardwareField(
                        "transport",
                        null);

                    serialTransport.Dispose();
                }
            }
        }
        [Fact]
        public void RepeatedCaptureStatus_HasNoSideEffects()
        {
            using (var context = new SupportTestContext())
            {
                int objectCountBefore =
                    context.Reflection.ReadServerObjectCount();

                context.Scope.SeedUniqueIds(Guid.NewGuid(), Guid.NewGuid());
                context.Scope.SetConfiguredComPort(TestComPort);
                context.Scope.SetFakeConnectedState(true);
                context.Scope.WriteSlewTrackingState("Starting");
                context.Scope.WriteMoveAxisState(MoveAxisState.Idle);

                object first = context.Reflection.CaptureSupportStatus();
                object second = context.Reflection.CaptureSupportStatus();

                Assert.Equal(
                    ReadSnapshot<int>(
                        context,
                        first,
                        StatusSnapshotMembers.ConnectedAscomClientCount),
                    ReadSnapshot<int>(
                        context,
                        second,
                        StatusSnapshotMembers.ConnectedAscomClientCount));
                Assert.Equal(
                    ReadSnapshot<string>(
                        context,
                        first,
                        StatusSnapshotMembers.ConfiguredComPort),
                    ReadSnapshot<string>(
                        context,
                        second,
                        StatusSnapshotMembers.ConfiguredComPort));
                Assert.Equal(
                    ReadSnapshot<bool>(
                        context,
                        first,
                        StatusSnapshotMembers.CachedHardwareConnected),
                    ReadSnapshot<bool>(
                        context,
                        second,
                        StatusSnapshotMembers.CachedHardwareConnected));
                Assert.Equal(
                    ReadSnapshot<object>(
                        context,
                        first,
                        StatusSnapshotMembers.GotoState).ToString(),
                    ReadSnapshot<object>(
                        context,
                        second,
                        StatusSnapshotMembers.GotoState).ToString());
                Assert.Equal(
                    ReadSnapshot<object>(
                        context,
                        first,
                        StatusSnapshotMembers.MoveAxisState).ToString(),
                    ReadSnapshot<object>(
                        context,
                        second,
                        StatusSnapshotMembers.MoveAxisState).ToString());
                Assert.Equal(
                    ReadSnapshot<bool>(
                        context,
                        first,
                        StatusSnapshotMembers.IsCachedMotionActive),
                    ReadSnapshot<bool>(
                        context,
                        second,
                        StatusSnapshotMembers.IsCachedMotionActive));

                DateTime firstCapturedUtc =
                    ReadSnapshot<DateTime>(
                        context,
                        first,
                        StatusSnapshotMembers.CapturedUtc);

                DateTime secondCapturedUtc =
                    ReadSnapshot<DateTime>(
                        context,
                        second,
                        StatusSnapshotMembers.CapturedUtc);

                Assert.True(secondCapturedUtc >= firstCapturedUtc);
                AssertNoHardwareAccess(context, objectCountBefore);
            }
        }

        [Fact]
        public void StatusSnapshot_IsImmutable()
        {
            DriverReflection reflection = DriverReflection.Load();
            Type snapshotType = reflection.StatusSnapshotType;

            Assert.True(snapshotType.IsSealed);

            PropertyInfo[] properties = snapshotType.GetProperties(
                BindingFlags.Instance |
                BindingFlags.Public |
                BindingFlags.NonPublic);

            Assert.Equal(10, properties.Length);
            Assert.All(
                properties,
                property => Assert.Null(property.GetSetMethod(true)));
        }

        [Fact]
        public void CaptureStatus_MapsUnknownInternalStatesConservatively()
        {
            using (var context = new SupportTestContext())
            {
                object unknownGoto =
                    context.Reflection.ReadPrivateEnumValue(
                        "SlewTrackingState",
                        int.MaxValue.ToString(CultureInfo.InvariantCulture));

                context.Scope.WriteHardwareField(
                    TelescopeHardwareMembers.SlewTrackingState,
                    unknownGoto);
                context.Scope.WriteMoveAxisState(MoveAxisState.Idle);

                object gotoSnapshot =
                    context.Reflection.CaptureSupportStatus();

                Assert.Equal(
                    "Unknown",
                    ReadSnapshot<object>(
                        context,
                        gotoSnapshot,
                        StatusSnapshotMembers.GotoState).ToString());
                Assert.True(
                    ReadSnapshot<bool>(
                        context,
                        gotoSnapshot,
                        StatusSnapshotMembers.IsCachedMotionActive));

                context.Scope.WriteSlewTrackingState("Idle");
                context.Scope.WriteMoveAxisState(
                    (MoveAxisState)int.MaxValue);

                object moveAxisSnapshot =
                    context.Reflection.CaptureSupportStatus();

                Assert.Equal(
                    "Unknown",
                    ReadSnapshot<object>(
                        context,
                        moveAxisSnapshot,
                        StatusSnapshotMembers.MoveAxisState).ToString());
                Assert.True(
                    ReadSnapshot<bool>(
                        context,
                        moveAxisSnapshot,
                        StatusSnapshotMembers.IsCachedMotionActive));
                Assert.Empty(context.Fake.Commands);
                Assert.Empty(context.Fake.Operations);
                Assert.Equal(0, context.Fake.IsConnectedReadCount);
            }
        }

        private static T ReadSnapshot<T>(
            SupportTestContext context,
            object snapshot,
            string propertyName)
        {
            return context.Reflection.ReadStatusSnapshotProperty<T>(
                snapshot,
                propertyName);
        }

        private static void AssertNoHardwareAccess(
            SupportTestContext context,
            int objectCountBefore)
        {
            Assert.Equal(0, context.Fake.ConnectCallCount);
            Assert.Equal(0, context.Fake.DisconnectCallCount);
            Assert.Equal(0, context.Fake.DisposeCallCount);
            Assert.Equal(0, context.Fake.IsConnectedReadCount);
            Assert.Empty(context.Fake.Commands);
            Assert.Empty(context.Fake.Operations);
            Assert.Null(context.Scope.SerialTransport);
            Assert.Equal(
                objectCountBefore,
                context.Reflection.ReadServerObjectCount());
        }

        private sealed class CommunicationTestSerialPortAdapter :
            ISerialPortAdapter
        {
            internal int InvocationCount { get; private set; }

            public bool IsOpen
            {
                get
                {
                    InvocationCount++;
                    return false;
                }
            }

            public int ReadTimeout
            {
                get
                {
                    throw UnexpectedAccess(
                        nameof(ReadTimeout));
                }

                set
                {
                    throw UnexpectedAccess(
                        nameof(ReadTimeout));
                }
            }

            public void Open()
            {
                throw UnexpectedAccess(
                    nameof(Open));
            }

            public void Close()
            {
                throw UnexpectedAccess(
                    nameof(Close));
            }

            public void Write(string text)
            {
                throw UnexpectedAccess(
                    nameof(Write));
            }

            public string ReadTo(string value)
            {
                throw UnexpectedAccess(
                    nameof(ReadTo));
            }

            public int ReadChar()
            {
                throw UnexpectedAccess(
                    nameof(ReadChar));
            }

            public void DiscardInBuffer()
            {
                throw UnexpectedAccess(
                    nameof(DiscardInBuffer));
            }

            public void Dispose()
            {
                // Disposal is cleanup, not status capture I/O.
            }

            private InvalidOperationException UnexpectedAccess(
                string memberName)
            {
                InvocationCount++;

                return new InvalidOperationException(
                    "Support status capture must not access " +
                    "the serial-port adapter. Unexpected call: " +
                    memberName);
            }
        }
        private sealed class SupportTestContext : IDisposable
        {
            internal SupportTestContext()
            {
                Reflection = DriverReflection.Load();
                Scope = TelescopeHardwareStateScope.Create(Reflection);
                Fake = new ScriptedMountTransport();
                Protocol = new Lx200Protocol(Fake);
                Scope.InjectProtocol(Protocol);
            }

            internal DriverReflection Reflection { get; }

            internal TelescopeHardwareStateScope Scope { get; }

            internal ScriptedMountTransport Fake { get; }

            private Lx200Protocol Protocol { get; }

            public void Dispose()
            {
                Scope.Dispose();
            }
        }
    }
}
