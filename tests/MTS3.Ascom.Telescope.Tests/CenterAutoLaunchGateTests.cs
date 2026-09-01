using System;
using System.Reflection;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using Xunit;
using Xunit.Sdk;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class CenterAutoLaunchGateTests
    {
        private const string ServerTypeName =
            "ASCOM.LocalServer.Server";

        private const string GateMethodName =
            "TryBeginCenterAutoLaunch";

        private const string HandledFieldName =
            "centerAutoLaunchHandled";

        [Fact]
        public void
            FirstPhysicalConnectOnly_ConsumesOneAutoLaunchAttemptPerServerSession()
        {
            Type serverType =
                LoadServerType();

            MethodInfo gate =
                RequireGateMethod(
                    serverType);

            FieldInfo handled =
                RequireHandledField(
                    serverType);

            handled.SetValue(
                null,
                false);

            try
            {
                Assert.False(
                    InvokeGate(
                        gate,
                        false));

                Assert.False(
                    Assert.IsType<bool>(
                        handled.GetValue(
                            null)));

                Assert.True(
                    InvokeGate(
                        gate,
                        true));

                Assert.True(
                    Assert.IsType<bool>(
                        handled.GetValue(
                            null)));

                Assert.False(
                    InvokeGate(
                        gate,
                        true));

                Assert.False(
                    InvokeGate(
                        gate,
                        false));

                Assert.False(
                    InvokeGate(
                        gate,
                        true));
            }
            finally
            {
                handled.SetValue(
                    null,
                    false);
            }
        }

        [Fact]
        public void
            FalseConnectionNotification_DoesNotConsumeFutureAutoLaunchAttempt()
        {
            Type serverType =
                LoadServerType();

            MethodInfo gate =
                RequireGateMethod(
                    serverType);

            FieldInfo handled =
                RequireHandledField(
                    serverType);

            handled.SetValue(
                null,
                false);

            try
            {
                Assert.False(
                    InvokeGate(
                        gate,
                        false));

                Assert.False(
                    InvokeGate(
                        gate,
                        false));

                Assert.True(
                    InvokeGate(
                        gate,
                        true));
            }
            finally
            {
                handled.SetValue(
                    null,
                    false);
            }
        }

        private static Type LoadServerType()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            return
                reflection.DriverAssembly.GetType(
                    ServerTypeName,
                    true);
        }

        private static MethodInfo RequireGateMethod(
            Type serverType)
        {
            MethodInfo method =
                serverType.GetMethod(
                    GateMethodName,
                    BindingFlags.Static |
                    BindingFlags.NonPublic,
                    null,
                    new[]
                    {
                        typeof(bool)
                    },
                    null);

            if (method == null)
            {
                throw new XunitException(
                    $"'{ServerTypeName}.{GateMethodName}(bool)' " +
                    "was not found.");
            }

            Assert.Equal(
                typeof(bool),
                method.ReturnType);

            return method;
        }

        private static FieldInfo RequireHandledField(
            Type serverType)
        {
            FieldInfo field =
                serverType.GetField(
                    HandledFieldName,
                    BindingFlags.Static |
                    BindingFlags.NonPublic);

            if (field == null)
            {
                throw new XunitException(
                    $"'{ServerTypeName}.{HandledFieldName}' " +
                    "was not found.");
            }

            Assert.Equal(
                typeof(bool),
                field.FieldType);

            Assert.True(
                field.IsStatic);

            Assert.True(
                field.IsPrivate);

            return field;
        }

        private static bool InvokeGate(
            MethodInfo gate,
            bool connected)
        {
            object result =
                gate.Invoke(
                    null,
                    new object[]
                    {
                        connected
                    });

            return
                Assert.IsType<bool>(
                    result);
        }
    }
}