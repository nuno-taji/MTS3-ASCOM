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

            Assert.Contains("Driver Online", labels);
            Assert.Contains("MTS-3 Connected", labels);
            Assert.Contains("COM Port", labels);
            Assert.Contains("Communication Normal", labels);
            Assert.Contains("Clients", labels);
            Assert.Contains("Motion", labels);
            Assert.Contains("Framing", labels);
            Assert.Contains("Diagnostics", labels);

            Assert.False(
                labels.Contains("GOTO"),
                "Main Window must not show the legacy standalone GOTO row.");

            Assert.False(
                labels.Contains("MoveAxis"),
                "Main Window must not show the legacy standalone MoveAxis row.");

            /*
             * The unified user-facing Motion label is intentional.
             * SPEC-05 removes only the old incomplete Active/Idle
             * implementation and its legacy display control.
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
