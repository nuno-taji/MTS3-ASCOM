using System;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class FramingHardwareStopProgressTests
    {
        [Fact]
        public void Idle_Update_DoesNotReportPhysicalConfirmation()
        {
            using (var context = new DriverTestContext())
            {
                DateTime nowUtc =
                    new DateTime(
                        2026,
                        8,
                        24,
                        0,
                        0,
                        0,
                        DateTimeKind.Utc);

                bool confirmed =
                    InvokeUpdateFramingStateFromCoordinates(
                        context.Reflection,
                        12.0,
                        -5.0,
                        nowUtc);

                Assert.False(confirmed);

                Assert.Equal(
                    "Idle",
                    ReadFramingStateName(context));
            }
        }

        [Fact]
        public void Stopping_FirstUpdate_StoresBaselineAndDoesNotConfirm()
        {
            using (var context = new DriverTestContext())
            {
                SetFramingState(
                    context,
                    "Stopping");

                DateTime nowUtc =
                    new DateTime(
                        2026,
                        8,
                        24,
                        0,
                        0,
                        0,
                        DateTimeKind.Utc);

                bool confirmed =
                    InvokeUpdateFramingStateFromCoordinates(
                        context.Reflection,
                        12.0,
                        -5.0,
                        nowUtc);

                Assert.False(confirmed);

                Assert.Equal(
                    "Stopping",
                    ReadFramingStateName(context));
            }
        }

        [Fact]
        public void Stopping_NoMovementBeforeSettle_DoesNotConfirm()
        {
            using (var context = new DriverTestContext())
            {
                SetFramingState(
                    context,
                    "Stopping");

                TimeSpan settleTime =
                    context.Scope.ReadHardwareField<TimeSpan>(
                        "slewSettleTime");

                Assert.True(
                    settleTime > TimeSpan.Zero);

                DateTime baselineUtc =
                    new DateTime(
                        2026,
                        8,
                        24,
                        0,
                        0,
                        0,
                        DateTimeKind.Utc);

                Assert.False(
                    InvokeUpdateFramingStateFromCoordinates(
                        context.Reflection,
                        12.0,
                        -5.0,
                        baselineUtc));

                bool confirmed =
                    InvokeUpdateFramingStateFromCoordinates(
                        context.Reflection,
                        12.0,
                        -5.0,
                        baselineUtc
                            .Add(settleTime)
                            .AddTicks(-1));

                Assert.False(confirmed);

                Assert.Equal(
                    "Stopping",
                    ReadFramingStateName(context));
            }
        }

        [Fact]
        public void Stopping_MovementDetected_RestartsSettle()
        {
            using (var context = new DriverTestContext())
            {
                SetFramingState(
                    context,
                    "Stopping");

                TimeSpan settleTime =
                    context.Scope.ReadHardwareField<TimeSpan>(
                        "slewSettleTime");

                Assert.True(
                    settleTime > TimeSpan.Zero);

                DateTime baselineUtc =
                    new DateTime(
                        2026,
                        8,
                        24,
                        0,
                        0,
                        0,
                        DateTimeKind.Utc);

                Assert.False(
                    InvokeUpdateFramingStateFromCoordinates(
                        context.Reflection,
                        12.0,
                        -5.0,
                        baselineUtc));

                DateTime movementUtc =
                    baselineUtc.Add(settleTime);

                // One whole degree of Declination change is deliberately
                // well above the configured coordinate-response resolution.
                Assert.False(
                    InvokeUpdateFramingStateFromCoordinates(
                        context.Reflection,
                        12.0,
                        -4.0,
                        movementUtc));

                bool confirmedBeforeNewSettle =
                    InvokeUpdateFramingStateFromCoordinates(
                        context.Reflection,
                        12.0,
                        -4.0,
                        movementUtc
                            .Add(settleTime)
                            .AddTicks(-1));

                Assert.False(
                    confirmedBeforeNewSettle);

                Assert.Equal(
                    "Stopping",
                    ReadFramingStateName(context));
            }
        }

        [Fact]
        public void Stopping_SettleElapsed_TransitionsIdleAndReportsConfirmation()
        {
            using (var context = new DriverTestContext())
            {
                SetFramingState(
                    context,
                    "Stopping");

                TimeSpan settleTime =
                    context.Scope.ReadHardwareField<TimeSpan>(
                        "slewSettleTime");

                Assert.True(
                    settleTime > TimeSpan.Zero);

                DateTime baselineUtc =
                    new DateTime(
                        2026,
                        8,
                        24,
                        0,
                        0,
                        0,
                        DateTimeKind.Utc);

                Assert.False(
                    InvokeUpdateFramingStateFromCoordinates(
                        context.Reflection,
                        12.0,
                        -5.0,
                        baselineUtc));

                bool confirmed =
                    InvokeUpdateFramingStateFromCoordinates(
                        context.Reflection,
                        12.0,
                        -5.0,
                        baselineUtc.Add(settleTime));

                Assert.True(confirmed);

                Assert.Equal(
                    "Idle",
                    ReadFramingStateName(context));
            }
        }

        private static bool InvokeUpdateFramingStateFromCoordinates(
            DriverReflection reflection,
            double currentRightAscension,
            double currentDeclination,
            DateTime nowUtc)
        {
            object? result =
                reflection.InvokeHardwareMethod(
                    "UpdateFramingStateFromCoordinates",
                    new[]
                    {
                        typeof(double),
                        typeof(double),
                        typeof(DateTime)
                    },
                    currentRightAscension,
                    currentDeclination,
                    nowUtc);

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

        private sealed class DriverTestContext : IDisposable
        {
            internal DriverTestContext()
            {
                Reflection =
                    DriverReflection.Load();

                Scope =
                    TelescopeHardwareStateScope.Create(
                        Reflection);
            }

            internal DriverReflection Reflection { get; }

            internal TelescopeHardwareStateScope Scope { get; }

            public void Dispose()
            {
                Scope.Dispose();
            }
        }
    }
}
