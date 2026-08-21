using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using MTS3.Core.RapUpProtocol;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class IncidentPersistencePolicyContractTests
    {
        private const BindingFlags InstanceMemberFlags =
            BindingFlags.Instance |
            BindingFlags.Public |
            BindingFlags.NonPublic;

        private const BindingFlags StaticMemberFlags =
            BindingFlags.Static |
            BindingFlags.Public |
            BindingFlags.NonPublic;

        [Fact]
        public void DefaultDirectory_UsesLocalApplicationData()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            Type writerType =
                RequireType(
                    reflection,
                    "ASCOM.LocalServer.Support.SupportIncidentFileWriter");

            MethodInfo? method =
                writerType.GetMethod(
                    "GetDefaultDestinationDirectory",
                    StaticMemberFlags,
                    null,
                    Type.EmptyTypes,
                    null);

            Assert.True(
                method != null,
                "IP-RED-4: SupportIncidentFileWriter must define the fixed default Incident directory.");

            string actual =
                Assert.IsType<string>(
                    method!.Invoke(
                        null,
                        null));

            string expected =
                Path.Combine(
                    Environment.GetFolderPath(
                        Environment.SpecialFolder.LocalApplicationData),
                    "MTS3-ASCOM",
                    "Incidents");

            Assert.Equal(
                expected,
                actual);
        }

        [Fact]
        public void DefaultQueueConstructor_IsBoundedAtEight()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            Type historyType =
                RequireType(
                    reflection,
                    "ASCOM.LocalServer.Support.SupportEventHistory");

            Type eventRecordType =
                RequireType(
                    reflection,
                    "ASCOM.LocalServer.Support.SupportEventRecord");

            Type writerType =
                RequireType(
                    reflection,
                    "ASCOM.LocalServer.Support.SupportIncidentFileWriter");

            Type queueType =
                RequireType(
                    reflection,
                    "ASCOM.LocalServer.Support.SupportIncidentPersistenceQueue");

            ConstructorInfo? defaultConstructor =
                queueType.GetConstructor(
                    InstanceMemberFlags,
                    null,
                    new[]
                    {
                        historyType,
                        writerType
                    },
                    null);

            Assert.True(
                defaultConstructor != null,
                "IP-RED-4: SupportIncidentPersistenceQueue must have a production-default constructor with capacity 8.");

            string directoryPath =
                CreateTemporaryDirectoryPath();

            object history =
                CreateHistory(
                    historyType,
                    64);

            object writer =
                CreateWriter(
                    writerType,
                    directoryPath);

            object incident =
                AddIncident(
                    historyType,
                    history,
                    new DateTime(
                        2026,
                        8,
                        21,
                        1,
                        0,
                        0,
                        DateTimeKind.Utc));

            object queue =
                defaultConstructor!.Invoke(
                    new[]
                    {
                        history,
                        writer
                    });

            try
            {
                MethodInfo tryEnqueue =
                    RequireMethod(
                        queueType,
                        "TryEnqueue",
                        eventRecordType);

                for (int index = 0;
                     index < 8;
                     index++)
                {
                    bool accepted =
                        Assert.IsType<bool>(
                            tryEnqueue.Invoke(
                                queue,
                                new[]
                                {
                                    incident
                                }));

                    Assert.True(
                        accepted,
                        "IP-RED-4: the first eight Incidents must fit in the default persistence queue.");
                }

                bool ninthAccepted =
                    Assert.IsType<bool>(
                        tryEnqueue.Invoke(
                            queue,
                            new[]
                            {
                                incident
                            }));

                Assert.False(
                    ninthAccepted);

                Assert.False(
                    Directory.Exists(
                        directoryPath));
            }
            finally
            {
                Dispose(
                    queue);

                DeleteDirectoryIfPresent(
                    directoryPath);
            }
        }

        [Fact]
        public void DefaultWriter_RetainsNewestThirtyTwoIncidentFiles()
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

            string directoryPath =
                CreateTemporaryDirectoryPath();

            object writer =
                CreateWriter(
                    writerType,
                    directoryPath);

            MethodInfo write =
                RequireMethod(
                    writerType,
                    "Write",
                    rapUpType);

            DateTime firstCapturedUtc =
                new DateTime(
                    2026,
                    8,
                    21,
                    2,
                    0,
                    0,
                    DateTimeKind.Utc);

            try
            {
                for (int index = 0;
                     index < 33;
                     index++)
                {
                    object rapUp =
                        CreateRapUp(
                            rapUpType,
                            firstCapturedUtc.AddSeconds(
                                index));

                    write.Invoke(
                        writer,
                        new[]
                        {
                            rapUp
                        });
                }

                string[] files =
                    Directory.GetFiles(
                        directoryPath,
                        "*.json",
                        SearchOption.TopDirectoryOnly);

                Assert.True(
                    files.Length == 32,
                    "IP-RED-4: SupportIncidentFileWriter must retain exactly the newest 32 Incident files by default.");

                var capturedUtcValues =
                    new HashSet<string>(
                        StringComparer.Ordinal);

                foreach (string file in files)
                {
                    RapUpSnapshotResponseWireMessage response =
                        RapUpWireCodec.DeserializeSnapshotResponse(
                            File.ReadAllBytes(
                                file));

                    RapUpIncidentWireRecord incident =
                        Assert.Single(
                            response.Incidents!);

                    Assert.NotNull(
                        incident.CapturedUtc);

                    capturedUtcValues.Add(
                        incident.CapturedUtc!);
                }

                Assert.DoesNotContain(
                    firstCapturedUtc.ToString("O"),
                    capturedUtcValues);

                Assert.Contains(
                    firstCapturedUtc
                        .AddSeconds(32)
                        .ToString("O"),
                    capturedUtcValues);
            }
            finally
            {
                DeleteDirectoryIfPresent(
                    directoryPath);
            }
        }

        [Fact]
        public void TryEnqueue_NonIncident_IsRejectedWithoutDiskWrite()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            Type historyType =
                RequireType(
                    reflection,
                    "ASCOM.LocalServer.Support.SupportEventHistory");

            Type eventRecordType =
                RequireType(
                    reflection,
                    "ASCOM.LocalServer.Support.SupportEventRecord");

            Type writerType =
                RequireType(
                    reflection,
                    "ASCOM.LocalServer.Support.SupportIncidentFileWriter");

            Type queueType =
                RequireType(
                    reflection,
                    "ASCOM.LocalServer.Support.SupportIncidentPersistenceQueue");

            string directoryPath =
                CreateTemporaryDirectoryPath();

            object history =
                CreateHistory(
                    historyType,
                    64);

            object writer =
                CreateWriter(
                    writerType,
                    directoryPath);

            object normalEvent =
                RequireConstructor(
                        eventRecordType,
                        typeof(DateTime),
                        typeof(string),
                        typeof(string),
                        typeof(string))
                    .Invoke(
                        new object?[]
                        {
                            new DateTime(
                                2026,
                                8,
                                21,
                                3,
                                0,
                                0,
                                DateTimeKind.Utc),
                            "GOTO",
                            "Moving",
                            null
                        });

            object queue =
                RequireConstructor(
                        queueType,
                        historyType,
                        writerType,
                        typeof(int))
                    .Invoke(
                        new object[]
                        {
                            history,
                            writer,
                            8
                        });

            try
            {
                MethodInfo tryEnqueue =
                    RequireMethod(
                        queueType,
                        "TryEnqueue",
                        eventRecordType);

                bool accepted =
                    Assert.IsType<bool>(
                        tryEnqueue.Invoke(
                            queue,
                            new[]
                            {
                                normalEvent
                            }));

                Assert.True(
                    !accepted,
                    "IP-RED-4: normal diagnostic events must not enter Incident persistence.");

                Assert.False(
                    Directory.Exists(
                        directoryPath));
            }
            finally
            {
                Dispose(
                    queue);

                DeleteDirectoryIfPresent(
                    directoryPath);
            }
        }

        private static object CreateHistory(
            Type historyType,
            int capacity)
        {
            return RequireConstructor(
                    historyType,
                    typeof(int))
                .Invoke(
                    new object[]
                    {
                        capacity
                    });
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

        private static object AddIncident(
            Type historyType,
            object history,
            DateTime capturedUtc)
        {
            MethodInfo? method =
                historyType.GetMethod(
                    "AddIncident",
                    InstanceMemberFlags);

            Assert.NotNull(
                method);

            object? incident =
                method!.Invoke(
                    history,
                    new object?[]
                    {
                        capturedUtc,
                        "GotoStartFailedOrUncertain",
                        "SafetyStopCommandSent",
                        null
                    });

            Assert.NotNull(
                incident);

            return incident!;
        }

        private static object CreateRapUp(
            Type rapUpType,
            DateTime capturedUtc)
        {
            ConstructorInfo[] constructors =
                rapUpType.GetConstructors(
                    InstanceMemberFlags);

            ConstructorInfo constructor =
                Assert.Single(
                    constructors);

            return constructor.Invoke(
                new object?[]
                {
                    capturedUtc,
                    "GotoStartFailedOrUncertain",
                    "SafetyStopCommandSent",
                    null,
                    null,
                    null
                });
        }

        private static string CreateTemporaryDirectoryPath()
        {
            return Path.Combine(
                Path.GetTempPath(),
                "MTS3-ASCOM-IP-RED-4-" +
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

        private static void Dispose(
            object instance)
        {
            IDisposable disposable =
                Assert.IsAssignableFrom<IDisposable>(
                    instance);

            disposable.Dispose();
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
    }
}