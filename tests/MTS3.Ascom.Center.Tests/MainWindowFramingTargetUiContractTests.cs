using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class MainWindowFramingTargetUiContractTests
    {
        private static readonly XNamespace Xaml =
            "http://schemas.microsoft.com/winfx/2006/xaml";

        [Fact]
        public void
            FramingControlSurface_ExplainsTargetMovementThroughHelpPopup()
        {
            XDocument document =
                XDocument.Load(
                    FindMainWindowXaml());

            XElement controlSurface =
                RequireNamedElement(
                    document,
                    "Border",
                    "FramingControlSurfaceBorder");

            XElement helpButton =
                RequireNamedElement(
                    document,
                    "Button",
                    "FramingHelpButton");

            XElement helpPopup =
                RequireNamedElement(
                    document,
                    "Popup",
                    "FramingHelpPopup");

            Assert.True(
                IsDescendantOf(
                    helpButton,
                    controlSurface),
                "Framing Help button must live inside the Framing control surface.");

            Assert.True(
                IsDescendantOf(
                    helpPopup,
                    controlSurface),
                "Framing Help popup must live inside the Framing control surface.");

            Assert.Equal(
                "{Binding ElementName=FramingHelpButton}",
                (string?)helpPopup.Attribute(
                    "PlacementTarget"));

            Assert.Equal(
                "Top",
                (string?)helpPopup.Attribute(
                    "Placement"));

            string[] expectedHelpText =
            {
                "Framing",
                "Use the arrows to move the target on the image.",
                "Hold an arrow to keep moving.",
                "Camera button rotates the orientation by 90\u00B0."
            };

            string[] actualHelpText =
                helpPopup
                    .Descendants()
                    .Where(
                        element =>
                            element.Name.LocalName ==
                                "TextBlock")
                    .Select(
                        element =>
                            (string?)element.Attribute(
                                "Text"))
                    .Where(
                        text =>
                            text != null)
                    .Cast<string>()
                    .ToArray();

            Assert.Equal(
                expectedHelpText,
                actualHelpText);

            Assert.DoesNotContain(
                document.Descendants(),
                element =>
                    string.Equals(
                        (string?)element.Attribute(
                            Xaml + "Name"),
                        "FramingTargetDirectionHintTextBlock",
                        StringComparison.Ordinal));

            Assert.DoesNotContain(
                document.Descendants(),
                element =>
                    string.Equals(
                        (string?)element.Attribute(
                            Xaml + "Name"),
                        "FramingDisplayModePanel",
                        StringComparison.Ordinal));

            Assert.DoesNotContain(
                document.Descendants(),
                element =>
                    string.Equals(
                        (string?)element.Attribute(
                            Xaml + "Name"),
                        "FramingFrameButton",
                        StringComparison.Ordinal));

            Assert.DoesNotContain(
                document.Descendants(),
                element =>
                    string.Equals(
                        (string?)element.Attribute(
                            Xaml + "Name"),
                        "FramingStarButton",
                        StringComparison.Ordinal));
        }
        [Fact]
        public void
            MainWindow_HasNoFramingDisplayModeStateOrHandlers()
        {
            string source =
                File.ReadAllText(
                    FindMainWindowCodeBehind());

            Assert.DoesNotContain(
                "FramingDisplayMode",
                source,
                StringComparison.Ordinal);

            Assert.DoesNotContain(
                "framingDisplayMode",
                source,
                StringComparison.Ordinal);

            Assert.DoesNotContain(
                "UpdateFramingDisplayModeVisual",
                source,
                StringComparison.Ordinal);

            Assert.DoesNotContain(
                "OnFramingDisplayModeButtonClick",
                source,
                StringComparison.Ordinal);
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

        private static string FindMainWindowXaml()
        {
            return FindRepositoryFile(
                "src",
                "MTS3.Ascom.Center",
                "MainWindow.xaml");
        }

        private static string FindMainWindowCodeBehind()
        {
            return FindRepositoryFile(
                "src",
                "MTS3.Ascom.Center",
                "MainWindow.xaml.cs");
        }

        private static string FindRepositoryFile(
            string first,
            string second,
            string third)
        {
            DirectoryInfo? directory =
                new DirectoryInfo(
                    AppDomain.CurrentDomain.BaseDirectory);

            while (directory != null)
            {
                string candidate =
                    Path.Combine(
                        directory.FullName,
                        first,
                        second,
                        third);

                if (File.Exists(candidate))
                {
                    return candidate;
                }

                directory =
                    directory.Parent;
            }

            throw new FileNotFoundException(
                third + " was not found.");
        }
    }
}