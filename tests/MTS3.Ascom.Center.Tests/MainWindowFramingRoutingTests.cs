using System;
using System.Reflection;
using MTS3.Core.FramingProtocol;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class MainWindowFramingRoutingTests
    {
        [Theory]
        [InlineData(
            "Frame",
            0,
            "Up",
            FramingWireProtocol.AxisSecondary,
            FramingWireProtocol.DirectionPositive)]
        [InlineData(
            "Frame",
            90,
            "Up",
            FramingWireProtocol.AxisPrimary,
            FramingWireProtocol.DirectionNegative)]
        [InlineData(
            "Star",
            0,
            "Right",
            FramingWireProtocol.AxisPrimary,
            FramingWireProtocol.DirectionPositive)]
        [InlineData(
            "Star",
            270,
            "Left",
            FramingWireProtocol.AxisSecondary,
            FramingWireProtocol.DirectionPositive)]
        public void
            Selection_ComposesScreenAndWireDirectionMappers(
                string mode,
                int cameraClockwiseDegrees,
                string arrow,
                string expectedAxis,
                string expectedDirection)
        {
            Assembly assembly =
                Assembly.Load(
                    "MTS3.Ascom.Center");

            Type windowType =
                Assert.IsAssignableFrom<Type>(
                    assembly.GetType(
                        "MTS3.Ascom.Center.MainWindow",
                        false));

            Type modeType =
                Assert.IsAssignableFrom<Type>(
                    assembly.GetType(
                        "MTS3.Ascom.Center.FramingDisplayMode",
                        false));

            Type arrowType =
                Assert.IsAssignableFrom<Type>(
                    assembly.GetType(
                        "MTS3.Ascom.Center.FramingArrowDirection",
                        false));

            MethodInfo method =
                Assert.IsAssignableFrom<MethodInfo>(
                    windowType.GetMethod(
                        "ResolveFramingWireDirection",
                        BindingFlags.Static |
                        BindingFlags.Public |
                        BindingFlags.NonPublic));

            object modeValue =
                Enum.Parse(
                    modeType,
                    mode);

            object arrowValue =
                Enum.Parse(
                    arrowType,
                    arrow);

            object?[] arguments =
            {
                modeValue,
                cameraClockwiseDegrees,
                arrowValue,
                null,
                null
            };

            method.Invoke(
                null,
                arguments);

            Assert.Equal(
                expectedAxis,
                Assert.IsType<string>(
                    arguments[3]));

            Assert.Equal(
                expectedDirection,
                Assert.IsType<string>(
                    arguments[4]));
        }
    }
}