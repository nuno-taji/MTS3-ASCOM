using System;
using System.IO;
using System.Reflection;
using MTS3.Core.LoggingProtocol;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class LocalServerLoggingContractTests
    {
        private static readonly Assembly ProductionAssembly =
            typeof(
                ASCOM.MtsMTS3Telescope.Telescope.Telescope)
                .Assembly;

        private static readonly Type HardwareType =
            ProductionAssembly.GetType(
                "ASCOM.MtsMTS3Telescope.Telescope.TelescopeHardware",
                true);

        private static readonly Type ServerType =
            ProductionAssembly.GetType(
                "ASCOM.LocalServer.Server",
                true);

        [Fact]
        public void HardwareExposesCurrentLoggingLevel()
        {
            FieldInfo levelField =
                HardwareType.GetField(
                    "loggingLevel",
                    BindingFlags.Static |
                    BindingFlags.NonPublic);

            PropertyInfo currentLevelProperty =
                HardwareType.GetProperty(
                    "CurrentLoggingLevel",
                    BindingFlags.Static |
                    BindingFlags.NonPublic);

            Assert.NotNull(levelField);
            Assert.NotNull(currentLevelProperty);

            object original =
                levelField.GetValue(null);

            try
            {
                levelField.SetValue(
                    null,
                    LoggingLevel.Detailed);

                Assert.Equal(
                    LoggingLevel.Detailed,
                    Assert.IsType<LoggingLevel>(
                        currentLevelProperty.GetValue(
                            null)));
            }
            finally
            {
                levelField.SetValue(
                    null,
                    original);
            }
        }

        [Theory]
        [InlineData(LoggingLevel.Off, false)]
        [InlineData(LoggingLevel.Troubleshooting, true)]
        [InlineData(LoggingLevel.Detailed, true)]
        [InlineData((LoggingLevel)999, false)]
        public void LocalServerLoggingLevelControlsServerLogger(
            LoggingLevel level,
            bool expectedEnabled)
        {
            FieldInfo serverLoggerField =
                ServerType.GetField(
                    "TL",
                    BindingFlags.Static |
                    BindingFlags.NonPublic);

            MethodInfo applyMethod =
                ServerType.GetMethod(
                    "ApplyLoggingLevelToLocalServer",
                    BindingFlags.Static |
                    BindingFlags.NonPublic);

            FieldInfo hardwareLoggerField =
                HardwareType.GetField(
                    "tl",
                    BindingFlags.Static |
                    BindingFlags.NonPublic);

            Assert.NotNull(serverLoggerField);
            Assert.NotNull(applyMethod);
            Assert.NotNull(hardwareLoggerField);

            object hardwareLogger =
                hardwareLoggerField.GetValue(null);

            Assert.NotNull(hardwareLogger);

            PropertyInfo enabledProperty =
                hardwareLogger.GetType().GetProperty(
                    "Enabled",
                    BindingFlags.Instance |
                    BindingFlags.Public);

            Assert.NotNull(enabledProperty);

            object originalServerLogger =
                serverLoggerField.GetValue(null);

            bool originalEnabled =
                Assert.IsType<bool>(
                    enabledProperty.GetValue(
                        hardwareLogger));

            try
            {
                serverLoggerField.SetValue(
                    null,
                    hardwareLogger);

                applyMethod.Invoke(
                    null,
                    new object[]
                    {
                        level
                    });

                Assert.Equal(
                    expectedEnabled,
                    Assert.IsType<bool>(
                        enabledProperty.GetValue(
                            hardwareLogger)));
            }
            finally
            {
                enabledProperty.SetValue(
                    hardwareLogger,
                    originalEnabled);

                serverLoggerField.SetValue(
                    null,
                    originalServerLogger);
            }
        }

        [Fact]
        public void LocalServerStartupAppliesLoggingBeforeFirstServerLog()
        {
            string source =
                ReadRepositorySource(
                    "src",
                    "MTS3.Ascom.Telescope",
                    "LocalServer.cs");

            string oldHardcodedEnable =
                "Enabled = true // Enable to debug local server operation";

            Assert.DoesNotContain(
                oldHardcodedEnable,
                source);

            int loggerCreation =
                source.IndexOf(
                    "new TraceLogger(\"\", \"MtsMTS3Telescope.LocalServer\")",
                    StringComparison.Ordinal);

            int disabledDefault =
                source.IndexOf(
                    "Enabled = false",
                    loggerCreation,
                    StringComparison.Ordinal);

            int currentLevel =
                source.IndexOf(
                    "TelescopeHardware.CurrentLoggingLevel",
                    loggerCreation,
                    StringComparison.Ordinal);

            int applyLevel =
                source.IndexOf(
                    "ApplyLoggingLevelToLocalServer",
                    loggerCreation,
                    StringComparison.Ordinal);

            int firstServerLog =
                source.IndexOf(
                    "TL.LogMessage(\"Main\", $\"Server started\")",
                    loggerCreation,
                    StringComparison.Ordinal);

            Assert.True(
                loggerCreation >= 0,
                "LocalServer TraceLogger creation was not found.");

            Assert.True(
                disabledDefault > loggerCreation,
                "LocalServer logger must begin disabled.");

            Assert.True(
                currentLevel > disabledDefault,
                "Configured Logging Level must be read after disabled logger creation.");

            Assert.True(
                applyLevel > disabledDefault &&
                applyLevel < firstServerLog,
                "Configured Logging Level must be applied before the first server log.");

            Assert.True(
                firstServerLog > applyLevel,
                "First LocalServer log must occur after Logging Level application.");

            Assert.Contains(
                "catch (Exception)",
                source);

            Assert.Contains(
                "LoggingLevel.Off",
                source);
        }

        private static string ReadRepositorySource(
            params string[] relativeParts)
        {
            DirectoryInfo directory =
                new DirectoryInfo(
                    AppContext.BaseDirectory);

            while (directory != null)
            {
                string candidate =
                    directory.FullName;

                foreach (string part in relativeParts)
                {
                    candidate =
                        Path.Combine(
                            candidate,
                            part);
                }

                if (File.Exists(candidate))
                {
                    return File.ReadAllText(candidate);
                }

                directory =
                    directory.Parent;
            }

            throw new InvalidOperationException(
                "Could not locate repository source file.");
        }
    }
}