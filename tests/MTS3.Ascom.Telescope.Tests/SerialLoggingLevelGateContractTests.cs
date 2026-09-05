using System;
using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class SerialLoggingLevelGateContractTests
    {
        [Fact]
        public void HardwareWiresNormalAndWireTraceChannelsSeparately()
        {
            string source =
                ReadHardwareSource();

            string normalPattern =
                @"options\.TraceMessage\s*=\s*" +
                @"message\s*=>\s*" +
                @"LogMessage\s*\(\s*" +
                @"""SerialTransport""\s*,\s*" +
                @"message\s*\)\s*;";

            Assert.True(
                Regex.IsMatch(
                    source,
                    normalPattern,
                    RegexOptions.Singleline),
                "Existing normal SerialTransport diagnostics must remain wired to LogMessage.");

            string wirePattern =
                @"options\.TraceWireMessage\s*=\s*" +
                @"(?:LogSerialWireMessage|" +
                @"message\s*=>\s*" +
                @"LogSerialWireMessage\s*\(\s*message\s*\))\s*;";

            Assert.True(
                Regex.IsMatch(
                    source,
                    wirePattern,
                    RegexOptions.Singleline),
                "Raw serial wire trace must use the dedicated Detailed-only helper.");

            string unconditionalWirePattern =
                @"options\.TraceWireMessage\s*=\s*" +
                @"message\s*=>\s*" +
                @"LogMessage\s*\(";

            Assert.False(
                Regex.IsMatch(
                    source,
                    unconditionalWirePattern,
                    RegexOptions.Singleline),
                "Raw serial wire trace must not bypass the Detailed-only gate.");
        }

        [Fact]
        public void SerialWireTraceReadsCurrentLoggingLevelAndAllowsOnlyDetailed()
        {
            string source =
                ReadHardwareSource();

            string helperPattern =
                @"private\s+static\s+void\s+" +
                @"LogSerialWireMessage\s*" +
                @"\(\s*string\s+message\s*\)\s*" +
                @"\{\s*" +
                @"if\s*\(\s*" +
                @"loggingLevel\s*!=\s*" +
                @"MTS3\.Core\.LoggingProtocol\.LoggingLevel\.Detailed" +
                @"\s*\)\s*" +
                @"\{\s*" +
                @"return\s*;\s*" +
                @"\}\s*" +
                @"LogMessage\s*\(\s*" +
                @"""SerialTransport""\s*,\s*" +
                @"message\s*\)\s*;\s*" +
                @"\}";

            Assert.True(
                Regex.IsMatch(
                    source,
                    helperPattern,
                    RegexOptions.Singleline),
                "Wire logging must read the current loggingLevel on every callback " +
                "and log only when the level is Detailed.");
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