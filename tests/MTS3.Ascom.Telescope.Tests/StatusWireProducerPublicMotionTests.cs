using System;
using System.Reflection;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using MTS3.Core.StatusProtocol;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class StatusWireProducerPublicMotionTests
    {
        private const BindingFlags InstanceMemberFlags =
            BindingFlags.Instance |
            BindingFlags.Public |
            BindingFlags.NonPublic;

        private const BindingFlags StaticMemberFlags =
            BindingFlags.Static |
            BindingFlags.Public |
            BindingFlags.NonPublic;

        [Theory]
        [InlineData(
            false,
            "Idle",
            "Idle",
            "Idle",
            StatusWireProtocol.PublicMotionUnknown)]
        [InlineData(
            true,
            "Idle",
            "Idle",
            "Idle",
            StatusWireProtocol.PublicMotionTracking)]
        [InlineData(
            true,
            "Moving",
            "Idle",
            "Idle",
            StatusWireProtocol.PublicMotionGoto)]
        [InlineData(
            true,
            "Idle",
            "PrimaryPositive",
            "Idle",
            StatusWireProtocol.PublicMotionManualSlew)]
        [InlineData(
            true,
            "Idle",
            "Idle",
            "Active",
            StatusWireProtocol.PublicMotionFraming)]
        [InlineData(
            true,
            "Idle",
            "Idle",
            "Stopping",
            StatusWireProtocol.PublicMotionStopping)]
        public void CreateMessage_MapsSnapshotPublicMotionToWireToken(
            bool connected,
            string gotoState,
            string moveAxisState,
            string framingState,
            string expectedToken)
        {
            DriverReflection reflection =
                DriverReflection.Load();

            Assembly productionAssembly =
                reflection.DriverAssembly;

            Type snapshotType =
                RequireType(
                    productionAssembly,
                    "ASCOM.LocalServer.Support.StatusSnapshot");

            Type gotoType =
                RequireType(
                    productionAssembly,
                    "ASCOM.LocalServer.Support.SupportGotoState");

            Type moveAxisType =
                RequireType(
                    productionAssembly,
                    "ASCOM.LocalServer.Support.SupportMoveAxisState");

            Type framingType =
                RequireType(
                    productionAssembly,
                    "ASCOM.LocalServer.Support.SupportFramingState");

            ConstructorInfo? constructor =
                snapshotType.GetConstructor(
                    InstanceMemberFlags,
                    null,
                    new[]
                    {
                        typeof(DateTime),
                        typeof(int),
                        typeof(string),
                        typeof(bool),
                        gotoType,
                        moveAxisType,
                        framingType
                    },
                    null);

            Assert.NotNull(
                constructor);

            object snapshot =
                constructor!.Invoke(
                    new object[]
                    {
                        new DateTime(
                            2026,
                            8,
                            26,
                            0,
                            0,
                            0,
                            DateTimeKind.Utc),
                        1,
                        "COM4",
                        connected,
                        Enum.Parse(
                            gotoType,
                            gotoState),
                        Enum.Parse(
                            moveAxisType,
                            moveAxisState),
                        Enum.Parse(
                            framingType,
                            framingState)
                    });

            Type adapterType =
                RequireType(
                    productionAssembly,
                    "ASCOM.LocalServer.Support.StatusWireProducerAdapter");

            MethodInfo? createMessage =
                adapterType.GetMethod(
                    "CreateMessage",
                    StaticMemberFlags,
                    null,
                    new[] { snapshotType },
                    null);

            Assert.NotNull(
                createMessage);

            object? result =
                createMessage!.Invoke(
                    null,
                    new[] { snapshot });

            StatusWireMessage message =
                Assert.IsType<StatusWireMessage>(
                    result);

            Assert.Equal(
                expectedToken,
                message.PublicMotion);
        }

        private static Type RequireType(
            Assembly assembly,
            string fullName)
        {
            Type? type =
                assembly.GetType(
                    fullName,
                    false);

            Assert.NotNull(
                type);

            return type!;
        }
    }
}
