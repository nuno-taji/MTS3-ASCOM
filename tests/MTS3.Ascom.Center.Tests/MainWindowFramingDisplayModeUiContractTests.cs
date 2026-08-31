using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class MainWindowFramingDisplayModeUiContractTests
    {
        private static readonly XNamespace Xaml =
            "http://schemas.microsoft.com/winfx/2006/xaml";

        [Fact]
        public void
            FrameStarSelector_UsesSimpleTaggedButtons()
        {
            XDocument document =
                XDocument.Load(
                    FindMainWindowXaml());

            XElement controlSurface =
                RequireNamedElement(
                    document,
                    "Border",
                    "FramingControlSurfaceBorder");

            XElement selector =
                RequireNamedElement(
                    document,
                    "StackPanel",
                    "FramingDisplayModePanel");

            Assert.True(
                IsDescendantOf(
                    selector,
                    controlSurface),
                "FRAME / STAR selector must live inside the Framing control surface.");

            AssertModeButton(
                document,
                selector,
                "FramingFrameButton",
                "FRAME",
                "Frame");

            AssertModeButton(
                document,
                selector,
                "FramingStarButton",
                "STAR",
                "Star");
        }

        [Fact]
        public void
            MainWindow_HoldsFrameAsInitialDisplayMode()
        {
            string source =
                File.ReadAllText(
                    FindMainWindowCodeBehind());

            Assert.Contains(
                "private FramingDisplayMode framingDisplayMode",
                source,
                StringComparison.Ordinal);

            Assert.Contains(
                "FramingDisplayMode.Frame",
                source,
                StringComparison.Ordinal);

            Assert.Contains(
                "OnFramingDisplayModeButtonClick",
                source,
                StringComparison.Ordinal);
        }

        [Fact]
        public void
            MainWindow_RefreshesFrameStarSelectionVisuals()
        {
            string source =
                File.ReadAllText(
                    FindMainWindowCodeBehind());

            Assert.Contains(
                "private void UpdateFramingDisplayModeVisual()",
                source,
                StringComparison.Ordinal);

            Assert.Contains(
                "FramingFrameButton",
                source,
                StringComparison.Ordinal);

            Assert.Contains(
                "FramingStarButton",
                source,
                StringComparison.Ordinal);

            Assert.Contains(
                "SetResourceReference",
                source,
                StringComparison.Ordinal);

            Assert.Contains(
                "CenterAccentBrush",
                source,
                StringComparison.Ordinal);

            Assert.Contains(
                "CenterBorderBrush",
                source,
                StringComparison.Ordinal);

            Assert.Contains(
                "CenterTextPrimaryBrush",
                source,
                StringComparison.Ordinal);

            int firstUpdate =
                source.IndexOf(
                    "UpdateFramingDisplayModeVisual();",
                    StringComparison.Ordinal);

            int secondUpdate =
                firstUpdate < 0
                    ? -1
                    : source.IndexOf(
                        "UpdateFramingDisplayModeVisual();",
                        firstUpdate + 1,
                        StringComparison.Ordinal);

            Assert.True(
                firstUpdate >= 0 &&
                secondUpdate > firstUpdate,
                "Selection visuals must be initialized and refreshed after mode changes.");
        }
        private static void AssertModeButton(
            XDocument document,
            XElement selector,
            string buttonName,
            string content,
            string tag)
        {
            XElement button =
                RequireNamedElement(
                    document,
                    "Button",
                    buttonName);

            Assert.True(
                IsDescendantOf(
                    button,
                    selector),
                buttonName +
                " must live inside FramingDisplayModePanel.");

            Assert.Equal(
                content,
                (string?)button.Attribute(
                    "Content"));

            Assert.Equal(
                tag,
                (string?)button.Attribute(
                    "Tag"));

            Assert.Equal(
                "OnFramingDisplayModeButtonClick",
                (string?)button.Attribute(
                    "Click"));

            Assert.Equal(
                "{DynamicResource CenterButtonStyle}",
                (string?)button.Attribute(
                    "Style"));

            Assert.Null(
                button.Attribute(
                    "PreviewMouseLeftButtonDown"));

            Assert.Null(
                button.Attribute(
                    "PreviewMouseLeftButtonUp"));

            Assert.Null(
                button.Attribute(
                    "LostMouseCapture"));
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