using System;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using MTS3.Core.RapUpProtocol;
using Xunit;
using Xunit.Sdk;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class RapUpWireProducerAdapterTests
    {
        private const string AdapterTypeName =
            "ASCOM.LocalServer.Support.RapUpWireProducerAdapter";

        private const string RapUpTypeName =
            "ASCOM.LocalServer.Support.SupportIncidentRapUp";

        private const string EventContextTypeName =
            "ASCOM.LocalServer.Support.SupportEventContext";

        private static readonly BindingFlags InstanceMemberFlags =
            BindingFlags.Instance |
            BindingFlags.Public |
            BindingFlags.NonPublic;

        [Fact]
        public void CreateSnapshotResponse_EmptyRapUps_ReturnsEmptySnapshot()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            RapUpSnapshotResponseWireMessage response =
                CreateSnapshotResponse(
                    reflection,
                    Array.Empty<object>());

            Assert.Equal(
                RapUpWireProtocol.ProtocolVersion,
                response.Version);

            Assert.Equal(
                RapUpWireProtocol.SnapshotResponseKind,
                response.Kind);

            Assert.NotNull(response.Incidents);
            Assert.Empty(response.Incidents!);
        }

        [Fact]
        public void CreateSnapshotResponse_MapsIncidentAndNestedFacts()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            DateTime incidentTime =
                new DateTime(
                    2026,
                    8,
                    18,
                    3,
                    4,
                    5,
                    678,
                    DateTimeKind.Utc)
                    .AddTicks(9012);

            object status =
                reflection.CreateStatusSnapshot(
                    new DateTime(
                        2026,
                        8,
                        18,
                        3,
                        4,
                        4,
                        DateTimeKind.Utc),
                    2,
                    "COM17",
                    true,
                    "Moving",
                    "PrimaryPositive");

            object before =
                CreateEventContext(
                    reflection,
                    new DateTime(
                        2026,
                        8,
                        18,
                        3,
                        4,
                        3,
                        DateTimeKind.Utc),
                    "Connection",
                    "Connected",
                    null);

            object after =
                CreateEventContext(
                    reflection,
                    new DateTime(
                        2026,
                        8,
                        18,
                        3,
                        4,
                        6,
                        DateTimeKind.Utc),
                    "GOTO",
                    "Stopping",
                    "detail-after");

            object rapUp =
                CreateRapUp(
                    reflection,
                    incidentTime,
                    "GotoStartFailedOrUncertain",
                    "SafetyStopCommandSent",
                    status,
                    new[] { before },
                    new[] { after });

            RapUpSnapshotResponseWireMessage response =
                CreateSnapshotResponse(
                    reflection,
                    new[] { rapUp });

            RapUpIncidentWireRecord incident =
                Assert.Single(response.Incidents!);

            Assert.Equal(
                incidentTime.ToUniversalTime()
                    .ToString(
                        "O",
                        CultureInfo.InvariantCulture),
                incident.CapturedUtc);

            Assert.Equal(
                "GotoStartFailedOrUncertain",
                incident.IssueCode);

            Assert.Equal(
                "SafetyStopCommandSent",
                incident.Detail);

            Assert.NotNull(incident.StatusAtIncident);

            Assert.Equal(
                "COM17",
                incident.StatusAtIncident!.ConfiguredComPort);

            Assert.Equal(
                2,
                incident.StatusAtIncident.ConnectedAscomClientCount);

            Assert.True(
                incident.StatusAtIncident.CachedHardwareConnected);

            Assert.Equal(
                "moving",
                incident.StatusAtIncident.GotoState);

            Assert.Equal(
                "primaryPositive",
                incident.StatusAtIncident.MoveAxisState);

            Assert.True(
                incident.StatusAtIncident.IsCachedMotionActive);

            RapUpEventContextWireRecord beforeWire =
                Assert.Single(incident.BeforeIncident!);

            Assert.Equal(
                "Connection",
                beforeWire.Category);

            Assert.Equal(
                "Connected",
                beforeWire.Code);

            Assert.Null(beforeWire.Detail);

            RapUpEventContextWireRecord afterWire =
                Assert.Single(incident.AfterIncident!);

            Assert.Equal(
                "GOTO",
                afterWire.Category);

            Assert.Equal(
                "Stopping",
                afterWire.Code);

            Assert.Equal(
                "detail-after",
                afterWire.Detail);
        }

        [Fact]
        public void CreateSnapshotResponse_PreservesUnavailableNestedValues()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            object rapUp =
                CreateRapUp(
                    reflection,
                    DateTime.UtcNow,
                    "MoveAxisStartFailedOrUncertain",
                    "SafetyStopCommandFailed",
                    null,
                    null,
                    null);

            RapUpSnapshotResponseWireMessage response =
                CreateSnapshotResponse(
                    reflection,
                    new[] { rapUp });

            RapUpIncidentWireRecord incident =
                Assert.Single(response.Incidents!);

            Assert.Null(incident.StatusAtIncident);
            Assert.Null(incident.BeforeIncident);
            Assert.Null(incident.AfterIncident);
        }

        [Fact]
        public void CreateSnapshotResponse_PreservesEmptyContextArrays()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            object rapUp =
                CreateRapUp(
                    reflection,
                    DateTime.UtcNow,
                    "GotoStartFailedOrUncertain",
                    null,
                    null,
                    Array.Empty<object>(),
                    Array.Empty<object>());

            RapUpSnapshotResponseWireMessage response =
                CreateSnapshotResponse(
                    reflection,
                    new[] { rapUp });

            RapUpIncidentWireRecord incident =
                Assert.Single(response.Incidents!);

            Assert.NotNull(incident.BeforeIncident);
            Assert.Empty(incident.BeforeIncident!);

            Assert.NotNull(incident.AfterIncident);
            Assert.Empty(incident.AfterIncident!);
        }

        [Theory]
        [InlineData("Unknown", "unknown")]
        [InlineData("Idle", "idle")]
        [InlineData("Starting", "starting")]
        [InlineData("Moving", "moving")]
        [InlineData("Settling", "settling")]
        [InlineData("Stopping", "stopping")]
        public void CreateSnapshotResponse_MapsEveryGotoState(
            string internalState,
            string expectedToken)
        {
            DriverReflection reflection =
                DriverReflection.Load();

            object status =
                reflection.CreateStatusSnapshot(
                    DateTime.UtcNow,
                    0,
                    null,
                    false,
                    internalState,
                    "Idle");

            object rapUp =
                CreateRapUp(
                    reflection,
                    DateTime.UtcNow,
                    "GotoStartFailedOrUncertain",
                    null,
                    status,
                    Array.Empty<object>(),
                    Array.Empty<object>());

            RapUpSnapshotResponseWireMessage response =
                CreateSnapshotResponse(
                    reflection,
                    new[] { rapUp });

            Assert.Equal(
                expectedToken,
                Assert.Single(response.Incidents!)
                    .StatusAtIncident!
                    .GotoState);
        }

        [Theory]
        [InlineData("Unknown", "unknown")]
        [InlineData("Idle", "idle")]
        [InlineData("PrimaryPositive", "primaryPositive")]
        [InlineData("PrimaryNegative", "primaryNegative")]
        [InlineData("PrimaryStopping", "primaryStopping")]
        [InlineData("SecondaryPositive", "secondaryPositive")]
        [InlineData("SecondaryNegative", "secondaryNegative")]
        [InlineData("SecondaryStopping", "secondaryStopping")]
        public void CreateSnapshotResponse_MapsEveryMoveAxisState(
            string internalState,
            string expectedToken)
        {
            DriverReflection reflection =
                DriverReflection.Load();

            object status =
                reflection.CreateStatusSnapshot(
                    DateTime.UtcNow,
                    0,
                    null,
                    false,
                    "Idle",
                    internalState);

            object rapUp =
                CreateRapUp(
                    reflection,
                    DateTime.UtcNow,
                    "MoveAxisStartFailedOrUncertain",
                    null,
                    status,
                    Array.Empty<object>(),
                    Array.Empty<object>());

            RapUpSnapshotResponseWireMessage response =
                CreateSnapshotResponse(
                    reflection,
                    new[] { rapUp });

            Assert.Equal(
                expectedToken,
                Assert.Single(response.Incidents!)
                    .StatusAtIncident!
                    .MoveAxisState);
        }

        private static RapUpSnapshotResponseWireMessage
            CreateSnapshotResponse(
                DriverReflection reflection,
                object[] rapUps)
        {
            Type adapterType =
                reflection.DriverAssembly.GetType(
                    AdapterTypeName,
                    throwOnError: false) ??
                throw new XunitException(
                    $"Required type '{AdapterTypeName}' was not found.");

            Type rapUpType =
                RequireType(
                    reflection,
                    RapUpTypeName);

            Array typedRapUps =
                Array.CreateInstance(
                    rapUpType,
                    rapUps.Length);

            for (int index = 0;
                 index < rapUps.Length;
                 index++)
            {
                typedRapUps.SetValue(
                    rapUps[index],
                    index);
            }

            MethodInfo method =
                adapterType.GetMethod(
                    "CreateSnapshotResponse",
                    BindingFlags.Static |
                    BindingFlags.NonPublic,
                    null,
                    new[] { typedRapUps.GetType() },
                    null) ??
                throw new XunitException(
                    $"Required method '{AdapterTypeName}.CreateSnapshotResponse' was not found.");

            try
            {
                return Assert.IsType<RapUpSnapshotResponseWireMessage>(
                    method.Invoke(
                        null,
                        new object[] { typedRapUps }));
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

        private static object CreateRapUp(
            DriverReflection reflection,
            DateTime capturedUtc,
            string issueCode,
            string? detail,
            object? statusAtIncident,
            object[]? beforeIncident,
            object[]? afterIncident)
        {
            Type rapUpType =
                RequireType(
                    reflection,
                    RapUpTypeName);

            Type eventContextType =
                RequireType(
                    reflection,
                    EventContextTypeName);

            ConstructorInfo constructor =
                rapUpType
                    .GetConstructors(InstanceMemberFlags)
                    .Single();

            return constructor.Invoke(
                new object?[]
                {
                    capturedUtc,
                    issueCode,
                    detail,
                    statusAtIncident,
                    CreateTypedArray(
                        eventContextType,
                        beforeIncident),
                    CreateTypedArray(
                        eventContextType,
                        afterIncident)
                });
        }

        private static object CreateEventContext(
            DriverReflection reflection,
            DateTime capturedUtc,
            string category,
            string code,
            string? detail)
        {
            Type eventContextType =
                RequireType(
                    reflection,
                    EventContextTypeName);

            ConstructorInfo constructor =
                eventContextType
                    .GetConstructors(InstanceMemberFlags)
                    .Single();

            return constructor.Invoke(
                new object?[]
                {
                    capturedUtc,
                    category,
                    code,
                    detail
                });
        }

        private static Array? CreateTypedArray(
            Type elementType,
            object[]? values)
        {
            if (values == null)
            {
                return null;
            }

            Array array =
                Array.CreateInstance(
                    elementType,
                    values.Length);

            for (int index = 0;
                 index < values.Length;
                 index++)
            {
                array.SetValue(
                    values[index],
                    index);
            }

            return array;
        }

        private static Type RequireType(
            DriverReflection reflection,
            string fullName)
        {
            return reflection.DriverAssembly.GetType(
                       fullName,
                       throwOnError: false) ??
                   throw new XunitException(
                       $"Required type '{fullName}' was not found.");
        }
    }
}