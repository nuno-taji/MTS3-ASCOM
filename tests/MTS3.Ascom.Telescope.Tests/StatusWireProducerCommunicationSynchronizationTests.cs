using System;
using System.Reflection;
using System.Text;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using MTS3.Core.StatusProtocol;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class
        StatusWireProducerCommunicationSynchronizationTests
    {
        private const BindingFlags InstanceMemberFlags =
            BindingFlags.Instance |
            BindingFlags.Public |
            BindingFlags.NonPublic;

        private const BindingFlags StaticMemberFlags =
            BindingFlags.Static |
            BindingFlags.Public |
            BindingFlags.NonPublic;

        private static readonly UTF8Encoding Utf8WithoutBom =
            new UTF8Encoding(
                false,
                true);

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void CreateMessage_PropagatesCommunicationSynchronized(
            bool expected)
        {
            StatusWireMessage message =
                CreateMessage(
                    expected);

            PropertyInfo? property =
                typeof(StatusWireMessage).GetProperty(
                    "CommunicationSynchronized",
                    BindingFlags.Instance |
                    BindingFlags.Public);

            Assert.NotNull(
                property);

            Assert.Equal(
                (bool?)expected,
                (bool?)property!.GetValue(
                    message));

            string json =
                Utf8WithoutBom.GetString(
                    StatusWireCodec.SerializeStatus(
                        message));

            string expectedFragment =
                "\"communicationSynchronized\":" +
                (expected
                    ? "true"
                    : "false");

            Assert.Contains(
                expectedFragment,
                json,
                StringComparison.Ordinal);
        }

        [Fact]
        public void CreateMessage_PreservesUnknownCommunicationAsNullAndOmitsField()
        {
            StatusWireMessage message =
                CreateMessage(
                    null);

            PropertyInfo? property =
                typeof(StatusWireMessage).GetProperty(
                    "CommunicationSynchronized",
                    BindingFlags.Instance |
                    BindingFlags.Public);

            Assert.NotNull(
                property);

            Assert.Null(
                property!.GetValue(
                    message));

            string json =
                Utf8WithoutBom.GetString(
                    StatusWireCodec.SerializeStatus(
                        message));

            Assert.DoesNotContain(
                "\"communicationSynchronized\"",
                json,
                StringComparison.Ordinal);
        }

        private static StatusWireMessage CreateMessage(
            bool? communicationSynchronized)
        {
            DriverReflection reflection =
                DriverReflection.Load();

            Type snapshotType =
                reflection.DriverAssembly.GetType(
                    "ASCOM.LocalServer.Support.StatusSnapshot",
                    true)!;

            Type gotoStateType =
                reflection.DriverAssembly.GetType(
                    "ASCOM.LocalServer.Support.SupportGotoState",
                    true)!;

            Type moveAxisStateType =
                reflection.DriverAssembly.GetType(
                    "ASCOM.LocalServer.Support.SupportMoveAxisState",
                    true)!;

            Type framingStateType =
                reflection.DriverAssembly.GetType(
                    "ASCOM.LocalServer.Support.SupportFramingState",
                    true)!;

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
                        typeof(bool?),
                        gotoStateType,
                        moveAxisStateType,
                        framingStateType
                    },
                    null);

            Assert.NotNull(
                constructor);

            object snapshot =
                constructor!.Invoke(
                    new object?[]
                    {
                        new DateTime(
                            2026,
                            8,
                            27,
                            1,
                            2,
                            3,
                            DateTimeKind.Utc),
                        1,
                        "COM17",
                        true,
                        communicationSynchronized,
                        Enum.Parse(
                            gotoStateType,
                            "Idle"),
                        Enum.Parse(
                            moveAxisStateType,
                            "Idle"),
                        Enum.Parse(
                            framingStateType,
                            "Idle")
                    });

            Type adapterType =
                reflection.DriverAssembly.GetType(
                    "ASCOM.LocalServer.Support.StatusWireProducerAdapter",
                    true)!;

            MethodInfo? createMessage =
                adapterType.GetMethod(
                    "CreateMessage",
                    StaticMemberFlags);

            Assert.NotNull(
                createMessage);

            return
                Assert.IsType<StatusWireMessage>(
                    createMessage!.Invoke(
                        null,
                        new[]
                        {
                            snapshot
                        }));
        }
    }
}