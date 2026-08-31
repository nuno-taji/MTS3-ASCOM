using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class MainWindowFramingFourArrowUiContractTests
    {
        private static readonly XNamespace Xaml =
            "http://schemas.microsoft.com/winfx/2006/xaml";

        [Theory]
        [InlineData("FramingUpButton", "Up")]
        [InlineData("FramingRightButton", "Right")]
        [InlineData("FramingDownButton", "Down")]
        [InlineData("FramingLeftButton", "Left")]
        public void
            FourArrowControls_UseSharedPressAndHoldLifecycle(
                string buttonName,
                string expectedTag)
        {
            XDocument document =
                XDocument.Load(
                    FindMainWindowXaml());

            XElement controlSurface =
                RequireNamedElement(
                    document,
                    "Border",
                    "FramingControlSurfaceBorder");

            XElement arrowGrid =
                RequireNamedElement(
                    document,
                    "Grid",
                    "FramingArrowScaffoldGrid");

            XElement button =
                RequireNamedElement(
                    document,
                    "Button",
                    buttonName);

            Assert.True(
                IsDescendantOf(
                    arrowGrid,
                    controlSurface),
                "Arrow grid must live inside the Framing control surface.");

            Assert.True(
                IsDescendantOf(
                    button,
                    arrowGrid),
                buttonName +
                " must live inside FramingArrowScaffoldGrid.");

            Assert.Equal(
                expectedTag,
                (string?)button.Attribute(
                    "Tag"));

            Assert.Equal(
                "{DynamicResource CenterButtonStyle}",
                (string?)button.Attribute(
                    "Style"));

            Assert.Null(
                button.Attribute(
                    "IsEnabled"));

            Assert.Equal(
                "OnFramingPreviewMouseLeftButtonDown",
                (string?)button.Attribute(
                    "PreviewMouseLeftButtonDown"));

            Assert.Equal(
                "OnFramingPreviewMouseLeftButtonUp",
                (string?)button.Attribute(
                    "PreviewMouseLeftButtonUp"));

            Assert.Equal(
                "OnFramingLostMouseCapture",
                (string?)button.Attribute(
                    "LostMouseCapture"));

            Assert.Null(
                button.Attribute(
                    "Click"));

            Assert.Equal(
                "False",
                (string?)button.Attribute(
                    "Focusable"));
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