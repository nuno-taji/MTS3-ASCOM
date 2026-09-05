using System;
using System.IO;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class LoggingLocalServerCompositionContractTests
    {
        [Fact]
        public void MainCreatesSessionScopedDedicatedLoggingTransport()
        {
            string main =
                ExtractMainMethod();

            Assert.Contains(
                "NamedPipeLoggingTransport",
                main,
                StringComparison.Ordinal);

            Assert.Contains(
                "LoggingWireProtocol",
                main,
                StringComparison.Ordinal);

            Assert.Contains(
                "CreateLoggingPipeName",
                main,
                StringComparison.Ordinal);

            Assert.Contains(
                "Process.GetCurrentProcess().SessionId",
                RemoveWhitespace(main),
                StringComparison.Ordinal);
        }

        [Fact]
        public void MainWiresLoggingTransportToExistingRuntimeAuthority()
        {
            string main =
                ExtractMainMethod();

            string compact =
                RemoveWhitespace(
                    main);

            Assert.Contains(
                "TelescopeHardware.CurrentLoggingLevel",
                compact,
                StringComparison.Ordinal);

            Assert.Contains(
                "SetLoggingLevelFromCenter",
                compact,
                StringComparison.Ordinal);

            Assert.DoesNotContain(
                "WriteProfile(",
                main,
                StringComparison.Ordinal);

            Assert.DoesNotContain(
                "WriteLoggingLevelProfile(",
                main,
                StringComparison.Ordinal);
        }

        [Fact]
        public void MainOwnsLoggingTransportFailOpenForProcessLifetime()
        {
            string main =
                ExtractMainMethod();

            string compact =
                RemoveWhitespace(
                    main);

            Assert.Contains(
                "loggingTransport",
                main,
                StringComparison.Ordinal);

            Assert.Contains(
                "loggingTransport.Start(",
                compact,
                StringComparison.Ordinal);

            Assert.Contains(
                "catch(Exception",
                compact,
                StringComparison.Ordinal);

            Assert.Contains(
                "Application.Run(",
                compact,
                StringComparison.Ordinal);

            Assert.Contains(
                "finally",
                main,
                StringComparison.Ordinal);

            Assert.Contains(
                "loggingTransport.Dispose(",
                compact,
                StringComparison.Ordinal);

            int start =
                compact.IndexOf(
                    "loggingTransport.Start(",
                    StringComparison.Ordinal);

            int run =
                compact.IndexOf(
                    "Application.Run(",
                    StringComparison.Ordinal);

            int dispose =
                compact.IndexOf(
                    "loggingTransport.Dispose(",
                    StringComparison.Ordinal);

            Assert.True(
                start >= 0 &&
                run > start,
                "Logging transport must start before the Local Server message loop.");

            Assert.True(
                dispose > run,
                "Logging transport must be disposed during shutdown after the message loop.");
        }

        private static string ExtractMainMethod()
        {
            string source =
                File.ReadAllText(
                    FindRepositoryFile(
                        @"src\MTS3.Ascom.Telescope\LocalServer.cs"));

            const string declaration =
                "static void Main(string[] args)";

            int declarationIndex =
                source.IndexOf(
                    declaration,
                    StringComparison.Ordinal);

            Assert.True(
                declarationIndex >= 0,
                "LocalServer Main declaration was not found.");

            int openBrace =
                source.IndexOf(
                    '{',
                    declarationIndex + declaration.Length);

            Assert.True(
                openBrace >= 0,
                "LocalServer Main opening brace was not found.");

            int depth = 0;

            for (
                int index = openBrace;
                index < source.Length;
                index++)
            {
                char value =
                    source[index];

                if (value == '{')
                {
                    depth++;
                }
                else if (value == '}')
                {
                    depth--;

                    if (depth == 0)
                    {
                        return source.Substring(
                            declarationIndex,
                            index - declarationIndex + 1);
                    }
                }
            }

            throw new Xunit.Sdk.XunitException(
                "LocalServer Main closing brace was not found.");
        }

        private static string RemoveWhitespace(
            string value)
        {
            var result =
                new System.Text.StringBuilder(
                    value.Length);

            foreach (char character in value)
            {
                if (!char.IsWhiteSpace(character))
                {
                    result.Append(
                        character);
                }
            }

            return result.ToString();
        }

        private static string FindRepositoryFile(
            string relativePath)
        {
            DirectoryInfo directory =
                new DirectoryInfo(
                    AppContext.BaseDirectory);

            while (directory != null)
            {
                string candidate =
                    Path.Combine(
                        directory.FullName,
                        relativePath);

                if (File.Exists(candidate))
                {
                    return candidate;
                }

                directory =
                    directory.Parent;
            }

            throw new FileNotFoundException(
                "Repository file was not found.",
                relativePath);
        }
    }
}