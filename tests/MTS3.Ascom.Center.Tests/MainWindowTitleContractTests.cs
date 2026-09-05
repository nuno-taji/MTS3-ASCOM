using System;
using System.IO;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class MainWindowTitleContractTests
    {
        [Fact]
        public void MainWindow_UsesCompactProductTitle()
        {
            string path =
                FindRepositoryFile(
                    "src",
                    "MTS3.Ascom.Center",
                    "MainWindow.xaml");

            string xaml =
                File.ReadAllText(path);

            Assert.Contains(
                "Title=\"MTS3\"",
                xaml,
                StringComparison.Ordinal);

            Assert.DoesNotContain(
                "Title=\"MTS3-ASCOM Center\"",
                xaml,
                StringComparison.Ordinal);
        }

        private static string FindRepositoryFile(
            params string[] relativeParts)
        {
            DirectoryInfo directory =
                new DirectoryInfo(
                    AppContext.BaseDirectory);

            while (directory != null)
            {
                string candidate =
                    directory.FullName;

                foreach (string part in relativeParts)
                {
                    candidate =
                        Path.Combine(
                            candidate,
                            part);
                }

                if (File.Exists(candidate))
                {
                    return candidate;
                }

                directory =
                    directory.Parent;
            }

            throw new FileNotFoundException(
                "Could not locate repository file.");
        }
    }
}