using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using MTS3.Core.RapUpProtocol;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class IncidentFileWriterContractTests
    {
        private const BindingFlags InstanceMemberFlags =
            BindingFlags.Instance |
            BindingFlags.Public |
            BindingFlags.NonPublic;

        [Fact]
        public void Write_PersistsSingleVersionedRapUpPayload()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            Type rapUpType =
                RequireType(
                    reflection,
                    "ASCOM.LocalServer.Support.SupportIncidentRapUp");

            DateTime capturedUtc =
                new DateTime(
                    2026,
                    8,
                    19,
                    12,
                    0,
                    1,
                    DateTimeKind.Utc);

            ConstructorInfo[] rapUpConstructors =
                rapUpType.GetConstructors(
                    InstanceMemberFlags);

            ConstructorInfo rapUpConstructor =
                Assert.Single(
                    rapUpConstructors);

            object rapUp =
                rapUpConstructor.Invoke(
                    new object?[]
                    {
                        capturedUtc,
                        "GotoStartFailedOrUncertain",
                        "SafetyStopCommandSent",
                        null,
                        null,
                        null
                    });

            Type? writerType =
                reflection.DriverAssembly.GetType(
                    "ASCOM.LocalServer.Support.SupportIncidentFileWriter",
                    false);

            Assert.True(
                writerType != null,
                "IP-RED-2: SupportIncidentFileWriter must exist.");

            ConstructorInfo? writerConstructor =
                writerType!.GetConstructor(
                    InstanceMemberFlags,
                    null,
                    new[]
                    {
                        typeof(string)
                    },
                    null);

            Assert.True(
                writerConstructor != null,
                "IP-RED-2: SupportIncidentFileWriter must accept " +
                "a destination directory.");

            MethodInfo? writeMethod =
                writerType.GetMethod(
                    "Write",
                    InstanceMemberFlags,
                    null,
                    new[]
                    {
                        rapUpType
                    },
                    null);

            Assert.True(
                writeMethod != null,
                "IP-RED-2: SupportIncidentFileWriter.Write must accept " +
                "one SupportIncidentRapUp.");

            string directoryPath =
                Path.Combine(
                    Path.GetTempPath(),
                    "MTS3-ASCOM-IP-RED-2-" +
                    Guid.NewGuid().ToString("N"));

            Assert.False(
                Directory.Exists(
                    directoryPath));

            try
            {
                object writer =
                    writerConstructor!.Invoke(
                        new object[]
                        {
                            directoryPath
                        });

                writeMethod!.Invoke(
                    writer,
                    new[]
                    {
                        rapUp
                    });

                Assert.True(
                    Directory.Exists(
                        directoryPath));

                string[] files =
                    Directory.GetFiles(
                        directoryPath,
                        "*.json",
                        SearchOption.TopDirectoryOnly);

                string filePath =
                    Assert.Single(
                        files);

                byte[] payload =
                    File.ReadAllBytes(
                        filePath);

                RapUpSnapshotResponseWireMessage response =
                    RapUpWireCodec.DeserializeSnapshotResponse(
                        payload);

                Assert.Equal(
                    RapUpWireProtocol.ProtocolVersion,
                    response.Version);

                Assert.Equal(
                    RapUpWireProtocol.SnapshotResponseKind,
                    response.Kind);

                RapUpIncidentWireRecord incident =
                    Assert.Single(
                        response.Incidents!);

                Assert.Equal(
                    capturedUtc.ToString(
                        "O",
                        CultureInfo.InvariantCulture),
                    incident.CapturedUtc);

                Assert.Equal(
                    "GotoStartFailedOrUncertain",
                    incident.IssueCode);

                Assert.Equal(
                    "SafetyStopCommandSent",
                    incident.Detail);
            }
            finally
            {
                if (Directory.Exists(
                    directoryPath))
                {
                    Directory.Delete(
                        directoryPath,
                        true);
                }
            }
        }

        private static Type RequireType(
            DriverReflection reflection,
            string fullName)
        {
            Type? type =
                reflection.DriverAssembly.GetType(
                    fullName,
                    false);

            Assert.NotNull(
                type);

            return type!;
        }
    }
}