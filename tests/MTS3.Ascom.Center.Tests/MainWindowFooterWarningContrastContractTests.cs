using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class
        MainWindowFooterWarningContrastContractTests
    {
        private const string WarningBrush =
            "{DynamicResource CenterStatusWarningTriangleBrush}";

        private const string ButtonBackgroundBrush =
            "{DynamicResource CenterStatusWarningGlyphBrush}";

        [Fact]
        public void
            WarningTriangle_IsFilledWithSemanticWarningBrush()
        {
            XElement warning =
                GetWarningIcon();

            XElement triangle =
                Assert.Single(
                    warning
                        .Descendants()
                        .Where(
                            element =>
                                element.Name.LocalName ==
                                    "Path" &&
                                string.Equals(
                                    (string?)element.Attribute(
                                        "Data"),
                                    "M8,1.5 L14.5,13.5 L1.5,13.5 Z",
                                    StringComparison.Ordinal)));

            Assert.Equal(
                WarningBrush,
                (string?)triangle.Attribute(
                    "Fill"));

            Assert.Equal(
                WarningBrush,
                (string?)triangle.Attribute(
                    "Stroke"));
        }

        [Fact]
        public void
            WarningExclamationStem_UsesButtonBackgroundForContrast()
        {
            XElement warning =
                GetWarningIcon();

            XElement stem =
                Assert.Single(
                    warning
                        .Descendants()
                        .Where(
                            element =>
                                element.Name.LocalName ==
                                    "Path" &&
                                string.Equals(
                                    (string?)element.Attribute(
                                        "Data"),
                                    "M8,5 L8,9",
                                    StringComparison.Ordinal)));

            Assert.Equal(
                ButtonBackgroundBrush,
                (string?)stem.Attribute(
                    "Stroke"));
        }

        [Fact]
        public void
            WarningExclamationDot_UsesButtonBackgroundForContrast()
        {
            XElement warning =
                GetWarningIcon();

            XElement dot =
                Assert.Single(
                    warning
                        .Descendants()
                        .Where(
                            element =>
                                element.Name.LocalName ==
                                    "Ellipse"));

            Assert.Equal(
                ButtonBackgroundBrush,
                (string?)dot.Attribute(
                    "Fill"));
        }

        private static XElement GetWarningIcon()
        {
            XDocument document =
                XDocument.Load(
                    FindRepositoryFile(
                        @"src\MTS3.Ascom.Center\MainWindow.xaml"));

            XNamespace xaml =
                "http://schemas.microsoft.com/winfx/2006/xaml";

            XElement[] matches =
                document
                    .Descendants()
                    .Where(
                        element =>
                            element.Name.LocalName ==
                                "Grid" &&
                            string.Equals(
                                (string?)element.Attribute(
                                    xaml + "Name"),
                                "StatusDiagnosticsWarningIconGrid",
                                StringComparison.Ordinal))
                    .ToArray();

            return Assert.Single(
                matches);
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
