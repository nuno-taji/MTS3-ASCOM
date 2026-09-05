using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class DriverIdentityContractTests
    {
        [Fact]
        public void
            DriverVersion_UsesReleaseMajorMinorWithoutChangingAssemblyIdentity()
        {
            Assembly assembly =
                LoadTelescopeAssembly();

            Assert.Equal(
                new Version(
                    1,
                    0,
                    0,
                    0),
                assembly.GetName().Version);

            AssemblyInformationalVersionAttribute informational =
                Assert.IsType<AssemblyInformationalVersionAttribute>(
                    assembly.GetCustomAttribute(
                        typeof(AssemblyInformationalVersionAttribute)));

            Assert.Equal(
                "1.2.0",
                informational.InformationalVersion);

            string driverVersion =
                ReadStaticStringProperty(
                    assembly,
                    "DriverVersion");

            Assert.Equal(
                "1.2",
                driverVersion);
        }

        [Fact]
        public void
            DriverInfo_ReportsReleaseVersion()
        {
            Assembly assembly =
                LoadTelescopeAssembly();

            string driverInfo =
                ReadStaticStringProperty(
                    assembly,
                    "DriverInfo");

            Assert.Contains(
                "Version: 1.2.0",
                driverInfo,
                StringComparison.Ordinal);
        }

        private static Assembly LoadTelescopeAssembly()
        {
            string assemblyPath =
                Path.Combine(
                    AppDomain.CurrentDomain.BaseDirectory,
                    "ASCOM.MtsMTS3Telescope.exe");

            Assert.True(
                File.Exists(
                    assemblyPath),
                "Telescope assembly missing from test output: " +
                assemblyPath);

            return
                Assembly.LoadFrom(
                    assemblyPath);
        }

        private static string ReadStaticStringProperty(
            Assembly assembly,
            string propertyName)
        {
            Type hardwareType =
                Assert.Single(
                    assembly
                        .GetTypes()
                        .Where(
                            type =>
                                string.Equals(
                                    type.Name,
                                    "TelescopeHardware",
                                    StringComparison.Ordinal)));

            PropertyInfo property =
                Assert.IsAssignableFrom<PropertyInfo>(
                    hardwareType.GetProperty(
                        propertyName,
                        BindingFlags.Static |
                        BindingFlags.Public |
                        BindingFlags.NonPublic));

            return
                Assert.IsType<string>(
                    property.GetValue(
                        null,
                        null));
        }
    }
}