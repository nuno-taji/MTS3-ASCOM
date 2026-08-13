using System;
using System.Diagnostics;
using System.IO.Pipes;
using System.Reflection;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class SupportBridgeTests
    {
        private const string SupportBridgeTypeName =
            "ASCOM.LocalServer.Support.SupportBridge";

        private const string StatusPipeNamePrefix =
            "ASCOM.MtsMTS3Telescope.Center.Status.v1.Session-";

        private const int ConnectTimeoutMilliseconds = 5000;

        [Fact]
        public void DefaultPipeName_UsesCurrentWindowsSession()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            Type bridgeType =
                GetSupportBridgeType(
                    reflection);

            MethodInfo? method =
                bridgeType.GetMethod(
                    "CreateDefaultStatusPipeName",
                    BindingFlags.Static |
                    BindingFlags.NonPublic);

            Assert.NotNull(method);

            string actual =
                Assert.IsType<string>(
                    method!.Invoke(
                        null,
                        null));

            int sessionId;

            using (Process currentProcess =
                Process.GetCurrentProcess())
            {
                sessionId =
                    currentProcess.SessionId;
            }

            Assert.Equal(
                StatusPipeNamePrefix + sessionId,
                actual);
        }

        [Fact]
        public void Constructor_StartsListenerWithoutChangingObjectCount()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            string pipeName =
                CreatePipeName();

            int objectCountBefore =
                reflection.ReadServerObjectCount();

            object bridge =
                CreateSupportBridge(
                    reflection,
                    pipeName);

            try
            {
                using (NamedPipeClientStream client =
                    CreateClient(pipeName))
                {
                    client.Connect(
                        ConnectTimeoutMilliseconds);

                    Assert.True(
                        client.IsConnected);
                }

                Assert.Equal(
                    objectCountBefore,
                    reflection.ReadServerObjectCount());
            }
            finally
            {
                DisposeSupportBridge(
                    bridge);
            }

            Assert.Equal(
                objectCountBefore,
                reflection.ReadServerObjectCount());
        }

        [Fact]
        public void Constructor_WhenPipeStartupFails_FailsOpen()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            string pipeName =
                CreatePipeName();

            int objectCountBefore =
                reflection.ReadServerObjectCount();

            using (var blocker =
                new NamedPipeServerStream(
                    pipeName,
                    PipeDirection.InOut,
                    1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous))
            {
                object bridge =
                    CreateSupportBridge(
                        reflection,
                        pipeName);

                try
                {
                    FieldInfo transportField =
                        GetStatusTransportField(
                            reflection);

                    Assert.Null(
                        transportField.GetValue(
                            bridge));

                    Assert.Equal(
                        objectCountBefore,
                        reflection.ReadServerObjectCount());
                }
                finally
                {
                    DisposeSupportBridge(
                        bridge);
                }
            }

            object recoveredBridge =
                CreateSupportBridge(
                    reflection,
                    pipeName);

            try
            {
                using (NamedPipeClientStream client =
                    CreateClient(pipeName))
                {
                    client.Connect(
                        ConnectTimeoutMilliseconds);

                    Assert.True(
                        client.IsConnected);
                }
            }
            finally
            {
                DisposeSupportBridge(
                    recoveredBridge);
            }

            Assert.Equal(
                objectCountBefore,
                reflection.ReadServerObjectCount());
        }

        [Fact]
        public void Dispose_IsIdempotentAndReleasesListener()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            string pipeName =
                CreatePipeName();

            object firstBridge =
                CreateSupportBridge(
                    reflection,
                    pipeName);

            DisposeSupportBridge(
                firstBridge);

            DisposeSupportBridge(
                firstBridge);

            object secondBridge =
                CreateSupportBridge(
                    reflection,
                    pipeName);

            try
            {
                using (NamedPipeClientStream client =
                    CreateClient(pipeName))
                {
                    client.Connect(
                        ConnectTimeoutMilliseconds);

                    Assert.True(
                        client.IsConnected);
                }
            }
            finally
            {
                DisposeSupportBridge(
                    secondBridge);
            }
        }

        [Fact]
        public void Bridge_OwnsOnlyNamedPipeTransport()
        {
            DriverReflection reflection =
                DriverReflection.Load();

            Type bridgeType =
                GetSupportBridgeType(
                    reflection);

            FieldInfo[] fields =
                bridgeType.GetFields(
                    BindingFlags.Instance |
                    BindingFlags.NonPublic);

            FieldInfo field =
                Assert.Single(fields);

            Assert.Equal(
                reflection.NamedPipeStatusTransportType,
                field.FieldType);

            Assert.Equal(
                "statusTransport",
                field.Name);
        }

        private static Type GetSupportBridgeType(
            DriverReflection reflection)
        {
            Type? bridgeType =
                reflection.DriverAssembly.GetType(
                    SupportBridgeTypeName,
                    false);

            Assert.NotNull(
                bridgeType);

            return bridgeType!;
        }

        private static object CreateSupportBridge(
            DriverReflection reflection,
            string pipeName)
        {
            Type bridgeType =
                GetSupportBridgeType(
                    reflection);

            ConstructorInfo? constructor =
                bridgeType.GetConstructor(
                    BindingFlags.Instance |
                    BindingFlags.NonPublic,
                    null,
                    new[] { typeof(string) },
                    null);

            Assert.NotNull(
                constructor);

            object? bridge =
                constructor!.Invoke(
                    new object?[]
                    {
                        pipeName
                    });

            Assert.NotNull(
                bridge);

            return bridge!;
        }

        private static FieldInfo GetStatusTransportField(
            DriverReflection reflection)
        {
            Type bridgeType =
                GetSupportBridgeType(
                    reflection);

            FieldInfo? field =
                bridgeType.GetField(
                    "statusTransport",
                    BindingFlags.Instance |
                    BindingFlags.NonPublic);

            Assert.NotNull(
                field);

            return field!;
        }

        private static void DisposeSupportBridge(
            object bridge)
        {
            ((IDisposable)bridge)
                .Dispose();
        }

        private static NamedPipeClientStream CreateClient(
            string pipeName)
        {
            return new NamedPipeClientStream(
                ".",
                pipeName,
                PipeDirection.InOut,
                PipeOptions.Asynchronous);
        }

        private static string CreatePipeName()
        {
            return
                "MTS3_ASCOM_SUPPORT_BRIDGE_TEST_" +
                Guid.NewGuid().ToString("N");
        }
    }
}