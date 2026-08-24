using System;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using MTS3.Core.Protocol;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class FramingHardwareFinalDisconnectCleanupTests
    {
        [Fact]
        public void FramingStopping_FinalDisconnect_DoesNotResendStopAndClearsMonitoringBookkeeping()
        {
            using (var context = new DriverTestContext())
            {
                Guid uniqueId =
                    Guid.NewGuid();

                context.Scope.SeedUniqueIds(
                    uniqueId);

                SetFramingState(
                    context,
                    "Stopping");

                DateTime seededLastMotionUtc =
                    new DateTime(
                        2026,
                        8,
                        24,
                        4,
                        5,
                        6,
                        DateTimeKind.Utc);

                context.Scope.WriteHardwareField(
                    TelescopeHardwareMembers
                        .HasPreviousFramingCoordinates,
                    true);

                context.Scope.WriteHardwareField(
                    TelescopeHardwareMembers
                        .PreviousFramingRightAscension,
                    10.25);

                context.Scope.WriteHardwareField(
                    TelescopeHardwareMembers
                        .PreviousFramingDeclination,
                    -18.5);

                context.Scope.WriteHardwareField(
                    TelescopeHardwareMembers
                        .LastFramingMotionUtc,
                    seededLastMotionUtc);

                context.Fake.EnqueueResult(
                    TransportOperationKind.Disconnect,
                    null);

                Exception actual =
                    Record.Exception(
                        () => context.Reflection
                            .InvokeFinalDisconnect(uniqueId));

                Assert.Null(actual);

                Assert.Collection(
                    context.Fake.Operations,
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
                            TransportOperationKind.Disconnect,
                            operation.Kind);

                        Assert.Null(
                            operation.Command);
                    });

                Assert.Empty(
                    context.Fake.Commands);

                Assert.Equal(
                    "Idle",
                    ReadFramingStateName(context));

                Assert.False(
                    context.Scope.ReadHardwareField<bool>(
                        TelescopeHardwareMembers
                            .HasPreviousFramingCoordinates));

                Assert.Equal(
                    0.0,
                    context.Scope.ReadHardwareField<double>(
                        TelescopeHardwareMembers
                            .PreviousFramingRightAscension));

                Assert.Equal(
                    0.0,
                    context.Scope.ReadHardwareField<double>(
                        TelescopeHardwareMembers
                            .PreviousFramingDeclination));

                Assert.Equal(
                    DateTime.MinValue,
                    context.Scope.ReadHardwareField<DateTime>(
                        TelescopeHardwareMembers
                            .LastFramingMotionUtc));
            }
        }

        private static void SetFramingState(
            DriverTestContext context,
            string stateName)
        {
            object state =
                context.Reflection.ReadPrivateEnumValue(
                    "FramingHardwareState",
                    stateName);

            context.Scope.WriteHardwareField(
                TelescopeHardwareMembers
                    .FramingHardwareState,
                state);
        }

        private static string ReadFramingStateName(
            DriverTestContext context)
        {
            object state =
                context.Scope.ReadHardwareField<object>(
                    TelescopeHardwareMembers
                        .FramingHardwareState);

            return state.ToString();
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
