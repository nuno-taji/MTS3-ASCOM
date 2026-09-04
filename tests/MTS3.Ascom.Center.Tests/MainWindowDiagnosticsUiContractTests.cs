using System;
using System.IO;
using System.Xml;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class MainWindowDiagnosticsUiContractTests
    {
        [Fact]
        public void
            MainWindow_DiagnosticsPopup_HasDiagnosticsIdentityAndRapUpControls()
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

            XmlNode diagnosticsButton =
                RequireNode(
                    document,
                    "//*[@x:Name='StatusDiagnosticsButton']",
                    namespaceManager);

            Assert.Equal(
                "OnStatusDiagnosticsClick",
                diagnosticsButton.Attributes?["Click"]?.Value);

            XmlNode diagnosticsPopup =
                RequireNode(
                    document,
                    "//*[@x:Name='StatusDiagnosticsPopup']",
                    namespaceManager);

            Assert.Equal(
                "{Binding ElementName=StatusDiagnosticsButton}",
                diagnosticsPopup.Attributes?["PlacementTarget"]?.Value);

            Assert.Equal(
                "Top",
                diagnosticsPopup.Attributes?["Placement"]?.Value);

            XmlNode diagnosticsHeading =
                RequireNode(
                    diagnosticsPopup,
                    ".//p:TextBlock[@Text='Diagnostics']",
                    namespaceManager);

            Assert.NotNull(
                diagnosticsHeading);

            XmlNode incidentHistoryHeading =
                RequireNode(
                    diagnosticsPopup,
                    ".//p:TextBlock[@Text='Incident History']",
                    namespaceManager);

            Assert.NotNull(
                incidentHistoryHeading);

            XmlNode refreshButton =
                RequireNode(
                    diagnosticsPopup,
                    ".//*[@x:Name='RapUpRefreshButton']",
                    namespaceManager);

            Assert.Equal(
                "Refresh",
                refreshButton.Attributes?["Content"]?.Value);

            XmlNode resultTextBox =
                RequireNode(
                    diagnosticsPopup,
                    ".//*[@x:Name='RapUpResultTextBox']",
                    namespaceManager);

            Assert.Equal(
                "True",
                resultTextBox.Attributes?["IsReadOnly"]?.Value);

            Assert.Null(
                document.SelectSingleNode(
                    "//*[@x:Name='DiagnosticsCardBorder']",
                    namespaceManager));
        }

        private static XmlNode RequireNode(
            XmlNode root,
            string xpath,
            XmlNamespaceManager namespaceManager)
        {
            XmlNode? node =
                root.SelectSingleNode(
                    xpath,
                    namespaceManager);

            Assert.NotNull(
                node);

            return node!;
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