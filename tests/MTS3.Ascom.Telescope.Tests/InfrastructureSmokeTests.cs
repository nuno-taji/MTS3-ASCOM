using System;
using System.IO;
using System.Reflection;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using MTS3.Core.Protocol;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class InfrastructureSmokeTests
    {
        [Fact]
        public void InfrastructureLoadsDriverAndRestoresStateWithoutHardwareAccess()
        {
            DriverReflection reflection = DriverReflection.Load();
            Assembly driverAssembly = reflection.DriverAssembly;

            Assert.Equal(
                "ASCOM.MtsMTS3Telescope",
                driverAssembly.GetName().Name);

            Assert.True(
                driverAssembly.Location.EndsWith(
                    ".exe",
                    StringComparison.OrdinalIgnoreCase),
                $"Expected the driver reference to load an EXE assembly, but " +
                $"loaded '{driverAssembly.Location}'.");

            Assert.True(File.Exists(driverAssembly.Location));

            byte[]? publicKeyToken =
                driverAssembly.GetName().GetPublicKeyToken();

            Assert.NotNull(publicKeyToken);
            Assert.NotEmpty(publicKeyToken!);
            Assert.NotEmpty(reflection.LoadAscomDependencies());

            int objectCountBefore =
                reflection.ReadServerObjectCount();

            Assert.Equal(0, objectCountBefore);

            TelescopeHardwareStateScope scope =
                TelescopeHardwareStateScope.Create(reflection);

            var fakeTransport = new ScriptedMountTransport();

            try
            {
                Assert.False(scope.TraceLoggerEnabled);
                Assert.False(scope.ConnectedState);
                Assert.Null(scope.Protocol);
                Assert.Null(scope.SerialTransport);

                var protocol = new Lx200Protocol(fakeTransport);
                scope.InjectProtocol(protocol);

                Assert.Same(protocol, scope.Protocol);
                Assert.Null(scope.SerialTransport);
                Assert.Equal(
                    objectCountBefore,
                    reflection.ReadServerObjectCount());

                Assert.False(fakeTransport.IsConnected);
                Assert.Equal(0, fakeTransport.ConnectCallCount);
                Assert.Equal(0, fakeTransport.DisconnectCallCount);
                Assert.Empty(fakeTransport.Commands);
                Assert.Empty(fakeTransport.Operations);
            }
            finally
            {
                scope.Dispose();
                fakeTransport.Dispose();
            }

            scope.AssertRestored();

            Assert.Equal(
                objectCountBefore,
                reflection.ReadServerObjectCount());

            Assert.False(fakeTransport.IsConnected);
            Assert.Equal(1, fakeTransport.DisposeCallCount);
            Assert.Empty(fakeTransport.Commands);
        }
    }
}
