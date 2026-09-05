using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class
        MainWindowFooterNightWarningContrastContractTests
    {
        private static readonly XNamespace Xaml =
            "http://schemas.microsoft.com/winfx/2006/xaml";

        private const string WarningBackgroundKey =
            "CenterStatusWarningButtonBackgroundBrush";

        private const string WarningTriangleKey =
            "CenterStatusWarningTriangleBrush";

        private const string WarningGlyphKey =
            "CenterStatusWarningGlyphBrush";

        [Fact]
        public void
            AllThemes_DefineWarningPresentationBrushes()
        {
            foreach (string theme in ThemeNames)
            {
                XDocument document =
                    LoadTheme(
                        theme);

                RequireBrush(
                    document,
                    WarningBackgroundKey);

                RequireBrush(
                    document,
                    WarningTriangleKey);

                RequireBrush(
                    document,
                    WarningGlyphKey);
            }
        }

        [Fact]
        public void
            NightTheme_ReversesWarningPresentation()
        {
            XDocument night =
                LoadTheme(
                    "Night");

            Assert.Equal(
                "#FFF29100",
                RequireBrushColor(
                    night,
                    WarningBackgroundKey));

            Assert.Equal(
                "#FF1A0D00",
                RequireBrushColor(
                    night,
                    WarningTriangleKey));

            Assert.Equal(
                "#FFF29100",
                RequireBrushColor(
                    night,
                    WarningGlyphKey));
        }

        [Fact]
        public void
            NonNightThemes_KeepTransparentWarningButtonSurface()
        {
            foreach (string theme in new[]
            {
                "Light",
                "Dark",
                "DeepTeal"
            })
            {
                XDocument document =
                    LoadTheme(
                        theme);

                Assert.Equal(
                    "#00000000",
                    RequireBrushColor(
                        document,
                        WarningBackgroundKey));
            }
        }

        [Fact]
        public void
            WarningPresentation_UsesThemeSemanticBrushes()
        {
            XDocument document =
                XDocument.Load(
                    FindRepositoryFile(
                        @"src\MTS3.Ascom.Center\MainWindow.xaml"));

            XElement warning =
                RequireNamedElement(
                    document,
                    "Grid",
                    "StatusDiagnosticsWarningIconGrid");

            XElement background =
                RequireNamedElement(
                    document,
                    "Border",
                    "StatusDiagnosticsWarningBackgroundBorder");

            Assert.Equal(
                "{DynamicResource " +
                    WarningBackgroundKey +
                    "}",
                (string?)background.Attribute(
                    "Background"));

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
                "{DynamicResource " +
                    WarningTriangleKey +
                    "}",
                (string?)triangle.Attribute(
                    "Fill"));

            Assert.Equal(
                "{DynamicResource " +
                    WarningTriangleKey +
                    "}",
                (string?)triangle.Attribute(
                    "Stroke"));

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
                "{DynamicResource " +
                    WarningGlyphKey +
                    "}",
                (string?)stem.Attribute(
                    "Stroke"));

            XElement dot =
                Assert.Single(
                    warning
                        .Descendants()
                        .Where(
                            element =>
                                element.Name.LocalName ==
                                    "Ellipse"));

            Assert.Equal(
                "{DynamicResource " +
                    WarningGlyphKey +
                    "}",
                (string?)dot.Attribute(
                    "Fill"));
        }

        private static readonly string[] ThemeNames =
        {
            "Light",
            "Dark",
            "Night",
            "DeepTeal"
        };

        private static XDocument LoadTheme(
            string theme)
        {
            return XDocument.Load(
                FindRepositoryFile(
                    Path.Combine(
                        "src",
                        "MTS3.Ascom.Center",
                        "Themes",
                        theme + ".xaml")));
        }

        private static XElement RequireBrush(
            XDocument document,
            string key)
        {
            XElement[] matches =
                document
                    .Descendants()
                    .Where(
                        element =>
                            element.Name.LocalName ==
                                "SolidColorBrush" &&
                            string.Equals(
                                (string?)element.Attribute(
                                    Xaml + "Key"),
                                key,
                                StringComparison.Ordinal))
                    .ToArray();

            Assert.True(
                matches.Length == 1,
                "Expected one brush '" +
                    key +
                    "', found " +
                    matches.Length +
                    ".");

            return matches[0];
        }

        private static string? RequireBrushColor(
            XDocument document,
            string key)
        {
            return (string?)RequireBrush(
                document,
                key).Attribute(
                    "Color");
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
                "Expected one " +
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
