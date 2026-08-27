using System;
using System.IO;
using System.Reflection;
using MTS3.Core.StatusProtocol;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class MainWindowStatusCardIntegrationTests
    {
        private const BindingFlags StaticMemberFlags =
            BindingFlags.Static |
            BindingFlags.Public |
            BindingFlags.NonPublic;

        [Theory]
        [InlineData(true, "正常")]
        [InlineData(false, "エラー")]
        public void
            FormatCommunicationStatus_UsesUserFacingJapanese(
                bool synchronized,
                string expected)
        {
            MethodInfo? method =
                typeof(MainWindow).GetMethod(
                    "FormatCommunicationStatus",
                    StaticMemberFlags);

            Assert.NotNull(method);

            Assert.Equal(
                typeof(string),
                method!.ReturnType);

            ParameterInfo[] parameters =
                method.GetParameters();

            Assert.Single(parameters);

            Assert.Equal(
                typeof(bool?),
                parameters[0].ParameterType);

            object? actual =
                method.Invoke(
                    null,
                    new object?[]
                    {
                        synchronized
                    });

            Assert.Equal(
                expected,
                Assert.IsType<string>(actual));
        }

        [Fact]
        public void
            FormatCommunicationStatus_UnknownIsDash()
        {
            MethodInfo? method =
                typeof(MainWindow).GetMethod(
                    "FormatCommunicationStatus",
                    StaticMemberFlags);

            Assert.NotNull(method);

            object? actual =
                method!.Invoke(
                    null,
                    new object?[]
                    {
                        null
                    });

            Assert.Equal(
                "-",
                Assert.IsType<string>(actual));
        }

        [Fact]
        public void
            MainWindow_ConnectsStatusCardOnlyToStatusPipeAndAuthoritativeMessageFacts()
        {
            string codeBehindPath =
                FindRepositoryFile(
                    @"src\MTS3.Ascom.Center\MainWindow.xaml.cs");

            string source =
                File.ReadAllText(
                    codeBehindPath);

            Assert.Contains(
                "private void UpdateStatusCardDisplay(",
                source);

            string updateMethod =
                ExtractMethod(
                    source,
                    "private void UpdateStatusCardDisplay(",
                    "private static string FormatStatusCardSeverityLabel(");

            Assert.Contains(
                "ClassifyStatusCardSeverity(",
                updateMethod);

            Assert.Contains(
                "FormatStatusCardSeverityLabel(",
                updateMethod);

            Assert.Contains(
                "FormatStatusCardExplanation(",
                updateMethod);

            Assert.Contains(
                "StatusCardSeverityTextBlock.Text",
                updateMethod);

            Assert.Contains(
                "StatusCardExplanationTextBlock.Text",
                updateMethod);

            Assert.Contains(
                "StatusCardClientsTextBlock.Text",
                updateMethod);

            Assert.Contains(
                "StatusCardMotionTextBlock.Text",
                updateMethod);

            Assert.Contains(
                "CommunicationValueTextBlock.Text",
                updateMethod);

            Assert.Contains(
                "FormatPublicMotion(message.PublicMotion)",
                updateMethod);

            Assert.Contains(
                "FormatCommunicationStatus(",
                updateMethod);

            Assert.DoesNotContain(
                "message.GotoState",
                updateMethod);

            Assert.DoesNotContain(
                "message.MoveAxisState",
                updateMethod);

            Assert.DoesNotContain(
                "message.IsCachedMotionActive",
                updateMethod);

            string connectionMethod =
                ExtractMethod(
                    source,
                    "private void OnConnectionChanged(bool connected)",
                    "private void OnStatusReceived(StatusWireMessage message)");

            Assert.Contains(
                "UpdateStatusCardDisplay(",
                connectionMethod);

            Assert.Contains(
                "true",
                connectionMethod);

            Assert.Contains(
                "null",
                connectionMethod);

            Assert.Contains(
                "SetOfflineDisplay();",
                connectionMethod);

            string offlineMethod =
                ExtractMethod(
                    source,
                    "private void SetOfflineDisplay()",
                    "private void ApplyStatus(StatusWireMessage message)");

            Assert.Contains(
                "UpdateStatusCardDisplay(",
                offlineMethod);

            Assert.Contains(
                "false",
                offlineMethod);

            Assert.Contains(
                "null",
                offlineMethod);

            string applyMethod =
                ExtractMethod(
                    source,
                    "private void ApplyStatus(StatusWireMessage message)",
                    "\n    }\n}");

            Assert.Contains(
                "UpdateStatusCardDisplay(",
                applyMethod);

            Assert.Contains(
                "true",
                applyMethod);

            Assert.Contains(
                "message",
                applyMethod);

            // Existing detailed Motion remains authoritative.
            Assert.Contains(
                "PublicMotionTextBlock.Text",
                applyMethod);

            Assert.Contains(
                "FormatPublicMotion(message.PublicMotion)",
                applyMethod);

            Assert.DoesNotContain(
                "message.GotoState",
                applyMethod);

            Assert.DoesNotContain(
                "message.MoveAxisState",
                applyMethod);

            Assert.DoesNotContain(
                "message.IsCachedMotionActive",
                applyMethod);

            // Integration must remain passive.
            Assert.DoesNotContain(
                "DispatcherTimer",
                updateMethod);

            Assert.DoesNotContain(
                "SerialPort",
                updateMethod);

            Assert.DoesNotContain(
                "Send(",
                updateMethod);

            Assert.DoesNotContain(
                "Task.Delay",
                updateMethod);
        }

        private static string ExtractMethod(
            string source,
            string startMarker,
            string endMarker)
        {
            int start =
                source.IndexOf(
                    startMarker,
                    StringComparison.Ordinal);

            Assert.True(
                start >= 0,
                "Start marker was not found: " + startMarker);

            int end =
                source.IndexOf(
                    endMarker,
                    start + startMarker.Length,
                    StringComparison.Ordinal);

            Assert.True(
                end > start,
                "End marker was not found after: " + startMarker);

            return source.Substring(
                start,
                end - start);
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