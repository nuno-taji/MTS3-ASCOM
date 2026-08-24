using System;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using MTS3.Core.Communication;
using MTS3.Core.Protocol;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class FramingHardwareDisposeTests
    {
        [Fact]
        public void FramingActive_HardwareDispose_StopsDisconnectsAndResetsFramingState()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            // TelescopeHardware.Dispose() intentionally tears down global
            // hardware resources. This test is therefore run alone in its
            // own VSTest process and does not restore the hardware singleton.
            TelescopeHardwareStateScope scope =
                TelescopeHardwareStateScope.Create(
                    reflection);

            var fake =
                new ScriptedMountTransport();

            try
            {
                var protocol =
                    new Lx200Protocol(
                        fake);

                scope.InjectProtocol(
                    protocol);

                fake.EnqueueResult(
                    TransportOperationKind.Connect,
                    null);

                protocol.Connect();

                scope.SetFakeConnectedState(
                    true);

                object active =
                    reflection.ReadPrivateEnumValue(
                        "FramingHardwareState",
                        "Active");

                scope.WriteHardwareField(
                    TelescopeHardwareMembers.FramingHardwareState,
                    active);

                DateTime seededLastMotionUtc =
                    new DateTime(
                        2026,
                        8,
                        24,
                        5,
                        6,
                        7,
                        DateTimeKind.Utc);

                scope.WriteHardwareField(
                    TelescopeHardwareMembers.HasPreviousFramingCoordinates,
                    true);

                scope.WriteHardwareField(
                    TelescopeHardwareMembers.PreviousFramingRightAscension,
                    8.75);

                scope.WriteHardwareField(
                    TelescopeHardwareMembers.PreviousFramingDeclination,
                    -23.5);

                scope.WriteHardwareField(
                    TelescopeHardwareMembers.LastFramingMotionUtc,
                    seededLastMotionUtc);

                fake.EnqueueResult(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion);

                fake.EnqueueResult(
                    TransportOperationKind.Disconnect,
                    null);

                Exception actual =
                    Record.Exception(
                        () => reflection.InvokeHardwareMethod(
                            "Dispose",
                            Type.EmptyTypes));

                Assert.Null(
                    actual);

                Assert.Collection(
                    fake.Operations,
                    operation =>
                    {
                        Assert.Equal(
                            TransportOperationKind.Connect,
                            operation.Kind);

                        Assert.Null(
                            operation.Command);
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

                        Assert.Null(
                            operation.Command);
                    });

                object framingState =
                    reflection.ReadHardwareField<object>(
                        TelescopeHardwareMembers.FramingHardwareState);

                Assert.Equal(
                    "Idle",
                    framingState.ToString());

                Assert.False(
                    reflection.ReadHardwareField<bool>(
                        TelescopeHardwareMembers.HasPreviousFramingCoordinates));

                Assert.Equal(
                    0.0,
                    reflection.ReadHardwareField<double>(
                        TelescopeHardwareMembers.PreviousFramingRightAscension));

                Assert.Equal(
                    0.0,
                    reflection.ReadHardwareField<double>(
                        TelescopeHardwareMembers.PreviousFramingDeclination));

                Assert.Equal(
                    DateTime.MinValue,
                    reflection.ReadHardwareField<DateTime>(
                        TelescopeHardwareMembers.LastFramingMotionUtc));
            }
            finally
            {
                fake.Dispose();

                // Do NOT call scope.Dispose() here.
                // TelescopeHardware.Dispose() has already disposed/nullified
                // global logger and ASCOM utility objects. This entire test
                // runs in an isolated VSTest process that exits immediately.
            }
        }
    }
}
