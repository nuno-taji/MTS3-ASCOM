using System;
using System.Linq;
using System.Reflection;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class IncidentAfterContextContractTests
    {
        private const BindingFlags InstanceMemberFlags =
            BindingFlags.Instance |
            BindingFlags.Public |
            BindingFlags.NonPublic;

        [Fact]
        public void Constructor_RetainsExactIncidentIdentity()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            Type eventRecordType =
                RequireType(
                    reflection,
                    "ASCOM.LocalServer.Support.SupportEventRecord");

            Type? afterContextType =
                reflection.DriverAssembly.GetType(
                    "ASCOM.LocalServer.Support.SupportIncidentAfterContext",
                    false);

            Assert.True(
                afterContextType != null,
                "IP-RED-5A: SupportIncidentAfterContext must exist.");

            object incident =
                CreateRecord(
                    eventRecordType,
                    new DateTime(
                        2026,
                        8,
                        21,
                        9,
                        0,
                        0,
                        DateTimeKind.Utc),
                    "Incident",
                    "GotoStartFailedOrUncertain",
                    "SafetyStopCommandSent");

            object tracker =
                RequireConstructor(
                        afterContextType!,
                        eventRecordType)
                    .Invoke(
                        new[]
                        {
                            incident
                        });

            PropertyInfo incidentProperty =
                RequireProperty(
                    afterContextType!,
                    "Incident");

            object? actual =
                incidentProperty.GetValue(
                    tracker);

            Assert.Same(
                incident,
                actual);
        }

        [Fact]
        public void TryAdd_AcceptsExactlyEightEventsInOrder()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            Type eventRecordType =
                RequireType(
                    reflection,
                    "ASCOM.LocalServer.Support.SupportEventRecord");

            Type eventContextType =
                RequireType(
                    reflection,
                    "ASCOM.LocalServer.Support.SupportEventContext");

            Type? afterContextType =
                reflection.DriverAssembly.GetType(
                    "ASCOM.LocalServer.Support.SupportIncidentAfterContext",
                    false);

            Assert.True(
                afterContextType != null,
                "IP-RED-5A: SupportIncidentAfterContext must exist.");

            object incident =
                CreateRecord(
                    eventRecordType,
                    new DateTime(
                        2026,
                        8,
                        21,
                        10,
                        0,
                        0,
                        DateTimeKind.Utc),
                    "Incident",
                    "MoveAxisStartFailedOrUncertain",
                    "SafetyStopCommandSent");

            object tracker =
                RequireConstructor(
                        afterContextType!,
                        eventRecordType)
                    .Invoke(
                        new[]
                        {
                            incident
                        });

            MethodInfo tryAdd =
                RequireMethod(
                    afterContextType!,
                    "TryAdd",
                    eventRecordType);

            MethodInfo snapshot =
                RequireMethod(
                    afterContextType!,
                    "Snapshot");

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
                            10,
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
                        tryAdd.Invoke(
                            tracker,
                            new[]
                            {
                                record
                            }));

                Assert.True(
                    accepted,
                    "IP-RED-5A: the first eight After-context events must be accepted.");
            }

            object ninth =
                CreateRecord(
                    eventRecordType,
                    new DateTime(
                        2026,
                        8,
                        21,
                        10,
                        0,
                        9,
                        DateTimeKind.Utc),
                    "Connection",
                    "After-8",
                    "must-not-be-retained");

            bool ninthAccepted =
                Assert.IsType<bool>(
                    tryAdd.Invoke(
                        tracker,
                        new[]
                        {
                            ninth
                        }));

            Assert.False(
                ninthAccepted);

            Array contexts =
                Assert.IsAssignableFrom<Array>(
                    snapshot.Invoke(
                        tracker,
                        null));

            Assert.Equal(
                8,
                contexts.Length);

            for (int index = 0;
                 index < 8;
                 index++)
            {
                object context =
                    contexts.GetValue(index) ??
                    throw new InvalidOperationException(
                        "After-context contained null.");

                Assert.True(
                    eventContextType.IsInstanceOfType(
                        context));

                Assert.Equal(
                    "GOTO",
                    ReadProperty<string>(
                        context,
                        "Category"));

                Assert.Equal(
                    "After-" + index,
                    ReadProperty<string>(
                        context,
                        "Code"));

                Assert.Equal(
                    new DateTime(
                        2026,
                        8,
                        21,
                        10,
                        0,
                        index + 1,
                        DateTimeKind.Utc),
                    ReadProperty<DateTime>(
                        context,
                        "CapturedUtc"));
            }
        }

        [Fact]
        public void Snapshot_ReturnsIndependentCopy()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            Type eventRecordType =
                RequireType(
                    reflection,
                    "ASCOM.LocalServer.Support.SupportEventRecord");

            Type? afterContextType =
                reflection.DriverAssembly.GetType(
                    "ASCOM.LocalServer.Support.SupportIncidentAfterContext",
                    false);

            Assert.True(
                afterContextType != null,
                "IP-RED-5A: SupportIncidentAfterContext must exist.");

            object incident =
                CreateRecord(
                    eventRecordType,
                    new DateTime(
                        2026,
                        8,
                        21,
                        11,
                        0,
                        0,
                        DateTimeKind.Utc),
                    "Incident",
                    "GotoStartFailedOrUncertain",
                    "SafetyStopCommandFailed");

            object tracker =
                RequireConstructor(
                        afterContextType!,
                        eventRecordType)
                    .Invoke(
                        new[]
                        {
                            incident
                        });

            MethodInfo tryAdd =
                RequireMethod(
                    afterContextType!,
                    "TryAdd",
                    eventRecordType);

            MethodInfo snapshot =
                RequireMethod(
                    afterContextType!,
                    "Snapshot");

            object afterRecord =
                CreateRecord(
                    eventRecordType,
                    new DateTime(
                        2026,
                        8,
                        21,
                        11,
                        0,
                        1,
                        DateTimeKind.Utc),
                    "MoveAxis",
                    "Stopping",
                    null);

            Assert.True(
                Assert.IsType<bool>(
                    tryAdd.Invoke(
                        tracker,
                        new[]
                        {
                            afterRecord
                        })));

            Array first =
                Assert.IsAssignableFrom<Array>(
                    snapshot.Invoke(
                        tracker,
                        null));

            Array second =
                Assert.IsAssignableFrom<Array>(
                    snapshot.Invoke(
                        tracker,
                        null));

            Assert.NotSame(
                first,
                second);

            Assert.Single(
                first.Cast<object>());

            Assert.Single(
                second.Cast<object>());

            first.SetValue(
                null,
                0);

            object remaining =
                second.GetValue(0) ??
                throw new InvalidOperationException(
                    "Independent snapshot was unexpectedly modified.");

            Assert.Equal(
                "Stopping",
                ReadProperty<string>(
                    remaining,
                    "Code"));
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
            string propertyName)
        {
            PropertyInfo? property =
                instance.GetType().GetProperty(
                    propertyName,
                    InstanceMemberFlags);

            Assert.NotNull(
                property);

            return Assert.IsType<T>(
                property!.GetValue(
                    instance));
        }
    }
}