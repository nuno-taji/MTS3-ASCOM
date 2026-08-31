using System;
using System.Reflection;
using MTS3.Core.FramingProtocol;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class FramingHardwareDirectionContractTests
    {
        [Fact]
        public void SkyDirections_MapToExistingFramingWireAxisAndDirection()
        {
            AssertMapping(
                "East",
                FramingWireProtocol.AxisPrimary,
                FramingWireProtocol.DirectionPositive);

            AssertMapping(
                "West",
                FramingWireProtocol.AxisPrimary,
                FramingWireProtocol.DirectionNegative);

            AssertMapping(
                "North",
                FramingWireProtocol.AxisSecondary,
                FramingWireProtocol.DirectionPositive);

            AssertMapping(
                "South",
                FramingWireProtocol.AxisSecondary,
                FramingWireProtocol.DirectionNegative);
        }

        private static void AssertMapping(
            string skyDirection,
            string expectedAxis,
            string expectedDirection)
        {
            Assembly assembly =
                Assembly.Load("MTS3.Ascom.Center");

            Type skyDirectionType =
                assembly.GetType(
                    "MTS3.Ascom.Center.FramingSkyDirection",
                    true);

            Type mapperType =
                assembly.GetType(
                    "MTS3.Ascom.Center.FramingWireDirectionMapper",
                    false);

            Assert.True(
                mapperType != null,
                "Expected FramingWireDirectionMapper is not implemented yet.");

            if (mapperType == null)
            {
                return;
            }

            MethodInfo method =
                mapperType.GetMethod(
                    "MapToWireDirection",
                    BindingFlags.Static |
                    BindingFlags.Public |
                    BindingFlags.NonPublic);

            Assert.True(
                method != null,
                "Expected MapToWireDirection method is not implemented yet.");

            if (method == null)
            {
                return;
            }

            object skyDirectionValue =
                Enum.Parse(
                    skyDirectionType,
                    skyDirection);

            object?[] arguments =
            {
                skyDirectionValue,
                null,
                null
            };

            method.Invoke(
                null,
                arguments);

            Assert.Equal(
                expectedAxis,
                Assert.IsType<string>(
                    arguments[1]));

            Assert.Equal(
                expectedDirection,
                Assert.IsType<string>(
                    arguments[2]));
        }
    }
}