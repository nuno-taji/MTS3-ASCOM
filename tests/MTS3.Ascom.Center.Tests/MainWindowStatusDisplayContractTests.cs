using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class MainWindowStatusDisplayContractTests
    {
        [Fact]
        public void
            MainWindow_RemovesLegacyRealtimeRowsButKeepsCoreSupportUi()
        {
            string xamlPath =
                FindRepositoryFile(
                    @"src\MTS3.Ascom.Center\MainWindow.xaml");

            string codeBehindPath =
                FindRepositoryFile(
                    @"src\MTS3.Ascom.Center\MainWindow.xaml.cs");

            XDocument document =
                XDocument.Load(xamlPath);

            XNamespace presentation =
                "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

            XElement scrollViewer =
                document.Root.Element(
                    presentation + "ScrollViewer");

            Assert.NotNull(scrollViewer);

            XElement grid =
                scrollViewer.Element(
                    presentation + "Grid");

            Assert.NotNull(grid);

            HashSet<string> labels =
                new HashSet<string>(
                    grid
                        .Descendants(presentation + "TextBlock")
                        .Select(
                            element =>
                                (string)element.Attribute("Text"))
                        .Where(
                            text => text != null),
                    StringComparer.Ordinal);

            Assert.Contains("Driver", labels);
            Assert.Contains("ASCOM Clients", labels);
            Assert.Contains("COM", labels);
            Assert.Contains("Hardware", labels);
            Assert.Contains("Framing", labels);
            Assert.Contains("Diagnostics", labels);

            Assert.False(
                labels.Contains("GOTO"),
                "Main Window must not show the legacy standalone GOTO row.");

            Assert.False(
                labels.Contains("MoveAxis"),
                "Main Window must not show the legacy standalone MoveAxis row.");

            /*
             * Do not forbid a future label named "Motion".
             *
             * The original Center GUI design reserves a user-facing Motion
             * concept for states such as Tracking, GOTO, Framing and
             * Stopping. SPEC-05 removes only the old incomplete
             * Active/Idle implementation.
             */

            string codeBehind =
                File.ReadAllText(codeBehindPath);

            Assert.DoesNotContain(
                "GotoValueTextBlock",
                codeBehind);

            Assert.DoesNotContain(
                "MoveAxisValueTextBlock",
                codeBehind);

            Assert.DoesNotContain(
                "MotionValueTextBlock",
                codeBehind);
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
