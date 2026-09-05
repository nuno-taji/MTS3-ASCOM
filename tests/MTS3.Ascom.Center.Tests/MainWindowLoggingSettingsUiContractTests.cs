using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class MainWindowLoggingSettingsUiContractTests
    {
        private static readonly XNamespace Xaml =
            "http://schemas.microsoft.com/winfx/2006/xaml";

        [Fact]
        public void
            SettingsPopup_HasLoggingSectionWithThreeCanonicalButtons()
        {
            XDocument document =
                LoadMainWindow();

            XElement settingsPopup =
                RequireNamedElement(
                    document,
                    "Popup",
                    "CenterSettingsPopup");

            XElement loggingHeading =
                RequireTextBlock(
                    settingsPopup,
                    "Logging");

            Assert.True(
                IsDescendantOf(
                    loggingHeading,
                    settingsPopup));

            AssertLoggingButton(
                document,
                settingsPopup,
                "LoggingOffButton",
                "Off",
                "Off");

            AssertLoggingButton(
                document,
                settingsPopup,
                "LoggingTroubleshootingButton",
                "Troubleshooting",
                "Troubleshooting");

            AssertLoggingButton(
                document,
                settingsPopup,
                "LoggingDetailedButton",
                "Detailed",
                "Detailed");
        }

        [Fact]
        public void
            SettingsPopup_ShowsCurrentAppliedLoggingLevel()
        {
            XDocument document =
                LoadMainWindow();

            XElement settingsPopup =
                RequireNamedElement(
                    document,
                    "Popup",
                    "CenterSettingsPopup");

            XElement currentLogging =
                RequireNamedElement(
                    document,
                    "TextBlock",
                    "CurrentLoggingTextBlock");

            Assert.True(
                IsDescendantOf(
                    currentLogging,
                    settingsPopup),
                "Current Logging value must live inside the existing Settings popup.");

            Assert.Equal(
                "-",
                (string?)currentLogging.Attribute("Text"));

            Assert.Null(
                currentLogging.Attribute("Foreground"));
        }

        [Fact]
        public void
            LoggingSettings_KeepExistingCompactShellAndUseButtonsOnly()
        {
            XDocument document =
                LoadMainWindow();

            XElement window =
                document.Root
                ?? throw new Xunit.Sdk.XunitException(
                    "MainWindow root Window is missing.");

            Assert.Equal(
                "240",
                (string?)window.Attribute("Width"));

            Assert.Equal(
                "Height",
                (string?)window.Attribute("SizeToContent"));

            Assert.Equal(
                "220",
                (string?)window.Attribute("MinWidth"));

            Assert.Equal(
                "CanMinimize",
                (string?)window.Attribute("ResizeMode"));

            XElement settingsPopup =
                RequireNamedElement(
                    document,
                    "Popup",
                    "CenterSettingsPopup");

            string[] loggingButtonNames =
            {
                "LoggingOffButton",
                "LoggingTroubleshootingButton",
                "LoggingDetailedButton"
            };

            foreach (string name in loggingButtonNames)
            {
                XElement button =
                    RequireNamedElement(
                        document,
                        "Button",
                        name);

                Assert.True(
                    IsDescendantOf(
                        button,
                        settingsPopup),
                    name +
                    " must stay inside the existing Settings popup.");
            }

            XElement[] loggingComboBoxes =
                settingsPopup
                    .Descendants()
                    .Where(
                        element =>
                            element.Name.LocalName ==
                                "ComboBox" &&
                            ((string?)element.Attribute(
                                Xaml + "Name"))
                                ?.StartsWith(
                                    "Logging",
                                    StringComparison.Ordinal) ==
                                true)
                    .ToArray();

            XElement[] loggingRadioButtons =
                settingsPopup
                    .Descendants()
                    .Where(
                        element =>
                            element.Name.LocalName ==
                                "RadioButton" &&
                            ((string?)element.Attribute(
                                Xaml + "Name"))
                                ?.StartsWith(
                                    "Logging",
                                    StringComparison.Ordinal) ==
                                true)
                    .ToArray();

            Assert.Empty(
                loggingComboBoxes);

            Assert.Empty(
                loggingRadioButtons);
        }

        private static void AssertLoggingButton(
            XDocument document,
            XElement settingsPopup,
            string name,
            string content,
            string tag)
        {
            XElement button =
                RequireNamedElement(
                    document,
                    "Button",
                    name);

            Assert.True(
                IsDescendantOf(
                    button,
                    settingsPopup),
                name +
                " must live inside the existing Settings popup.");

            Assert.Equal(
                content,
                (string?)button.Attribute("Content"));

            Assert.Equal(
                tag,
                (string?)button.Attribute("Tag"));

            Assert.Equal(
                "{DynamicResource CenterButtonStyle}",
                (string?)button.Attribute("Style"));
        }

        private static XElement RequireTextBlock(
            XElement ancestor,
            string text)
        {
            XElement[] matches =
                ancestor
                    .Descendants()
                    .Where(
                        element =>
                            element.Name.LocalName ==
                                "TextBlock" &&
                            string.Equals(
                                (string?)element.Attribute(
                                    "Text"),
                                text,
                                StringComparison.Ordinal))
                    .ToArray();

            Assert.Single(
                matches);

            return matches[0];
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

        private static XDocument LoadMainWindow()
        {
            return XDocument.Load(
                FindRepositoryFile(
                    @"src\MTS3.Ascom.Center\MainWindow.xaml"));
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
