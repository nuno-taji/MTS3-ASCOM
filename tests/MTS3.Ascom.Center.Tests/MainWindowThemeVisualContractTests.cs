using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class MainWindowThemeVisualContractTests
    {
        private const string DynamicWindowBackground =
            "{DynamicResource CenterWindowBackgroundBrush}";

        private const string DynamicPrimaryText =
            "{DynamicResource CenterTextPrimaryBrush}";

        private const string DynamicSurface =
            "{DynamicResource CenterSurfaceBrush}";

        private const string DynamicBorder =
            "{DynamicResource CenterBorderBrush}";

        private const string DynamicButtonStyle =
            "{DynamicResource CenterButtonStyle}";

        private const string DynamicReadOnlyTextBoxStyle =
            "{DynamicResource CenterReadOnlyTextBoxStyle}";

        [Fact]
        public void
            MainWindow_UsesThemeResourcesForWindowAndStatusCard()
        {
            XDocument document =
                XDocument.Load(
                    FindRepositoryPath(
                        "src",
                        "MTS3.Ascom.Center",
                        "MainWindow.xaml"));

            XElement window =
                Assert.IsType<XElement>(
                    document.Root);

            Assert.Equal(
                DynamicWindowBackground,
                (string?)window.Attribute(
                    "Background"));

            Assert.Equal(
                DynamicPrimaryText,
                (string?)window.Attribute(
                    "Foreground"));

            XElement statusCard =
                RequireNamedElement(
                    document,
                    "Border",
                    "StatusCardBorder");

            Assert.Equal(
                DynamicSurface,
                (string?)statusCard.Attribute(
                    "Background"));

            Assert.Equal(
                DynamicBorder,
                (string?)statusCard.Attribute(
                    "BorderBrush"));
        }

        [Fact]
        public void
            MainWindow_UsesSharedThemeStylesForOperationalControls()
        {
            XDocument document =
                XDocument.Load(
                    FindRepositoryPath(
                        "src",
                        "MTS3.Ascom.Center",
                        "MainWindow.xaml"));

            XElement framing =
                RequireNamedElement(
                    document,
                    "Button",
                    "FramingPositiveButton");

            XElement refresh =
                RequireNamedElement(
                    document,
                    "Button",
                    "RapUpRefreshButton");

            XElement diagnostics =
                RequireNamedElement(
                    document,
                    "TextBox",
                    "RapUpResultTextBox");

            Assert.Equal(
                DynamicButtonStyle,
                (string?)framing.Attribute(
                    "Style"));

            Assert.Equal(
                DynamicButtonStyle,
                (string?)refresh.Attribute(
                    "Style"));

            Assert.Equal(
                DynamicReadOnlyTextBoxStyle,
                (string?)diagnostics.Attribute(
                    "Style"));
        }

        [Fact]
        public void
            App_DefinesDynamicSharedThemeStyles()
        {
            XDocument document =
                XDocument.Load(
                    FindRepositoryPath(
                        "src",
                        "MTS3.Ascom.Center",
                        "App.xaml"));

            XNamespace x =
                "http://schemas.microsoft.com/winfx/2006/xaml";

            XElement buttonStyle =
                RequireResourceByKey(
                    document,
                    x,
                    "Style",
                    "CenterButtonStyle");

            XElement textBoxStyle =
                RequireResourceByKey(
                    document,
                    x,
                    "Style",
                    "CenterReadOnlyTextBoxStyle");

            Assert.Equal(
                "Button",
                (string?)buttonStyle.Attribute(
                    "TargetType"));

            Assert.Equal(
                "TextBox",
                (string?)textBoxStyle.Attribute(
                    "TargetType"));

            string appText =
                File.ReadAllText(
                    FindRepositoryPath(
                        "src",
                        "MTS3.Ascom.Center",
                        "App.xaml"));

            Assert.Contains(
                "CenterButtonBackgroundBrush",
                appText);

            Assert.Contains(
                "CenterButtonHoverBrush",
                appText);

            Assert.Contains(
                "CenterButtonPressedBrush",
                appText);

            Assert.Contains(
                "CenterTextPrimaryBrush",
                appText);

            Assert.Contains(
                "CenterSurfaceAltBrush",
                appText);

            Assert.Contains(
                "CenterBorderBrush",
                appText);
        }

        private static XElement RequireNamedElement(
            XDocument document,
            string localName,
            string name)
        {
            XNamespace x =
                "http://schemas.microsoft.com/winfx/2006/xaml";

            XElement? element =
                document
                    .Descendants()
                    .SingleOrDefault(
                        candidate =>
                            candidate.Name.LocalName ==
                                localName &&
                            string.Equals(
                                (string?)candidate.Attribute(
                                    x + "Name"),
                                name,
                                StringComparison.Ordinal));

            Assert.True(
                element != null,
                "GUI-3A RED: named element missing: " +
                name);

            return element!;
        }

        private static XElement RequireResourceByKey(
            XDocument document,
            XNamespace x,
            string localName,
            string key)
        {
            XElement? element =
                document
                    .Descendants()
                    .SingleOrDefault(
                        candidate =>
                            candidate.Name.LocalName ==
                                localName &&
                            string.Equals(
                                (string?)candidate.Attribute(
                                    x + "Key"),
                                key,
                                StringComparison.Ordinal));

            Assert.True(
                element != null,
                "GUI-3A RED: resource missing: " +
                key);

            return element!;
        }

        private static string FindRepositoryPath(
            params string[] parts)
        {
            string? found =
                TryFindFrom(
                    Directory.GetCurrentDirectory(),
                    parts);

            if (found != null)
            {
                return found;
            }

            found =
                TryFindFrom(
                    AppContext.BaseDirectory,
                    parts);

            if (found != null)
            {
                return found;
            }

            throw new InvalidOperationException(
                "Repository root could not be located.");
        }

        private static string? TryFindFrom(
            string start,
            string[] parts)
        {
            var directory =
                new DirectoryInfo(start);

            while (directory != null)
            {
                string marker =
                    Path.Combine(
                        directory.FullName,
                        "src",
                        "MTS3.Ascom.Center",
                        "MTS3.Ascom.Center.csproj");

                if (File.Exists(marker))
                {
                    string path =
                        directory.FullName;

                    foreach (string part in parts)
                    {
                        path =
                            Path.Combine(
                                path,
                                part);
                    }

                    return path;
                }

                directory =
                    directory.Parent;
            }

            return null;
        }
    }
}