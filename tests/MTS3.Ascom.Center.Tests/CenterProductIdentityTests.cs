using System.Diagnostics;
using System.Reflection;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class CenterProductIdentityTests
    {
        [Fact]
        public void CenterAssembly_HasPublishedProductIdentity()
        {
            Assembly assembly =
                typeof(MainWindow).Assembly;

            var title =
                Assert.IsType<AssemblyTitleAttribute>(
                    assembly.GetCustomAttribute(
                        typeof(AssemblyTitleAttribute)));

            var product =
                Assert.IsType<AssemblyProductAttribute>(
                    assembly.GetCustomAttribute(
                        typeof(AssemblyProductAttribute)));

            AssemblyCompanyAttribute company =
                assembly.GetCustomAttribute<AssemblyCompanyAttribute>();

            var description =
                Assert.IsType<AssemblyDescriptionAttribute>(
                    assembly.GetCustomAttribute(
                        typeof(AssemblyDescriptionAttribute)));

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
                "MTS3-ASCOM Center",
                title.Title);

            Assert.Equal(
                "MTS3-ASCOM",
                product.Product);

            Assert.Equal(
                string.Empty,
                company?.Company ?? string.Empty);

            Assert.Equal(
                "Support utility for the MTS3-ASCOM telescope driver",
                description.Description);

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