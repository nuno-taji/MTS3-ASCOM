using System;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using MTS3.Core.Protocol;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class FramingHardwareStopReadBoundaryTests
    {
        [Fact]
        public void Idle_Progress_DoesNotReadCoordinatesAndReturnsFalse()
        {
            using (var context = new DriverTestContext())
            {
                bool confirmed =
                    InvokeProgressFramingStop(
                        context.Reflection);

                Assert.False(confirmed);

                Assert.Empty(
                    context.Fake.Commands);

                Assert.Equal(
                    "Idle",
                    ReadFramingStateName(context));
            }
        }

        [Fact]
        public void Stopping_FirstProgress_ReadsRaThenDecAndStoresBaseline()
        {
            using (var context = new DriverTestContext())
            {
                SetFramingState(
                    context,
                    "Stopping");

                SeedEmptyMonitoringState(context);

                context.Fake.EnqueueResult(
                    TransportOperationKind.SendAndReadTerminated,
                    Lx200Commands.GetRightAscension,
                    "12:30:00");

                context.Fake.EnqueueResult(
                    TransportOperationKind.SendAndReadTerminated,
                    Lx200Commands.GetDeclination,
                    "-11:47:30");

                bool confirmed =
                    InvokeProgressFramingStop(
                        context.Reflection);

                Assert.False(confirmed);

                Assert.Collection(
                    context.Fake.Commands,
                    command => Assert.Equal(
                        Lx200Commands.GetRightAscension,
                        command),
                    command => Assert.Equal(
                        Lx200Commands.GetDeclination,
                        command));

                Assert.Equal(
                    "Stopping",
                    ReadFramingStateName(context));

                Assert.True(
                    context.Scope.ReadHardwareField<bool>(
                        TelescopeHardwareMembers
                            .HasPreviousFramingCoordinates));

                Assert.Equal(
                    12.5,
                    context.Scope.ReadHardwareField<double>(
                        TelescopeHardwareMembers
                            .PreviousFramingRightAscension),
                    precision: 8);

                Assert.Equal(
                    -11.7916666667,
                    context.Scope.ReadHardwareField<double>(
                        TelescopeHardwareMembers
                            .PreviousFramingDeclination),
                    precision: 8);

                Assert.NotEqual(
                    DateTime.MinValue,
                    context.Scope.ReadHardwareField<DateTime>(
                        TelescopeHardwareMembers
                            .LastFramingMotionUtc));
            }
        }

        [Fact]
        public void Stopping_RaReadFailure_PreservesMonitoringState()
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
                        1,
                        2,
                        3,
                        DateTimeKind.Utc);

                SeedMonitoringState(
                    context,
                    true,
                    7.25,
                    22.5,
                    preservedLastMotionUtc);

                var expected =
                    new InvalidOperationException(
                        "scripted Framing RA read failure");

                context.Fake.EnqueueException(
                    TransportOperationKind.SendAndReadTerminated,
                    Lx200Commands.GetRightAscension,
                    expected);

                Exception actual =
                    Record.Exception(
                        () => InvokeProgressFramingStop(
                            context.Reflection));

                Assert.Same(
                    expected,
                    actual);

                Assert.Collection(
                    context.Fake.Commands,
                    command => Assert.Equal(
                        Lx200Commands.GetRightAscension,
                        command));

                Assert.Equal(
                    "Stopping",
                    ReadFramingStateName(context));

                Assert.True(
                    context.Scope.ReadHardwareField<bool>(
                        TelescopeHardwareMembers
                            .HasPreviousFramingCoordinates));

                Assert.Equal(
                    7.25,
                    context.Scope.ReadHardwareField<double>(
                        TelescopeHardwareMembers
                            .PreviousFramingRightAscension));

                Assert.Equal(
                    22.5,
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

        [Fact]
        public void Stopping_RaSucceedsButDecReadFails_DoesNotPartiallyStoreBaseline()
        {
            using (var context = new DriverTestContext())
            {
                SetFramingState(
                    context,
                    "Stopping");

                SeedEmptyMonitoringState(context);

                context.Fake.EnqueueResult(
                    TransportOperationKind.SendAndReadTerminated,
                    Lx200Commands.GetRightAscension,
                    "12:30:00");

                var expected =
                    new InvalidOperationException(
                        "scripted Framing Dec read failure");

                context.Fake.EnqueueException(
                    TransportOperationKind.SendAndReadTerminated,
                    Lx200Commands.GetDeclination,
                    expected);

                Exception actual =
                    Record.Exception(
                        () => InvokeProgressFramingStop(
                            context.Reflection));

                Assert.Same(
                    expected,
                    actual);

                Assert.Collection(
                    context.Fake.Commands,
                    command => Assert.Equal(
                        Lx200Commands.GetRightAscension,
                        command),
                    command => Assert.Equal(
                        Lx200Commands.GetDeclination,
                        command));

                Assert.Equal(
                    "Stopping",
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

        private static bool InvokeProgressFramingStop(
            DriverReflection reflection)
        {
            object? result =
                reflection.InvokeHardwareMethod(
                    "ProgressFramingStop",
                    Type.EmptyTypes);

            return Assert.IsType<bool>(
                result);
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

        private static void SeedEmptyMonitoringState(
            DriverTestContext context)
        {
            SeedMonitoringState(
                context,
                false,
                0.0,
                0.0,
                DateTime.MinValue);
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
