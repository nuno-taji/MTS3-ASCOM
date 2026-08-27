using System;
using System.IO;
using System.Xml;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class MainWindowDiagnosticsUiContractTests
    {
        [Fact]
        public void MainWindow_DiagnosticsArea_HasDiagnosticsIdentity()
        {
            string xaml =
                File.ReadAllText(
                    FindMainWindowXaml());

            var document =
                new XmlDocument();

            document.LoadXml(xaml);

            var namespaceManager =
                new XmlNamespaceManager(
                    document.NameTable);

            namespaceManager.AddNamespace(
                "p",
                "http://schemas.microsoft.com/winfx/2006/xaml/presentation");

            namespaceManager.AddNamespace(
                "x",
                "http://schemas.microsoft.com/winfx/2006/xaml");

            XmlNode diagnosticsHeading =
                document.SelectSingleNode(
                    "//p:TextBlock[@Text='Diagnostics']",
                    namespaceManager);

            Assert.NotNull(
                diagnosticsHeading);

            XmlNode refreshButton =
                document.SelectSingleNode(
                    "//*[@x:Name='RapUpRefreshButton']",
                    namespaceManager);

            Assert.NotNull(
                refreshButton);

            XmlNode resultTextBox =
                document.SelectSingleNode(
                    "//*[@x:Name='RapUpResultTextBox']",
                    namespaceManager);

            Assert.NotNull(
                resultTextBox);

            Assert.Equal(
                "6",
                FindRootRow(
                    diagnosticsHeading));

            Assert.Equal(
                "6",
                FindRootRow(
                    refreshButton));

            Assert.Equal(
                "6",
                FindRootRow(
                    resultTextBox));

            XmlNode framingButton =
                document.SelectSingleNode(
                    "//*[@x:Name='FramingPositiveButton']",
                    namespaceManager);

            Assert.NotNull(
                framingButton);

            Assert.Equal(
                "5",
                FindRootRow(
                    framingButton));
        }

        private static string? FindRootRow(
            XmlNode node)
        {
            XmlNode current =
                node;

            while (current != null)
            {
                XmlAttribute? row =
                    current.Attributes?[
                        "Grid.Row"];

                if (row != null)
                {
                    return row.Value;
                }

                current =
                    current.ParentNode;
            }

            return null;
        }

        private static string FindMainWindowXaml()
        {
            DirectoryInfo directory =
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