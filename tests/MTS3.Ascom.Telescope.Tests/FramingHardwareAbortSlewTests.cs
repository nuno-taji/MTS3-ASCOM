using System;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using MTS3.Core.Protocol;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class FramingHardwareAbortSlewTests
    {
        [Fact]
        public void FramingActive_AbortSlew_SendsStopAndEntersStopping()
        {
            using (var context = new DriverTestContext())
            {
                SetFramingState(
                    context,
                    "Active");

                context.Fake.EnqueueResult(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion);

                Exception actual =
                    Record.Exception(
                        () => context.Reflection.InvokeAbortSlew());

                Assert.Null(actual);

                Assert.Collection(
                    context.Fake.Commands,
                    command => Assert.Equal(
                        Lx200Commands.StopAllMotion,
                        command));

                Assert.Equal(
                    "Stopping",
                    ReadFramingStateName(context));

                Assert.False(
                    context.Scope.ReadHardwareField<bool>(
                        TelescopeHardwareMembers
                            .HasPreviousFramingCoordinates));

                Assert.Equal(
                    DateTime.MinValue,
                    context.Scope.ReadHardwareField<DateTime>(
                        TelescopeHardwareMembers
                            .LastFramingMotionUtc));
            }
        }

        [Fact]
        public void FramingActive_AbortSlew_StopFailure_RemainsActive()
        {
            using (var context = new DriverTestContext())
            {
                SetFramingState(
                    context,
                    "Active");

                SeedMonitoringState(
                    context,
                    true,
                    8.5,
                    -12.25,
                    new DateTime(
                        2026,
                        8,
                        24,
                        2,
                        3,
                        4,
                        DateTimeKind.Utc));

                var expected =
                    new InvalidOperationException(
                        "scripted AbortSlew Framing stop failure");

                context.Fake.EnqueueException(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion,
                    expected);

                Exception actual =
                    Record.Exception(
                        () => context.Reflection.InvokeAbortSlew());

                Assert.Same(
                    expected,
                    actual);

                Assert.Collection(
                    context.Fake.Commands,
                    command => Assert.Equal(
                        Lx200Commands.StopAllMotion,
                        command));

                Assert.Equal(
                    "Active",
                    ReadFramingStateName(context));

                Assert.True(
                    context.Scope.ReadHardwareField<bool>(
                        TelescopeHardwareMembers
                            .HasPreviousFramingCoordinates));

                Assert.Equal(
                    8.5,
                    context.Scope.ReadHardwareField<double>(
                        TelescopeHardwareMembers
                            .PreviousFramingRightAscension));

                Assert.Equal(
                    -12.25,
                    context.Scope.ReadHardwareField<double>(
                        TelescopeHardwareMembers
                            .PreviousFramingDeclination));
            }
        }

        [Fact]
        public void FramingStopping_AbortSlew_DoesNotResendStop()
        {
            using (var context = new DriverTestContext())
            {
                SetFramingState(
                    context,
                    "Stopping");

                DateTime preservedLastMotionUtc =
                    new DateTime(
                        2026,
                        8,
                        24,
                        3,
                        4,
                        5,
                        DateTimeKind.Utc);

                SeedMonitoringState(
                    context,
                    true,
                    9.25,
                    17.5,
                    preservedLastMotionUtc);

                Exception actual =
                    Record.Exception(
                        () => context.Reflection.InvokeAbortSlew());

                Assert.Null(actual);

                Assert.Empty(
                    context.Fake.Commands);

                Assert.Equal(
                    "Stopping",
                    ReadFramingStateName(context));

                Assert.True(
                    context.Scope.ReadHardwareField<bool>(
                        TelescopeHardwareMembers
                            .HasPreviousFramingCoordinates));

                Assert.Equal(
                    9.25,
                    context.Scope.ReadHardwareField<double>(
                        TelescopeHardwareMembers
                            .PreviousFramingRightAscension));

                Assert.Equal(
                    17.5,
                    context.Scope.ReadHardwareField<double>(
                        TelescopeHardwareMembers
                            .PreviousFramingDeclination));

                Assert.Equal(
                    preservedLastMotionUtc,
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
                TelescopeHardwareMembers.FramingHardwareState,
                state);
        }

        private static string ReadFramingStateName(
            DriverTestContext context)
        {
            object state =
                context.Scope.ReadHardwareField<object>(
                    TelescopeHardwareMembers.FramingHardwareState);

            return state.ToString();
        }

        private static void SeedMonitoringState(
            DriverTestContext context,
            bool hasPreviousCoordinates,
            double previousRightAscension,
            double previousDeclination,
            DateTime lastMotionUtc)
        {
            context.Scope.WriteHardwareField(
                TelescopeHardwareMembers
                    .HasPreviousFramingCoordinates,
                hasPreviousCoordinates);

            context.Scope.WriteHardwareField(
                TelescopeHardwareMembers
                    .PreviousFramingRightAscension,
                previousRightAscension);

            context.Scope.WriteHardwareField(
                TelescopeHardwareMembers
                    .PreviousFramingDeclination,
                previousDeclination);

            context.Scope.WriteHardwareField(
                TelescopeHardwareMembers
                    .LastFramingMotionUtc,
                lastMotionUtc);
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
