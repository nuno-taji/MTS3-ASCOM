using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class MainWindowFooterHealthColorContractTests
    {
        private static readonly XNamespace Xaml =
            "http://schemas.microsoft.com/winfx/2006/xaml";

        [Fact]
        public void
            NormalHealthIcon_KeepsCurrentPrimaryTextColor()
        {
            AssertIconUsesOnlyBrush(
                "StatusDiagnosticsOkIconGrid",
                "{DynamicResource CenterTextPrimaryBrush}");
        }

        [Fact]
        public void
            WarningHealthIcon_UsesSemanticWarningBrush()
        {
            AssertIconContainsBrush(
                "StatusDiagnosticsWarningIconGrid",
                "{DynamicResource CenterStatusWarningTriangleBrush}");
        }

        [Fact]
        public void
            ErrorHealthIcon_UsesSemanticErrorBrush()
        {
            AssertIconUsesOnlyBrush(
                "StatusDiagnosticsErrorIconGrid",
                "{DynamicResource CenterStatusErrorBrush}");
        }

        private static void AssertIconContainsBrush(
            string iconName,
            string expectedBrush)
        {
            XDocument document =
                XDocument.Load(
                    FindRepositoryFile(
                        @"src\MTS3.Ascom.Center\MainWindow.xaml"));

            XElement icon =
                RequireNamedElement(
                    document,
                    "Grid",
                    iconName);

            string[] paints =
                icon
                    .Descendants()
                    .Where(
                        element =>
                            element.Name.LocalName == "Path" ||
                            element.Name.LocalName == "Ellipse")
                    .SelectMany(
                        element =>
                            new[]
                            {
                                (string?)element.Attribute("Stroke"),
                                (string?)element.Attribute("Fill")
                            })
                    .Where(
                        value =>
                            value != null)
                    .Cast<string>()
                    .ToArray();

            Assert.Contains(
                expectedBrush,
                paints);
        }
        private static void AssertIconUsesOnlyBrush(
            string iconName,
            string expectedBrush)
        {
            XDocument document =
                XDocument.Load(
                    FindRepositoryFile(
                        @"src\MTS3.Ascom.Center\MainWindow.xaml"));

            XElement icon =
                RequireNamedElement(
                    document,
                    "Grid",
                    iconName);

            XElement[] vectors =
                icon
                    .Descendants()
                    .Where(
                        element =>
                            element.Name.LocalName == "Path" ||
                            element.Name.LocalName == "Ellipse")
                    .ToArray();

            Assert.NotEmpty(
                vectors);

            string[] paints =
                vectors
                    .SelectMany(
                        element =>
                            new[]
                            {
                                (string?)element.Attribute("Stroke"),
                                (string?)element.Attribute("Fill")
                            })
                    .Where(
                        value =>
                            value != null)
                    .Cast<string>()
                    .ToArray();

            Assert.NotEmpty(
                paints);

            foreach (string paint in paints)
            {
                Assert.Equal(
                    expectedBrush,
                    paint);
            }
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
