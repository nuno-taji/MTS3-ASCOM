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
            0,
            "Up",
            FramingWireProtocol.AxisSecondary,
            FramingWireProtocol.DirectionNegative)]
        [InlineData(
            90,
            "Up",
            FramingWireProtocol.AxisPrimary,
            FramingWireProtocol.DirectionPositive)]
        [InlineData(
            180,
            "Right",
            FramingWireProtocol.AxisPrimary,
            FramingWireProtocol.DirectionNegative)]
        [InlineData(
            270,
            "Left",
            FramingWireProtocol.AxisSecondary,
            FramingWireProtocol.DirectionPositive)]
        public void
            TargetSelection_ComposesScreenAndWireDirectionMappers(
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

            ParameterInfo[] parameters =
                method.GetParameters();

            Assert.Equal(
                4,
                parameters.Length);

            object arrowValue =
                Enum.Parse(
                    arrowType,
                    arrow);

            object?[] arguments =
            {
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
                    arguments[2]));

            Assert.Equal(
                expectedDirection,
                Assert.IsType<string>(
                    arguments[3]));
        }
    }
}