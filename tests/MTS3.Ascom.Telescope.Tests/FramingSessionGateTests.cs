using System;
using System.Reflection;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class FramingSessionGateTests
    {
        private const string GateTypeName =
            "ASCOM.LocalServer.FramingControl.FramingSessionGate";

        private const string SessionA =
            "01234567-89ab-cdef-0123-456789abcdef";

        private const string SessionB =
            "fedcba98-7654-3210-fedc-ba9876543210";

        [Fact]
        public void
            NewGate_IsIdleWithNoCurrentSession()
        {
            object gate =
                CreateGate();

            Assert.Equal(
                "Idle",
                GetStateName(gate));

            Assert.Null(
                GetCurrentSessionId(gate));
        }

        [Fact]
        public void
            TryActivate_FromIdle_ActivatesExactSession()
        {
            object gate =
                CreateGate();

            Assert.True(
                InvokeBool(
                    gate,
                    "TryActivate",
                    SessionA));

            Assert.Equal(
                "Active",
                GetStateName(gate));

            Assert.Equal(
                SessionA,
                GetCurrentSessionId(gate));
        }

        [Theory]
        [InlineData(SessionA)]
        [InlineData(SessionB)]
        public void
            TryActivate_WhileActive_IsRejectedAndPreservesCurrentSession(
                string requestedSessionId)
        {
            object gate =
                CreateActiveGate(
                    SessionA);

            Assert.False(
                InvokeBool(
                    gate,
                    "TryActivate",
                    requestedSessionId));

            Assert.Equal(
                "Active",
                GetStateName(gate));

            Assert.Equal(
                SessionA,
                GetCurrentSessionId(gate));
        }

        [Fact]
        public void
            ActiveHeartbeat_AcceptsOnlyCurrentSession()
        {
            object gate =
                CreateActiveGate(
                    SessionA);

            Assert.True(
                InvokeBool(
                    gate,
                    "AcceptHeartbeat",
                    SessionA));

            Assert.False(
                InvokeBool(
                    gate,
                    "AcceptHeartbeat",
                    SessionB));

            Assert.Equal(
                "Active",
                GetStateName(gate));

            Assert.Equal(
                SessionA,
                GetCurrentSessionId(gate));
        }

        [Fact]
        public void
            BeginStopping_RejectsStaleSessionAndAcceptsCurrentSession()
        {
            object gate =
                CreateActiveGate(
                    SessionA);

            Assert.False(
                InvokeBool(
                    gate,
                    "TryBeginStopping",
                    SessionB));

            Assert.Equal(
                "Active",
                GetStateName(gate));

            Assert.Equal(
                SessionA,
                GetCurrentSessionId(gate));

            Assert.True(
                InvokeBool(
                    gate,
                    "TryBeginStopping",
                    SessionA));

            Assert.Equal(
                "Stopping",
                GetStateName(gate));

            Assert.Equal(
                SessionA,
                GetCurrentSessionId(gate));
        }

        [Fact]
        public void
            Stopping_SameSessionStopIsIdempotent()
        {
            object gate =
                CreateStoppingGate(
                    SessionA);

            Assert.True(
                InvokeBool(
                    gate,
                    "TryBeginStopping",
                    SessionA));

            Assert.Equal(
                "Stopping",
                GetStateName(gate));

            Assert.Equal(
                SessionA,
                GetCurrentSessionId(gate));
        }

        [Theory]
        [InlineData(SessionA)]
        [InlineData(SessionB)]
        public void
            Stopping_HeartbeatCannotReactivate(
                string heartbeatSessionId)
        {
            object gate =
                CreateStoppingGate(
                    SessionA);

            Assert.False(
                InvokeBool(
                    gate,
                    "AcceptHeartbeat",
                    heartbeatSessionId));

            Assert.Equal(
                "Stopping",
                GetStateName(gate));

            Assert.Equal(
                SessionA,
                GetCurrentSessionId(gate));
        }

        [Theory]
        [InlineData(SessionA)]
        [InlineData(SessionB)]
        public void
            Stopping_RejectsEveryActivate(
                string requestedSessionId)
        {
            object gate =
                CreateStoppingGate(
                    SessionA);

            Assert.False(
                InvokeBool(
                    gate,
                    "TryActivate",
                    requestedSessionId));

            Assert.Equal(
                "Stopping",
                GetStateName(gate));

            Assert.Equal(
                SessionA,
                GetCurrentSessionId(gate));
        }

        [Fact]
        public void
            CompleteStop_RejectsStaleSessionAndCurrentSessionReturnsIdle()
        {
            object gate =
                CreateStoppingGate(
                    SessionA);

            Assert.False(
                InvokeBool(
                    gate,
                    "TryCompleteStop",
                    SessionB));

            Assert.Equal(
                "Stopping",
                GetStateName(gate));

            Assert.Equal(
                SessionA,
                GetCurrentSessionId(gate));

            Assert.True(
                InvokeBool(
                    gate,
                    "TryCompleteStop",
                    SessionA));

            Assert.Equal(
                "Idle",
                GetStateName(gate));

            Assert.Null(
                GetCurrentSessionId(gate));
        }

        private static object
            CreateActiveGate(
                string sessionId)
        {
            object gate =
                CreateGate();

            Assert.True(
                InvokeBool(
                    gate,
                    "TryActivate",
                    sessionId));

            return gate;
        }

        private static object
            CreateStoppingGate(
                string sessionId)
        {
            object gate =
                CreateActiveGate(
                    sessionId);

            Assert.True(
                InvokeBool(
                    gate,
                    "TryBeginStopping",
                    sessionId));

            return gate;
        }

        private static object
            CreateGate()
        {
            Type type =
                RequireGateType();

            ConstructorInfo constructor =
                Assert.IsAssignableFrom<ConstructorInfo>(
                    type.GetConstructor(
                        BindingFlags.Instance |
                        BindingFlags.Public |
                        BindingFlags.NonPublic,
                        null,
                        Type.EmptyTypes,
                        null));

            return
                Assert.IsAssignableFrom<object>(
                    constructor.Invoke(
                        null));
        }

        private static Type
            RequireGateType()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            Type type =
                reflection.DriverAssembly.GetType(
                    GateTypeName,
                    false);

            Assert.NotNull(
                type);

            return type;
        }

        private static bool
            InvokeBool(
                object gate,
                string methodName,
                string sessionId)
        {
            MethodInfo method =
                Assert.IsAssignableFrom<MethodInfo>(
                    gate.GetType().GetMethod(
                        methodName,
                        BindingFlags.Instance |
                        BindingFlags.Public |
                        BindingFlags.NonPublic));

            object result =
                method.Invoke(
                    gate,
                    new object[]
                    {
                        sessionId
                    });

            return
                Assert.IsType<bool>(
                    result);
        }

        private static string
            GetStateName(
                object gate)
        {
            PropertyInfo property =
                Assert.IsAssignableFrom<PropertyInfo>(
                    gate.GetType().GetProperty(
                        "State",
                        BindingFlags.Instance |
                        BindingFlags.Public |
                        BindingFlags.NonPublic));

            object value =
                Assert.IsAssignableFrom<object>(
                    property.GetValue(
                        gate));

            return
                value.ToString();
        }

        private static string
            GetCurrentSessionId(
                object gate)
        {
            PropertyInfo property =
                Assert.IsAssignableFrom<PropertyInfo>(
                    gate.GetType().GetProperty(
                        "CurrentSessionId",
                        BindingFlags.Instance |
                        BindingFlags.Public |
                        BindingFlags.NonPublic));

            return
                (string)property.GetValue(
                    gate);
        }
    }
}
