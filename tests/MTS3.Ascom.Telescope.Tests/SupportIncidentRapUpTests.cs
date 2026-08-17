using System;
using System.Linq;
using System.Reflection;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class SupportIncidentRapUpTests
    {

        private static readonly Type EventContextType =
            RequireType(
                "ASCOM.LocalServer.Support.SupportEventContext");

        private static readonly Type RapUpType =
            RequireType(
                "ASCOM.LocalServer.Support.SupportIncidentRapUp");

        [Fact]
        public void Constructor_PreservesIncidentFacts()
        {
            DateTime capturedUtc =
                new DateTime(
                    2026,
                    1,
                    1,
                    0,
                    0,
                    1,
                    DateTimeKind.Utc);

            object rapUp =
                CreateRapUp(
                    capturedUtc,
                    "GotoStartFailedOrUncertain",
                    "SafetyStopCommandSent",
                    null,
                    Array.CreateInstance(EventContextType, 0),
                    Array.CreateInstance(EventContextType, 0));

            Assert.Equal(
                capturedUtc,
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

            Assert.Null(
                ReadPropertyValue(
                    rapUp,
                    "StatusAtIncident"));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Constructor_RejectsInvalidIssueCode(
            string? issueCode)
        {
            TargetInvocationException exception =
                Assert.Throws<TargetInvocationException>(
                    () => CreateRapUp(
                        DateTime.UtcNow,
                        issueCode,
                        "SafetyStopCommandSent",
                        null,
                        Array.CreateInstance(EventContextType, 0),
                        Array.CreateInstance(EventContextType, 0)));

            Assert.IsType<ArgumentException>(
                exception.InnerException);
        }

        [Fact]
        public void BeforeAndAfterIncident_ReturnIndependentArrays()
        {
            Array before =
                Array.CreateInstance(
                    EventContextType,
                    1);

            before.SetValue(
                CreateContext(
                    1,
                    "GOTO",
                    "Starting"),
                0);

            Array after =
                Array.CreateInstance(
                    EventContextType,
                    1);

            after.SetValue(
                CreateContext(
                    2,
                    "GOTO",
                    "Stopping"),
                0);

            object rapUp =
                CreateRapUp(
                    DateTime.UtcNow,
                    "GotoStartFailedOrUncertain",
                    "SafetyStopCommandSent",
                    null,
                    before,
                    after);

            before.SetValue(null, 0);
            after.SetValue(null, 0);

            Array firstBefore =
                Assert.IsAssignableFrom<Array>(
                    ReadPropertyValue(
                        rapUp,
                        "BeforeIncident"));

            Array firstAfter =
                Assert.IsAssignableFrom<Array>(
                    ReadPropertyValue(
                        rapUp,
                        "AfterIncident"));

            Assert.NotNull(
                firstBefore.GetValue(0));

            Assert.NotNull(
                firstAfter.GetValue(0));

            firstBefore.SetValue(null, 0);
            firstAfter.SetValue(null, 0);

            Array secondBefore =
                Assert.IsAssignableFrom<Array>(
                    ReadPropertyValue(
                        rapUp,
                        "BeforeIncident"));

            Array secondAfter =
                Assert.IsAssignableFrom<Array>(
                    ReadPropertyValue(
                        rapUp,
                        "AfterIncident"));

            Assert.NotSame(
                firstBefore,
                secondBefore);

            Assert.NotSame(
                firstAfter,
                secondAfter);

            Assert.NotNull(
                secondBefore.GetValue(0));

            Assert.NotNull(
                secondAfter.GetValue(0));
        }

        [Fact]
        public void Constructor_PreservesNullAndEmptyContextSemantics()
        {
            object unavailable =
                CreateRapUp(
                    DateTime.UtcNow,
                    "MoveAxisStartFailedOrUncertain",
                    "SafetyStopCommandFailed",
                    null,
                    null,
                    null);

            Assert.Null(
                ReadPropertyValue(
                    unavailable,
                    "BeforeIncident"));

            Assert.Null(
                ReadPropertyValue(
                    unavailable,
                    "AfterIncident"));

            object empty =
                CreateRapUp(
                    DateTime.UtcNow,
                    "MoveAxisStartFailedOrUncertain",
                    "SafetyStopCommandSent",
                    null,
                    Array.CreateInstance(EventContextType, 0),
                    Array.CreateInstance(EventContextType, 0));

            Assert.Empty(
                Assert.IsAssignableFrom<Array>(
                    ReadPropertyValue(
                        empty,
                        "BeforeIncident")));

            Assert.Empty(
                Assert.IsAssignableFrom<Array>(
                    ReadPropertyValue(
                        empty,
                        "AfterIncident")));
        }

        private static object CreateRapUp(
            DateTime capturedUtc,
            string? issueCode,
            string detail,
            object? statusAtIncident,
            Array? beforeIncident,
            Array? afterIncident)
        {
            ConstructorInfo constructor =
                RapUpType
                    .GetConstructors(
                        BindingFlags.Instance |
                        BindingFlags.NonPublic)
                    .Single();

            return constructor.Invoke(
                new object?[]
                {
                    capturedUtc,
                    issueCode,
                    detail,
                    statusAtIncident,
                    beforeIncident,
                    afterIncident
                });
        }

        private static object CreateContext(
            int marker,
            string category,
            string code)
        {
            ConstructorInfo constructor =
                EventContextType
                    .GetConstructors(
                        BindingFlags.Instance |
                        BindingFlags.NonPublic)
                    .Single();

            return constructor.Invoke(
                new object?[]
                {
                    new DateTime(
                        2026,
                        1,
                        1,
                        0,
                        0,
                        marker,
                        DateTimeKind.Utc),
                    category,
                    code,
                    "detail-" + marker
                });
        }

        private static object? ReadPropertyValue(
            object instance,
            string name)
        {
            PropertyInfo property =
                instance.GetType().GetProperty(
                    name,
                    BindingFlags.Instance |
                    BindingFlags.Public |
                    BindingFlags.NonPublic) ??
                throw new InvalidOperationException(
                    $"Property {name} was not found.");

            return property.GetValue(instance);
        }

        private static T ReadProperty<T>(
            object instance,
            string name)
        {
            return Assert.IsType<T>(
                ReadPropertyValue(
                    instance,
                    name));
        }

        private static Type RequireType(
            string fullName)
        {
            return DriverReflection
                       .Load()
                       .DriverAssembly
                       .GetType(
                           fullName,
                           throwOnError: false) ??
                   throw new InvalidOperationException(
                       $"Type {fullName} was not found.");
        }
    }
}