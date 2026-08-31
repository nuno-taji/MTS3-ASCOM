using System;
using System.IO;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class
        MainWindowFramingMouseCaptureOwnershipContractTests
    {
        [Fact]
        public void
            MouseDown_CapturesAndRemembersTheSenderButton()
        {
            string source =
                File.ReadAllText(
                    FindMainWindowCodeBehind());

            string method =
                ExtractMethod(
                    source,
                    "private async void OnFramingPreviewMouseLeftButtonDown(");

            Assert.Contains(
                "private Button framingCapturedButton;",
                source,
                StringComparison.Ordinal);

            Assert.Contains(
                "sender is Button pressedButton",
                method,
                StringComparison.Ordinal);

            Assert.Contains(
                "pressedButton.CaptureMouse()",
                method,
                StringComparison.Ordinal);

            Assert.Contains(
                "framingCapturedButton =",
                method,
                StringComparison.Ordinal);

            Assert.Contains(
                "pressedButton;",
                method,
                StringComparison.Ordinal);

            Assert.DoesNotContain(
                "FramingPositiveButton.CaptureMouse()",
                method,
                StringComparison.Ordinal);
        }

        [Fact]
        public void
            Release_UsesAndClearsTheRememberedButton()
        {
            string source =
                File.ReadAllText(
                    FindMainWindowCodeBehind());

            string method =
                ExtractMethod(
                    source,
                    "private void ReleaseFramingMouseCapture()");

            Assert.Contains(
                "Button capturedButton =",
                method,
                StringComparison.Ordinal);

            Assert.Contains(
                "framingCapturedButton;",
                method,
                StringComparison.Ordinal);

            int clearIndex =
                method.IndexOf(
                    "framingCapturedButton =",
                    StringComparison.Ordinal);

            int releaseIndex =
                method.IndexOf(
                    "capturedButton.ReleaseMouseCapture()",
                    StringComparison.Ordinal);

            Assert.True(
                clearIndex >= 0,
                "Capture ownership must be cleared.");

            Assert.True(
                releaseIndex >= 0,
                "Remembered Button must be released.");

            Assert.True(
                clearIndex < releaseIndex,
                "Capture ownership must be cleared before ReleaseMouseCapture.");

            Assert.Contains(
                "capturedButton.IsMouseCaptured",
                method,
                StringComparison.Ordinal);

            Assert.DoesNotContain(
                "FramingPositiveButton.IsMouseCaptured",
                method,
                StringComparison.Ordinal);

            Assert.DoesNotContain(
                "FramingPositiveButton.ReleaseMouseCapture()",
                method,
                StringComparison.Ordinal);
        }

        private static string ExtractMethod(
            string source,
            string signature)
        {
            int start =
                source.IndexOf(
                    signature,
                    StringComparison.Ordinal);

            Assert.True(
                start >= 0,
                "Required method missing: " +
                signature);

            int next =
                source.IndexOf(
                    "\n        private ",
                    start + signature.Length,
                    StringComparison.Ordinal);

            if (next < 0)
            {
                next =
                    source.IndexOf(
                        "\n        protected ",
                        start + signature.Length,
                        StringComparison.Ordinal);
            }

            return
                next >= 0
                    ? source.Substring(
                        start,
                        next - start)
                    : source.Substring(
                        start);
        }

        private static string FindMainWindowCodeBehind()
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
                        "MainWindow.xaml.cs");

                if (File.Exists(candidate))
                {
                    return candidate;
                }

                directory =
                    directory.Parent;
            }

            throw new FileNotFoundException(
                "MainWindow.xaml.cs was not found.");
        }
    }
}