using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using MTS3.Core.FramingProtocol;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class MainWindowFinalNormalLayoutContractTests
    {
        private static readonly XNamespace Presentation =
            "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

        private static readonly XNamespace Xaml =
            "http://schemas.microsoft.com/winfx/2006/xaml";

        [Fact]
        public void
            MainWindow_StatusDetailsLiveInsideStatusCard()
        {
            XDocument document =
                LoadMainWindow();

            XElement statusCard =
                RequireNamedElement(
                    document,
                    "Border",
                    "StatusCardBorder");

            XElement details =
                RequireNamedElement(
                    document,
                    "Expander",
                    "StatusDetailsExpander");

            Assert.True(
                IsDescendantOf(
                    details,
                    statusCard),
                "StatusDetailsExpander must live inside StatusCardBorder.");
        }

        [Fact]
        public void
            MainWindow_DetailLabelsMatchFinalNormalDesign()
        {
            XDocument document =
                LoadMainWindow();

            XElement details =
                RequireNamedElement(
                    document,
                    "Expander",
                    "StatusDetailsExpander");

            HashSet<string> labels =
                new HashSet<string>(
                    details
                        .Descendants(
                            Presentation + "TextBlock")
                        .Where(
                            element =>
                                element.Attribute(
                                    Xaml + "Name") == null)
                        .Select(
                            element =>
                                (string?)element.Attribute(
                                    "Text"))
                        .Where(
                            text =>
                                !string.IsNullOrEmpty(text))
                        .Select(
                            text =>
                                text!),
                    StringComparer.Ordinal);

            Assert.Contains(
                "Driver Online",
                labels);

            Assert.Contains(
                "MTS-3 Connected",
                labels);

            Assert.Contains(
                "COM Port",
                labels);

            Assert.Contains(
                "Communication Normal",
                labels);

            Assert.Contains(
                "Clients",
                labels);

            Assert.Contains(
                "Motion",
                labels);

            Assert.DoesNotContain(
                "Driver",
                labels);

            Assert.DoesNotContain(
                "ASCOM Clients",
                labels);

            Assert.DoesNotContain(
                "COM",
                labels);

            Assert.DoesNotContain(
                "Hardware",
                labels);

            Assert.DoesNotContain(
                "通信",
                labels);
        }

        [Fact]
        public void
            MainWindow_FramingHasDedicatedCard()
        {
            XDocument document =
                LoadMainWindow();

            XElement framingCard =
                RequireNamedElement(
                    document,
                    "Border",
                    "FramingCardBorder");

            XElement framingButton =
                RequireNamedElement(
                    document,
                    "Button",
                    "FramingUpButton");

            Assert.True(
                IsDescendantOf(
                    framingButton,
                    framingCard),
                "FramingUpButton must remain inside FramingCardBorder.");

            Assert.Contains(
                framingCard
                    .Descendants(
                        Presentation + "TextBlock"),
                element =>
                    string.Equals(
                        (string?)element.Attribute(
                            "Text"),
                        "Framing",
                        StringComparison.Ordinal));

            Assert.Equal(
                "↑",
                (string?)framingButton.Attribute(
                    "Content"));
        }

        [Fact]
        public void
            MainWindow_FramingUsesCompactTwoColumnLayoutWithoutLegacyPrimaryButton()
        {
            XDocument document =
                LoadMainWindow();

            XElement window =
                Assert.IsType<XElement>(
                    document.Root);

            XElement compactGrid =
                RequireNamedElement(
                    document,
                    "Grid",
                    "FramingCompactGrid");

            XElement modePanel =
                RequireNamedElement(
                    document,
                    "StackPanel",
                    "FramingModePanel");

            XElement arrowGrid =
                RequireNamedElement(
                    document,
                    "Grid",
                    "FramingArrowScaffoldGrid");

            Assert.True(
                IsDescendantOf(
                    modePanel,
                    compactGrid),
                "Framing mode controls must live in the compact grid.");

            Assert.True(
                IsDescendantOf(
                    arrowGrid,
                    compactGrid),
                "Framing arrows must live in the compact grid.");

            Assert.Equal(
                "0",
                (string?)modePanel.Attribute(
                    "Grid.Column"));

            Assert.Equal(
                "1",
                (string?)arrowGrid.Attribute(
                    "Grid.Column"));

            Assert.Equal(
                "720",
                (string?)window.Attribute(
                    "Height"));

            Assert.DoesNotContain(
                document.Descendants(),
                element =>
                    string.Equals(
                        (string?)element.Attribute(
                            Xaml + "Name"),
                        "FramingPositiveButton",
                        StringComparison.Ordinal));
        }

        [Fact]
        public void
            MainWindow_DiagnosticsHasDedicatedCard()
        {
            XDocument document =
                LoadMainWindow();

            XElement diagnosticsCard =
                RequireNamedElement(
                    document,
                    "Border",
                    "DiagnosticsCardBorder");

            XElement refreshButton =
                RequireNamedElement(
                    document,
                    "Button",
                    "RapUpRefreshButton");

            XElement resultTextBox =
                RequireNamedElement(
                    document,
                    "TextBox",
                    "RapUpResultTextBox");

            Assert.True(
                IsDescendantOf(
                    refreshButton,
                    diagnosticsCard),
                "RapUpRefreshButton must live inside DiagnosticsCardBorder.");

            Assert.True(
                IsDescendantOf(
                    resultTextBox,
                    diagnosticsCard),
                "RapUpResultTextBox must live inside DiagnosticsCardBorder.");

            Assert.Contains(
                diagnosticsCard
                    .Descendants(
                        Presentation + "TextBlock"),
                element =>
                    string.Equals(
                        (string?)element.Attribute(
                            "Text"),
                        "Diagnostics",
                        StringComparison.Ordinal));
        }

        [Fact]
        public void
            MainWindow_ThemePanelComesAfterOperationalCards()
        {
            XDocument document =
                LoadMainWindow();

            XElement contentGrid =
                RequireContentGrid(
                    document);

            XElement statusCard =
                RequireNamedElement(
                    document,
                    "Border",
                    "StatusCardBorder");

            XElement framingCard =
                RequireNamedElement(
                    document,
                    "Border",
                    "FramingCardBorder");

            XElement diagnosticsCard =
                RequireNamedElement(
                    document,
                    "Border",
                    "DiagnosticsCardBorder");

            XElement themePanel =
                RequireNamedElement(
                    document,
                    "StackPanel",
                    "ThemePanel");

            Assert.Same(
                contentGrid,
                statusCard.Parent);

            Assert.Same(
                contentGrid,
                framingCard.Parent);

            Assert.Same(
                contentGrid,
                diagnosticsCard.Parent);

            Assert.Same(
                contentGrid,
                themePanel.Parent);

            List<XElement> children =
                contentGrid
                    .Elements()
                    .ToList();

            int statusIndex =
                children.IndexOf(
                    statusCard);

            int framingIndex =
                children.IndexOf(
                    framingCard);

            int diagnosticsIndex =
                children.IndexOf(
                    diagnosticsCard);

            int themeIndex =
                children.IndexOf(
                    themePanel);

            Assert.True(
                statusIndex >= 0);

            Assert.True(
                framingIndex > statusIndex,
                "Framing card must follow Status card.");

            Assert.True(
                diagnosticsIndex > framingIndex,
                "Diagnostics card must follow Framing card.");

            Assert.True(
                themeIndex > diagnosticsIndex,
                "Theme panel must be the final Normal-mode section.");
        }

        [Fact]
        public void
            MainWindow_FramingOffersFineAndFastSpeedSelection()
        {
            XDocument document =
                LoadMainWindow();

            XElement modePanel =
                RequireNamedElement(
                    document,
                    "StackPanel",
                    "FramingModePanel");

            XElement fineButton =
                RequireNamedElement(
                    document,
                    "Button",
                    "FramingFineSpeedButton");

            XElement fastButton =
                RequireNamedElement(
                    document,
                    "Button",
                    "FramingFastSpeedButton");

            XElement selectedSpeed =
                RequireNamedElement(
                    document,
                    "TextBlock",
                    "FramingSelectedSpeedTextBlock");

            Assert.True(
                IsDescendantOf(
                    fineButton,
                    modePanel),
                "FINE speed button must live inside FramingModePanel.");

            Assert.True(
                IsDescendantOf(
                    fastButton,
                    modePanel),
                "FAST speed button must live inside FramingModePanel.");

            Assert.True(
                IsDescendantOf(
                    selectedSpeed,
                    modePanel),
                "Selected speed display must live inside FramingModePanel.");

            Assert.Equal(
                "FINE",
                (string?)fineButton.Attribute(
                    "Content"));

            Assert.Equal(
                FramingWireProtocol.SpeedFine,
                (string?)fineButton.Attribute(
                    "Tag"));

            Assert.Equal(
                "OnFramingSpeedClick",
                (string?)fineButton.Attribute(
                    "Click"));

            Assert.Equal(
                "FAST",
                (string?)fastButton.Attribute(
                    "Content"));

            Assert.Equal(
                FramingWireProtocol.SpeedFast,
                (string?)fastButton.Attribute(
                    "Tag"));

            Assert.Equal(
                "OnFramingSpeedClick",
                (string?)fastButton.Attribute(
                    "Click"));

            Assert.Equal(
                "FAST",
                (string?)selectedSpeed.Attribute(
                    "Text"));
        }
        private static XElement RequireContentGrid(
            XDocument document)
        {
            XElement window =
                Assert.IsType<XElement>(
                    document.Root);

            XElement scrollViewer =
                Assert.Single(
                    window
                        .Elements()
                        .Where(
                            element =>
                                element.Name.LocalName ==
                                    "ScrollViewer"));

            XElement contentGrid =
                Assert.Single(
                    scrollViewer
                        .Elements()
                        .Where(
                            element =>
                                element.Name.LocalName ==
                                    "Grid"));

            Assert.Equal(
                "Top",
                (string?)contentGrid.Attribute(
                    "VerticalAlignment"));

            return contentGrid;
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