using System;
using System.Reflection;
using MTS3.Core.StatusProtocol;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class MainWindowStatusCardClassificationTests
    {
        private const BindingFlags StaticMemberFlags =
            BindingFlags.Static |
            BindingFlags.Public |
            BindingFlags.NonPublic;

        [Fact]
        public void
            ClassifyStatusCardSeverity_UsesAuthoritativeFactsConservatively()
        {
            MethodInfo? method =
                typeof(MainWindow).GetMethod(
                    "ClassifyStatusCardSeverity",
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

            // Status pipe offline.
            AssertSeverity(
                method,
                false,
                null,
                "Warning");

            // Pipe online, but no status snapshot has arrived yet.
            AssertSeverity(
                method,
                true,
                null,
                "Warning");

            // Local Server online, but COM is not configured.
            AssertSeverity(
                method,
                true,
                CreateMessage(
                    clients: 0,
                    configuredComPort: null,
                    hardwareConnected: false,
                    communicationSynchronized: null,
                    publicMotion: null),
                "Warning");

            // Normal standby:
            // COM configured, no ASCOM clients, physical hardware closed.
            AssertSeverity(
                method,
                true,
                CreateMessage(
                    clients: 0,
                    configuredComPort: "COM17",
                    hardwareConnected: false,
                    communicationSynchronized: null,
                    publicMotion: null),
                "Normal");

            // A live ASCOM client exists but hardware is disconnected.
            AssertSeverity(
                method,
                true,
                CreateMessage(
                    clients: 1,
                    configuredComPort: "COM17",
                    hardwareConnected: false,
                    communicationSynchronized: null,
                    publicMotion: null),
                "Error");

            // Hardware is connected, but the SerialTransport response
            // stream is known to be unsynchronized.
            AssertSeverity(
                method,
                true,
                CreateMessage(
                    clients: 1,
                    configuredComPort: "COM17",
                    hardwareConnected: true,
                    communicationSynchronized: false,
                    publicMotion:
                        StatusWireProtocol.PublicMotionTracking),
                "Error");

            // Hardware connected but communication authority unavailable.
            AssertSeverity(
                method,
                true,
                CreateMessage(
                    clients: 1,
                    configuredComPort: "COM17",
                    hardwareConnected: true,
                    communicationSynchronized: null,
                    publicMotion:
                        StatusWireProtocol.PublicMotionTracking),
                "Warning");

            // Communication is healthy, but an old sender supplies no
            // authoritative PublicMotion field.
            AssertSeverity(
                method,
                true,
                CreateMessage(
                    clients: 1,
                    configuredComPort: "COM17",
                    hardwareConnected: true,
                    communicationSynchronized: true,
                    publicMotion: null),
                "Warning");

            // Explicit authoritative Unknown is also a warning.
            AssertSeverity(
                method,
                true,
                CreateMessage(
                    clients: 1,
                    configuredComPort: "COM17",
                    hardwareConnected: true,
                    communicationSynchronized: true,
                    publicMotion:
                        StatusWireProtocol.PublicMotionUnknown),
                "Warning");

            // Every valid authoritative public motion is normal when
            // communication is healthy.
            AssertHealthyMotionIsNormal(
                method,
                StatusWireProtocol.PublicMotionTracking);

            AssertHealthyMotionIsNormal(
                method,
                StatusWireProtocol.PublicMotionGoto);

            AssertHealthyMotionIsNormal(
                method,
                StatusWireProtocol.PublicMotionManualSlew);

            AssertHealthyMotionIsNormal(
                method,
                StatusWireProtocol.PublicMotionFraming);

            AssertHealthyMotionIsNormal(
                method,
                StatusWireProtocol.PublicMotionStopping);
        }

        private static void AssertHealthyMotionIsNormal(
            MethodInfo method,
            string publicMotion)
        {
            AssertSeverity(
                method,
                true,
                CreateMessage(
                    clients: 1,
                    configuredComPort: "COM17",
                    hardwareConnected: true,
                    communicationSynchronized: true,
                    publicMotion: publicMotion),
                "Normal");
        }

        private static void AssertSeverity(
            MethodInfo method,
            bool statusPipeOnline,
            StatusWireMessage? message,
            string expected)
        {
            object? result =
                method.Invoke(
                    null,
                    new object?[]
                    {
                        statusPipeOnline,
                        message
                    });

            Assert.Equal(
                expected,
                Assert.IsType<string>(
                    result));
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