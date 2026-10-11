using System.Diagnostics;
using System.Reflection;
using Xunit;

namespace MTS3.Core.Tests
{
    public sealed class CoreProductIdentityTests
    {
        [Fact]
        public void CoreAssembly_UsesUnifiedReleaseVersion()
        {
            Assembly assembly =
                typeof(
                    MTS3.Core.LoggingProtocol.LoggingLevel)
                    .Assembly;

            var fileVersion =
                Assert.IsType<AssemblyFileVersionAttribute>(
                    assembly.GetCustomAttribute(
                        typeof(AssemblyFileVersionAttribute)));

            var informationalVersion =
                Assert.IsType<AssemblyInformationalVersionAttribute>(
                    assembly.GetCustomAttribute(
                        typeof(AssemblyInformationalVersionAttribute)));

            FileVersionInfo fileInfo =
                FileVersionInfo.GetVersionInfo(
                    assembly.Location);

            Assert.Equal(
                "1.0.0.0",
                assembly.GetName().Version?.ToString());

            Assert.Equal(
                "1.2.1.0",
                fileVersion.Version);

            Assert.Equal(
                "1.2.1",
                informationalVersion.InformationalVersion);

            Assert.Equal(
                "1.2.1",
                fileInfo.ProductVersion);
        }
    }
}