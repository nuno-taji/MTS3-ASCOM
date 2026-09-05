using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class MainWindowFooterHealthIconContractTests
    {
        private static readonly XNamespace Xaml =
            "http://schemas.microsoft.com/winfx/2006/xaml";

        [Fact]
        public void
            FooterHealthButton_IsCompactIconOnlyPeerOfSettings()
        {
            XDocument document =
                LoadMainWindow();

            XElement healthButton =
                RequireNamedElement(
                    document,
                    "Button",
                    "StatusDiagnosticsButton");

            XElement settingsButton =
                RequireNamedElement(
                    document,
                    "Button",
                    "CenterSettingsButton");

            Assert.Equal(
                "29",
                (string?)healthButton.Attribute(
                    "Width"));

            Assert.Equal(
                "26",
                (string?)healthButton.Attribute(
                    "Height"));

            Assert.Equal(
                "0",
                (string?)healthButton.Attribute(
                    "Padding"));

            Assert.Equal(
                (string?)settingsButton.Attribute(
                    "Width"),
                (string?)healthButton.Attribute(
                    "Width"));

            Assert.Equal(
                (string?)settingsButton.Attribute(
                    "Height"),
                (string?)healthButton.Attribute(
                    "Height"));

            Assert.Equal(
                "OnStatusDiagnosticsClick",
                (string?)healthButton.Attribute(
                    "Click"));

            XElement legacyIconText =
                RequireNamedElement(
                    document,
                    "TextBlock",
                    "StatusCardSeverityIconTextBlock");

            XElement legacyLabelText =
                RequireNamedElement(
                    document,
                    "TextBlock",
                    "StatusCardSeverityTextBlock");

            Assert.Equal(
                "Collapsed",
                (string?)legacyIconText.Attribute(
                    "Visibility"));

            Assert.Equal(
                "Collapsed",
                (string?)legacyLabelText.Attribute(
                    "Visibility"));

            XElement diagnosticsPopup =
                RequireNamedElement(
                    document,
                    "Popup",
                    "StatusDiagnosticsPopup");

            Assert.Equal(
                "{Binding ElementName=StatusDiagnosticsButton}",
                (string?)diagnosticsPopup.Attribute(
                    "PlacementTarget"));
        }

        [Fact]
        public void
            FooterHealthButton_HasThreeDedicatedVectorStatusIcons()
        {
            XDocument document =
                LoadMainWindow();

            XElement healthButton =
                RequireNamedElement(
                    document,
                    "Button",
                    "StatusDiagnosticsButton");

            string[] iconNames =
            {
                "StatusDiagnosticsOkIconGrid",
                "StatusDiagnosticsWarningIconGrid",
                "StatusDiagnosticsErrorIconGrid"
            };

            foreach (string iconName in iconNames)
            {
                XElement icon =
                    RequireNamedElement(
                        document,
                        "Grid",
                        iconName);

                Assert.True(
                    IsDescendantOf(
                        icon,
                        healthButton),
                    iconName +
                    " must live inside StatusDiagnosticsButton.");

                XElement[] vectors =
                    icon
                        .Descendants()
                        .Where(
                            element =>
                                element.Name.LocalName ==
                                    "Path" ||
                                element.Name.LocalName ==
                                    "Ellipse")
                        .ToArray();

                Assert.NotEmpty(
                    vectors);

                Assert.Empty(
                    icon
                        .Descendants()
                        .Where(
                            element =>
                                element.Name.LocalName ==
                                    "TextBlock"));
            }
        }

        [Fact]
        public void
            StatusDisplay_UpdatesVectorIconAndDiagnosticsTooltip()
        {
            string code =
                File.ReadAllText(
                    FindRepositoryFile(
                        @"src\MTS3.Ascom.Center\MainWindow.xaml.cs"));

            Assert.Contains(
                "private void UpdateStatusDiagnosticsVisual(",
                code);

            Assert.True(
                Regex.Matches(
                    code,
                    @"UpdateStatusDiagnosticsVisual\s*\(")
                    .Count >= 2,
                "UpdateStatusDiagnosticsVisual must be both defined and used.");

            Assert.Contains(
                "StatusDiagnosticsOkIconGrid.Visibility",
                code);

            Assert.Contains(
                "StatusDiagnosticsWarningIconGrid.Visibility",
                code);

            Assert.Contains(
                "StatusDiagnosticsErrorIconGrid.Visibility",
                code);

            Assert.Contains(
                "StatusDiagnosticsButton.ToolTip",
                code);

            Assert.Contains(
                "\"Diagnostics: \" + severityLabel",
                code);

            Assert.Contains(
                "Visibility.Visible",
                code);

            Assert.Contains(
                "Visibility.Collapsed",
                code);
        }

        private static XDocument LoadMainWindow()
        {
            return XDocument.Load(
                FindRepositoryFile(
                    @"src\MTS3.Ascom.Center\MainWindow.xaml"));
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

        private static bool IsDescendantOf(
            XElement element,
            XElement ancestor)
        {
            XElement? current =
                element.Parent;

            while (current != null)
            {
                if (ReferenceEquals(
                    current,
                    ancestor))
                {
                    return true;
                }

                current =
                    current.Parent;
            }

            return false;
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
