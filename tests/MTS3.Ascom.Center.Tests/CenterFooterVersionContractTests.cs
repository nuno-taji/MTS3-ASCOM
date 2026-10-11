using System;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class CenterFooterVersionContractTests
    {
        [Fact]
        public void FooterVersionText_ComesFromCenterInformationalVersion()
        {
            MethodInfo method =
                Assert.IsAssignableFrom<MethodInfo>(
                    typeof(global::MTS3.Ascom.Center.MainWindow).GetMethod(
                        "GetFooterVersionText",
                        BindingFlags.Static | BindingFlags.NonPublic));

            string text =
                Assert.IsType<string>(
                    method.Invoke(null, null));

            Assert.Equal(
                "Version 1.2.1",
                text);
        }

        [Fact]
        public void MainWindow_FooterVersion_IsLeftMutedAndSeparatedFromRightControls()
        {
            string xamlPath =
                FindRepositoryFile(
                    "src",
                    "MTS3.Ascom.Center",
                    "MainWindow.xaml");

            string xaml =
                File.ReadAllText(xamlPath);

            int versionIndex =
                xaml.IndexOf(
                    "x:Name=\"CenterVersionTextBlock\"",
                    StringComparison.Ordinal);

            int rightControlsIndex =
                xaml.IndexOf(
                    "<StackPanel HorizontalAlignment=\"Right\"",
                    StringComparison.Ordinal);

            int diagnosticsIndex =
                xaml.IndexOf(
                    "x:Name=\"StatusDiagnosticsButton\"",
                    StringComparison.Ordinal);

            Assert.True(
                versionIndex >= 0,
                "Center footer version TextBlock is missing.");

            Assert.True(
                rightControlsIndex >= 0,
                "Footer right-side controls container is missing.");

            Assert.True(
                versionIndex < rightControlsIndex,
                "Version must be outside and to the left of the right-side controls.");

            Assert.True(
                diagnosticsIndex > rightControlsIndex,
                "Diagnostics must remain inside the right-side footer controls.");

            Match versionBlock =
                Regex.Match(
                    xaml,
                    "<TextBlock\\s+x:Name=\"CenterVersionTextBlock\"[\\s\\S]*?/>",
                    RegexOptions.CultureInvariant);

            Assert.True(
                versionBlock.Success,
                "CenterVersionTextBlock element could not be isolated.");

            Assert.Contains(
                "HorizontalAlignment=\"Left\"",
                versionBlock.Value);

            Assert.Contains(
                "VerticalAlignment=\"Center\"",
                versionBlock.Value);

            Assert.Contains(
                "Foreground=\"{DynamicResource CenterTextSecondaryBrush}\"",
                versionBlock.Value);

            Assert.Contains(
                "FontSize=\"12\"",
                versionBlock.Value);

            Assert.DoesNotContain(
                "Text=\"Version 1.2.1\"",
                versionBlock.Value);

            Assert.DoesNotContain(
                "Text=\"v1.2.1\"",
                versionBlock.Value);
        }

        private static string FindRepositoryFile(
            params string[] relativeParts)
        {
            DirectoryInfo directory =
                new DirectoryInfo(AppContext.BaseDirectory);

            while (directory != null)
            {
                string candidate =
                    directory.FullName;

                foreach (string part in relativeParts)
                {
                    candidate =
                        Path.Combine(candidate, part);
                }

                if (File.Exists(candidate))
                {
                    return candidate;
                }

                directory =
                    directory.Parent;
            }

            throw new FileNotFoundException(
                "Repository source file could not be located.");
        }
    }
}
