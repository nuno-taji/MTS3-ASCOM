using System;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using MTS3.Core.Communication;
using MTS3.Core.Protocol;
using MTS3.Core.Safety;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class FramingHardwareMutualExclusionTests
    {
        [Fact]
        public void FramingActive_GotoStartIsRejectedWithoutMountCommand()
        {
            using (var context = new DriverTestContext())
            {
                SetFramingActive(context);

                Exception actual =
                    Record.Exception(
                        () => context.Reflection
                            .InvokeSlewToCoordinatesAsync(
                                12.0,
                                -5.0));

                Assert.NotNull(actual);
                Assert.Equal(
                    "ASCOM.InvalidOperationException",
                    actual.GetType().FullName);

                Assert.Contains(
                    "Framing",
                    actual.Message);

                Assert.Empty(
                    context.Fake.Commands);
            }
        }

        [Fact]
        public void FramingActive_MoveAxisStartIsRejectedWithoutMountCommand()
        {
            using (var context = new DriverTestContext())
            {
                SetFramingActive(context);

                Exception actual =
                    Record.Exception(
                        () => context.Reflection.InvokeMoveAxis(
                            Guid.NewGuid(),
                            "axisPrimary",
                            MoveAxisRatePolicy
                                .SupportedRateDegreesPerSecond));

                Assert.NotNull(actual);
                Assert.Equal(
                    "ASCOM.InvalidOperationException",
                    actual.GetType().FullName);

                Assert.Contains(
                    "Framing",
                    actual.Message);

                Assert.Empty(
                    context.Fake.Commands);
            }
        }

        [Fact]
        public void FramingStopping_GotoStartIsRejectedWithoutMountCommand()
        {
            using (var context = new DriverTestContext())
            {
                SetFramingStopping(context);

                Exception actual =
                    Record.Exception(
                        () => context.Reflection
                            .InvokeSlewToCoordinatesAsync(
                                12.0,
                                -5.0));

                Assert.NotNull(actual);
                Assert.Equal(
                    "ASCOM.InvalidOperationException",
                    actual.GetType().FullName);

                Assert.Contains(
                    "Framing",
                    actual.Message);

                Assert.Empty(
                    context.Fake.Commands);
            }
        }

        [Fact]
        public void FramingStopping_MoveAxisStartIsRejectedWithoutMountCommand()
        {
            using (var context = new DriverTestContext())
            {
                SetFramingStopping(context);

                Exception actual =
                    Record.Exception(
                        () => context.Reflection.InvokeMoveAxis(
                            Guid.NewGuid(),
                            "axisPrimary",
                            MoveAxisRatePolicy
                                .SupportedRateDegreesPerSecond));

                Assert.NotNull(actual);
                Assert.Equal(
                    "ASCOM.InvalidOperationException",
                    actual.GetType().FullName);

                Assert.Contains(
                    "Framing",
                    actual.Message);

                Assert.Empty(
                    context.Fake.Commands);
            }
        }

        [Fact]
        public void FramingActive_SlewToTarget_IsRejectedBeforeMountIo()
        {
            using (var context = new DriverTestContext())
            {
                SetFramingActive(context);

                Exception actual =
                    Record.Exception(
                        () => context.Reflection.InvokeHardwareMethod(
                            "SlewToTarget",
                            Type.EmptyTypes));

                Assert.NotNull(actual);
                Assert.Equal(
                    "ASCOM.InvalidOperationException",
                    actual.GetType().FullName);

                Assert.Contains(
                    "Framing",
                    actual.Message);

                Assert.Empty(
                    context.Fake.Commands);
            }
        }

        [Fact]
        public void FramingActive_SlewToTargetAsync_IsRejectedBeforeMountIo()
        {
            using (var context = new DriverTestContext())
            {
                SetFramingActive(context);

                Exception actual =
                    Record.Exception(
                        () => context.Reflection.InvokeHardwareMethod(
                            "SlewToTargetAsync",
                            Type.EmptyTypes));

                Assert.NotNull(actual);
                Assert.Equal(
                    "ASCOM.InvalidOperationException",
                    actual.GetType().FullName);

                Assert.Contains(
                    "Framing",
                    actual.Message);

                Assert.Empty(
                    context.Fake.Commands);
            }
        }

        [Fact]
        public void FramingStopping_SlewToTarget_IsRejectedBeforeMountIo()
        {
            using (var context = new DriverTestContext())
            {
                SetFramingStopping(context);

                Exception actual =
                    Record.Exception(
                        () => context.Reflection.InvokeHardwareMethod(
                            "SlewToTarget",
                            Type.EmptyTypes));

                Assert.NotNull(actual);
                Assert.Equal(
                    "ASCOM.InvalidOperationException",
                    actual.GetType().FullName);

                Assert.Contains(
                    "Framing",
                    actual.Message);

                Assert.Empty(
                    context.Fake.Commands);
            }
        }

        [Fact]
        public void FramingStopping_SlewToTargetAsync_IsRejectedBeforeMountIo()
        {
            using (var context = new DriverTestContext())
            {
                SetFramingStopping(context);

                Exception actual =
                    Record.Exception(
                        () => context.Reflection.InvokeHardwareMethod(
                            "SlewToTargetAsync",
                            Type.EmptyTypes));

                Assert.NotNull(actual);
                Assert.Equal(
                    "ASCOM.InvalidOperationException",
                    actual.GetType().FullName);

                Assert.Contains(
                    "Framing",
                    actual.Message);

                Assert.Empty(
                    context.Fake.Commands);
            }
        }

        private static void SetFramingStopping(
            DriverTestContext context)
        {
            object stopping =
                context.Reflection.ReadPrivateEnumValue(
                    "FramingHardwareState",
                    "Stopping");

            context.Scope.WriteHardwareField(
                TelescopeHardwareMembers.FramingHardwareState,
                stopping);
        }

        private static void SetFramingActive(
            DriverTestContext context)
        {
            object active =
                context.Reflection.ReadPrivateEnumValue(
                    "FramingHardwareState",
                    "Active");

            context.Scope.WriteHardwareField(
                TelescopeHardwareMembers.FramingHardwareState,
                active);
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
