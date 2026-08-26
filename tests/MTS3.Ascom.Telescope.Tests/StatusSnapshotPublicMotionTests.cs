using System;
using System.Reflection;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class StatusSnapshotPublicMotionTests
    {
        private const BindingFlags InstanceMemberFlags =
            BindingFlags.Instance |
            BindingFlags.Public |
            BindingFlags.NonPublic;

        [Fact]
        public void StatusSnapshot_DerivesUnifiedPublicMotionFromHardwareState()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            Assembly productionAssembly =
                reflection.DriverAssembly;

            Type statusSnapshotType =
                RequireExistingType(
                    productionAssembly,
                    "ASCOM.LocalServer.Support.StatusSnapshot");

            Type gotoStateType =
                RequireExistingType(
                    productionAssembly,
                    "ASCOM.LocalServer.Support.SupportGotoState");

            Type moveAxisStateType =
                RequireExistingType(
                    productionAssembly,
                    "ASCOM.LocalServer.Support.SupportMoveAxisState");

            /*
             * RED boundary:
             * production does not yet expose Framing through the
             * Support snapshot model.
             */
            Type? framingStateType =
                productionAssembly.GetType(
                    "ASCOM.LocalServer.Support.SupportFramingState",
                    false);

            Assert.NotNull(
                framingStateType);

            PropertyInfo? publicMotionProperty =
                statusSnapshotType.GetProperty(
                    "PublicMotion",
                    InstanceMemberFlags);

            Assert.NotNull(
                publicMotionProperty);

            ConstructorInfo? constructor =
                statusSnapshotType.GetConstructor(
                    InstanceMemberFlags,
                    null,
                    new[]
                    {
                        typeof(DateTime),
                        typeof(int),
                        typeof(string),
                        typeof(bool),
                        gotoStateType,
                        moveAxisStateType,
                        framingStateType!
                    },
                    null);

            Assert.NotNull(
                constructor);

            // Disconnected is stronger than all stale motion state.
            Verify(
                constructor!,
                gotoStateType,
                moveAxisStateType,
                framingStateType!,
                publicMotionProperty!,
                false,
                "Stopping",
                "PrimaryPositive",
                "Active",
                "Unknown");

            // Connected and completely idle means normal tracking.
            Verify(
                constructor!,
                gotoStateType,
                moveAxisStateType,
                framingStateType!,
                publicMotionProperty!,
                true,
                "Idle",
                "Idle",
                "Idle",
                "Tracking");

            // GOTO active states.
            Verify(
                constructor!,
                gotoStateType,
                moveAxisStateType,
                framingStateType!,
                publicMotionProperty!,
                true,
                "Starting",
                "Idle",
                "Idle",
                "Goto");

            Verify(
                constructor!,
                gotoStateType,
                moveAxisStateType,
                framingStateType!,
                publicMotionProperty!,
                true,
                "Moving",
                "Idle",
                "Idle",
                "Goto");

            Verify(
                constructor!,
                gotoStateType,
                moveAxisStateType,
                framingStateType!,
                publicMotionProperty!,
                true,
                "Settling",
                "Idle",
                "Idle",
                "Goto");

            // Public MoveAxis is user-facing Manual Slew.
            Verify(
                constructor!,
                gotoStateType,
                moveAxisStateType,
                framingStateType!,
                publicMotionProperty!,
                true,
                "Idle",
                "PrimaryPositive",
                "Idle",
                "ManualSlew");

            Verify(
                constructor!,
                gotoStateType,
                moveAxisStateType,
                framingStateType!,
                publicMotionProperty!,
                true,
                "Idle",
                "SecondaryNegative",
                "Idle",
                "ManualSlew");

            // Center Framing.
            Verify(
                constructor!,
                gotoStateType,
                moveAxisStateType,
                framingStateType!,
                publicMotionProperty!,
                true,
                "Idle",
                "Idle",
                "Active",
                "Framing");

            // Any stopping state is user-facing Stopping.
            Verify(
                constructor!,
                gotoStateType,
                moveAxisStateType,
                framingStateType!,
                publicMotionProperty!,
                true,
                "Stopping",
                "Idle",
                "Idle",
                "Stopping");

            Verify(
                constructor!,
                gotoStateType,
                moveAxisStateType,
                framingStateType!,
                publicMotionProperty!,
                true,
                "Idle",
                "PrimaryStopping",
                "Idle",
                "Stopping");

            Verify(
                constructor!,
                gotoStateType,
                moveAxisStateType,
                framingStateType!,
                publicMotionProperty!,
                true,
                "Idle",
                "Idle",
                "Stopping",
                "Stopping");

            // Stopping is stronger than an otherwise unknown state.
            Verify(
                constructor!,
                gotoStateType,
                moveAxisStateType,
                framingStateType!,
                publicMotionProperty!,
                true,
                "Unknown",
                "Idle",
                "Stopping",
                "Stopping");

            // Unknown internal state is not guessed.
            Verify(
                constructor!,
                gotoStateType,
                moveAxisStateType,
                framingStateType!,
                publicMotionProperty!,
                true,
                "Unknown",
                "Idle",
                "Idle",
                "Unknown");

            Verify(
                constructor!,
                gotoStateType,
                moveAxisStateType,
                framingStateType!,
                publicMotionProperty!,
                true,
                "Idle",
                "Unknown",
                "Idle",
                "Unknown");

            Verify(
                constructor!,
                gotoStateType,
                moveAxisStateType,
                framingStateType!,
                publicMotionProperty!,
                true,
                "Idle",
                "Idle",
                "Unknown",
                "Unknown");

            // Multiple simultaneous active motion kinds are inconsistent.
            Verify(
                constructor!,
                gotoStateType,
                moveAxisStateType,
                framingStateType!,
                publicMotionProperty!,
                true,
                "Moving",
                "PrimaryPositive",
                "Idle",
                "Unknown");

            Verify(
                constructor!,
                gotoStateType,
                moveAxisStateType,
                framingStateType!,
                publicMotionProperty!,
                true,
                "Moving",
                "Idle",
                "Active",
                "Unknown");

            Verify(
                constructor!,
                gotoStateType,
                moveAxisStateType,
                framingStateType!,
                publicMotionProperty!,
                true,
                "Idle",
                "PrimaryPositive",
                "Active",
                "Unknown");

            // A stopping state remains stronger than another active kind.
            Verify(
                constructor!,
                gotoStateType,
                moveAxisStateType,
                framingStateType!,
                publicMotionProperty!,
                true,
                "Moving",
                "PrimaryStopping",
                "Idle",
                "Stopping");
        }

        private static Type RequireExistingType(
            Assembly productionAssembly,
            string fullName)
        {
            Type? type =
                productionAssembly.GetType(
                    fullName,
                    false);

            Assert.NotNull(
                type);

            return type!;
        }

        private static void Verify(
            ConstructorInfo constructor,
            Type gotoStateType,
            Type moveAxisStateType,
            Type framingStateType,
            PropertyInfo publicMotionProperty,
            bool connected,
            string gotoState,
            string moveAxisState,
            string framingState,
            string expectedPublicMotion)
        {
            object snapshot =
                constructor.Invoke(
                    new object[]
                    {
                        DateTime.UtcNow,
                        1,
                        "COM4",
                        connected,
                        Enum.Parse(
                            gotoStateType,
                            gotoState),
                        Enum.Parse(
                            moveAxisStateType,
                            moveAxisState),
                        Enum.Parse(
                            framingStateType,
                            framingState)
                    });

            object? publicMotion =
                publicMotionProperty.GetValue(
                    snapshot,
                    null);

            Assert.NotNull(
                publicMotion);

            Assert.Equal(
                expectedPublicMotion,
                publicMotion!.ToString());
        }
    }
}
