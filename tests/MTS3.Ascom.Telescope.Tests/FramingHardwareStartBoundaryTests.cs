using System;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using MTS3.Core.FramingProtocol;
using MTS3.Core.Protocol;
using MTS3.Core.Safety;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class FramingHardwareStartBoundaryTests
    {
        [Fact]
        public void Disconnected_RequestIsRejectedWithoutMountCommand()
        {
            using (var context = new DriverTestContext())
            {
                context.Scope.SetFakeConnectedState(false);

                bool accepted =
                    InvokeTryStartFraming(
                        context.Reflection,
                        CreateFastStartMessage());

                Assert.False(accepted);
                Assert.Empty(context.Fake.Commands);
            }
        }

        [Fact]
        public void GotoActive_RequestIsRejectedWithoutMountCommand()
        {
            using (var context = new DriverTestContext())
            {
                context.Scope.WriteSlewTrackingState(
                    "Moving");

                bool accepted =
                    InvokeTryStartFraming(
                        context.Reflection,
                        CreateFastStartMessage());

                Assert.False(accepted);
                Assert.Empty(context.Fake.Commands);
                Assert.Equal(
                    "Moving",
                    context.Scope.SlewTrackingStateName);
            }
        }

        [Fact]
        public void MoveAxisActive_RequestIsRejectedWithoutMountCommand()
        {
            using (var context = new DriverTestContext())
            {
                context.Scope.WriteMoveAxisState(
                    MoveAxisState.PrimaryPositive);

                bool accepted =
                    InvokeTryStartFraming(
                        context.Reflection,
                        CreateFastStartMessage());

                Assert.False(accepted);
                Assert.Empty(context.Fake.Commands);
                Assert.Equal(
                    MoveAxisState.PrimaryPositive,
                    context.Scope.MoveAxisState);
            }
        }

        [Fact]
        public void FramingStopping_RequestIsRejectedWithoutMountCommand()
        {
            using (var context = new DriverTestContext())
            {
                object stopping =
                    context.Reflection.ReadPrivateEnumValue(
                        "FramingHardwareState",
                        "Stopping");

                context.Scope.WriteHardwareField(
                    TelescopeHardwareMembers.FramingHardwareState,
                    stopping);

                bool accepted =
                    InvokeTryStartFraming(
                        context.Reflection,
                        CreateFastStartMessage());

                Assert.False(accepted);
                Assert.Empty(context.Fake.Commands);
            }
        }

        [Fact]
        public void ConnectedIdle_FastPrimaryPositive_StartsOnceAndRejectsDuplicate()
        {
            using (var context = new DriverTestContext())
            {
                context.Fake.EnqueueResult(
                    TransportOperationKind.Send,
                    Lx200Commands.SelectFindSpeed);

                context.Fake.EnqueueResult(
                    TransportOperationKind.Send,
                    Lx200Commands.MoveEast);

                FramingStartWireMessage message =
                    CreateFastStartMessage();

                bool firstAccepted =
                    InvokeTryStartFraming(
                        context.Reflection,
                        message);

                Assert.True(firstAccepted);

                Assert.Collection(
                    context.Fake.Commands,
                    command => Assert.Equal(
                        Lx200Commands.SelectFindSpeed,
                        command),
                    command => Assert.Equal(
                        Lx200Commands.MoveEast,
                        command));

                bool secondAccepted =
                    InvokeTryStartFraming(
                        context.Reflection,
                        message);

                Assert.False(secondAccepted);

                Assert.Collection(
                    context.Fake.Commands,
                    command => Assert.Equal(
                        Lx200Commands.SelectFindSpeed,
                        command),
                    command => Assert.Equal(
                        Lx200Commands.MoveEast,
                        command));
            }
        }

        [Fact]
        public void ConnectedIdle_FastPrimaryNegative_StartsWest()
        {
            AssertFastStartSendsDirection(
                FramingWireProtocol.AxisPrimary,
                FramingWireProtocol.DirectionNegative,
                Lx200Commands.MoveWest);
        }

        [Fact]
        public void ConnectedIdle_FastSecondaryPositive_StartsNorth()
        {
            AssertFastStartSendsDirection(
                FramingWireProtocol.AxisSecondary,
                FramingWireProtocol.DirectionPositive,
                Lx200Commands.MoveNorth);
        }

        [Fact]
        public void ConnectedIdle_FastSecondaryNegative_StartsSouth()
        {
            AssertFastStartSendsDirection(
                FramingWireProtocol.AxisSecondary,
                FramingWireProtocol.DirectionNegative,
                Lx200Commands.MoveSouth);
        }

        [Fact]
        public void ConnectedIdle_FinePrimaryPositive_SelectsCenterSpeedAndStartsEast()
        {
            using (var context = new DriverTestContext())
            {
                context.Fake.EnqueueResult(
                    TransportOperationKind.Send,
                    Lx200Commands.SelectCenterSpeed);

                context.Fake.EnqueueResult(
                    TransportOperationKind.Send,
                    Lx200Commands.MoveEast);

                bool accepted =
                    InvokeTryStartFraming(
                        context.Reflection,
                        new FramingStartWireMessage(
                            FramingWireProtocol.ProtocolVersion,
                            FramingWireProtocol.StartKind,
                            "Framing-fine-start-test-session",
                            FramingWireProtocol.AxisPrimary,
                            FramingWireProtocol.DirectionPositive,
                            FramingWireProtocol.SpeedFine));

                Assert.True(accepted);

                Assert.Collection(
                    context.Fake.Commands,
                    command => Assert.Equal(
                        Lx200Commands.SelectCenterSpeed,
                        command),
                    command => Assert.Equal(
                        Lx200Commands.MoveEast,
                        command));
            }
        }

        private static void AssertFastStartSendsDirection(
            string axis,
            string direction,
            string expectedDirectionCommand)
        {
            using (var context = new DriverTestContext())
            {
                context.Fake.EnqueueResult(
                    TransportOperationKind.Send,
                    Lx200Commands.SelectFindSpeed);

                context.Fake.EnqueueResult(
                    TransportOperationKind.Send,
                    expectedDirectionCommand);

                bool accepted =
                    InvokeTryStartFraming(
                        context.Reflection,
                        CreateFastStartMessage(
                            axis,
                            direction));

                Assert.True(accepted);

                Assert.Collection(
                    context.Fake.Commands,
                    command => Assert.Equal(
                        Lx200Commands.SelectFindSpeed,
                        command),
                    command => Assert.Equal(
                        expectedDirectionCommand,
                        command));
            }
        }
        private static FramingStartWireMessage
            CreateFastStartMessage()
        {
            return
                CreateFastStartMessage(
                    FramingWireProtocol.AxisPrimary,
                    FramingWireProtocol.DirectionPositive);
        }

        private static FramingStartWireMessage
            CreateFastStartMessage(
                string axis,
                string direction)
        {
            return
                new FramingStartWireMessage(
                    FramingWireProtocol.ProtocolVersion,
                    FramingWireProtocol.StartKind,
                    "FC-4B0-test-session",
                    axis,
                    direction,
                    FramingWireProtocol.SpeedFast);
        }

        private static bool
            InvokeTryStartFraming(
                DriverReflection reflection,
                FramingStartWireMessage message)
        {
            object? result =
                reflection.InvokeHardwareMethod(
                    "TryStartFraming",
                    new[]
                    {
                        typeof(FramingStartWireMessage)
                    },
                    message);

            return
                Assert.IsType<bool>(
                    result);
        }

        private sealed class DriverTestContext : IDisposable
        {
            internal DriverTestContext()
            {
                Reflection =
                    DriverReflection.Load();

                Scope =
                    TelescopeHardwareStateScope.Create(
                        Reflection);

                Fake =
                    new ScriptedMountTransport();

                Protocol =
                    new Lx200Protocol(
                        Fake);

                Scope.InjectProtocol(
                    Protocol);

                Fake.EnqueueResult(
                    TransportOperationKind.Connect,
                    null);

                Protocol.Connect();

                Scope.SetFakeConnectedState(
                    true);
            }

            internal DriverReflection Reflection { get; }

            internal TelescopeHardwareStateScope Scope { get; }

            internal ScriptedMountTransport Fake { get; }

            private Lx200Protocol Protocol { get; }

            public void Dispose()
            {
                try
                {
                    Scope.Dispose();
                }
                finally
                {
                    Fake.Dispose();
                }
            }
        }
    }
}
