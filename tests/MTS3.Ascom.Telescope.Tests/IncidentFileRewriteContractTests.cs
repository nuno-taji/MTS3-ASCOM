using System;
using System.IO;
using System.Reflection;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using MTS3.Core.RapUpProtocol;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class IncidentFileRewriteContractTests
    {
        private const BindingFlags InstanceMemberFlags =
            BindingFlags.Instance |
            BindingFlags.Public |
            BindingFlags.NonPublic;

        [Fact]
        public void Write_ReturnsOwnedFileNameIdentity()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            Type writerType =
                RequireType(
                    reflection,
                    "ASCOM.LocalServer.Support.SupportIncidentFileWriter");

            Type rapUpType =
                RequireType(
                    reflection,
                    "ASCOM.LocalServer.Support.SupportIncidentRapUp");

            MethodInfo write =
                RequireMethod(
                    writerType,
                    "Write",
                    rapUpType);

            Assert.True(
                write.ReturnType == typeof(string),
                "IP-RED-5B1: Write must return the generated Incident file-name identity.");

            string directoryPath =
                CreateTemporaryDirectoryPath();

            object writer =
                CreateWriter(
                    writerType,
                    directoryPath);

            object rapUp =
                CreateRapUp(
                    reflection,
                    rapUpType,
                    new DateTime(
                        2026,
                        8,
                        21,
                        12,
                        0,
                        0,
                        DateTimeKind.Utc),
                    null);

            try
            {
                string fileName =
                    Assert.IsType<string>(
                        write.Invoke(
                            writer,
                            new[]
                            {
                                rapUp
                            }));

                Assert.Equal(
                    Path.GetFileName(fileName),
                    fileName);

                Assert.StartsWith(
                    "MTS3-ASCOM-Incident-",
                    fileName);

                Assert.EndsWith(
                    ".json",
                    fileName,
                    StringComparison.OrdinalIgnoreCase);

                Assert.True(
                    File.Exists(
                        Path.Combine(
                            directoryPath,
                            fileName)));

                Assert.Single(
                    Directory.GetFiles(
                        directoryPath,
                        "*.json",
                        SearchOption.TopDirectoryOnly));
            }
            finally
            {
                DeleteDirectoryIfPresent(
                    directoryPath);
            }
        }

        [Fact]
        public void Rewrite_ReplacesPayloadInSameIncidentFile()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            Type writerType =
                RequireType(
                    reflection,
                    "ASCOM.LocalServer.Support.SupportIncidentFileWriter");

            Type rapUpType =
                RequireType(
                    reflection,
                    "ASCOM.LocalServer.Support.SupportIncidentRapUp");

            MethodInfo write =
                RequireMethod(
                    writerType,
                    "Write",
                    rapUpType);

            Assert.True(
                write.ReturnType == typeof(string),
                "IP-RED-5B1: Write must return the generated Incident file-name identity.");

            MethodInfo? rewrite =
                writerType.GetMethod(
                    "Rewrite",
                    InstanceMemberFlags,
                    null,
                    new[]
                    {
                        typeof(string),
                        rapUpType
                    },
                    null);

            Assert.True(
                rewrite != null,
                "IP-RED-5B1: SupportIncidentFileWriter must rewrite the same owned Incident file.");

            string directoryPath =
                CreateTemporaryDirectoryPath();

            object writer =
                CreateWriter(
                    writerType,
                    directoryPath);

            DateTime capturedUtc =
                new DateTime(
                    2026,
                    8,
                    21,
                    13,
                    0,
                    0,
                    DateTimeKind.Utc);

            object initialRapUp =
                CreateRapUp(
                    reflection,
                    rapUpType,
                    capturedUtc,
                    null);

            object afterContext =
                CreateContext(
                    reflection,
                    new DateTime(
                        2026,
                        8,
                        21,
                        13,
                        0,
                        1,
                        DateTimeKind.Utc),
                    "GOTO",
                    "Settling",
                    null);

            object finalRapUp =
                CreateRapUp(
                    reflection,
                    rapUpType,
                    capturedUtc,
                    afterContext);

            try
            {
                string fileName =
                    Assert.IsType<string>(
                        write.Invoke(
                            writer,
                            new[]
                            {
                                initialRapUp
                            }));

                string filePath =
                    Path.Combine(
                        directoryPath,
                        fileName);

                string[] beforeRewrite =
                    Directory.GetFiles(
                        directoryPath,
                        "*.json",
                        SearchOption.TopDirectoryOnly);

                Assert.Single(
                    beforeRewrite);

                Assert.Equal(
                    filePath,
                    beforeRewrite[0]);

                rewrite!.Invoke(
                    writer,
                    new[]
                    {
                        fileName,
                        finalRapUp
                    });

                string[] afterRewrite =
                    Directory.GetFiles(
                        directoryPath,
                        "*.json",
                        SearchOption.TopDirectoryOnly);

                Assert.Single(
                    afterRewrite);

                Assert.Equal(
                    filePath,
                    afterRewrite[0]);

                RapUpSnapshotResponseWireMessage response =
                    RapUpWireCodec.DeserializeSnapshotResponse(
                        File.ReadAllBytes(
                            filePath));

                object incident =
                    Assert.Single(
                        response.Incidents!);

                PropertyInfo afterIncidentProperty =
                    RequireProperty(
                        incident.GetType(),
                        "AfterIncident");

                Array afterIncident =
                    Assert.IsAssignableFrom<Array>(
                        afterIncidentProperty.GetValue(
                            incident));

                object? context =
                    Assert.Single(
                        afterIncident);

                Assert.NotNull(
                    context);

                Assert.Equal(
                    "GOTO",
                    ReadProperty<string>(
                        context!,
                        "Category"));

                Assert.Equal(
                    "Settling",
                    ReadProperty<string>(
                        context!,
                        "Code"));
            }
            finally
            {
                DeleteDirectoryIfPresent(
                    directoryPath);
            }
        }

        private static object CreateWriter(
            Type writerType,
            string directoryPath)
        {
            return RequireConstructor(
                    writerType,
                    typeof(string))
                .Invoke(
                    new object[]
                    {
                        directoryPath
                    });
        }

        private static object CreateRapUp(
            DriverReflection reflection,
            Type rapUpType,
            DateTime capturedUtc,
            object? afterContext)
        {
            Type statusSnapshotType =
                RequireType(
                    reflection,
                    "ASCOM.LocalServer.Support.StatusSnapshot");

            Type eventContextType =
                RequireType(
                    reflection,
                    "ASCOM.LocalServer.Support.SupportEventContext");

            Array? afterIncident =
                null;

            if (afterContext != null)
            {
                afterIncident =
                    Array.CreateInstance(
                        eventContextType,
                        1);

                afterIncident.SetValue(
                    afterContext,
                    0);
            }

            ConstructorInfo constructor =
                RequireConstructor(
                    rapUpType,
                    typeof(DateTime),
                    typeof(string),
                    typeof(string),
                    statusSnapshotType,
                    eventContextType.MakeArrayType(),
                    eventContextType.MakeArrayType());

            return constructor.Invoke(
                new object?[]
                {
                    capturedUtc,
                    "GotoStartFailedOrUncertain",
                    "SafetyStopCommandSent",
                    null,
                    null,
                    afterIncident
                });
        }

        private static object CreateContext(
            DriverReflection reflection,
            DateTime capturedUtc,
            string category,
            string code,
            string? detail)
        {
            Type eventContextType =
                RequireType(
                    reflection,
                    "ASCOM.LocalServer.Support.SupportEventContext");

            return RequireConstructor(
                    eventContextType,
                    typeof(DateTime),
                    typeof(string),
                    typeof(string),
                    typeof(string))
                .Invoke(
                    new object?[]
                    {
                        capturedUtc,
                        category,
                        code,
                        detail
                    });
        }

        private static string CreateTemporaryDirectoryPath()
        {
            return Path.Combine(
                Path.GetTempPath(),
                "MTS3-ASCOM-IP-RED-5B1-" +
                Guid.NewGuid().ToString("N"));
        }

        private static void DeleteDirectoryIfPresent(
            string directoryPath)
        {
            if (Directory.Exists(
                    directoryPath))
            {
                Directory.Delete(
                    directoryPath,
                    true);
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

        private static ConstructorInfo RequireConstructor(
            Type type,
            params Type[] parameterTypes)
        {
            ConstructorInfo? constructor =
                type.GetConstructor(
                    InstanceMemberFlags,
                    null,
                    parameterTypes,
                    null);

            Assert.NotNull(
                constructor);

            return constructor!;
        }

        private static MethodInfo RequireMethod(
            Type type,
            string name,
            params Type[] parameterTypes)
        {
            MethodInfo? method =
                type.GetMethod(
                    name,
                    InstanceMemberFlags,
                    null,
                    parameterTypes,
                    null);

            Assert.NotNull(
                method);

            return method!;
        }

        private static PropertyInfo RequireProperty(
            Type type,
            string name)
        {
            PropertyInfo? property =
                type.GetProperty(
                    name,
                    InstanceMemberFlags);

            Assert.NotNull(
                property);

            return property!;
        }

        private static T ReadProperty<T>(
            object instance,
            string name)
        {
            PropertyInfo property =
                RequireProperty(
                    instance.GetType(),
                    name);

            return Assert.IsType<T>(
                property.GetValue(
                    instance));
        }
    }
}