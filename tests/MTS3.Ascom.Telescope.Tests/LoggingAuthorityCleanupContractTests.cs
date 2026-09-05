using System;
using System.IO;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class LoggingAuthorityCleanupContractTests
    {
        [Fact]
        public void DriverUsesOnlySharedHardwareLogger()
        {
            string source =
                ReadRepositorySource(
                    "src",
                    "MTS3.Ascom.Telescope",
                    "TelescopeDriver",
                    "TelescopeDriver.cs");

            Assert.DoesNotContain(
                "TraceLogger tl",
                source);

            Assert.DoesNotContain(
                "new TraceLogger(",
                source);

            Assert.DoesNotContain(
                "SetTraceState(",
                source);

            Assert.DoesNotContain(
                "tl.LogMessage",
                source);

            Assert.Contains(
                "TelescopeHardware.LogMessage(identifier, message);",
                source);
        }

        [Fact]
        public void SetupDialogNoLongerOwnsLoggingControl()
        {
            string source =
                ReadRepositorySource(
                    "src",
                    "MTS3.Ascom.Telescope",
                    "TelescopeDriver",
                    "SetupDialogForm.cs");

            Assert.DoesNotContain(
                "TraceLogger",
                source);

            Assert.DoesNotContain(
                "chkTrace",
                source);

            Assert.DoesNotContain(
                "tl.Enabled",
                source);

            Assert.DoesNotContain(
                "tl.LogMessage",
                source);

            Assert.Contains(
                "public SetupDialogForm()",
                source);

            Assert.Contains(
                "TelescopeHardware.LogMessage",
                source);
        }

        [Fact]
        public void SetupDialogDesignerHasNoTraceCheckbox()
        {
            string source =
                ReadRepositorySource(
                    "src",
                    "MTS3.Ascom.Telescope",
                    "TelescopeDriver",
                    "SetupDialogForm.Designer.cs");

            Assert.DoesNotContain(
                "chkTrace",
                source);

            Assert.DoesNotContain(
                "Trace on",
                source);
        }

        [Fact]
        public void HardwareCreatesSetupDialogWithoutLoggerArgument()
        {
            string source =
                ReadRepositorySource(
                    "src",
                    "MTS3.Ascom.Telescope",
                    "TelescopeDriver",
                    "TelescopeHardware.cs");

            Assert.Contains(
                "new SetupDialogForm()",
                source);

            Assert.DoesNotContain(
                "new SetupDialogForm(tl)",
                source);
        }

        [Fact]
        public void LegacyTraceProfileAuthorityIsRemoved()
        {
            string hardwareSource =
                ReadRepositorySource(
                    "src",
                    "MTS3.Ascom.Telescope",
                    "TelescopeDriver",
                    "TelescopeHardware.cs");

            string driverSource =
                ReadRepositorySource(
                    "src",
                    "MTS3.Ascom.Telescope",
                    "TelescopeDriver",
                    "TelescopeDriver.cs");

            Assert.DoesNotContain(
                "traceStateProfileName",
                hardwareSource);

            Assert.DoesNotContain(
                "traceStateDefault",
                hardwareSource);

            Assert.DoesNotContain(
                "traceStateProfileName",
                driverSource);

            Assert.DoesNotContain(
                "traceStateDefault",
                driverSource);

            Assert.Contains(
                "loggingLevelProfileName",
                hardwareSource);

            Assert.Contains(
                "loggingLevelDefault",
                hardwareSource);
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