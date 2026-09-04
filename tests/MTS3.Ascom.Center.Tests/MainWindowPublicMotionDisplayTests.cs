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
            MainWindow_HasUnifiedMotionStatusTileWithoutRestoringLegacyMotionControl()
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


            XElement motionTile =
                grid
                    .Descendants(presentation + "Border")
                    .SingleOrDefault(
                        element =>
                            string.Equals(
                                (string)element.Attribute(
                                    xaml + "Name"),
                                "StatusMotionTileBorder",
                                StringComparison.Ordinal));

            Assert.NotNull(motionTile);

            XElement motionValue =
                motionTile
                    .Descendants(presentation + "TextBlock")
                    .SingleOrDefault(
                        element =>
                            string.Equals(
                                (string)element.Attribute(
                                    xaml + "Name"),
                                "StatusCardMotionTextBlock",
                                StringComparison.Ordinal));

            Assert.NotNull(motionValue);

            Assert.Equal(
                "-",
                (string)motionValue.Attribute("Text"));

            XElement motionLabel =
                motionTile
                    .Descendants(presentation + "TextBlock")
                    .SingleOrDefault(
                        element =>
                            string.Equals(
                                (string)element.Attribute("Text"),
                                "Motion",
                                StringComparison.Ordinal));

            Assert.NotNull(motionLabel);

            XElement framingButton =
                grid
                    .Descendants()
                    .Single(
                        element =>
                            string.Equals(
                                (string)element.Attribute(
                                    xaml + "Name"),
                                "FramingUpButton",
                                StringComparison.Ordinal));

            Assert.NotNull(
                framingButton);

            XElement diagnosticsLabel =
                grid
                    .Descendants(presentation + "TextBlock")
                    .SingleOrDefault(
                        element =>
                            string.Equals(
                                (string)element.Attribute("Text"),
                                "Diagnostics",
                                StringComparison.Ordinal));

            Assert.NotNull(
                diagnosticsLabel);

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
                "Slewing",
                InvokeFormatter(
                    method,
                    StatusWireProtocol.PublicMotionGoto));

            Assert.Equal(
                "Slewing",
                InvokeFormatter(
                    method,
                    StatusWireProtocol.PublicMotionManualSlew));

            Assert.Equal(
                "Framing",
                InvokeFormatter(
                    method,
                    StatusWireProtocol.PublicMotionFraming));

            Assert.Equal(
                "Stopping",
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
                "StatusCardMotionTextBlock.Text = \"-\";",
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
