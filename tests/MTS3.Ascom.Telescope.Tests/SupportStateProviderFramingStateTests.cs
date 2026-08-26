using System;
using System.Globalization;
using System.Reflection;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using MTS3.Core.Safety;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class SupportStateProviderFramingStateTests
    {
        private const BindingFlags InstanceMemberFlags =
            BindingFlags.Instance |
            BindingFlags.Public |
            BindingFlags.NonPublic;

        [Fact]
        public void CaptureStatus_PropagatesActualFramingStateIntoPublicMotion()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            using (
                TelescopeHardwareStateScope scope =
                    TelescopeHardwareStateScope.Create(
                        reflection))
            {
                scope.SetFakeConnectedState(
                    true);

                scope.WriteSlewTrackingState(
                    "Idle");

                scope.WriteMoveAxisState(
                    MoveAxisState.Idle);

                VerifyFramingState(
                    reflection,
                    scope,
                    "Idle",
                    "Idle",
                    "Tracking");

                VerifyFramingState(
                    reflection,
                    scope,
                    "Active",
                    "Active",
                    "Framing");

                VerifyFramingState(
                    reflection,
                    scope,
                    "Stopping",
                    "Stopping",
                    "Stopping");

                // Unknown production enum values must remain conservative.
                VerifyFramingState(
                    reflection,
                    scope,
                    int.MaxValue.ToString(
                        CultureInfo.InvariantCulture),
                    "Unknown",
                    "Unknown");
            }
        }

        private static void VerifyFramingState(
            DriverReflection reflection,
            TelescopeHardwareStateScope scope,
            string hardwareStateName,
            string expectedSupportFramingState,
            string expectedPublicMotion)
        {
            SetPrivateHardwareEnum(
                reflection,
                scope,
                TelescopeHardwareMembers.FramingHardwareState,
                "FramingHardwareState",
                hardwareStateName);

            object snapshot =
                reflection.CaptureSupportStatus();

            Assert.Equal(
                expectedSupportFramingState,
                ReadSnapshotProperty(
                    snapshot,
                    "FramingState").ToString());

            Assert.Equal(
                expectedPublicMotion,
                ReadSnapshotProperty(
                    snapshot,
                    "PublicMotion").ToString());
        }

        private static void SetPrivateHardwareEnum(
            DriverReflection reflection,
            TelescopeHardwareStateScope scope,
            string fieldName,
            string enumTypeName,
            string stateName)
        {
            object state =
                reflection.ReadPrivateEnumValue(
                    enumTypeName,
                    stateName);

            scope.WriteHardwareField(
                fieldName,
                state);
        }

        private static object ReadSnapshotProperty(
            object snapshot,
            string propertyName)
        {
            PropertyInfo? property =
                snapshot.GetType().GetProperty(
                    propertyName,
                    InstanceMemberFlags);

            Assert.NotNull(
                property);

            object? value =
                property!.GetValue(
                    snapshot,
                    null);

            Assert.NotNull(
                value);

            return value!;
        }
    }
}
