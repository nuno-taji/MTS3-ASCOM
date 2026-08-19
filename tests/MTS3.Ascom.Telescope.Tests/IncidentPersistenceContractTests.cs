using System;
using System.Reflection;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class IncidentPersistenceContractTests
    {
        private const BindingFlags InstanceMemberFlags =
            BindingFlags.Instance |
            BindingFlags.Public |
            BindingFlags.NonPublic;

        [Fact]
        public void AddIncident_ReturnsExactFrozenIncidentRecord()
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

            object history =
                RequireConstructor(
                        eventHistoryType,
                        typeof(int))
                    .Invoke(
                        new object[]
                        {
                            4
                        });

            object beforeRecord =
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
                                19,
                                10,
                                0,
                                0,
                                DateTimeKind.Utc),
                            "GOTO",
                            "Starting",
                            null
                        });

            RequireMethod(
                    eventHistoryType,
                    "Add")
                .Invoke(
                    history,
                    new[]
                    {
                        beforeRecord
                    });

            MethodInfo addIncident =
                RequireMethod(
                    eventHistoryType,
                    "AddIncident");

            Assert.True(
                addIncident.ReturnType == eventRecordType,
                "IP-RED-1: SupportEventHistory.AddIncident must return " +
                "the exact SupportEventRecord that it adds.");

            object? result =
                addIncident.Invoke(
                    history,
                    new object?[]
                    {
                        new DateTime(
                            2026,
                            8,
                            19,
                            10,
                            0,
                            1,
                            DateTimeKind.Utc),
                        "GotoStartFailedOrUncertain",
                        "SafetyStopCommandSent",
                        null
                    });

            Assert.NotNull(
                result);

            object incident =
                result!;

            Array snapshot =
                Assert.IsAssignableFrom<Array>(
                    RequireMethod(
                            eventHistoryType,
                            "Snapshot")
                        .Invoke(
                            history,
                            null));

            Assert.Equal(
                2,
                snapshot.Length);

            Assert.Same(
                incident,
                snapshot.GetValue(1));

            Array beforeIncident =
                Assert.IsAssignableFrom<Array>(
                    RequireProperty(
                            eventRecordType,
                            "BeforeIncident")
                        .GetValue(
                            incident));

            Assert.Single(
                beforeIncident);

            object context =
                Assert.IsAssignableFrom<object>(
                    beforeIncident.GetValue(0));

            Assert.Equal(
                "GOTO",
                RequireProperty(
                        context.GetType(),
                        "Category")
                    .GetValue(
                        context));

            Assert.Equal(
                "Starting",
                RequireProperty(
                        context.GetType(),
                        "Code")
                    .GetValue(
                        context));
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
            string name)
        {
            MethodInfo? method =
                type.GetMethod(
                    name,
                    InstanceMemberFlags);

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
    }
}