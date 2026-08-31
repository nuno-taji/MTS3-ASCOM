using System;
using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class
        MainWindowFramingStartRoutingContractTests
    {
        [Fact]
        public void
            TaggedArrow_IsValidatedAndResolvedBeforeMouseCapture()
        {
            string source =
                File.ReadAllText(
                    FindMainWindowCodeBehind());

            string method =
                ExtractMethod(
                    source,
                    "private async void OnFramingPreviewMouseLeftButtonDown(");

            Assert.Contains(
                "sender is Button pressedButton",
                method,
                StringComparison.Ordinal);

            Assert.Contains(
                "pressedButton.Tag as string",
                method,
                StringComparison.Ordinal);

            Assert.Contains(
                "FramingArrowDirection arrow",
                method,
                StringComparison.Ordinal);

            Assert.Contains(
                "Enum.TryParse(",
                method,
                StringComparison.Ordinal);

            Assert.Contains(
                "typeof(FramingArrowDirection)",
                method,
                StringComparison.Ordinal);

            Assert.Contains(
                "Enum.IsDefined(",
                method,
                StringComparison.Ordinal);

            Assert.Contains(
                "ResolveFramingWireDirection(",
                method,
                StringComparison.Ordinal);

            Assert.Contains(
                "framingDisplayMode",
                method,
                StringComparison.Ordinal);

            Assert.Contains(
                "cameraClockwiseDegrees",
                method,
                StringComparison.Ordinal);

            int resolveIndex =
                method.IndexOf(
                    "ResolveFramingWireDirection(",
                    StringComparison.Ordinal);

            int captureIndex =
                method.IndexOf(
                    "pressedButton.CaptureMouse()",
                    StringComparison.Ordinal);

            Assert.True(
                resolveIndex >= 0,
                "Tagged-arrow direction resolution is missing.");

            Assert.True(
                captureIndex >= 0,
                "Pressed-button mouse capture is missing.");

            Assert.True(
                resolveIndex < captureIndex,
                "Arrow Tag must be validated and resolved before mouse capture.");
        }

        [Fact]
        public void
            MouseDown_UsesDirectionalStartForArrowsButPreservesLegacyPrimaryPositive()
        {
            string source =
                File.ReadAllText(
                    FindMainWindowCodeBehind());

            string method =
                ExtractMethod(
                    source,
                    "private async void OnFramingPreviewMouseLeftButtonDown(");

            Assert.Contains(
                "ReferenceEquals(",
                method,
                StringComparison.Ordinal);

            Assert.Contains(
                "pressedButton",
                method,
                StringComparison.Ordinal);

            Assert.Contains(
                "FramingPositiveButton",
                method,
                StringComparison.Ordinal);

            Assert.True(
                Regex.IsMatch(
                    method,
                    @"TryStartSessionAsync\s*" +
                    @"\(\s*" +
                    @"cancellation\.Token\s*" +
                    @"\)",
                    RegexOptions.CultureInvariant),
                "Legacy Primary+ START wrapper must remain available.");

            Assert.True(
                Regex.IsMatch(
                    method,
                    @"TryStartSessionAsync\s*" +
                    @"\(\s*" +
                    @"axis\s*,\s*" +
                    @"direction\s*,\s*" +
                    @"cancellation\.Token\s*" +
                    @"\)",
                    RegexOptions.CultureInvariant),
                "Tagged arrows must use the directional START overload.");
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

            int nextPrivate =
                source.IndexOf(
                    "\n        private ",
                    start + signature.Length,
                    StringComparison.Ordinal);

            int nextProtected =
                source.IndexOf(
                    "\n        protected ",
                    start + signature.Length,
                    StringComparison.Ordinal);

            int next;

            if (nextPrivate < 0)
            {
                next =
                    nextProtected;
            }
            else if (nextProtected < 0)
            {
                next =
                    nextPrivate;
            }
            else
            {
                next =
                    Math.Min(
                        nextPrivate,
                        nextProtected);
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