using System;
using System.Reflection;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class FramingScreenDirectionContractTests
    {
        [Fact]
        public void Frame_MapsScreenArrowsThroughClockwiseCameraOrientation()
        {
            AssertMapping("Frame", 0,   "Up",    "North");
            AssertMapping("Frame", 0,   "Right", "West");
            AssertMapping("Frame", 0,   "Down",  "South");
            AssertMapping("Frame", 0,   "Left",  "East");

            AssertMapping("Frame", 90,  "Up",    "West");
            AssertMapping("Frame", 90,  "Right", "South");
            AssertMapping("Frame", 90,  "Down",  "East");
            AssertMapping("Frame", 90,  "Left",  "North");

            AssertMapping("Frame", 180, "Up",    "South");
            AssertMapping("Frame", 180, "Right", "East");
            AssertMapping("Frame", 180, "Down",  "North");
            AssertMapping("Frame", 180, "Left",  "West");

            AssertMapping("Frame", 270, "Up",    "East");
            AssertMapping("Frame", 270, "Right", "North");
            AssertMapping("Frame", 270, "Down",  "West");
            AssertMapping("Frame", 270, "Left",  "South");
        }

        [Fact]
        public void Star_UsesOppositeMountDirectionFromFrame()
        {
            AssertMapping("Star", 0,   "Up",    "South");
            AssertMapping("Star", 0,   "Right", "East");
            AssertMapping("Star", 0,   "Down",  "North");
            AssertMapping("Star", 0,   "Left",  "West");

            AssertMapping("Star", 90,  "Up",    "East");
            AssertMapping("Star", 90,  "Right", "North");
            AssertMapping("Star", 90,  "Down",  "West");
            AssertMapping("Star", 90,  "Left",  "South");

            AssertMapping("Star", 180, "Up",    "North");
            AssertMapping("Star", 180, "Right", "West");
            AssertMapping("Star", 180, "Down",  "South");
            AssertMapping("Star", 180, "Left",  "East");

            AssertMapping("Star", 270, "Up",    "West");
            AssertMapping("Star", 270, "Right", "South");
            AssertMapping("Star", 270, "Down",  "East");
            AssertMapping("Star", 270, "Left",  "North");
        }

        private static void AssertMapping(
            string mode,
            int cameraClockwiseDegrees,
            string arrow,
            string expectedSkyDirection)
        {
            Assembly assembly =
                Assembly.Load("MTS3.Ascom.Center");

            Type mapperType =
                assembly.GetType(
                    "MTS3.Ascom.Center.FramingDirectionMapper",
                    false);

            Assert.True(
                mapperType != null,
                "Expected pure FramingDirectionMapper is not implemented yet.");

            Type modeType =
                assembly.GetType(
                    "MTS3.Ascom.Center.FramingDisplayMode",
                    true);

            Type arrowType =
                assembly.GetType(
                    "MTS3.Ascom.Center.FramingArrowDirection",
                    true);

            MethodInfo method =
                mapperType.GetMethod(
                    "MapMountSkyDirection",
                    BindingFlags.Static |
                    BindingFlags.Public |
                    BindingFlags.NonPublic);

            Assert.True(
                method != null,
                "Expected MapMountSkyDirection method is not implemented yet.");

            object modeValue =
                Enum.Parse(
                    modeType,
                    mode);

            object arrowValue =
                Enum.Parse(
                    arrowType,
                    arrow);

            object actual =
                method.Invoke(
                    null,
                    new object[]
                    {
                        modeValue,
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