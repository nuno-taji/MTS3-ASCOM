using System;
using System.IO;
using System.Reflection;
using System.Threading;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using MTS3.Core.RapUpProtocol;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class IncidentPersistenceQueueContractTests
    {
        private const BindingFlags InstanceMemberFlags =
            BindingFlags.Instance |
            BindingFlags.Public |
            BindingFlags.NonPublic;

        [Fact]
        public void TryEnqueue_BeforeStart_IsBoundedAndDoesNotWrite()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            Type eventRecordType =
                RequireType(
                    reflection,
                    "ASCOM.LocalServer.Support.SupportEventRecord");

            Type eventHistoryType =
                RequireType(
                    reflection,
                    "ASCOM.LocalServer.Support.SupportEventHistory");

            Type writerType =
                RequireType(
                    reflection,
                    "ASCOM.LocalServer.Support.SupportIncidentFileWriter");

            Type? queueType =
                reflection.DriverAssembly.GetType(
                    "ASCOM.LocalServer.Support.SupportIncidentPersistenceQueue",
                    false);

            Assert.True(
                queueType != null,
                "IP-RED-3: SupportIncidentPersistenceQueue must exist.");

            string directoryPath =
                Path.Combine(
                    Path.GetTempPath(),
                    "MTS3-ASCOM-IP-RED-3-" +
                    Guid.NewGuid().ToString("N"));

            object history =
                CreateHistory(
                    eventHistoryType);

            object writer =
                CreateWriter(
                    writerType,
                    directoryPath);

            object incident =
                AddIncident(
                    eventHistoryType,
                    history,
                    new DateTime(
                        2026,
                        8,
                        19,
                        12,
                        30,
                        0,
                        DateTimeKind.Utc));

            object queue =
                CreateQueue(
                    queueType!,
                    eventHistoryType,
                    writerType,
                    history,
                    writer,
                    1);

            try
            {
                MethodInfo tryEnqueue =
                    RequireMethod(
                        queueType!,
                        "TryEnqueue",
                        eventRecordType);

                bool first =
                    Assert.IsType<bool>(
                        tryEnqueue.Invoke(
                            queue,
                            new[]
                            {
                                incident
                            }));

                bool second =
                    Assert.IsType<bool>(
                        tryEnqueue.Invoke(
                            queue,
                            new[]
                            {
                                incident
                            }));

                Assert.True(
                    first);

                Assert.False(
                    second);

                Assert.False(
                    Directory.Exists(
                        directoryPath));
            }
            finally
            {
                Dispose(
                    queue);

                if (Directory.Exists(
                    directoryPath))
                {
                    Directory.Delete(
                        directoryPath,
                        true);
                }
            }
        }

        [Fact]
        public void Start_PersistsQueuedIncidentOnWorker()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            Type eventRecordType =
                RequireType(
                    reflection,
                    "ASCOM.LocalServer.Support.SupportEventRecord");

            Type eventHistoryType =
                RequireType(
                    reflection,
                    "ASCOM.LocalServer.Support.SupportEventHistory");

            Type writerType =
                RequireType(
                    reflection,
                    "ASCOM.LocalServer.Support.SupportIncidentFileWriter");

            Type? queueType =
                reflection.DriverAssembly.GetType(
                    "ASCOM.LocalServer.Support.SupportIncidentPersistenceQueue",
                    false);

            Assert.True(
                queueType != null,
                "IP-RED-3: SupportIncidentPersistenceQueue must exist.");

            string directoryPath =
                Path.Combine(
                    Path.GetTempPath(),
                    "MTS3-ASCOM-IP-RED-3-" +
                    Guid.NewGuid().ToString("N"));

            DateTime incidentTime =
                new DateTime(
                    2026,
                    8,
                    19,
                    12,
                    31,
                    0,
                    DateTimeKind.Utc);

            object history =
                CreateHistory(
                    eventHistoryType);

            object writer =
                CreateWriter(
                    writerType,
                    directoryPath);

            object incident =
                AddIncident(
                    eventHistoryType,
                    history,
                    incidentTime);

            object queue =
                CreateQueue(
                    queueType!,
                    eventHistoryType,
                    writerType,
                    history,
                    writer,
                    2);

            try
            {
                MethodInfo tryEnqueue =
                    RequireMethod(
                        queueType!,
                        "TryEnqueue",
                        eventRecordType);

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

                Assert.False(
                    Directory.Exists(
                        directoryPath));

                RequireMethod(
                        queueType!,
                        "Start")
                    .Invoke(
                        queue,
                        null);

                string[] files =
                    WaitForSingleJsonFile(
                        directoryPath);

                string filePath =
                    Assert.Single(
                        files);

                RapUpSnapshotResponseWireMessage response =
                    RapUpWireCodec.DeserializeSnapshotResponse(
                        File.ReadAllBytes(
                            filePath));

                RapUpIncidentWireRecord persisted =
                    Assert.Single(
                        response.Incidents!);

                Assert.Equal(
                    "GotoStartFailedOrUncertain",
                    persisted.IssueCode);

                Assert.Equal(
                    "SafetyStopCommandSent",
                    persisted.Detail);

                Assert.Equal(
                    incidentTime.ToString("O"),
                    persisted.CapturedUtc);
            }
            finally
            {
                Dispose(
                    queue);

                if (Directory.Exists(
                    directoryPath))
                {
                    Directory.Delete(
                        directoryPath,
                        true);
                }
            }
        }

        private static object CreateHistory(
            Type eventHistoryType)
        {
            return RequireConstructor(
                    eventHistoryType,
                    typeof(int))
                .Invoke(
                    new object[]
                    {
                        8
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

        private static object CreateQueue(
            Type queueType,
            Type eventHistoryType,
            Type writerType,
            object history,
            object writer,
            int capacity)
        {
            return RequireConstructor(
                    queueType,
                    eventHistoryType,
                    writerType,
                    typeof(int))
                .Invoke(
                    new object[]
                    {
                        history,
                        writer,
                        capacity
                    });
        }

        private static object AddIncident(
            Type eventHistoryType,
            object history,
            DateTime capturedUtc)
        {
            object? incident =
                RequireMethod(
                        eventHistoryType,
                        "AddIncident")
                    .Invoke(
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

        private static string[] WaitForSingleJsonFile(
            string directoryPath)
        {
            DateTime deadline =
                DateTime.UtcNow.AddSeconds(5);

            while (DateTime.UtcNow < deadline)
            {
                if (Directory.Exists(
                    directoryPath))
                {
                    string[] files =
                        Directory.GetFiles(
                            directoryPath,
                            "*.json",
                            SearchOption.TopDirectoryOnly);

                    if (files.Length == 1)
                    {
                        return files;
                    }
                }

                Thread.Sleep(
                    25);
            }

            return Array.Empty<string>();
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