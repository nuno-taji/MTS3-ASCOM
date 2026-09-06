using System;
using System.IO;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class CenterLogFolderContractTests
    {
        [Fact]
        public void CenterUsesRuntimeAscomUtilitiesResolutionForLogFolderDiscovery()
        {
            string root =
                FindRepositoryRoot();

            string project =
                File.ReadAllText(
                    Path.Combine(
                        root,
                        "src",
                        "MTS3.Ascom.Center",
                        "MTS3.Ascom.Center.csproj"));

            string code =
                File.ReadAllText(
                    Path.Combine(
                        root,
                        "src",
                        "MTS3.Ascom.Center",
                        "MainWindow.xaml.cs"));

            Assert.DoesNotContain(
                "ASCOM.Utilities",
                project);

            Assert.Contains(
                "System.Reflection.Assembly.Load",
                code);

            Assert.Contains(
                "ASCOM.Utilities, Version=6.0.0.0",
                code);

            Assert.Contains(
                "ASCOM.Utilities.TraceLogger",
                code);

            Assert.Contains(
                "LogFilePath",
                code);
        }

        [Fact]
        public void SettingsShowsDynamicAscomLogFolderWithoutChangingLoggingWire()
        {
            string root =
                FindRepositoryRoot();

            string xaml =
                File.ReadAllText(
                    Path.Combine(
                        root,
                        "src",
                        "MTS3.Ascom.Center",
                        "MainWindow.xaml"));

            string code =
                File.ReadAllText(
                    Path.Combine(
                        root,
                        "src",
                        "MTS3.Ascom.Center",
                        "MainWindow.xaml.cs"));

            string stateMessage =
                File.ReadAllText(
                    Path.Combine(
                        root,
                        "src",
                        "MTS3.Core",
                        "LoggingProtocol",
                        "LoggingStateResponseWireMessage.cs"));

            string wireProtocol =
                File.ReadAllText(
                    Path.Combine(
                        root,
                        "src",
                        "MTS3.Core",
                        "LoggingProtocol",
                        "LoggingWireProtocol.cs"));

            Assert.Contains(
                "Text=\"Log folder\"",
                xaml);

            Assert.Contains(
                "<TextBox x:Name=\"LoggingLogFolderTextBlock\"",
                xaml);

            Assert.Contains(
                "IsReadOnly=\"True\"",
                xaml);

            Assert.Contains(
                "BorderThickness=\"0\"",
                xaml);

            Assert.Contains(
                "Background=\"Transparent\"",
                xaml);

            Assert.Contains(
                "TextWrapping=\"Wrap\"",
                xaml);

            Assert.Contains(
                "<Grid Margin=\"0,12,0,0\">",
                xaml);

            Assert.Contains(
                "Foreground=\"{DynamicResource CenterTextSecondaryBrush}\"",
                xaml);

            Assert.Contains(
                "FontSize=\"11\"",
                xaml);

            Assert.Contains(
                "TraceLogger",
                code);

            Assert.Contains(
                "LogFilePath",
                code);

            Assert.Matches(
                @"try\s*\{\s*disposable\.Dispose\(\);\s*\}\s*catch\s*\{",
                code);

            Assert.Contains(
                "Log-folder discovery is best-effort and must not block Center startup.",
                code);

            Assert.Contains(
                "LoggingLogFolderTextBlock.Text",
                code);

            Assert.DoesNotContain(
                @"Documents\ASCOM",
                code);

            Assert.DoesNotContain(
                @"Documents\ASCOM",
                xaml);

            // Frozen Logging protocol v1 remains level-only.
            Assert.DoesNotContain(
                "LogFilePath",
                stateMessage);

            Assert.DoesNotContain(
                "LogFilePath",
                wireProtocol);
        }

        [Fact]
        public void UserDocumentationExplainsWhereDiagnosticLogsAreFound()
        {
            string root =
                FindRepositoryRoot();

            string readme =
                File.ReadAllText(
                    Path.Combine(
                        root,
                        "README.md"));

            string installedReadme =
                File.ReadAllText(
                    Path.Combine(
                        root,
                        "src",
                        "MTS3.Ascom.Telescope",
                        "ReadMe.htm"));

            Assert.True(
                readme.IndexOf(
                    "ASCOM log folder",
                    StringComparison.OrdinalIgnoreCase) >= 0);

            Assert.True(
                readme.IndexOf(
                    "Settings",
                    StringComparison.OrdinalIgnoreCase) >= 0);

            Assert.True(
                readme.IndexOf(
                    "Logging",
                    StringComparison.OrdinalIgnoreCase) >= 0);

            Assert.True(
                installedReadme.IndexOf(
                    "ASCOM log folder",
                    StringComparison.OrdinalIgnoreCase) >= 0);

            Assert.True(
                installedReadme.IndexOf(
                    "Settings",
                    StringComparison.OrdinalIgnoreCase) >= 0);

            Assert.True(
                installedReadme.IndexOf(
                    "Logging",
                    StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static string FindRepositoryRoot()
        {
            DirectoryInfo directory =
                new DirectoryInfo(
                    AppContext.BaseDirectory);

            while (directory != null)
            {
                if (
                    File.Exists(
                        Path.Combine(
                            directory.FullName,
                            "MTS3-ASCOM.slnx"))
                )
                {
                    return directory.FullName;
                }

                directory =
                    directory.Parent;
            }

            throw new InvalidOperationException(
                "Repository root was not found.");
        }
    }
}