using System;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using MTS3.Core.LoggingProtocol;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class LoggingRuntimeAuthorityContractTests
    {
        private static readonly Assembly DriverAssembly =
            typeof(
                ASCOM.MtsMTS3Telescope.Telescope.Telescope)
                .Assembly;

        [Fact]
        public void HardwareHasDedicatedRuntimeLoggingSetter()
        {
            Type hardwareType =
                RequireType(
                    "ASCOM.MtsMTS3Telescope.Telescope.TelescopeHardware");

            MethodInfo method =
                hardwareType.GetMethod(
                    "SetLoggingLevel",
                    BindingFlags.Static |
                    BindingFlags.NonPublic);

            Assert.True(
                method != null,
                "TelescopeHardware.SetLoggingLevel must exist.");

            Assert.Equal(
                typeof(LoggingLevel),
                method.ReturnType);

            ParameterInfo[] parameters =
                method.GetParameters();

            Assert.Single(parameters);

            Assert.Equal(
                typeof(LoggingLevel),
                parameters[0].ParameterType);
        }

        [Fact]
        public void HardwareUsesLoggingOnlyFailOpenPersistence()
        {
            string source =
                File.ReadAllText(
                    FindRepositoryFile(
                        @"src\MTS3.Ascom.Telescope\TelescopeDriver\TelescopeHardware.cs"));

            string persistenceBody =
                ExtractMethodBody(
                    source,
                    @"private\s+static\s+void\s+" +
                    @"WriteLoggingLevelProfile\s*\(",
                    "TelescopeHardware.WriteLoggingLevelProfile must exist.");

            Assert.Contains(
                "new Profile",
                persistenceBody);

            Assert.Contains(
                "loggingLevelProfileName",
                persistenceBody);

            Assert.Contains(
                "loggingLevel.ToString()",
                persistenceBody);

            Assert.Contains(
                "WriteValue",
                persistenceBody);

            Assert.DoesNotContain(
                "comPortProfileName",
                persistenceBody);

            Assert.DoesNotContain(
                "siteLatitudeProfileName",
                persistenceBody);

            Assert.DoesNotContain(
                "siteLongitudeProfileName",
                persistenceBody);

            Assert.DoesNotContain(
                "siteElevationProfileName",
                persistenceBody);

            string setterBody =
                ExtractMethodBody(
                    source,
                    @"internal\s+static\s+" +
                    @"(?:MTS3\.Core\.LoggingProtocol\.)?" +
                    @"LoggingLevel\s+" +
                    @"SetLoggingLevel\s*\(",
                    "TelescopeHardware.SetLoggingLevel source contract must exist.");

            int applyIndex =
                setterBody.IndexOf(
                    "ApplyLoggingLevel(",
                    StringComparison.Ordinal);

            int persistIndex =
                setterBody.IndexOf(
                    "WriteLoggingLevelProfile(",
                    StringComparison.Ordinal);

            Assert.True(
                applyIndex >= 0,
                "SetLoggingLevel must reuse ApplyLoggingLevel.");

            Assert.True(
                persistIndex > applyIndex,
                "Runtime apply must occur before persistence.");

            Assert.Contains(
                "try",
                setterBody);

            Assert.Contains(
                "catch",
                setterBody);

            Assert.DoesNotContain(
                "WriteProfile(",
                setterBody);

            Assert.Contains(
                "return loggingLevel;",
                setterBody);
        }

        [Fact]
        public void LocalServerHasSingleCenterRuntimeLoggingCoordinator()
        {
            Type serverType =
                RequireType(
                    "ASCOM.LocalServer.Server");

            MethodInfo method =
                serverType.GetMethod(
                    "SetLoggingLevelFromCenter",
                    BindingFlags.Static |
                    BindingFlags.NonPublic);

            Assert.True(
                method != null,
                "Server.SetLoggingLevelFromCenter must exist.");

            Assert.Equal(
                typeof(LoggingLevel),
                method.ReturnType);

            ParameterInfo[] parameters =
                method.GetParameters();

            Assert.Single(parameters);

            Assert.Equal(
                typeof(LoggingLevel),
                parameters[0].ParameterType);

            string source =
                File.ReadAllText(
                    FindRepositoryFile(
                        @"src\MTS3.Ascom.Telescope\LocalServer.cs"));

            string body =
                ExtractMethodBody(
                    source,
                    @"internal\s+static\s+" +
                    @"(?:MTS3\.Core\.LoggingProtocol\.)?" +
                    @"LoggingLevel\s+" +
                    @"SetLoggingLevelFromCenter\s*\(",
                    "Server.SetLoggingLevelFromCenter source contract must exist.");

            int hardwareIndex =
                body.IndexOf(
                    "TelescopeHardware.SetLoggingLevel(",
                    StringComparison.Ordinal);

            int serverIndex =
                body.IndexOf(
                    "ApplyLoggingLevelToLocalServer(",
                    StringComparison.Ordinal);

            Assert.True(
                hardwareIndex >= 0,
                "Center runtime SET must first use the Hardware authority.");

            Assert.True(
                serverIndex > hardwareIndex,
                "LocalServer logger must follow the level returned by Hardware.");

            Assert.Contains(
                "return",
                body);

            Assert.DoesNotContain(
                "WriteProfile(",
                body);
        }

        private static Type RequireType(
            string fullName)
        {
            Type type =
                DriverAssembly.GetType(
                    fullName,
                    false);

            Assert.True(
                type != null,
                $"Required production type is missing: {fullName}");

            return type;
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
                "Could not locate repository file.",
                relativePath);
        }

        private static string ExtractMethodBody(
            string source,
            string declarationPattern,
            string missingMessage)
        {
            Match declaration =
                Regex.Match(
                    source,
                    declarationPattern,
                    RegexOptions.CultureInvariant);

            Assert.True(
                declaration.Success,
                missingMessage);

            int openBrace =
                source.IndexOf(
                    '{',
                    declaration.Index +
                    declaration.Length);

            Assert.True(
                openBrace >= 0,
                "Method opening brace was not found.");

            int depth = 0;

            for (
                int index = openBrace;
                index < source.Length;
                index++)
            {
                if (source[index] == '{')
                {
                    depth++;
                }
                else if (source[index] == '}')
                {
                    depth--;

                    if (depth == 0)
                    {
                        return source.Substring(
                            openBrace + 1,
                            index - openBrace - 1);
                    }
                }
            }

            throw new InvalidDataException(
                "Method closing brace was not found.");
        }
    }
}