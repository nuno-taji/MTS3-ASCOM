using System;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using MTS3.Core.FramingProtocol;
using Xunit;
using Xunit.Sdk;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class FramingLocalServerStartIsolationTests
    {
        private const string ServerTypeName =
            "ASCOM.LocalServer.Server";

        private const string BridgeTypeName =
            "ASCOM.LocalServer.FramingControl.FramingControlBridge";

        private static readonly BindingFlags StaticMemberFlags =
            BindingFlags.Static |
            BindingFlags.Public |
            BindingFlags.NonPublic;

        private static readonly BindingFlags InstanceMemberFlags =
            BindingFlags.Instance |
            BindingFlags.Public |
            BindingFlags.NonPublic;

        [Fact]
        public void UnstartedBridge_TryStart_ReturnsTrue()
        {
            DriverReflection.Load();

            object bridge =
                CreateBridge();

            IDisposable disposable =
                Assert.IsAssignableFrom<IDisposable>(
                    bridge);

            try
            {
                bool started =
                    InvokeTryStartFramingControlBridge(
                        bridge);

                Assert.True(
                    started);
            }
            finally
            {
                disposable.Dispose();
            }
        }

        [Fact]
        public void DisposedBridge_StartFailure_IsIsolatedAndReturnsFalse()
        {
            DriverReflection.Load();

            object bridge =
                CreateBridge();

            IDisposable disposable =
                Assert.IsAssignableFrom<IDisposable>(
                    bridge);

            disposable.Dispose();

            Exception? exception =
                Record.Exception(
                    () =>
                    {
                        bool started =
                            InvokeTryStartFramingControlBridge(
                                bridge);

                        Assert.False(
                            started);
                    });

            Assert.Null(
                exception);
        }

        private static object CreateBridge()
        {
            Type bridgeType =
                RequireLoadedType(
                    BridgeTypeName);

            ConstructorInfo? constructor =
                bridgeType.GetConstructor(
                    InstanceMemberFlags,
                    null,
                    new[]
                    {
                        typeof(string),
                        typeof(Func<FramingStartWireMessage, bool>),
                        typeof(Action),
                        typeof(Action<Exception>)
                    },
                    null);

            if (constructor == null)
            {
                throw new XunitException(
                    "Required FramingControlBridge constructor was not found.");
            }

            object? bridge =
                constructor.Invoke(
                    new object[]
                    {
                        "MTS3-ASCOM-FC-4C2E3-" +
                            Guid.NewGuid().ToString("N"),
                        new Func<FramingStartWireMessage, bool>(
                            _ => true),
                        new Action(
                            () => { }),
                        null!
                    });

            if (bridge == null)
            {
                throw new XunitException(
                    "FramingControlBridge construction returned null.");
            }

            return bridge;
        }

        private static bool InvokeTryStartFramingControlBridge(
            object bridge)
        {
            Type serverType =
                RequireLoadedType(
                    ServerTypeName);

            MethodInfo? method =
                serverType.GetMethod(
                    "TryStartFramingControlBridge",
                    StaticMemberFlags,
                    null,
                    new[]
                    {
                        bridge.GetType()
                    },
                    null);

            if (method == null)
            {
                throw new XunitException(
                    "Required production safety method " +
                    "'ASCOM.LocalServer.Server.TryStartFramingControlBridge(" +
                    "FramingControlBridge)' was not found.");
            }

            try
            {
                object? result =
                    method.Invoke(
                        null,
                        new[]
                        {
                            bridge
                        });

                return
                    Assert.IsType<bool>(
                        result);
            }
            catch (TargetInvocationException ex)
                when (ex.InnerException != null)
            {
                ExceptionDispatchInfo
                    .Capture(ex.InnerException)
                    .Throw();

                throw;
            }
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
