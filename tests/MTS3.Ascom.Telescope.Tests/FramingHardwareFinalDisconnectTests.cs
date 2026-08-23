using System;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using MTS3.Core.Communication;
using MTS3.Core.Protocol;
using MTS3.Core.Safety;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class FramingHardwareFinalDisconnectTests
    {
        [Fact]
        public void FramingActive_FinalDisconnect_SendsStopBeforeDisconnect()
        {
            using (var context = new DriverTestContext())
            {
                Guid uniqueId = Guid.NewGuid();

                context.Scope.SeedUniqueIds(uniqueId);
                SetFramingActive(context);

                context.Fake.EnqueueResult(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion);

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
                        Assert.Null(operation.Command);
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
                        Assert.Null(operation.Command);
                    });
            }
        }

        [Fact]
        public void FramingActive_FinalDisconnect_ResetsFramingHardwareState()
        {
            using (var context = new DriverTestContext())
            {
                Guid uniqueId = Guid.NewGuid();

                context.Scope.SeedUniqueIds(uniqueId);

                // Existing GOTO activity guarantees that the current
                // final-disconnect path already sends :Q#.
                context.Scope.WriteSlewTrackingState(
                    "Moving");

                SetFramingActive(context);

                context.Fake.EnqueueResult(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion);

                context.Fake.EnqueueResult(
                    TransportOperationKind.Disconnect,
                    null);

                Exception actual =
                    Record.Exception(
                        () => context.Reflection
                            .InvokeFinalDisconnect(uniqueId));

                Assert.Null(actual);

                object framingState =
                    context.Scope.ReadHardwareField<object>(
                        TelescopeHardwareMembers.FramingHardwareState);

                Assert.Equal(
                    "Idle",
                    framingState.ToString());
            }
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
