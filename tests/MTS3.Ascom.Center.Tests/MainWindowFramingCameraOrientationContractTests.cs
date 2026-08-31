using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class
        MainWindowFramingCameraOrientationContractTests
    {
        private static readonly XNamespace Xaml =
            "http://schemas.microsoft.com/winfx/2006/xaml";

        [Fact]
        public void
            CameraControl_OccupiesCenterCellAndOwnsRotatingVisual()
        {
            XDocument document =
                XDocument.Load(
                    FindMainWindowXaml());

            XElement arrowGrid =
                RequireNamedElement(
                    document,
                    "Grid",
                    "FramingArrowScaffoldGrid");

            XElement cameraButton =
                RequireNamedElement(
                    document,
                    "Button",
                    "FramingCameraButton");

            Assert.True(
                IsDescendantOf(
                    cameraButton,
                    arrowGrid),
                "FramingCameraButton must live inside the arrow grid.");

            Assert.Equal(
                "1",
                (string?)cameraButton.Attribute(
                    "Grid.Row"));

            Assert.Equal(
                "1",
                (string?)cameraButton.Attribute(
                    "Grid.Column"));

            Assert.Equal(
                "OnFramingCameraClick",
                (string?)cameraButton.Attribute(
                    "Click"));

            Assert.Null(
                cameraButton.Attribute(
                    "PreviewMouseLeftButtonDown"));

            Assert.Null(
                cameraButton.Attribute(
                    "PreviewMouseLeftButtonUp"));

            Assert.Null(
                cameraButton.Attribute(
                    "LostMouseCapture"));

            XElement cameraVisual =
                RequireNamedElement(
                    document,
                    "Grid",
                    "FramingCameraVisual");

            Assert.True(
                IsDescendantOf(
                    cameraVisual,
                    cameraButton));

            XElement rotateTransform =
                RequireNamedElement(
                    document,
                    "RotateTransform",
                    "FramingCameraRotateTransform");

            Assert.True(
                IsDescendantOf(
                    rotateTransform,
                    cameraVisual));

            Assert.Equal(
                "0",
                (string?)rotateTransform.Attribute(
                    "Angle"));
        }

        [Fact]
        public void
            MainWindow_HoldsOneInitialCameraOrientationState()
        {
            string source =
                File.ReadAllText(
                    FindMainWindowCodeBehind());

            Assert.Contains(
                "private int cameraClockwiseDegrees = 0;",
                source,
                StringComparison.Ordinal);

            Assert.Contains(
                "OnFramingCameraClick",
                source,
                StringComparison.Ordinal);

            Assert.Contains(
                "FramingCameraRotateTransform.Angle =",
                source,
                StringComparison.Ordinal);

            Assert.Contains(
                "cameraClockwiseDegrees;",
                source,
                StringComparison.Ordinal);
        }

        [Fact]
        public void
            CameraRotation_IsRejectedWhileFramingIsBusy()
        {
            string source =
                File.ReadAllText(
                    FindMainWindowCodeBehind());

            int handlerStart =
                source.IndexOf(
                    "private void OnFramingCameraClick(",
                    StringComparison.Ordinal);

            Assert.True(
                handlerStart >= 0,
                "OnFramingCameraClick is missing.");

            int nextMethod =
                source.IndexOf(
                    "\n        private ",
                    handlerStart + 1,
                    StringComparison.Ordinal);

            string handler =
                nextMethod >= 0
                    ? source.Substring(
                        handlerStart,
                        nextMethod - handlerStart)
                    : source.Substring(
                        handlerStart);

            Assert.Contains(
                "framingPressHeld",
                handler,
                StringComparison.Ordinal);

            Assert.Contains(
                "framingSessionActive",
                handler,
                StringComparison.Ordinal);

            Assert.Contains(
                "framingStopPending",
                handler,
                StringComparison.Ordinal);

            Assert.Contains(
                "framingStartCancellation != null",
                handler,
                StringComparison.Ordinal);
        }

        [Theory]
        [InlineData(0, 90)]
        [InlineData(90, 180)]
        [InlineData(180, 270)]
        [InlineData(270, 0)]
        public void
            CameraOrientationCyclesClockwiseByQuarterTurn(
                int current,
                int expected)
        {
            Assembly assembly =
                Assembly.Load(
                    "MTS3.Ascom.Center");

            Type windowType =
                Assert.IsAssignableFrom<Type>(
                    assembly.GetType(
                        "MTS3.Ascom.Center.MainWindow",
                        false));

            MethodInfo method =
                Assert.IsAssignableFrom<MethodInfo>(
                    windowType.GetMethod(
                        "NextFramingCameraClockwiseDegrees",
                        BindingFlags.Static |
                        BindingFlags.Public |
                        BindingFlags.NonPublic));

            object? actual =
                method.Invoke(
                    null,
                    new object[]
                    {
                        current
                    });

            Assert.Equal(
                expected,
                Assert.IsType<int>(
                    actual));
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
                "MainWindow.xaml");
        }

        private static string FindMainWindowCodeBehind()
        {
            return FindRepositoryFile(
                "MainWindow.xaml.cs");
        }

        private static string FindRepositoryFile(
            string fileName)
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
                        fileName);

                if (File.Exists(candidate))
                {
                    return candidate;
                }

                directory =
                    directory.Parent;
            }

            throw new FileNotFoundException(
                fileName +
                " was not found.");
        }
    }
}