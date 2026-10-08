using System;
using System.Reflection;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class LocalServerRegistrationResultTests
    {
        private static Type GetServerType()
        {
            return typeof(ASCOM.MtsMTS3Telescope.Telescope.Telescope)
                .Assembly.GetType("ASCOM.LocalServer.Server", true)!;
        }

        [Fact]
        public void RegisterObjects_ReturnsSuccessOrFailure()
        {
            MethodInfo? method = GetServerType().GetMethod(
                "RegisterObjects",
                BindingFlags.Static | BindingFlags.NonPublic);

            Assert.NotNull(method);
            Assert.Equal(typeof(bool), method!.ReturnType);
        }
        [Fact]
        public void RegistrationDispatch_PropagatesExitCode()
        {
            System.IO.DirectoryInfo? dir =
                new System.IO.DirectoryInfo(AppContext.BaseDirectory);

            while (dir != null)
            {
                string path = System.IO.Path.Combine(
                    dir.FullName,
                    "src",
                    "MTS3.Ascom.Telescope",
                    "LocalServer.cs");

                if (System.IO.File.Exists(path))
                {
                    string source = System.IO.File.ReadAllText(path);

                    int start = source.IndexOf(
                        "private static bool ProcessArguments(string[] args)",
                        StringComparison.Ordinal);

                    Assert.True(start >= 0);

                    int end = source.IndexOf(
                        "#endregion",
                        start,
                        StringComparison.Ordinal);

                    Assert.True(end > start);

                    string method = source.Substring(start, end - start);

                    Assert.Matches(
                        @"Environment\s*\.\s*ExitCode\s*=\s*RegisterObjects\s*\(\s*\)\s*\?\s*0\s*:\s*1\s*;",
                        method);

                    return;
                }

                dir = dir.Parent;
            }

            throw new InvalidOperationException(
                "Repository source not found.");
        }
        [Fact]
        public void ElevateRegistration_ReturnsSuccessOrFailure()
        {
            MethodInfo? method = GetServerType().GetMethod(
                "ElevateRegistration",
                BindingFlags.Static | BindingFlags.NonPublic);

            Assert.NotNull(method);
            Assert.Equal(typeof(bool), method!.ReturnType);
            Assert.Empty(method.GetParameters());
        }
        [Fact]
        public void Registration_RejectsZeroDiscoveredDrivers()
        {
            string source = ReadLocalServerSource();
            int start = source.IndexOf("private static bool RegisterObjects()", StringComparison.Ordinal);
            int end = source.IndexOf("private static void UnregisterObjects()", start, StringComparison.Ordinal);
            Assert.True(start >= 0 && end > start);
            string registration = source.Substring(start, end - start);

            int guard = registration.IndexOf(
                "if (driverTypes == null || driverTypes.Count == 0)", StringComparison.Ordinal);
            int failure = registration.IndexOf("return false;", guard, StringComparison.Ordinal);
            int registryWrite = registration.IndexOf("Registry.ClassesRoot.CreateSubKey", StringComparison.Ordinal);

            Assert.True(guard >= 0, "Missing null/zero-driver guard.");
            Assert.True(failure > guard, "Guard must return false.");
            Assert.True(registryWrite > failure, "Guard must precede registry writes.");

            string unregistration = source.Substring(end);
            Assert.DoesNotContain("No ASCOM drivers found for registration.", unregistration);
        }

        private static string ReadLocalServerSource()
        {
            System.IO.DirectoryInfo? dir =
                new System.IO.DirectoryInfo(AppContext.BaseDirectory);

            while (dir != null)
            {
                string path = System.IO.Path.Combine(
                    dir.FullName, "src", "MTS3.Ascom.Telescope", "LocalServer.cs");

                if (System.IO.File.Exists(path))
                    return System.IO.File.ReadAllText(path);

                dir = dir.Parent;
            }

            throw new InvalidOperationException("LocalServer.cs not found.");
        }

        [Fact]
        public void Elevation_UsesChildProcessExitCode()
        {
            string source = ReadLocalServerSource();
            int start = source.IndexOf("private static bool ElevateRegistration()", StringComparison.Ordinal);
            int end = source.IndexOf("private static void ElevateSelf(", start, StringComparison.Ordinal);

            Assert.True(start >= 0 && end > start);
            string method = source.Substring(start, end - start);

            Assert.Contains("Process.Start(info)", method);
            Assert.Contains("process.WaitForExit()", method);
            Assert.Contains("return process.ExitCode == 0;", method);
            Assert.Contains("using (Process process =", method);
            Assert.Contains("catch (Exception ex)", method);
            Assert.Contains("return false;", method);
        }

        [Fact]
        public void Registration_UsesElevationResult()
        {
            string source = ReadLocalServerSource();
            int start = source.IndexOf("private static bool RegisterObjects()", StringComparison.Ordinal);
            int end = source.IndexOf("private static void UnregisterObjects()", start, StringComparison.Ordinal);

            Assert.True(start >= 0 && end > start);
            string method = source.Substring(start, end - start);

            Assert.Contains("if (!IsAdministrator)", method);
            Assert.Contains("return ElevateRegistration();", method);
        }


        [Fact]
        public void DriverDiscoveryFailure_SetsRegistrationExitCode()
        {
            string source = ReadLocalServerSource();
            int start = source.IndexOf(
                "static void Main(string[] args)", StringComparison.Ordinal);
            int end = source.IndexOf(
                "private static bool PopulateListOfAscomDrivers(",
                start, StringComparison.Ordinal);

            Assert.True(start >= 0 && end > start);
            string main = source.Substring(start, end - start);

            Assert.Matches(
                @"if\s*\(\s*!PopulateListOfAscomDrivers\(\)\s*\)\s*\{\s*if\s*\(\s*IsRegistrationOrUnregistrationCommand\(args\)\s*\)\s*\{\s*Environment\.ExitCode\s*=\s*1\s*;\s*\}\s*return\s*;\s*\}",
                main);
        }

    }
}
