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

            XmlNode diagnosticsCard =
                document.SelectSingleNode(
                    "//*[@x:Name='DiagnosticsCardBorder']",
                    namespaceManager);

            Assert.NotNull(
                diagnosticsCard);

            XmlNode diagnosticsHeading =
                diagnosticsCard.SelectSingleNode(
                    ".//p:TextBlock[@Text='Diagnostics']",
                    namespaceManager);

            Assert.NotNull(
                diagnosticsHeading);

            XmlNode refreshButton =
                diagnosticsCard.SelectSingleNode(
                    ".//*[@x:Name='RapUpRefreshButton']",
                    namespaceManager);

            Assert.NotNull(
                refreshButton);

            XmlNode resultTextBox =
                diagnosticsCard.SelectSingleNode(
                    ".//*[@x:Name='RapUpResultTextBox']",
                    namespaceManager);

            Assert.NotNull(
                resultTextBox);

            XmlNode framingCard =
                document.SelectSingleNode(
                    "//*[@x:Name='FramingCardBorder']",
                    namespaceManager);

            Assert.NotNull(
                framingCard);

            XmlNode framingButton =
                framingCard.SelectSingleNode(
                    ".//*[@x:Name='FramingPositiveButton']",
                    namespaceManager);

            Assert.NotNull(
                framingButton);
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