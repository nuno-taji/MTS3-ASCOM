using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class MainWindowLoggingRuntimeContractTests
    {
        private static readonly XNamespace Xaml =
            "http://schemas.microsoft.com/winfx/2006/xaml";

        [Fact]
        public void
            MainWindow_ComposesSessionScopedLoggingClient()
        {
            string code =
                File.ReadAllText(
                    FindRepositoryFile(
                        @"src\MTS3.Ascom.Center\MainWindow.xaml.cs"));

            Assert.Contains(
                "private readonly CenterLoggingClient loggingClient;",
                code);

            Assert.True(
                Regex.IsMatch(
                    code,
                    @"LoggingWireProtocol\s*" +
                    @"\.\s*" +
                    @"CreateLoggingPipeName\s*" +
                    @"\(\s*sessionId\s*\)"),
                "MainWindow must derive the Logging pipe from the existing Windows Session ID.");

            Assert.True(
                Regex.IsMatch(
                    code,
                    @"loggingClient\s*=\s*" +
                    @"new\s+CenterLoggingClient\s*" +
                    @"\(\s*loggingPipeName\s*\)"),
                "MainWindow must compose exactly one CenterLoggingClient.");
        }

        [Fact]
        public void
            LoggingButtons_RouteToOneSharedSetHandler()
        {
            XDocument document =
                XDocument.Load(
                    FindRepositoryFile(
                        @"src\MTS3.Ascom.Center\MainWindow.xaml"));

            string[] names =
            {
                "LoggingOffButton",
                "LoggingTroubleshootingButton",
                "LoggingDetailedButton"
            };

            foreach (string name in names)
            {
                XElement button =
                    RequireNamedElement(
                        document,
                        "Button",
                        name);

                Assert.Equal(
                    "OnLoggingButtonClick",
                    (string?)button.Attribute(
                        "Click"));
            }
        }

        [Fact]
        public void
            OpeningSettings_PerformsTimedGetAndShowsAppliedState()
        {
            string code =
                File.ReadAllText(
                    FindRepositoryFile(
                        @"src\MTS3.Ascom.Center\MainWindow.xaml.cs"));

            Assert.Contains(
                "private const int LoggingRequestTimeoutMilliseconds = 5000;",
                code);

            Assert.Contains(
                "private async void OnCenterSettingsClick(",
                code);

            Assert.True(
                Regex.IsMatch(
                    code,
                    @"OnCenterSettingsClick\s*\(" +
                    @"[\s\S]*?" +
                    @"await\s+RefreshLoggingLevelAsync\s*\(\s*\)"),
                "Opening Settings must refresh Logging through the dedicated client.");

            Assert.True(
                Regex.IsMatch(
                    code,
                    @"RefreshLoggingLevelAsync\s*\(" +
                    @"[\s\S]*?" +
                    @"CancelAfter\s*\(\s*" +
                    @"LoggingRequestTimeoutMilliseconds\s*\)"),
                "Logging GET must use the bounded request timeout.");

            Assert.True(
                Regex.IsMatch(
                    code,
                    @"RefreshLoggingLevelAsync\s*\(" +
                    @"[\s\S]*?" +
                    @"loggingClient\s*" +
                    @"\.\s*" +
                    @"GetAsync\s*\("),
                "Settings refresh must use CenterLoggingClient.GetAsync.");

            Assert.True(
                Regex.IsMatch(
                    code,
                    @"LoggingLevel\s+\w+\s*=\s*" +
                    @"await\s+loggingClient\s*" +
                    @"\.\s*" +
                    @"GetAsync\s*\("),
                "Current Logging display must come from the GET response.");
        }

        [Fact]
        public void
            LoggingSet_UsesAuthorityResponseAndFailsOpenToUnknownDisplay()
        {
            string code =
                File.ReadAllText(
                    FindRepositoryFile(
                        @"src\MTS3.Ascom.Center\MainWindow.xaml.cs"));

            Assert.Contains(
                "private async void OnLoggingButtonClick(",
                code);

            Assert.True(
                Regex.IsMatch(
                    code,
                    @"OnLoggingButtonClick\s*\(" +
                    @"[\s\S]*?" +
                    @"loggingClient\s*" +
                    @"\.\s*" +
                    @"SetAsync\s*\("),
                "Logging buttons must SET through CenterLoggingClient.");

            Assert.True(
                Regex.IsMatch(
                    code,
                    @"LoggingLevel\s+appliedLevel\s*=\s*" +
                    @"await\s+loggingClient\s*" +
                    @"\.\s*" +
                    @"SetAsync\s*\("),
                "SET display must use the authority-returned applied level.");

            Assert.Contains(
                "CurrentLoggingTextBlock.Text =",
                code);

            Assert.True(
                Regex.Matches(
                    code,
                    @"CurrentLoggingTextBlock\s*" +
                    @"\.\s*Text\s*=\s*""-""\s*;")
                    .Count >= 2,
                "GET/SET failure or uncertainty must display '-' rather than inventing a Logging state.");

            Assert.DoesNotContain(
                "WriteProfile(",
                code);

            Assert.DoesNotContain(
                "WriteLoggingLevelProfile(",
                code);
        }

        private static XElement RequireNamedElement(
            XDocument document,
            string localName,
            string name)
        {
            XElement[] matches =
                document
                    .Descendants()
                    .Where(
                        element =>
                            element.Name.LocalName ==
                                localName &&
                            string.Equals(
                                (string?)element.Attribute(
                                    Xaml + "Name"),
                                name,
                                StringComparison.Ordinal))
                    .ToArray();

            Assert.True(
                matches.Length == 1,
                "Expected exactly one " +
                localName +
                " named '" +
                name +
                "', found " +
                matches.Length +
                ".");

            return matches[0];
        }

        private static string FindRepositoryFile(
            string relativePath)
        {
            DirectoryInfo? directory =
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
