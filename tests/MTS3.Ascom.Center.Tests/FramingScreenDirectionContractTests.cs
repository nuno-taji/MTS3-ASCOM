using System;
using System.Reflection;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class FramingScreenDirectionContractTests
    {
        [Fact]
        public void
            Target_MapsScreenArrowsThroughClockwiseCameraOrientation()
        {
            Assembly assembly =
                Assembly.Load(
                    "MTS3.Ascom.Center");

            Assert.Null(
                assembly.GetType(
                    "MTS3.Ascom.Center.FramingDisplayMode",
                    false));

            AssertMapping(0,   "Up",    "South");
            AssertMapping(0,   "Right", "East");
            AssertMapping(0,   "Down",  "North");
            AssertMapping(0,   "Left",  "West");

            AssertMapping(90,  "Up",    "East");
            AssertMapping(90,  "Right", "North");
            AssertMapping(90,  "Down",  "West");
            AssertMapping(90,  "Left",  "South");

            AssertMapping(180, "Up",    "North");
            AssertMapping(180, "Right", "West");
            AssertMapping(180, "Down",  "South");
            AssertMapping(180, "Left",  "East");

            AssertMapping(270, "Up",    "West");
            AssertMapping(270, "Right", "South");
            AssertMapping(270, "Down",  "East");
            AssertMapping(270, "Left",  "North");
        }

        private static void AssertMapping(
            int cameraClockwiseDegrees,
            string arrow,
            string expectedSkyDirection)
        {
            Assembly assembly =
                Assembly.Load(
                    "MTS3.Ascom.Center");

            Type mapperType =
                Assert.IsAssignableFrom<Type>(
                    assembly.GetType(
                        "MTS3.Ascom.Center.FramingDirectionMapper",
                        false));

            Type arrowType =
                Assert.IsAssignableFrom<Type>(
                    assembly.GetType(
                        "MTS3.Ascom.Center.FramingArrowDirection",
                        false));

            MethodInfo method =
                Assert.IsAssignableFrom<MethodInfo>(
                    mapperType.GetMethod(
                        "MapMountSkyDirection",
                        BindingFlags.Static |
                        BindingFlags.Public |
                        BindingFlags.NonPublic));

            ParameterInfo[] parameters =
                method.GetParameters();

            Assert.Equal(
                2,
                parameters.Length);

            Assert.Equal(
                typeof(int),
                parameters[0].ParameterType);

            Assert.Equal(
                arrowType,
                parameters[1].ParameterType);

            object arrowValue =
                Enum.Parse(
                    arrowType,
                    arrow);

            object actual =
                method.Invoke(
                    null,
                    new object[]
                    {
                        cameraClockwiseDegrees,
                        arrowValue
                    });

            Assert.NotNull(actual);

            Assert.Equal(
                expectedSkyDirection,
                actual.ToString());
        }
    }
}