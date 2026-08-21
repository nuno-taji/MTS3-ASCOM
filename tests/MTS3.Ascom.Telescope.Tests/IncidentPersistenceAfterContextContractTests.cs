using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using MTS3.Core.RapUpProtocol;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class IncidentPersistenceAfterContextContractTests
    {
        private const BindingFlags InstanceMemberFlags =
            BindingFlags.Instance |
            BindingFlags.Public |
            BindingFlags.NonPublic;

        [Fact]
        public void EightAfterEvents_FinalizeTheSamePersistedIncidentFile()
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

            MethodInfo? tryRecordAfterContext =
                queueType.GetMethod(
                    "TryRecordAfterContext",
                    InstanceMemberFlags,
                    null,
                    new[]
                    {
                        eventRecordType
                    },
                    null);

            Assert.True(
                tryRecordAfterContext != null,
                "IP-RED-5B2: SupportIncidentPersistenceQueue must accept bounded After-context for active Incidents.");

            string directoryPath =
                CreateTemporaryDirectoryPath();

            object history =
                RequireConstructor(
                        historyType,
                        typeof(int))
                    .Invoke(
                        new object[]
                        {
                            64
                        });

            object writer =
                RequireConstructor(
                        writerType,
                        typeof(string))
                    .Invoke(
                        new object[]
                        {
                            directoryPath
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
                MethodInfo start =
                    RequireMethod(
                        queueType,
                        "Start");

                MethodInfo tryEnqueue =
                    RequireMethod(
                        queueType,
                        "TryEnqueue",
                        eventRecordType);

                start.Invoke(
                    queue,
                    null);

                object incident =
                    AddIncident(
                        historyType,
                        history,
                        new DateTime(
                            2026,
                            8,
                            21,
                            14,
                            0,
                            0,
                            DateTimeKind.Utc));

                bool incidentAccepted =
                    Assert.IsType<bool>(
                        tryEnqueue.Invoke(
                            queue,
                            new[]
                            {
                                incident
                            }));

                Assert.True(
                    incidentAccepted);

                string initialFilePath =
                    WaitForSingleIncidentFile(
                        directoryPath,
                        TimeSpan.FromSeconds(5));

                AssertIncidentAfterCount(
                    initialFilePath,
                    0);

                for (int index = 0;
                     index < 8;
                     index++)
                {
                    object record =
                        CreateRecord(
                            eventRecordType,
                            new DateTime(
                                2026,
                                8,
                                21,
                                14,
                                0,
                                index + 1,
                                DateTimeKind.Utc),
                            "GOTO",
                            "After-" + index,
                            index == 0
                                ? null
                                : "detail-" + index);

                    bool accepted =
                        Assert.IsType<bool>(
                            tryRecordAfterContext!.Invoke(
                                queue,
                                new[]
                                {
                                    record
                                }));

                    Assert.True(
                        accepted,
                        "IP-RED-5B2: each of the first eight After-context events must be accepted.");
                }

                WaitForIncidentAfterCount(
                    initialFilePath,
                    8,
                    TimeSpan.FromSeconds(5));

                string[] files =
                    Directory.GetFiles(
                        directoryPath,
                        "MTS3-ASCOM-Incident-*.json",
                        SearchOption.TopDirectoryOnly);

                Assert.Single(
                    files);

                Assert.Equal(
                    initialFilePath,
                    files[0]);

                RapUpSnapshotResponseWireMessage response =
                    RapUpWireCodec.DeserializeSnapshotResponse(
                        File.ReadAllBytes(
                            initialFilePath));

                RapUpIncidentWireRecord persistedIncident =
                    Assert.Single(
                        response.Incidents!);

                RapUpEventContextWireRecord[] afterIncident =
                    Assert.IsType<RapUpEventContextWireRecord[]>(
                        persistedIncident.AfterIncident);

                Assert.Equal(
                    8,
                    afterIncident.Length);

                for (int index = 0;
                     index < 8;
                     index++)
                {
                    Assert.Equal(
                        "GOTO",
                        afterIncident[index].Category);

                    Assert.Equal(
                        "After-" + index,
                        afterIncident[index].Code);
                }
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
        public void AfterContextWithoutActiveIncident_IsRejectedWithoutDiskWrite()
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

            MethodInfo? tryRecordAfterContext =
                queueType.GetMethod(
                    "TryRecordAfterContext",
                    InstanceMemberFlags,
                    null,
                    new[]
                    {
                        eventRecordType
                    },
                    null);

            Assert.True(
                tryRecordAfterContext != null,
                "IP-RED-5B2: SupportIncidentPersistenceQueue must accept bounded After-context for active Incidents.");

            string directoryPath =
                CreateTemporaryDirectoryPath();

            object history =
                RequireConstructor(
                        historyType,
                        typeof(int))
                    .Invoke(
                        new object[]
                        {
                            64
                        });

            object writer =
                RequireConstructor(
                        writerType,
                        typeof(string))
                    .Invoke(
                        new object[]
                        {
                            directoryPath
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
                object ordinaryEvent =
                    CreateRecord(
                        eventRecordType,
                        new DateTime(
                            2026,
                            8,
                            21,
                            15,
                            0,
                            0,
                            DateTimeKind.Utc),
                        "Connection",
                        "Connected",
                        null);

                bool accepted =
                    Assert.IsType<bool>(
                        tryRecordAfterContext!.Invoke(
                            queue,
                            new[]
                            {
                                ordinaryEvent
                            }));

                Assert.False(
                    accepted);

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
        public void FullAfterTrackingCapacity_DoesNotRejectNextInitialIncidentPersistence()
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
                RequireConstructor(
                        historyType,
                        typeof(int))
                    .Invoke(
                        new object[]
                        {
                            64
                        });

            object writer =
                RequireConstructor(
                        writerType,
                        typeof(string))
                    .Invoke(
                        new object[]
                        {
                            directoryPath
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
                MethodInfo start =
                    RequireMethod(
                        queueType,
                        "Start");

                MethodInfo tryEnqueue =
                    RequireMethod(
                        queueType,
                        "TryEnqueue",
                        eventRecordType);

                start.Invoke(
                    queue,
                    null);

                for (int index = 0;
                     index < 8;
                     index++)
                {
                    object incident =
                        AddIncident(
                            historyType,
                            history,
                            new DateTime(
                                2026,
                                8,
                                21,
                                16,
                                0,
                                index,
                                DateTimeKind.Utc));

                    bool accepted =
                        Assert.IsType<bool>(
                            tryEnqueue.Invoke(
                                queue,
                                new[]
                                {
                                    incident
                                }));

                    Assert.True(
                        accepted);
                }

                WaitForIncidentFileCount(
                    directoryPath,
                    8,
                    TimeSpan.FromSeconds(5));

                object ninthIncident =
                    AddIncident(
                        historyType,
                        history,
                        new DateTime(
                            2026,
                            8,
                            21,
                            16,
                            1,
                            0,
                            DateTimeKind.Utc));

                bool ninthAccepted =
                    Assert.IsType<bool>(
                        tryEnqueue.Invoke(
                            queue,
                            new[]
                            {
                                ninthIncident
                            }));

                Assert.True(
                    ninthAccepted,
                    "IP-RED-5B2P: full After-context tracking capacity must not block initial Incident persistence.");

                WaitForIncidentFileCount(
                    directoryPath,
                    9,
                    TimeSpan.FromSeconds(5));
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
        public void Dispose_FinalizesPartialAfterContextIntoSamePersistedIncidentFile()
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

            MethodInfo tryRecordAfterContext =
                RequireMethod(
                    queueType,
                    "TryRecordAfterContext",
                    eventRecordType);

            string directoryPath =
                CreateTemporaryDirectoryPath();

            object history =
                RequireConstructor(
                        historyType,
                        typeof(int))
                    .Invoke(
                        new object[]
                        {
                            64
                        });

            object writer =
                RequireConstructor(
                        writerType,
                        typeof(string))
                    .Invoke(
                        new object[]
                        {
                            directoryPath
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
                MethodInfo start =
                    RequireMethod(
                        queueType,
                        "Start");

                MethodInfo tryEnqueue =
                    RequireMethod(
                        queueType,
                        "TryEnqueue",
                        eventRecordType);

                start.Invoke(
                    queue,
                    null);

                object incident =
                    AddIncident(
                        historyType,
                        history,
                        new DateTime(
                            2026,
                            8,
                            21,
                            17,
                            0,
                            0,
                            DateTimeKind.Utc));

                bool incidentAccepted =
                    Assert.IsType<bool>(
                        tryEnqueue.Invoke(
                            queue,
                            new[]
                            {
                                incident
                            }));

                Assert.True(
                    incidentAccepted);

                string initialFilePath =
                    WaitForSingleIncidentFile(
                        directoryPath,
                        TimeSpan.FromSeconds(5));

                AssertIncidentAfterCount(
                    initialFilePath,
                    0);

                for (int index = 0;
                     index < 3;
                     index++)
                {
                    object record =
                        CreateRecord(
                            eventRecordType,
                            new DateTime(
                                2026,
                                8,
                                21,
                                17,
                                0,
                                index + 1,
                                DateTimeKind.Utc),
                            "GOTO",
                            "Shutdown-After-" + index,
                            null);

                    bool accepted =
                        Assert.IsType<bool>(
                            tryRecordAfterContext.Invoke(
                                queue,
                                new[]
                                {
                                    record
                                }));

                    Assert.True(
                        accepted);
                }

                Dispose(
                    queue);

                string[] files =
                    Directory.GetFiles(
                        directoryPath,
                        "MTS3-ASCOM-Incident-*.json",
                        SearchOption.TopDirectoryOnly);

                Assert.Single(
                    files);

                Assert.Equal(
                    initialFilePath,
                    files[0]);

                RapUpSnapshotResponseWireMessage response =
                    RapUpWireCodec.DeserializeSnapshotResponse(
                        File.ReadAllBytes(
                            initialFilePath));

                RapUpIncidentWireRecord persistedIncident =
                    Assert.Single(
                        response.Incidents!);

                int afterCount =
                    persistedIncident.AfterIncident?.Length ??
                    0;

                Assert.True(
                    afterCount == 3,
                    "IP-RED-5B3: normal shutdown must best-effort finalize partial After-context into the same Incident file.");

                RapUpEventContextWireRecord[] afterIncident =
                    Assert.IsType<RapUpEventContextWireRecord[]>(
                        persistedIncident.AfterIncident);

                for (int index = 0;
                     index < 3;
                     index++)
                {
                    Assert.Equal(
                        "GOTO",
                        afterIncident[index].Category);

                    Assert.Equal(
                        "Shutdown-After-" + index,
                        afterIncident[index].Code);
                }
            }
            finally
            {
                Dispose(
                    queue);

                DeleteDirectoryIfPresent(
                    directoryPath);
            }
        }

        private static void WaitForIncidentFileCount(
            string directoryPath,
            int expectedCount,
            TimeSpan timeout)
        {
            var stopwatch =
                Stopwatch.StartNew();

            while (stopwatch.Elapsed < timeout)
            {
                if (Directory.Exists(
                        directoryPath))
                {
                    string[] files =
                        Directory.GetFiles(
                            directoryPath,
                            "MTS3-ASCOM-Incident-*.json",
                            SearchOption.TopDirectoryOnly);

                    if (files.Length == expectedCount)
                    {
                        return;
                    }

                    Assert.True(
                        files.Length <= expectedCount,
                        "More Incident files were created than expected.");
                }

                Thread.Sleep(
                    20);
            }

            throw new TimeoutException(
                "Timed out waiting for persisted Incident files.");
        }

        private static object AddIncident(
            Type historyType,
            object history,
            DateTime capturedUtc)
        {
            MethodInfo addIncident =
                RequireMethod(
                    historyType,
                    "AddIncident");

            object? incident =
                addIncident.Invoke(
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

        private static object CreateRecord(
            Type eventRecordType,
            DateTime capturedUtc,
            string category,
            string code,
            string? detail)
        {
            return RequireConstructor(
                    eventRecordType,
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

        private static string WaitForSingleIncidentFile(
            string directoryPath,
            TimeSpan timeout)
        {
            var stopwatch =
                Stopwatch.StartNew();

            while (stopwatch.Elapsed < timeout)
            {
                if (Directory.Exists(
                        directoryPath))
                {
                    string[] files =
                        Directory.GetFiles(
                            directoryPath,
                            "MTS3-ASCOM-Incident-*.json",
                            SearchOption.TopDirectoryOnly);

                    if (files.Length == 1)
                    {
                        return files[0];
                    }

                    Assert.True(
                        files.Length <= 1,
                        "IP-RED-5B2: one Incident must not create multiple persisted files.");
                }

                Thread.Sleep(
                    20);
            }

            throw new TimeoutException(
                "Timed out waiting for the initial Incident file.");
        }

        private static void WaitForIncidentAfterCount(
            string filePath,
            int expectedCount,
            TimeSpan timeout)
        {
            var stopwatch =
                Stopwatch.StartNew();

            while (stopwatch.Elapsed < timeout)
            {
                try
                {
                    RapUpSnapshotResponseWireMessage response =
                        RapUpWireCodec.DeserializeSnapshotResponse(
                            File.ReadAllBytes(
                                filePath));

                    RapUpIncidentWireRecord incident =
                        Assert.Single(
                            response.Incidents!);

                    int actualCount =
                        incident.AfterIncident?.Length ??
                        0;

                    if (actualCount == expectedCount)
                    {
                        return;
                    }
                }
                catch (IOException)
                {
                    // The worker may be replacing the file at this instant.
                }

                Thread.Sleep(
                    20);
            }

            throw new TimeoutException(
                "Timed out waiting for finalized Incident After-context.");
        }

        private static void AssertIncidentAfterCount(
            string filePath,
            int expectedCount)
        {
            RapUpSnapshotResponseWireMessage response =
                RapUpWireCodec.DeserializeSnapshotResponse(
                    File.ReadAllBytes(
                        filePath));

            RapUpIncidentWireRecord incident =
                Assert.Single(
                    response.Incidents!);

            Assert.Equal(
                expectedCount,
                incident.AfterIncident?.Length ??
                0);
        }

        private static string CreateTemporaryDirectoryPath()
        {
            return Path.Combine(
                Path.GetTempPath(),
                "MTS3-ASCOM-IP-RED-5B2-" +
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
                parameterTypes.Length == 0
                    ? type.GetMethod(
                        name,
                        InstanceMemberFlags)
                    : type.GetMethod(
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