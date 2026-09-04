using System;
using System.Reflection;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class MainWindowStatusCardPresentationTests
    {
        private const BindingFlags StaticMemberFlags =
            BindingFlags.Static |
            BindingFlags.Public |
            BindingFlags.NonPublic;

        [Theory]
        [InlineData("Normal", "OK")]
        [InlineData("Warning", "Warning")]
        [InlineData("Error", "Error")]
        [InlineData("Unexpected", "Warning")]
        public void
            FormatStatusCardSeverityLabel_UsesEnglishUserFacingText(
                string severity,
                string expected)
        {
            Assert.Equal(
                expected,
                InvokeSeverityFormatter(
                    "FormatStatusCardSeverityLabel",
                    severity));
        }

        [Theory]
        [InlineData("Normal", "\u2713")]
        [InlineData("Warning", "\u26A0")]
        [InlineData("Error", "\u00D7")]
        [InlineData("Unexpected", "\u26A0")]
        public void
            FormatStatusCardSeverityIcon_UsesCompactStatusIcon(
                string severity,
                string expected)
        {
            Assert.Equal(
                expected,
                InvokeSeverityFormatter(
                    "FormatStatusCardSeverityIcon",
                    severity));
        }

        private static string InvokeSeverityFormatter(
            string methodName,
            string severity)
        {
            MethodInfo? method =
                typeof(MainWindow).GetMethod(
                    methodName,
                    StaticMemberFlags);

            Assert.NotNull(method);

            Assert.Equal(
                typeof(string),
                method!.ReturnType);

            ParameterInfo[] parameters =
                method.GetParameters();

            Assert.Single(parameters);

            Assert.Equal(
                typeof(string),
                parameters[0].ParameterType);

            object? actual =
                method.Invoke(
                    null,
                    new object[]
                    {
                        severity
                    });

            return Assert.IsType<string>(
                actual);
        }
    }
}