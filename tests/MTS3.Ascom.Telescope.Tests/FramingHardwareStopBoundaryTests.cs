using System;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using MTS3.Core.Protocol;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class FramingHardwareStopBoundaryTests
    {
        [Fact]
        public void Idle_Stop_DoesNotSendMountCommand()
        {
            using (var context = new DriverTestContext())
            {
                Exception actual =
                    Record.Exception(
                        () => InvokeStopFraming(
                            context.Reflection));

                Assert.Null(actual);

                Assert.Empty(
                    context.Fake.Commands);

                Assert.Equal(
                    "Idle",
                    ReadFramingStateName(context));
            }
        }

        [Fact]
        public void Active_Stop_SendsStopAndEntersStopping()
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
                        () => InvokeStopFraming(
                            context.Reflection));

                Assert.Null(actual);

                Assert.Collection(
                    context.Fake.Commands,
                    command => Assert.Equal(
                        Lx200Commands.StopAllMotion,
                        command));

                Assert.Equal(
                    "Stopping",
                    ReadFramingStateName(context));
            }
        }

        [Fact]
        public void Stopping_Stop_DoesNotResendStop()
        {
            using (var context = new DriverTestContext())
            {
                SetFramingState(
                    context,
                    "Stopping");

                Exception actual =
                    Record.Exception(
                        () => InvokeStopFraming(
                            context.Reflection));

                Assert.Null(actual);

                Assert.Empty(
                    context.Fake.Commands);

                Assert.Equal(
                    "Stopping",
                    ReadFramingStateName(context));
            }
        }

        [Fact]
        public void Active_StopFailure_RemainsActive()
        {
            using (var context = new DriverTestContext())
            {
                SetFramingState(
                    context,
                    "Active");

                var expected =
                    new InvalidOperationException(
                        "scripted Framing stop failure");

                context.Fake.EnqueueException(
                    TransportOperationKind.Send,
                    Lx200Commands.StopAllMotion,
                    expected);

                Exception actual =
                    Record.Exception(
                        () => InvokeStopFraming(
                            context.Reflection));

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
            }
        }

        private static void InvokeStopFraming(
            DriverReflection reflection)
        {
            reflection.InvokeHardwareMethod(
                "StopFraming",
                Type.EmptyTypes);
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

                // These are ordinary StopFraming tests while a normal
                // ASCOM hardware owner is still connected. Without a live
                // unique ID, Active + connected protocol intentionally
                // represents the retained final-disconnect safety state.
                Scope.SeedUniqueIds(
                    Guid.NewGuid());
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
