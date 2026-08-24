using System;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using MTS3.Core.FramingProtocol;
using Xunit;
using Xunit.Sdk;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class FramingLocalServerCompositionTests
    {
        private const string ServerTypeName =
            "ASCOM.LocalServer.Server";

        private const string BridgeTypeName =
            "ASCOM.LocalServer.FramingControl.FramingControlBridge";

        private const string HardwareTypeName =
            "ASCOM.MtsMTS3Telescope.Telescope.TelescopeHardware";

        private static readonly BindingFlags StaticMemberFlags =
            BindingFlags.Static |
            BindingFlags.Public |
            BindingFlags.NonPublic;

        private static readonly BindingFlags InstanceMemberFlags =
            BindingFlags.Instance |
            BindingFlags.Public |
            BindingFlags.NonPublic;

        [Fact]
        public void CreateFramingControlBridge_ForwardsProgressRequestWithCurrentSessionAndHardwareCallbacks()
        {
            DriverReflection.Load();

            Type serverType =
                RequireLoadedType(
                    ServerTypeName);

            Type hardwareType =
                RequireLoadedType(
                    HardwareTypeName);

            MethodInfo? factory =
                serverType.GetMethod(
                    "CreateFramingControlBridge",
                    StaticMemberFlags,
                    null,
                    new[]
                    {
                        typeof(Action)
                    },
                    null);

            if (factory == null)
            {
                throw new XunitException(
                    "Required side-effect-free production composition method " +
                    "'ASCOM.LocalServer.Server.CreateFramingControlBridge(Action)' " +
                    "was not found.");
            }

            Action requestStopProgress =
                () => { };

            object? bridgeObject;

            try
            {
                bridgeObject =
                    factory.Invoke(
                        null,
                        new object?[]
                        {
                            requestStopProgress
                        });
            }
            catch (TargetInvocationException ex)
                when (ex.InnerException != null)
            {
                ExceptionDispatchInfo
                    .Capture(ex.InnerException)
                    .Throw();

                throw;
            }

            Assert.NotNull(
                bridgeObject);

            Assert.Equal(
                BridgeTypeName,
                bridgeObject.GetType().FullName);

            IDisposable bridge =
                Assert.IsAssignableFrom<IDisposable>(
                    bridgeObject);

            try
            {
                object transport =
                    ReadRequiredField<object>(
                        bridgeObject,
                        "transport");

                string actualPipeName =
                    ReadRequiredField<string>(
                        transport,
                        "pipeName");

                string expectedPipeName =
                    FramingWireProtocol.CreateFramingPipeName(
                        Process.GetCurrentProcess().SessionId);

                Assert.Equal(
                    expectedPipeName,
                    actualPipeName);

                Delegate startFraming =
                    ReadRequiredField<Delegate>(
                        bridgeObject,
                        "startFraming");

                Assert.Equal(
                    "TryStartFraming",
                    startFraming.Method.Name);

                Assert.Equal(
                    hardwareType,
                    startFraming.Method.DeclaringType);

                Assert.Null(
                    startFraming.Target);

                Delegate stopFraming =
                    ReadRequiredField<Delegate>(
                        bridgeObject,
                        "stopFraming");

                Assert.Equal(
                    "StopFraming",
                    stopFraming.Method.Name);

                Assert.Equal(
                    hardwareType,
                    stopFraming.Method.DeclaringType);

                Assert.Null(
                    stopFraming.Target);

                Delegate actualRequestStopProgress =
                    ReadRequiredField<Delegate>(
                        bridgeObject,
                        "requestStopProgress");

                Assert.Same(
                    requestStopProgress,
                    actualRequestStopProgress);
            }
            finally
            {
                // The production factory being tested must only construct.
                // It must not Start() the Named Pipe. Disposing an Idle,
                // unstarted bridge is therefore side-effect-free for hardware.
                bridge.Dispose();
            }
        }
        private static T ReadRequiredField<T>(
            object instance,
            string fieldName)
        {
            FieldInfo? field =
                instance
                    .GetType()
                    .GetField(
                        fieldName,
                        InstanceMemberFlags);

            if (field == null)
            {
                throw new XunitException(
                    $"Required field '{instance.GetType().FullName}.{fieldName}' " +
                    "was not found.");
            }

            object? value =
                field.GetValue(
                    instance);

            if (value == null)
            {
                throw new XunitException(
                    $"Required field '{instance.GetType().FullName}.{fieldName}' " +
                    "was unexpectedly null.");
            }

            return
                Assert.IsAssignableFrom<T>(
                    value);
        }

        private static Type RequireLoadedType(
            string fullName)
        {
            Type? type =
                AppDomain
                    .CurrentDomain
                    .GetAssemblies()
                    .Select(
                        assembly =>
                            assembly.GetType(
                                fullName,
                                false))
                    .FirstOrDefault(
                        candidate =>
                            candidate != null);

            if (type == null)
            {
                throw new XunitException(
                    $"Required type '{fullName}' was not loaded.");
            }

            return type;
        }
    }
}
