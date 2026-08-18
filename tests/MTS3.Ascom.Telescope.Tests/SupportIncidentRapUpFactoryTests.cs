using System;
using System.Linq;
using System.Reflection;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class SupportIncidentRapUpFactoryTests
    {
        private const BindingFlags InstanceMemberFlags =
            BindingFlags.Instance |
            BindingFlags.Public |
            BindingFlags.NonPublic;

        private const BindingFlags StaticMemberFlags =
            BindingFlags.Static |
            BindingFlags.Public |
            BindingFlags.NonPublic;

        private static readonly Type EventRecordType =
            RequireType(
                "ASCOM.LocalServer.Support.SupportEventRecord");

        private static readonly Type EventHistoryType =
            RequireType(
                "ASCOM.LocalServer.Support.SupportEventHistory");

        private static readonly Type RapUpType =
            RequireType(
                "ASCOM.LocalServer.Support.SupportIncidentRapUp");

        private static readonly Type RapUpFactoryType =
            RequireType(
                "ASCOM.LocalServer.Support.SupportIncidentRapUpFactory");

        [Fact]
        public void Create_PreservesIncidentFactsAndDerivesFollowingEvents()
        {
            object history = CreateHistory(5);

            Add(
                history,
                CreateRecord(
                    1,
                    "Connection",
                    "Connected"));

            AddIncident(
                history,
                2,
                "GotoStartFailedOrUncertain",
                "SafetyStopCommandSent");

            object incident =
                Snapshot(history)
                    .Cast<object>()
                    .Single(record =>
                        ReadProperty<string>(
                            record,
                            "Category") == "Incident");

            Add(
                history,
                CreateRecord(
                    3,
                    "GOTO",
                    "Stopping"));

            Add(
                history,
                CreateRecord(
                    4,
                    "GOTO",
                    "Idle"));

            object rapUp =
                CreateRapUp(
                    history,
                    incident);

            Assert.Equal(
                ReadProperty<DateTime>(
                    incident,
                    "CapturedUtc"),
                ReadProperty<DateTime>(
                    rapUp,
                    "CapturedUtc"));

            Assert.Equal(
                "GotoStartFailedOrUncertain",
                ReadProperty<string>(
                    rapUp,
                    "IssueCode"));

            Assert.Equal(
                "SafetyStopCommandSent",
                ReadProperty<string>(
                    rapUp,
                    "Detail"));

            Array beforeIncident =
                Assert.IsAssignableFrom<Array>(
                    ReadPropertyValue(
                        rapUp,
                        "BeforeIncident"));

            Assert.Single(beforeIncident);

            Assert.Equal(
                "Connected",
                ReadProperty<string>(
                    beforeIncident.GetValue(0)!,
                    "Code"));

            Array afterIncident =
                Assert.IsAssignableFrom<Array>(
                    ReadPropertyValue(
                        rapUp,
                        "AfterIncident"));

            Assert.Collection(
                afterIncident.Cast<object>(),
                record =>
                    Assert.Equal(
                        "Stopping",
                        ReadProperty<string>(
                            record,
                            "Code")),
                record =>
                    Assert.Equal(
                        "Idle",
                        ReadProperty<string>(
                            record,
                            "Code")));
        }

        [Fact]
        public void Create_LatestIncident_ReturnsEmptyAfterIncident()
        {
            object history = CreateHistory(3);

            AddIncident(
                history,
                1,
                "MoveAxisStartFailedOrUncertain",
                "SafetyStopCommandSent");

            object incident =
                Snapshot(history).GetValue(0)!;

            object rapUp =
                CreateRapUp(
                    history,
                    incident);

            Assert.Empty(
                Assert.IsAssignableFrom<Array>(
                    ReadPropertyValue(
                        rapUp,
                        "AfterIncident")));
        }

        [Fact]
        public void Create_OverwrittenIncident_ReturnsNullAfterIncident()
        {
            object history = CreateHistory(2);

            AddIncident(
                history,
                1,
                "GotoStartFailedOrUncertain",
                "SafetyStopCommandFailed");

            object incident =
                Snapshot(history).GetValue(0)!;

            Add(
                history,
                CreateRecord(
                    2,
                    "GOTO",
                    "Stopping"));

            Add(
                history,
                CreateRecord(
                    3,
                    "GOTO",
                    "Idle"));

            object rapUp =
                CreateRapUp(
                    history,
                    incident);

            Assert.Null(
                ReadPropertyValue(
                    rapUp,
                    "AfterIncident"));
        }

        [Fact]
        public void Create_NullHistory_Throws()
        {
            object incident =
                CreateRecord(
                    1,
                    "Incident",
                    "GotoStartFailedOrUncertain");

            TargetInvocationException exception =
                Assert.Throws<TargetInvocationException>(
                    () => InvokeCreate(
                        null,
                        incident));

            Assert.IsType<ArgumentNullException>(
                exception.InnerException);
        }

        [Fact]
        public void Create_NullIncident_Throws()
        {
            object history = CreateHistory(2);

            TargetInvocationException exception =
                Assert.Throws<TargetInvocationException>(
                    () => InvokeCreate(
                        history,
                        null));

            Assert.IsType<ArgumentNullException>(
                exception.InnerException);
        }

        [Fact]
        public void Create_NonIncidentRecord_Throws()
        {
            object history = CreateHistory(2);

            object record =
                CreateRecord(
                    1,
                    "GOTO",
                    "Idle");

            Add(
                history,
                record);

            TargetInvocationException exception =
                Assert.Throws<TargetInvocationException>(
                    () => InvokeCreate(
                        history,
                        record));

            Assert.IsType<ArgumentException>(
                exception.InnerException);
        }

        private static object CreateHistory(
            int capacity)
        {
            return RequireConstructor(
                    EventHistoryType,
                    typeof(int))
                .Invoke(
                    new object[]
                    {
                        capacity
                    }) ??
                throw new InvalidOperationException(
                    "SupportEventHistory construction returned null.");
        }

        private static object CreateRecord(
            int marker,
            string category,
            string code)
        {
            return RequireConstructor(
                    EventRecordType,
                    typeof(DateTime),
                    typeof(string),
                    typeof(string),
                    typeof(string))
                .Invoke(
                    new object?[]
                    {
                        CreateTimestamp(marker),
                        category,
                        code,
                        "detail-" + marker
                    }) ??
                throw new InvalidOperationException(
                    "SupportEventRecord construction returned null.");
        }

        private static void AddIncident(
            object history,
            int marker,
            string code,
            string detail)
        {
            MethodInfo method =
                RequireMethod(
                    EventHistoryType,
                    "AddIncident");

            method.Invoke(
                history,
                new object?[]
                {
                    CreateTimestamp(marker),
                    code,
                    detail,
                    null
                });
        }

        private static void Add(
            object history,
            object record)
        {
            RequireMethod(
                    EventHistoryType,
                    "Add")
                .Invoke(
                    history,
                    new[]
                    {
                        record
                    });
        }

        private static Array Snapshot(
            object history)
        {
            return Assert.IsAssignableFrom<Array>(
                RequireMethod(
                        EventHistoryType,
                        "Snapshot")
                    .Invoke(
                        history,
                        null));
        }

        private static object CreateRapUp(
            object history,
            object incident)
        {
            return InvokeCreate(
                       history,
                       incident) ??
                   throw new InvalidOperationException(
                       "Rap-up factory returned null.");
        }

        private static object? InvokeCreate(
            object? history,
            object? incident)
        {
            MethodInfo method =
                RapUpFactoryType.GetMethod(
                    "Create",
                    StaticMemberFlags) ??
                throw new InvalidOperationException(
                    "Rap-up factory Create method was not found.");

            object? result =
                method.Invoke(
                    null,
                    new[]
                    {
                        history,
                        incident
                    });

            if (result != null &&
                !RapUpType.IsInstanceOfType(result))
            {
                throw new InvalidOperationException(
                    "Rap-up factory returned an unexpected type.");
            }

            return result;
        }

        private static DateTime CreateTimestamp(
            int marker)
        {
            return new DateTime(
                    2026,
                    1,
                    1,
                    0,
                    0,
                    0,
                    DateTimeKind.Utc)
                .AddSeconds(marker);
        }

        private static object? ReadPropertyValue(
            object instance,
            string propertyName)
        {
            PropertyInfo property =
                instance.GetType().GetProperty(
                    propertyName,
                    InstanceMemberFlags) ??
                throw new InvalidOperationException(
                    $"Property {propertyName} was not found.");

            return property.GetValue(instance);
        }

        private static T ReadProperty<T>(
            object instance,
            string propertyName)
        {
            return Assert.IsType<T>(
                ReadPropertyValue(
                    instance,
                    propertyName));
        }

        private static Type RequireType(
            string fullName)
        {
            Type? type =
                DriverReflection
                    .Load()
                    .DriverAssembly
                    .GetType(
                        fullName,
                        false);

            Assert.NotNull(type);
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

            Assert.NotNull(constructor);
            return constructor!;
        }

        private static MethodInfo RequireMethod(
            Type type,
            string methodName)
        {
            MethodInfo? method =
                type.GetMethod(
                    methodName,
                    InstanceMemberFlags);

            Assert.NotNull(method);
            return method!;
        }
    }
}