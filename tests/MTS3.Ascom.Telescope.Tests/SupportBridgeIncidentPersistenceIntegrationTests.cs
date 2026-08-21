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
    public sealed class SupportBridgeIncidentPersistenceIntegrationTests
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
        public void IncidentAndFollowingEvents_AreFinalizedByBridgeDispose()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            Type bridgeType =
                RequireType(
                    reflection,
                    "ASCOM.LocalServer.Support.SupportBridge");

            Type historyType =
                RequireType(
                    reflection,
                    "ASCOM.LocalServer.Support.SupportEventHistory");

            Type writerType =
                RequireType(
                    reflection,
                    "ASCOM.LocalServer.Support.SupportIncidentFileWriter");

            Type queueType =
                RequireType(
                    reflection,
                    "ASCOM.LocalServer.Support.SupportIncidentPersistenceQueue");

            Type diagnosticEventsType =
                RequireType(
                    reflection,
                    "ASCOM.LocalServer.Support.HardwareSupportDiagnosticEvents");

            string directoryPath =
                CreateTemporaryDirectoryPath();

            object? bridge = null;
            object? queue = null;

            try
            {
                bridge =
                    RequireConstructor(
                            bridgeType,
                            typeof(string))
                        .Invoke(
                            new object[]
                            {
                                "MTS3-ASCOM-IP-RED-6A-" +
                                Guid.NewGuid().ToString("N")
                            });

                FieldInfo persistenceField =
                    bridgeType.GetField(
                        "incidentPersistenceQueue",
                        InstanceMemberFlags);

                Assert.True(
                    persistenceField != null,
                    "IP-RED-6A: SupportBridge must own the durable Incident persistence queue.");

                object history =
                    RequireField(
                            bridgeType,
                            "eventHistory")
                        .GetValue(
                            bridge);

                Assert.NotNull(
                    history);

                Assert.True(
                    historyType.IsInstanceOfType(
                        history));

                object writer =
                    RequireConstructor(
                            writerType,
                            typeof(string))
                        .Invoke(
                            new object[]
                            {
                                directoryPath
                            });

                queue =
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

                RequireMethod(
                        queueType,
                        "Start")
                    .Invoke(
                        queue,
                        null);

                persistenceField.SetValue(
                    bridge,
                    queue);

                MethodInfo raiseIncident =
                    RequireStaticMethod(
                        diagnosticEventsType,
                        "RaiseIncidentOccurred",
                        typeof(string),
                        typeof(string));

                MethodInfo raiseGoto =
                    RequireStaticMethod(
                        diagnosticEventsType,
                        "RaiseGotoStateChanged",
                        typeof(string));

                raiseIncident.Invoke(
                    null,
                    new object[]
                    {
                        "GotoStartFailedOrUncertain",
                        "SafetyStopCommandSent"
                    });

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
                    raiseGoto.Invoke(
                        null,
                        new object[]
                        {
                            "Bridge-After-" + index
                        });
                }

                Dispose(
                    bridge);

                bridge =
                    null;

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

                RapUpIncidentWireRecord incident =
                    Assert.Single(
                        response.Incidents!);

                RapUpEventContextWireRecord[] afterIncident =
                    Assert.IsType<RapUpEventContextWireRecord[]>(
                        incident.AfterIncident);

                Assert.Equal(
                    3,
                    afterIncident.Length);

                for (int index = 0;
                     index < 3;
                     index++)
                {
                    Assert.Equal(
                        "GOTO",
                        afterIncident[index].Category);

                    Assert.Equal(
                        "Bridge-After-" + index,
                        afterIncident[index].Code);
                }
            }
            finally
            {
                if (bridge != null)
                {
                    Dispose(
                        bridge);
                }

                if (queue != null)
                {
                    Dispose(
                        queue);
                }

                DeleteDirectoryIfPresent(
                    directoryPath);
            }
        }

        [Fact]
        public void DefaultBridge_StartsDefaultPersistence_WhileNamedPipeConstructorsRemainPersistenceFree()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            Type bridgeType =
                RequireType(
                    reflection,
                    "ASCOM.LocalServer.Support.SupportBridge");

            Type queueType =
                RequireType(
                    reflection,
                    "ASCOM.LocalServer.Support.SupportIncidentPersistenceQueue");

            Type writerType =
                RequireType(
                    reflection,
                    "ASCOM.LocalServer.Support.SupportIncidentFileWriter");

            FieldInfo persistenceField =
                RequireField(
                    bridgeType,
                    "incidentPersistenceQueue");

            object defaultBridge =
                RequireConstructor(
                        bridgeType)
                    .Invoke(
                        Array.Empty<object>());

            try
            {
                object? persistenceValue =
                    persistenceField.GetValue(
                        defaultBridge);

                Assert.True(
                    persistenceValue != null,
                    "IP-RED-6B: default SupportBridge must own a started durable Incident persistence queue.");

                object persistenceQueue =
                    persistenceValue!;

                Assert.True(
                    queueType.IsInstanceOfType(
                        persistenceQueue));

                bool started =
                    Assert.IsType<bool>(
                        RequireField(
                                queueType,
                                "started")
                            .GetValue(
                                persistenceQueue));

                Assert.True(
                    started,
                    "IP-RED-6B: default SupportBridge persistence queue must be started.");

                int capacity =
                    Assert.IsType<int>(
                        RequireField(
                                queueType,
                                "capacity")
                            .GetValue(
                                persistenceQueue));

                Assert.Equal(
                    8,
                    capacity);

                object? writerValue =
                    RequireField(
                            queueType,
                            "writer")
                        .GetValue(
                            persistenceQueue);

                Assert.NotNull(
                    writerValue);

                object writer =
                    writerValue!;

                string actualDirectory =
                    Assert.IsType<string>(
                        RequireField(
                                writerType,
                                "destinationDirectory")
                            .GetValue(
                                writer));

                string expectedDirectory =
                    Assert.IsType<string>(
                        RequireStaticMethod(
                                writerType,
                                "GetDefaultDestinationDirectory")
                            .Invoke(
                                null,
                                null));

                Assert.Equal(
                    expectedDirectory,
                    actualDirectory);
            }
            finally
            {
                Dispose(
                    defaultBridge);
            }

            object namedStatusBridge =
                RequireConstructor(
                        bridgeType,
                        typeof(string))
                    .Invoke(
                        new object[]
                        {
                            "MTS3-ASCOM-IP-RED-6B-Status-" +
                            Guid.NewGuid().ToString("N")
                        });

            try
            {
                Assert.Null(
                    persistenceField.GetValue(
                        namedStatusBridge));
            }
            finally
            {
                Dispose(
                    namedStatusBridge);
            }

            object namedStatusAndRapUpBridge =
                RequireConstructor(
                        bridgeType,
                        typeof(string),
                        typeof(string))
                    .Invoke(
                        new object[]
                        {
                            "MTS3-ASCOM-IP-RED-6B-Status-" +
                            Guid.NewGuid().ToString("N"),

                            "MTS3-ASCOM-IP-RED-6B-RapUp-" +
                            Guid.NewGuid().ToString("N")
                        });

            try
            {
                Assert.Null(
                    persistenceField.GetValue(
                        namedStatusAndRapUpBridge));
            }
            finally
            {
                Dispose(
                    namedStatusAndRapUpBridge);
            }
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
                        "One SupportBridge Incident must not create multiple persisted files.");
                }

                Thread.Sleep(
                    20);
            }

            throw new TimeoutException(
                "Timed out waiting for SupportBridge Incident persistence.");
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
                "MTS3-ASCOM-IP-RED-6A-" +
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
            ConstructorInfo constructor =
                type.GetConstructor(
                    InstanceMemberFlags,
                    null,
                    parameterTypes,
                    null);

            Assert.NotNull(
                constructor);

            return constructor;
        }

        private static FieldInfo RequireField(
            Type type,
            string name)
        {
            FieldInfo field =
                type.GetField(
                    name,
                    InstanceMemberFlags);

            Assert.NotNull(
                field);

            return field;
        }

        private static MethodInfo RequireMethod(
            Type type,
            string name,
            params Type[] parameterTypes)
        {
            MethodInfo method =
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

            return method;
        }

        private static MethodInfo RequireStaticMethod(
            Type type,
            string name,
            params Type[] parameterTypes)
        {
            MethodInfo method =
                type.GetMethod(
                    name,
                    StaticMemberFlags,
                    null,
                    parameterTypes,
                    null);

            Assert.NotNull(
                method);

            return method;
        }
    }
}