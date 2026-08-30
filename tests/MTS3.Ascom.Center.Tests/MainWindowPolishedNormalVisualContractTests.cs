using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class MainWindowPolishedNormalVisualContractTests
    {
        private static readonly XNamespace Presentation =
            "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

        private static readonly XNamespace Xaml =
            "http://schemas.microsoft.com/winfx/2006/xaml";

        [Fact]
        public void
            MainWindow_IsNarrowVerticalCompanionTool()
        {
            XDocument document =
                LoadMainWindow();

            XElement window =
                Assert.IsType<XElement>(
                    document.Root);

            double width =
                ParseDimension(
                    window,
                    "Width");

            double height =
                ParseDimension(
                    window,
                    "Height");

            Assert.InRange(
                width,
                380.0,
                480.0);

            Assert.True(
                height > width,
                "Normal Center should be a narrow vertical companion tool.");
        }

        [Fact]
        public void
            MainWindow_StatusCardHasDedicatedStatusBanner()
        {
            XDocument document =
                LoadMainWindow();

            XElement statusCard =
                RequireNamedElement(
                    document,
                    "Border",
                    "StatusCardBorder");

            XElement banner =
                RequireNamedElement(
                    document,
                    "Border",
                    "StatusBannerBorder");

            XElement severity =
                RequireNamedElement(
                    document,
                    "TextBlock",
                    "StatusCardSeverityTextBlock");

            XElement explanation =
                RequireNamedElement(
                    document,
                    "TextBlock",
                    "StatusCardExplanationTextBlock");

            Assert.True(
                IsDescendantOf(
                    banner,
                    statusCard));

            Assert.True(
                IsDescendantOf(
                    severity,
                    banner));

            Assert.True(
                IsDescendantOf(
                    explanation,
                    banner));

            Assert.Equal(
                "{DynamicResource CenterSurfaceAltBrush}",
                (string?)banner.Attribute(
                    "Background"));
        }

        [Fact]
        public void
            MainWindow_StatusCardHasThreeSummaryTiles()
        {
            XDocument document =
                LoadMainWindow();

            XElement summaryGrid =
                RequireNamedElement(
                    document,
                    "Grid",
                    "StatusSummaryGrid");

            XElement clients =
                RequireNamedElement(
                    document,
                    "Border",
                    "ClientsSummaryCardBorder");

            XElement communication =
                RequireNamedElement(
                    document,
                    "Border",
                    "CommunicationSummaryCardBorder");

            XElement motion =
                RequireNamedElement(
                    document,
                    "Border",
                    "MotionSummaryCardBorder");

            XElement[] tiles =
            {
                clients,
                communication,
                motion
            };

            foreach (XElement tile in tiles)
            {
                Assert.Same(
                    summaryGrid,
                    tile.Parent);

                Assert.Equal(
                    "{DynamicResource CenterSurfaceAltBrush}",
                    (string?)tile.Attribute(
                        "Background"));

                Assert.Equal(
                    "{DynamicResource CenterBorderBrush}",
                    (string?)tile.Attribute(
                        "BorderBrush"));
            }
        }

        [Fact]
        public void
            MainWindow_SummaryTilesExposeAuthoritativeValues()
        {
            XDocument document =
                LoadMainWindow();

            XElement clientsCard =
                RequireNamedElement(
                    document,
                    "Border",
                    "ClientsSummaryCardBorder");

            XElement communicationCard =
                RequireNamedElement(
                    document,
                    "Border",
                    "CommunicationSummaryCardBorder");

            XElement motionCard =
                RequireNamedElement(
                    document,
                    "Border",
                    "MotionSummaryCardBorder");

            XElement clients =
                RequireNamedElement(
                    document,
                    "TextBlock",
                    "StatusCardClientsTextBlock");

            XElement communication =
                RequireNamedElement(
                    document,
                    "TextBlock",
                    "StatusCardCommunicationTextBlock");

            XElement motion =
                RequireNamedElement(
                    document,
                    "TextBlock",
                    "StatusCardMotionTextBlock");

            Assert.True(
                IsDescendantOf(
                    clients,
                    clientsCard));

            Assert.True(
                IsDescendantOf(
                    communication,
                    communicationCard));

            Assert.True(
                IsDescendantOf(
                    motion,
                    motionCard));
        }

        [Fact]
        public void
            MainWindow_FramingCardHasDedicatedControlSurface()
        {
            XDocument document =
                LoadMainWindow();

            XElement framingCard =
                RequireNamedElement(
                    document,
                    "Border",
                    "FramingCardBorder");

            XElement controlSurface =
                RequireNamedElement(
                    document,
                    "Border",
                    "FramingControlSurfaceBorder");

            XElement button =
                RequireNamedElement(
                    document,
                    "Button",
                    "FramingPositiveButton");

            Assert.True(
                IsDescendantOf(
                    controlSurface,
                    framingCard));

            Assert.True(
                IsDescendantOf(
                    button,
                    controlSurface));

            Assert.Equal(
                "{DynamicResource CenterSurfaceAltBrush}",
                (string?)controlSurface.Attribute(
                    "Background"));

            Assert.Equal(
                "Press & Hold: Primary + (FAST)",
                (string?)button.Attribute(
                    "Content"));
        }

        [Fact]
        public void
            MainWindow_ThemePanelIsCompactSingleRow()
        {
            XDocument document =
                LoadMainWindow();

            XElement themePanel =
                RequireNamedElement(
                    document,
                    "StackPanel",
                    "ThemePanel");

            Assert.Equal(
                "Horizontal",
                (string?)themePanel.Attribute(
                    "Orientation"));

            XElement currentTheme =
                RequireNamedElement(
                    document,
                    "TextBlock",
                    "CurrentThemeTextBlock");

            Assert.True(
                IsDescendantOf(
                    currentTheme,
                    themePanel));

            string[] themeButtons =
            {
                "ThemeLightButton",
                "ThemeDarkButton",
                "ThemeNightButton",
                "ThemeDeepTealButton"
            };

            foreach (string name in themeButtons)
            {
                XElement button =
                    RequireNamedElement(
                        document,
                        "Button",
                        name);

                Assert.True(
                    IsDescendantOf(
                        button,
                        themePanel));
            }
        }

        private static double ParseDimension(
            XElement element,
            string attributeName)
        {
            string? text =
                (string?)element.Attribute(
                    attributeName);

            Assert.False(
                string.IsNullOrWhiteSpace(
                    text));

            return double.Parse(
                text!,
                CultureInfo.InvariantCulture);
        }

        private static XElement RequireNamedElement(
            XDocument document,
            string localName,
            string name)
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
                                    Xaml + "Name"),
                                name,
                                StringComparison.Ordinal));

            Assert.True(
                element != null,
                "Required element missing: " +
                name);

            return element!;
        }

        private static bool IsDescendantOf(
            XElement child,
            XElement possibleAncestor)
        {
            XElement? current =
                child.Parent;

            while (current != null)
            {
                if (ReferenceEquals(
                    current,
                    possibleAncestor))
                {
                    return true;
                }

                current =
                    current.Parent;
            }

            return false;
        }

        private static XDocument LoadMainWindow()
        {
            return XDocument.Load(
                FindRepositoryPath(
                    "src",
                    "MTS3.Ascom.Center",
                    "MainWindow.xaml"));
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
                new DirectoryInfo(
                    start);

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