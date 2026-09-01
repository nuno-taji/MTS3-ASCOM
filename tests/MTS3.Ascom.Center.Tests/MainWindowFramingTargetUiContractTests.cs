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
            FramingControlSurface_ExplainsTargetMovementWithoutModeSelector()
        {
            XDocument document =
                XDocument.Load(
                    FindMainWindowXaml());

            XElement controlSurface =
                RequireNamedElement(
                    document,
                    "Border",
                    "FramingControlSurfaceBorder");

            XElement hint =
                RequireNamedElement(
                    document,
                    "TextBlock",
                    "FramingTargetDirectionHintTextBlock");

            Assert.True(
                IsDescendantOf(
                    hint,
                    controlSurface),
                "Target-direction explanation must live inside the Framing control surface.");

            Assert.Equal(
                "矢印方向へ画像上の対象を移動",
                (string?)hint.Attribute(
                    "Text"));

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