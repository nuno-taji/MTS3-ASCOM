using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using SharedStatusWireCodec =
    MTS3.Core.StatusProtocol.StatusWireCodec;
using SharedStatusWireMessage =
    MTS3.Core.StatusProtocol.StatusWireMessage;
using Xunit;
using Xunit.Sdk;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class StatusWireProducerAdapterTests
    {
        private const string AdapterTypeName =
            "ASCOM.LocalServer.Support.StatusWireProducerAdapter";

        private const string GoldenJson =
            "{\"version\":1,\"kind\":\"status\",\"capturedUtc\":\"2026-08-12T01:02:03.4567890Z\",\"connectedAscomClientCount\":2,\"configuredComPort\":\"COM17\",\"cachedHardwareConnected\":true,\"gotoState\":\"moving\",\"moveAxisState\":\"primaryPositive\",\"isCachedMotionActive\":true,\"publicMotion\":\"unknown\"}";

        private static readonly UTF8Encoding Utf8WithoutBom =
            new UTF8Encoding(false, true);

        public static IEnumerable<object[]> GotoMappings()
        {
            yield return new object[] { "Unknown", "unknown" };
            yield return new object[] { "Idle", "idle" };
            yield return new object[] { "Starting", "starting" };
            yield return new object[] { "Moving", "moving" };
            yield return new object[] { "Settling", "settling" };
            yield return new object[] { "Stopping", "stopping" };
        }

        public static IEnumerable<object[]> MoveAxisMappings()
        {
            yield return new object[] { "Unknown", "unknown" };
            yield return new object[] { "Idle", "idle" };
            yield return new object[] { "PrimaryPositive", "primaryPositive" };
            yield return new object[] { "PrimaryNegative", "primaryNegative" };
            yield return new object[] { "PrimaryStopping", "primaryStopping" };
            yield return new object[] { "SecondaryPositive", "secondaryPositive" };
            yield return new object[] { "SecondaryNegative", "secondaryNegative" };
            yield return new object[] { "SecondaryStopping", "secondaryStopping" };
        }

        [Fact]
        public void CreateMessage_WithNullSnapshot_Throws()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            ArgumentNullException exception =
                Assert.Throws<ArgumentNullException>(
                    () => CreateMessage(reflection, null));

            Assert.Equal("snapshot", exception.ParamName);
        }

        [Theory]
        [MemberData(nameof(GotoMappings))]
        public void CreateMessage_MapsEveryGotoState(
            string producerState,
            string expectedToken)
        {
            DriverReflection reflection =
                DriverReflection.Load();

            object snapshot = reflection.CreateStatusSnapshot(
                new DateTime(2026, 8, 12, 1, 2, 3, DateTimeKind.Utc),
                0,
                null,
                false,
                producerState,
                "Idle");

            SharedStatusWireMessage message =
                CreateMessage(reflection, snapshot);

            Assert.Equal(expectedToken, message.GotoState);
        }

        [Fact]
        public void CreateMessage_MapsUndefinedGotoStateToUnknown()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            object snapshot =
                reflection.CreateStatusSnapshotWithUnknownInternalStates();

            SharedStatusWireMessage message =
                CreateMessage(reflection, snapshot);

            Assert.Equal("unknown", message.GotoState);
        }

        [Theory]
        [MemberData(nameof(MoveAxisMappings))]
        public void CreateMessage_MapsEveryMoveAxisState(
            string producerState,
            string expectedToken)
        {
            DriverReflection reflection =
                DriverReflection.Load();

            object snapshot = reflection.CreateStatusSnapshot(
                new DateTime(2026, 8, 12, 1, 2, 3, DateTimeKind.Utc),
                0,
                null,
                false,
                "Idle",
                producerState);

            SharedStatusWireMessage message =
                CreateMessage(reflection, snapshot);

            Assert.Equal(expectedToken, message.MoveAxisState);
        }

        [Fact]
        public void CreateMessage_MapsUndefinedMoveAxisStateToUnknown()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            object snapshot =
                reflection.CreateStatusSnapshotWithUnknownInternalStates();

            SharedStatusWireMessage message =
                CreateMessage(reflection, snapshot);

            Assert.Equal("unknown", message.MoveAxisState);
        }

        [Fact]
        public void CreateMessage_CopiesSnapshotFieldsAndFormatsUtcTimestamp()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            var instant = new DateTimeOffset(
                2026,
                8,
                12,
                10,
                2,
                3,
                456,
                TimeSpan.FromHours(9)).AddTicks(7890);

            DateTime localInput = instant.LocalDateTime;

            Assert.Equal(DateTimeKind.Local, localInput.Kind);

            object snapshot = reflection.CreateStatusSnapshot(
                localInput,
                17,
                "COM_ADAPTER",
                true,
                "Moving",
                "Idle");

            SharedStatusWireMessage message =
                CreateMessage(reflection, snapshot);

            bool snapshotMotionActive =
                reflection.ReadStatusSnapshotProperty<bool>(
                    snapshot,
                    StatusSnapshotMembers.IsCachedMotionActive);

            Assert.Equal(
                "2026-08-12T01:02:03.4567890Z",
                message.CapturedUtc);
            Assert.Equal(17, message.ConnectedAscomClientCount);
            Assert.Equal("COM_ADAPTER", message.ConfiguredComPort);
            Assert.True(message.CachedHardwareConnected);
            Assert.Equal(
                snapshotMotionActive,
                message.IsCachedMotionActive);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("COM17")]
        public void CreateMessage_CopiesConfiguredComPortExactly(
            string? configuredComPort)
        {
            DriverReflection reflection =
                DriverReflection.Load();

            object snapshot = reflection.CreateStatusSnapshot(
                new DateTime(2026, 8, 12, 1, 2, 3, DateTimeKind.Utc),
                0,
                configuredComPort,
                false,
                "Idle",
                "Idle");

            SharedStatusWireMessage message =
                CreateMessage(reflection, snapshot);

            Assert.Equal(configuredComPort, message.ConfiguredComPort);
        }

        [Theory]
        [InlineData("Idle", "Idle")]
        [InlineData("Moving", "Idle")]
        public void CreateMessage_CopiesStoredMotionActiveValue(
            string gotoState,
            string moveAxisState)
        {
            DriverReflection reflection =
                DriverReflection.Load();

            object snapshot = reflection.CreateStatusSnapshot(
                new DateTime(2026, 8, 12, 1, 2, 3, DateTimeKind.Utc),
                0,
                null,
                false,
                gotoState,
                moveAxisState);

            bool snapshotValue =
                reflection.ReadStatusSnapshotProperty<bool>(
                    snapshot,
                    StatusSnapshotMembers.IsCachedMotionActive);

            SharedStatusWireMessage message =
                CreateMessage(reflection, snapshot);

            Assert.Equal(snapshotValue, message.IsCachedMotionActive);
        }

        [Fact]
        public void AdapterAndSharedCodec_FixedSnapshot_ProduceGoldenJson()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            object snapshot = reflection.CreateStatusSnapshot(
                new DateTime(
                    2026,
                    8,
                    12,
                    1,
                    2,
                    3,
                    456,
                    DateTimeKind.Utc).AddTicks(7890),
                2,
                "COM17",
                true,
                "Moving",
                "PrimaryPositive");

            SharedStatusWireMessage message =
                CreateMessage(reflection, snapshot);

            byte[] payload =
                SharedStatusWireCodec.SerializeStatus(message);

            Assert.Equal(
                Utf8WithoutBom.GetBytes(GoldenJson),
                payload);
            Assert.Equal(
                GoldenJson,
                Utf8WithoutBom.GetString(payload));
        }

        private static SharedStatusWireMessage CreateMessage(
            DriverReflection reflection,
            object? snapshot)
        {
            Type adapterType =
                reflection.DriverAssembly.GetType(
                    AdapterTypeName,
                    true)!;

            MethodInfo? method = adapterType.GetMethod(
                "CreateMessage",
                BindingFlags.Static |
                BindingFlags.NonPublic);

            if (method == null)
            {
                throw new XunitException(
                    $"Required method '{AdapterTypeName}.CreateMessage' was not found.");
            }

            try
            {
                return Assert.IsType<SharedStatusWireMessage>(
                    method.Invoke(
                        null,
                        new[] { snapshot }));
            }
            catch (TargetInvocationException ex)
                when (ex.InnerException != null)
            {
                ExceptionDispatchInfo
                    .Capture(ex.InnerException)
                    .Throw();

                throw;
            }
        }
    }
}
