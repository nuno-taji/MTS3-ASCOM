using System;
using System.IO;
using System.Reflection;
using MTS3.Core.LoggingProtocol;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class LoggingProfileWiringContractTests
    {
        private const string HardwareTypeName =
            "ASCOM.MtsMTS3Telescope.Telescope.TelescopeHardware";

        private static readonly Type HardwareType =
            typeof(
                ASCOM.MtsMTS3Telescope.Telescope.Telescope)
                .Assembly
                .GetType(
                    HardwareTypeName,
                    true);

        [Theory]
        [InlineData(LoggingLevel.Off, false)]
        [InlineData(LoggingLevel.Troubleshooting, true)]
        [InlineData(LoggingLevel.Detailed, true)]
        public void ApplyingLoggingLevelControlsSharedHardwareLogger(
            LoggingLevel level,
            bool expectedEnabled)
        {
            FieldInfo levelField =
                HardwareType.GetField(
                    "loggingLevel",
                    BindingFlags.Static |
                    BindingFlags.NonPublic);

            MethodInfo applyMethod =
                HardwareType.GetMethod(
                    "ApplyLoggingLevel",
                    BindingFlags.Static |
                    BindingFlags.NonPublic);

            FieldInfo loggerField =
                HardwareType.GetField(
                    "tl",
                    BindingFlags.Static |
                    BindingFlags.NonPublic);

            Assert.NotNull(levelField);
            Assert.NotNull(applyMethod);
            Assert.NotNull(loggerField);

            object logger =
                loggerField.GetValue(null);

            Assert.NotNull(logger);

            PropertyInfo enabledProperty =
                logger.GetType().GetProperty(
                    "Enabled",
                    BindingFlags.Instance |
                    BindingFlags.Public);

            Assert.NotNull(enabledProperty);

            object originalLevel =
                levelField.GetValue(null);

            bool originalEnabled =
                Assert.IsType<bool>(
                    enabledProperty.GetValue(logger));

            try
            {
                applyMethod.Invoke(
                    null,
                    new object[]
                    {
                        level
                    });

                Assert.Equal(
                    level,
                    Assert.IsType<LoggingLevel>(
                        levelField.GetValue(null)));

                Assert.Equal(
                    expectedEnabled,
                    Assert.IsType<bool>(
                        enabledProperty.GetValue(logger)));
            }
            finally
            {
                levelField.SetValue(
                    null,
                    originalLevel);

                enabledProperty.SetValue(
                    logger,
                    originalEnabled);
            }
        }

        [Fact]
        public void ReadProfileUsesThreeLevelLoggingAuthority()
        {
            string source =
                ReadHardwareSource();

            Assert.Matches(
                @"ApplyLoggingLevel\s*\(\s*" +
                @"ParseLoggingLevelProfileValue\s*\(\s*" +
                @"driverProfile\.GetValue\s*\(\s*" +
                @"DriverProgId\s*,\s*" +
                @"loggingLevelProfileName\s*,\s*" +
                @"string\.Empty\s*,\s*" +
                @"loggingLevelDefault\s*\)\s*\)\s*\)",
                source);

            Assert.DoesNotMatch(
                @"tl\.Enabled\s*=\s*" +
                @"Convert\.ToBoolean\s*\(\s*" +
                @"driverProfile\.GetValue\s*\(\s*" +
                @"DriverProgId\s*,\s*" +
                @"traceStateProfileName",
                source);
        }

        [Fact]
        public void WriteProfilePersistsThreeLevelLoggingAuthority()
        {
            string source =
                ReadHardwareSource();

            Assert.Matches(
                @"driverProfile\.WriteValue\s*\(\s*" +
                @"DriverProgId\s*,\s*" +
                @"loggingLevelProfileName\s*,\s*" +
                @"loggingLevel\.ToString\s*\(\s*\)\s*\)",
                source);

            Assert.DoesNotMatch(
                @"driverProfile\.WriteValue\s*\(\s*" +
                @"DriverProgId\s*,\s*" +
                @"traceStateProfileName\s*,\s*" +
                @"tl\.Enabled\.ToString\s*\(\s*\)\s*\)",
                source);
        }

        private static string ReadHardwareSource()
        {
            DirectoryInfo directory =
                new DirectoryInfo(
                    AppContext.BaseDirectory);

            while (directory != null)
            {
                string candidate =
                    Path.Combine(
                        directory.FullName,
                        "src",
                        "MTS3.Ascom.Telescope",
                        "TelescopeDriver",
                        "TelescopeHardware.cs");

                if (File.Exists(candidate))
                {
                    return File.ReadAllText(candidate);
                }

                directory =
                    directory.Parent;
            }

            throw new InvalidOperationException(
                "Could not locate TelescopeHardware.cs.");
        }
    }
}