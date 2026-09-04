using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class MainWindowCompactShellContractTests
    {
        private static readonly XNamespace Xaml =
            "http://schemas.microsoft.com/winfx/2006/xaml";

        [Fact]
        public void
            MainWindow_HasCompactStatusEntrancesWithoutLegacyDetailSurfaces()
        {
            XDocument document =
                XDocument.Load(
                    FindMainWindowXaml());

            RequireNamedElement(
                document,
                "Button",
                "CenterSettingsButton");

            RequireNamedElement(
                document,
                "Button",
                "StatusDiagnosticsButton");

            AssertNamedElementAbsent(
                document,
                "StatusBannerBorder");

            AssertNamedElementAbsent(
                document,
                "StatusDetailsExpander");

            AssertNamedElementAbsent(
                document,
                "DiagnosticsCardBorder");

            AssertNamedElementAbsent(
                document,
                "ThemePanel");
        }
        [Fact]
        public void
            MainWindow_StatusSummaryContainsRawValuesAndHealthOpensDiagnostics()
        {
            XDocument document =
                XDocument.Load(
                    FindMainWindowXaml());

            XElement summary =
                RequireNamedElement(
                    document,
                    "Grid",
                    "StatusSummaryGrid");

            string[] rawValueNames =
            {
                "StatusCardClientsTextBlock",
                "StatusCardCommunicationTextBlock",
                "StatusCardMotionTextBlock"
            };

            foreach (string name in rawValueNames)
            {
                XElement value =
                    RequireNamedElement(
                        document,
                        "TextBlock",
                        name);

                Assert.True(
                    IsDescendantOf(
                        value,
                        summary),
                    name +
                    " must live inside the raw status summary.");
            }

            XElement diagnostics =
                RequireNamedElement(
                    document,
                    "Button",
                    "StatusDiagnosticsButton");

            XElement severity =
                RequireNamedElement(
                    document,
                    "TextBlock",
                    "StatusCardSeverityTextBlock");

            Assert.True(
                IsDescendantOf(
                    severity,
                    diagnostics),
                "Overall health label must live inside the Diagnostics entrance.");

            Assert.False(
                IsDescendantOf(
                    diagnostics,
                    summary),
                "Overall health must appear below the three raw status rows.");

            Assert.False(
                IsDescendantOf(
                    severity,
                    summary),
                "Overall health label must not be duplicated inside the raw status summary.");

            AssertNamedElementAbsent(
                document,
                "ClientsSummaryCardBorder");

            AssertNamedElementAbsent(
                document,
                "CommunicationSummaryCardBorder");

            AssertNamedElementAbsent(
                document,
                "MotionSummaryCardBorder");
        }


        [Fact]
        public void
            MainWindow_FramingUsesHelpEntranceWithoutPersistentExplanation()
        {
            XDocument document =
                XDocument.Load(
                    FindMainWindowXaml());

            XElement controlSurface =
                RequireNamedElement(
                    document,
                    "Border",
                    "FramingControlSurfaceBorder");

            XElement help =
                RequireNamedElement(
                    document,
                    "Button",
                    "FramingHelpButton");

            Assert.True(
                IsDescendantOf(
                    help,
                    controlSurface),
                "Framing Help entrance must live inside the Framing surface.");

            string[] retainedControls =
            {
                "FramingFineSpeedButton",
                "FramingFastSpeedButton",
                "FramingUpButton",
                "FramingLeftButton",
                "FramingCameraButton",
                "FramingRightButton",
                "FramingDownButton"
            };

            foreach (string name in retainedControls)
            {
                XElement control =
                    RequireNamedElement(
                        document,
                        "Button",
                        name);

                Assert.True(
                    IsDescendantOf(
                        control,
                        controlSurface),
                    name +
                    " must remain inside the Framing surface.");
            }

            AssertNamedElementAbsent(
                document,
                "FramingTargetDirectionHintTextBlock");

            AssertNamedElementAbsent(
                document,
                "FramingSelectedSpeedTextBlock");

            Assert.DoesNotContain(
                document.Descendants(),
                element =>
                    element.Name.LocalName ==
                        "TextBlock" &&
                    string.Equals(
                        (string?)element.Attribute(
                            "Text"),
                        "矢印方向へ画像上の対象を移動",
                        StringComparison.Ordinal));

            Assert.DoesNotContain(
                document.Descendants(),
                element =>
                    element.Name.LocalName ==
                        "TextBlock" &&
                    string.Equals(
                        (string?)element.Attribute(
                            "Text"),
                        "押している間だけ移動します",
                        StringComparison.Ordinal));
        }
        [Fact]
        public void
            MainWindow_IsVerticalSlimCompanionForLiveView()
        {
            XDocument document =
                XDocument.Load(
                    FindMainWindowXaml());

            XElement window =
                document.Root!;

            Assert.Equal(
                "240",
                (string?)window.Attribute("Width"));

            Assert.Null(
                (string?)window.Attribute("Height"));

            Assert.Equal(
                "Height",
                (string?)window.Attribute("SizeToContent"));

            Assert.Equal(
                "220",
                (string?)window.Attribute("MinWidth"));

            Assert.Equal(
                "CanMinimize",
                (string?)window.Attribute("ResizeMode"));

            XElement statusCard =
                RequireNamedElement(
                    document,
                    "Border",
                    "StatusCardBorder");

            XElement summary =
                RequireNamedElement(
                    document,
                    "Grid",
                    "StatusSummaryGrid");

            XElement clientsTile =
                RequireNamedElement(
                    document,
                    "Border",
                    "StatusClientsTileBorder");

            XElement communicationTile =
                RequireNamedElement(
                    document,
                    "Border",
                    "StatusCommunicationTileBorder");

            XElement motionTile =
                RequireNamedElement(
                    document,
                    "Border",
                    "StatusMotionTileBorder");

            XElement healthButton =
                RequireNamedElement(
                    document,
                    "Button",
                    "StatusDiagnosticsButton");

            XElement diagnosticsPopup =
                RequireNamedElement(
                    document,
                    "Popup",
                    "StatusDiagnosticsPopup");

            XElement footer =
                RequireNamedElement(
                    document,
                    "Grid",
                    "CenterFooterGrid");

            XElement settingsButton =
                RequireNamedElement(
                    document,
                    "Button",
                    "CenterSettingsButton");

            XElement settingsPopup =
                RequireNamedElement(
                    document,
                    "Popup",
                    "CenterSettingsPopup");

            XElement columnDefinitions =
                summary
                    .Elements()
                    .Single(
                        element =>
                            element.Name.LocalName ==
                            "Grid.ColumnDefinitions");

            Assert.Equal(
                3,
                columnDefinitions
                    .Elements()
                    .Count(
                        element =>
                            element.Name.LocalName ==
                            "ColumnDefinition"));

            Assert.True(
                IsDescendantOf(
                    clientsTile,
                    summary));

            Assert.True(
                IsDescendantOf(
                    communicationTile,
                    summary));

            Assert.True(
                IsDescendantOf(
                    motionTile,
                    summary));

            Assert.True(
                IsDescendantOf(
                    summary,
                    statusCard));

            Assert.False(
                IsDescendantOf(
                    healthButton,
                    statusCard));

            Assert.False(
                IsDescendantOf(
                    healthButton,
                    summary));

            Assert.True(
                IsDescendantOf(
                    healthButton,
                    footer));

            Assert.True(
                IsDescendantOf(
                    settingsButton,
                    footer));

            Assert.Equal(
                "Top",
                (string?)diagnosticsPopup.Attribute(
                    "Placement"));

            Assert.Equal(
                "{Binding ElementName=CenterSettingsButton}",
                (string?)settingsPopup.Attribute(
                    "PlacementTarget"));

            Assert.Equal(
                "Top",
                (string?)settingsPopup.Attribute(
                    "Placement"));

            XElement footerButtonPanel =
                footer
                    .Elements()
                    .Single(
                        element =>
                            element.Name.LocalName ==
                            "StackPanel");

            Assert.Equal(
                "Right",
                (string?)footerButtonPanel.Attribute(
                    "HorizontalAlignment"));

            Assert.Equal(
                "Horizontal",
                (string?)footerButtonPanel.Attribute(
                    "Orientation"));

            XElement[] footerButtons =
                footerButtonPanel
                    .Elements()
                    .Where(
                        element =>
                            element.Name.LocalName ==
                            "Button")
                    .ToArray();

            Assert.Equal(
                2,
                footerButtons.Length);

            Assert.Equal(
                "StatusDiagnosticsButton",
                (string?)footerButtons[0].Attribute(
                    Xaml + "Name"));

            Assert.Equal(
                "CenterSettingsButton",
                (string?)footerButtons[1].Attribute(
                    Xaml + "Name"));

            Assert.Equal(
                "5,0,0,0",
                (string?)footerButtons[1].Attribute(
                    "Margin"));

            AssertNamedElementAbsent(
                document,
                "CenterSettingsOverlayGrid");
        }
        private static void AssertNamedElementAbsent(
            XDocument document,
            string name)
        {
            Assert.DoesNotContain(
                document.Descendants(),
                element =>
                    string.Equals(
                        (string?)element.Attribute(
                            Xaml + "Name"),
                        name,
                        StringComparison.Ordinal));
        }

        private static XElement RequireNamedElement(
            XDocument document,
            string localName,
            string name)
        {
            XNamespace xaml =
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
                                    xaml + "Name"),
                                name,
                                StringComparison.Ordinal));

            Assert.True(
                element != null,
                "Required element missing: " +
                name);

            return element!;
        }
        private static bool IsDescendantOf(
            XElement element,
            XElement ancestor)
        {
            return element
                .Ancestors()
                .Contains(
                    ancestor);
        }

        private static string FindMainWindowCodeBehind()
        {
            DirectoryInfo? directory =
                new DirectoryInfo(
                    AppDomain.CurrentDomain.BaseDirectory);

            while (directory != null)
            {
                string candidate =
                    Path.Combine(
                        directory.FullName,
                        "src",
                        "MTS3.Ascom.Center",
                        "MainWindow.xaml.cs");

                if (File.Exists(candidate))
                {
                    return candidate;
                }

                directory =
                    directory.Parent;
            }

            throw new FileNotFoundException(
                "MainWindow.xaml.cs was not found.");
        }
        private static string FindMainWindowXaml()
        {
            DirectoryInfo? directory =
                new DirectoryInfo(
                    AppDomain.CurrentDomain.BaseDirectory);

            while (directory != null)
            {
                string candidate =
                    Path.Combine(
                        directory.FullName,
                        "src",
                        "MTS3.Ascom.Center",
                        "MainWindow.xaml");

                if (File.Exists(candidate))
                {
                    return candidate;
                }

                directory =
                    directory.Parent;
            }

            throw new FileNotFoundException(
                "MainWindow.xaml was not found.");
        }
    }
}
