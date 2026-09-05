using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class DarkThemeWarningColorContractTests
    {
        [Fact]
        public void DarkTheme_UsesClearYellowWarningColor()
        {
            XDocument document =
                XDocument.Load(
                    FindRepositoryFile(
                        @"src\MTS3.Ascom.Center\Themes\Dark.xaml"));

            XElement[] matches =
                document
                    .Descendants()
                    .Where(
                        element =>
                            element.Name.LocalName ==
                                "SolidColorBrush" &&
                            string.Equals(
                                (string?)element.Attribute(
                                    XName.Get(
                                        "Key",
                                        "http://schemas.microsoft.com/winfx/2006/xaml")),
                                "CenterStatusWarningBrush",
                                StringComparison.Ordinal))
                    .ToArray();

            XElement brush =
                Assert.Single(
                    matches);

            Assert.Equal(
                "#FFF2C94C",
                (string?)brush.Attribute("Color"));
        }

        private static string FindRepositoryFile(
            string relativePath)
        {
            DirectoryInfo? directory =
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
