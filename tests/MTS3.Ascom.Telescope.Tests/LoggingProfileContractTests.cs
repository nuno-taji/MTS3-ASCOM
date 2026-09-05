using System;
using System.Reflection;
using MTS3.Core.LoggingProtocol;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class LoggingProfileContractTests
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

        [Fact]
        public void LoggingProfileKeyIsLoggingLevel()
        {
            Assert.Equal(
                "Logging Level",
                ReadStaticStringField(
                    "loggingLevelProfileName"));
        }

        [Fact]
        public void LoggingProfileDefaultIsOff()
        {
            Assert.Equal(
                "Off",
                ReadStaticStringField(
                    "loggingLevelDefault"));
        }

        [Theory]
        [InlineData("Off", LoggingLevel.Off)]
        [InlineData(
            "Troubleshooting",
            LoggingLevel.Troubleshooting)]
        [InlineData(
            "Detailed",
            LoggingLevel.Detailed)]
        public void CanonicalProfileValuesAreAccepted(
            string value,
            LoggingLevel expected)
        {
            Assert.Equal(
                expected,
                ParseLoggingLevel(value));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("true")]
        [InlineData("false")]
        [InlineData("detailed")]
        [InlineData(" Detailed ")]
        [InlineData("Verbose")]
        [InlineData("Unexpected")]
        public void MissingOldOrInvalidProfileValuesFallBackToOff(
            string value)
        {
            Assert.Equal(
                LoggingLevel.Off,
                ParseLoggingLevel(value));
        }

        private static string ReadStaticStringField(
            string fieldName)
        {
            FieldInfo field =
                HardwareType.GetField(
                    fieldName,
                    BindingFlags.Static |
                    BindingFlags.NonPublic);

            Assert.NotNull(field);

            object value =
                field.GetValue(null);

            Assert.IsType<string>(value);

            return (string)value;
        }

        private static LoggingLevel ParseLoggingLevel(
            string value)
        {
            MethodInfo method =
                HardwareType.GetMethod(
                    "ParseLoggingLevelProfileValue",
                    BindingFlags.Static |
                    BindingFlags.NonPublic);

            Assert.NotNull(method);

            object result =
                method.Invoke(
                    null,
                    new object[]
                    {
                        value
                    });

            Assert.IsType<LoggingLevel>(result);

            return (LoggingLevel)result;
        }
    }
}