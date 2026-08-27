using System;
using System.Reflection;
using MTS3.Core.StatusProtocol;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class MainWindowStatusCardPresentationTests
    {
        private const BindingFlags StaticMemberFlags =
            BindingFlags.Static |
            BindingFlags.Public |
            BindingFlags.NonPublic;

        [Theory]
        [InlineData("Normal", "正常")]
        [InlineData("Warning", "注意")]
        [InlineData("Error", "エラー")]
        [InlineData("Unexpected", "注意")]
        public void FormatStatusCardSeverityLabel_UsesJapaneseUserFacingText(
            string severity,
            string expected)
        {
            MethodInfo? method =
                typeof(MainWindow).GetMethod(
                    "FormatStatusCardSeverityLabel",
                    StaticMemberFlags);

            Assert.NotNull(method);

            Assert.Equal(
                typeof(string),
                method!.ReturnType);

            ParameterInfo[] parameters =
                method.GetParameters();

            Assert.Single(parameters);

            Assert.Equal(
                typeof(string),
                parameters[0].ParameterType);

            object? actual =
                method.Invoke(
                    null,
                    new object[]
                    {
                        severity
                    });

            Assert.Equal(
                expected,
                Assert.IsType<string>(actual));
        }

        [Fact]
        public void
            FormatStatusCardExplanation_UsesShortJapaneseReasonFromAuthoritativeFacts()
        {
            MethodInfo? method =
                typeof(MainWindow).GetMethod(
                    "FormatStatusCardExplanation",
                    StaticMemberFlags);

            Assert.NotNull(method);

            ParameterInfo[] parameters =
                method!.GetParameters();

            Assert.Equal(
                2,
                parameters.Length);

            Assert.Equal(
                typeof(bool),
                parameters[0].ParameterType);

            Assert.Equal(
                typeof(StatusWireMessage),
                parameters[1].ParameterType);

            Assert.Equal(
                typeof(string),
                method.ReturnType);

            // Offline wins even if a stale healthy message exists.
            AssertExplanation(
                method,
                false,
                CreateMessage(
                    clients: 1,
                    configuredComPort: "COM17",
                    hardwareConnected: true,
                    communicationSynchronized: true,
                    publicMotion:
                        StatusWireProtocol.PublicMotionTracking),
                "ドライバーとの状態通信を確認できません。");

            // Pipe connected, but no snapshot has arrived yet.
            AssertExplanation(
                method,
                true,
                null,
                "状態情報を待っています。");

            AssertExplanation(
                method,
                true,
                CreateMessage(
                    clients: 0,
                    configuredComPort: null,
                    hardwareConnected: false,
                    communicationSynchronized: null,
                    publicMotion: null),
                "COMポートが設定されていません。");

            // Normal standby is not an error.
            AssertExplanation(
                method,
                true,
                CreateMessage(
                    clients: 0,
                    configuredComPort: "COM17",
                    hardwareConnected: false,
                    communicationSynchronized: null,
                    publicMotion: null),
                "接続待機中です。");

            AssertExplanation(
                method,
                true,
                CreateMessage(
                    clients: 1,
                    configuredComPort: "COM17",
                    hardwareConnected: false,
                    communicationSynchronized: null,
                    publicMotion: null),
                "MTS-3に接続できていません。");

            AssertExplanation(
                method,
                true,
                CreateMessage(
                    clients: 1,
                    configuredComPort: "COM17",
                    hardwareConnected: true,
                    communicationSynchronized: false,
                    publicMotion:
                        StatusWireProtocol.PublicMotionTracking),
                "MTS-3との通信でエラーが発生しています。");

            AssertExplanation(
                method,
                true,
                CreateMessage(
                    clients: 1,
                    configuredComPort: "COM17",
                    hardwareConnected: true,
                    communicationSynchronized: null,
                    publicMotion:
                        StatusWireProtocol.PublicMotionTracking),
                "MTS-3との通信状態を確認できません。");

            AssertExplanation(
                method,
                true,
                CreateMessage(
                    clients: 1,
                    configuredComPort: "COM17",
                    hardwareConnected: true,
                    communicationSynchronized: true,
                    publicMotion: null),
                "現在の動作状態を確認できません。");

            AssertExplanation(
                method,
                true,
                CreateMessage(
                    clients: 1,
                    configuredComPort: "COM17",
                    hardwareConnected: true,
                    communicationSynchronized: true,
                    publicMotion:
                        StatusWireProtocol.PublicMotionUnknown),
                "現在の動作状態を確認できません。");

            AssertHealthy(
                method,
                StatusWireProtocol.PublicMotionTracking);

            AssertHealthy(
                method,
                StatusWireProtocol.PublicMotionGoto);

            AssertHealthy(
                method,
                StatusWireProtocol.PublicMotionManualSlew);

            AssertHealthy(
                method,
                StatusWireProtocol.PublicMotionFraming);

            AssertHealthy(
                method,
                StatusWireProtocol.PublicMotionStopping);
        }

        private static void AssertHealthy(
            MethodInfo method,
            string motion)
        {
            AssertExplanation(
                method,
                true,
                CreateMessage(
                    clients: 1,
                    configuredComPort: "COM17",
                    hardwareConnected: true,
                    communicationSynchronized: true,
                    publicMotion: motion),
                "正常に使用できます。");
        }

        private static void AssertExplanation(
            MethodInfo method,
            bool statusPipeOnline,
            StatusWireMessage? message,
            string expected)
        {
            object? actual =
                method.Invoke(
                    null,
                    new object?[]
                    {
                        statusPipeOnline,
                        message
                    });

            Assert.Equal(
                expected,
                Assert.IsType<string>(actual));
        }

        private static StatusWireMessage CreateMessage(
            int clients,
            string? configuredComPort,
            bool hardwareConnected,
            bool? communicationSynchronized,
            string? publicMotion)
        {
            return new StatusWireMessage(
                StatusWireProtocol.ProtocolVersion,
                StatusWireProtocol.StatusKind,
                "2026-08-27T04:00:00.0000000Z",
                clients,
                configuredComPort,
                hardwareConnected,
                StatusWireProtocol.GotoIdle,
                StatusWireProtocol.MoveAxisIdle,
                false,
                publicMotion,
                communicationSynchronized);
        }
    }
}