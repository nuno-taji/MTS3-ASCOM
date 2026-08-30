using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class MainWindowStatusCardUiContractTests
    {
        [Fact]
        public void
            MainWindow_HasTopStatusCardAndCollapsedDetailsWithoutHidingOperationalTools()
        {
            string xamlPath =
                FindRepositoryFile(
                    @"src\MTS3.Ascom.Center\MainWindow.xaml");

            XDocument document =
                XDocument.Load(xamlPath);

            XNamespace presentation =
                "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

            XNamespace xaml =
                "http://schemas.microsoft.com/winfx/2006/xaml";

            XElement scrollViewer =
                document.Root.Element(
                    presentation + "ScrollViewer");

            Assert.NotNull(scrollViewer);

            XElement rootGrid =
                scrollViewer.Element(
                    presentation + "Grid");

            Assert.NotNull(rootGrid);

            XElement severity =
                RequireNamedElement(
                    rootGrid,
                    presentation + "TextBlock",
                    xaml,
                    "StatusCardSeverityTextBlock");

            XElement explanation =
                RequireNamedElement(
                    rootGrid,
                    presentation + "TextBlock",
                    xaml,
                    "StatusCardExplanationTextBlock");

            XElement clients =
                RequireNamedElement(
                    rootGrid,
                    presentation + "TextBlock",
                    xaml,
                    "StatusCardClientsTextBlock");

            XElement motion =
                RequireNamedElement(
                    rootGrid,
                    presentation + "TextBlock",
                    xaml,
                    "StatusCardMotionTextBlock");

            Assert.Equal(
                "注意",
                (string)severity.Attribute("Text"));

            Assert.Equal(
                "ドライバーとの状態通信を確認できません。",
                (string)explanation.Attribute("Text"));

            Assert.Equal(
                "-",
                (string)clients.Attribute("Text"));

            Assert.Equal(
                "-",
                (string)motion.Attribute("Text"));

            string fontSizeText =
                (string)severity.Attribute("FontSize");

            Assert.False(
                string.IsNullOrWhiteSpace(fontSizeText));

            Assert.True(
                double.Parse(
                    fontSizeText,
                    CultureInfo.InvariantCulture) >= 24.0);

            XElement details =
                RequireNamedElement(
                    rootGrid,
                    presentation + "Expander",
                    xaml,
                    "StatusDetailsExpander");

            Assert.Equal(
                "詳細を表示",
                (string)details.Attribute("Header"));

            Assert.Equal(
                "False",
                (string)details.Attribute("IsExpanded"));

            // Existing detailed values must live under the Expander.
            string[] detailedValueNames =
            {
                "DriverValueTextBlock",
                "AscomClientsValueTextBlock",
                "ComValueTextBlock",
                "HardwareValueTextBlock",
                "PublicMotionTextBlock",
                "CommunicationValueTextBlock"
            };

            foreach (string name in detailedValueNames)
            {
                Assert.NotNull(
                    FindNamedDescendant(
                        details,
                        xaml,
                        name));
            }

            // Keep authoritative unified Motion row identity.
            XElement publicMotion =
                FindNamedDescendant(
                    details,
                    xaml,
                    "PublicMotionTextBlock");

            Assert.NotNull(publicMotion);

            Assert.Equal(
                "4",
                (string)publicMotion.Attribute("Grid.Row"));

            // Communication detail must be user-facing, not protocol jargon.
            XElement communicationLabel =
                details
                    .Descendants(
                        presentation + "TextBlock")
                    .SingleOrDefault(
                        element =>
                            string.Equals(
                                (string)element.Attribute("Text"),
                                "通信",
                                StringComparison.Ordinal));

            Assert.NotNull(
                communicationLabel);

            // Framing remains an operational control outside collapsed details.
            XElement framingButton =
                RequireNamedElement(
                    rootGrid,
                    presentation + "Button",
                    xaml,
                    "FramingPositiveButton");

            Assert.False(
                IsDescendantOf(
                    framingButton,
                    details));

            Assert.Equal(
                "5",
                (string)framingButton.Attribute("Grid.Row"));

            // Diagnostics also remains outside collapsed details.
            XElement incidentLabel =
                rootGrid
                    .Descendants(
                        presentation + "TextBlock")
                    .SingleOrDefault(
                        element =>
                            string.Equals(
                                (string)element.Attribute("Text"),
                                "Diagnostics",
                                StringComparison.Ordinal));

            Assert.NotNull(
                incidentLabel);

            Assert.False(
                IsDescendantOf(
                    incidentLabel,
                    details));

            XElement incidentPanel =
                incidentLabel.Parent.Parent;

            Assert.NotNull(
                incidentPanel);

            Assert.Equal(
                "6",
                (string)incidentPanel.Attribute("Grid.Row"));
        }

        private static XElement RequireNamedElement(
            XElement root,
            XName elementName,
            XNamespace xaml,
            string name)
        {
            XElement element =
                root
                    .Descendants(elementName)
                    .SingleOrDefault(
                        candidate =>
                            string.Equals(
                                (string)candidate.Attribute(
                                    xaml + "Name"),
                                name,
                                StringComparison.Ordinal));

            Assert.NotNull(element);

            return element;
        }

        private static XElement FindNamedDescendant(
            XElement root,
            XNamespace xaml,
            string name)
        {
            return
                root
                    .Descendants()
                    .SingleOrDefault(
                        candidate =>
                            string.Equals(
                                (string)candidate.Attribute(
                                    xaml + "Name"),
                                name,
                                StringComparison.Ordinal));
        }

        private static bool IsDescendantOf(
            XElement child,
            XElement possibleAncestor)
        {
            XElement current =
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

        private static string FindRepositoryFile(
            string relativePath)
        {
            DirectoryInfo directory =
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