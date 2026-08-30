using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;
using MTS3.Ascom.Center;
using MTS3.Core.StatusProtocol;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class MainWindowPublicMotionDisplayTests
    {
        [Fact]
        public void
            MainWindow_HasUnifiedMotionRowWithoutRestoringLegacyMotionControl()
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

            XElement grid =
                scrollViewer.Element(
                    presentation + "Grid");

            Assert.NotNull(grid);

            XElement rowDefinitions =
                grid.Element(
                    presentation + "Grid.RowDefinitions");

            Assert.NotNull(rowDefinitions);

            Assert.Equal(
                7,
                rowDefinitions
                    .Elements(presentation + "RowDefinition")
                    .Count());

            XElement motionValue =
                grid
                    .Descendants()
                    .SingleOrDefault(
                        element =>
                            string.Equals(
                                (string)element.Attribute(
                                    xaml + "Name"),
                                "PublicMotionTextBlock",
                                StringComparison.Ordinal));

            Assert.NotNull(motionValue);

            Assert.Equal(
                "4",
                (string)motionValue.Attribute("Grid.Row"));

            Assert.Equal(
                "-",
                (string)motionValue.Attribute("Text"));

            XElement motionGrid =
                motionValue.Parent;

            Assert.NotNull(motionGrid);

            XElement motionLabel =
                motionGrid
                    .Elements(presentation + "TextBlock")
                    .SingleOrDefault(
                        element =>
                            string.Equals(
                                (string)element.Attribute("Text"),
                                "Motion",
                                StringComparison.Ordinal));

            Assert.NotNull(motionLabel);

            Assert.Equal(
                "4",
                (string)motionLabel.Attribute("Grid.Row"));

            XElement framingButton =
                grid
                    .Descendants()
                    .Single(
                        element =>
                            string.Equals(
                                (string)element.Attribute(
                                    xaml + "Name"),
                                "FramingPositiveButton",
                                StringComparison.Ordinal));

            Assert.Equal(
                "5",
                (string)framingButton.Attribute("Grid.Row"));

            XElement incidentPanel =
                grid
                    .Elements(presentation + "StackPanel")
                    .Single(
                        panel =>
                            panel
                                .Descendants(presentation + "TextBlock")
                                .Any(
                                    element =>
                                        string.Equals(
                                            (string)element.Attribute("Text"),
                                            "Diagnostics",
                                            StringComparison.Ordinal)));

            Assert.Equal(
                "6",
                (string)incidentPanel.Attribute("Grid.Row"));

            string xamlText =
                File.ReadAllText(xamlPath);

            Assert.DoesNotContain(
                "MotionValueTextBlock",
                xamlText);

            Assert.DoesNotContain(
                "GotoValueTextBlock",
                xamlText);

            Assert.DoesNotContain(
                "MoveAxisValueTextBlock",
                xamlText);
        }

        [Fact]
        public void
            FormatPublicMotion_MapsOnlyAuthoritativeWireTokenToDisplayText()
        {
            MethodInfo method =
                typeof(MainWindow).GetMethod(
                    "FormatPublicMotion",
                    BindingFlags.Static |
                    BindingFlags.NonPublic);

            Assert.NotNull(method);

            Assert.Equal(
                "-",
                InvokeFormatter(method, null));

            Assert.Equal(
                "-",
                InvokeFormatter(
                    method,
                    StatusWireProtocol.PublicMotionUnknown));

            Assert.Equal(
                "Tracking",
                InvokeFormatter(
                    method,
                    StatusWireProtocol.PublicMotionTracking));

            Assert.Equal(
                "GOTO",
                InvokeFormatter(
                    method,
                    StatusWireProtocol.PublicMotionGoto));

            Assert.Equal(
                "Manual Slew",
                InvokeFormatter(
                    method,
                    StatusWireProtocol.PublicMotionManualSlew));

            Assert.Equal(
                "Framing",
                InvokeFormatter(
                    method,
                    StatusWireProtocol.PublicMotionFraming));

            Assert.Equal(
                "Stopping...",
                InvokeFormatter(
                    method,
                    StatusWireProtocol.PublicMotionStopping));

            Assert.Equal(
                "-",
                InvokeFormatter(
                    method,
                    "unexpected"));
        }

        [Fact]
        public void
            MainWindow_UsesPublicMotionDirectlyAndResetsItOffline()
        {
            string codeBehindPath =
                FindRepositoryFile(
                    @"src\MTS3.Ascom.Center\MainWindow.xaml.cs");

            string codeBehind =
                File.ReadAllText(
                    codeBehindPath);

            Assert.Contains(
                "PublicMotionTextBlock.Text = \"-\";",
                codeBehind);

            Assert.Contains(
                "FormatPublicMotion(message.PublicMotion)",
                codeBehind);

            Assert.DoesNotContain(
                "message.GotoState",
                codeBehind);

            Assert.DoesNotContain(
                "message.MoveAxisState",
                codeBehind);

            Assert.DoesNotContain(
                "message.IsCachedMotionActive",
                codeBehind);

            // SPEC-05 legacy display control must stay gone.
            Assert.DoesNotContain(
                "MotionValueTextBlock",
                codeBehind);
        }

        private static string InvokeFormatter(
            MethodInfo method,
            string token)
        {
            object result =
                method.Invoke(
                    null,
                    new object[] { token });

            return Assert.IsType<string>(
                result);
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
