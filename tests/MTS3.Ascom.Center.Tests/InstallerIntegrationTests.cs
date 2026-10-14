using System;
using System.IO;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class InstallerIntegrationTests
    {
        [Fact]
        public void Installer_PackagesCenterWithoutChangingDriverLifecycle()
        {
            string installer =
                File.ReadAllText(
                    FindInstallerPath());

            Assert.Contains(
                @"AppID={{8ae0088d-01e0-4202-8991-7ae9a1afa357}",
                installer);

            Assert.Contains(
                "AppName=MTS3-ASCOM Telescope Driver",
                installer);

            Assert.Contains(
                "AppVerName=MTS3-ASCOM Telescope Driver 1.2.1",
                installer);

            Assert.Contains(
                "AppVersion=1.2.1",
                installer);

            Assert.Contains(
                "VersionInfoVersion=1.2.1.0",
                installer);

            Assert.Contains(
                @"OutputBaseFilename=""MTS3-ASCOM-1.2.1-Setup""",
                installer);

            Assert.Contains(
                "DisableProgramGroupPage=yes",
                installer);

            Assert.Contains(
                @"Source: ""..\src\MTS3.Ascom.Telescope\bin\Release\ASCOM.MtsMTS3Telescope.exe""; DestDir: ""{app}""; Flags: replacesameversion",
                installer);

            Assert.Contains(
                @"Source: ""..\src\MTS3.Ascom.Telescope\bin\Release\MTS3.Core.dll""; DestDir: ""{app}""; Flags: replacesameversion",
                installer);

            Assert.Contains(
                @"Source: ""..\src\MTS3.Ascom.Center\bin\Release\net48\MTS3.Ascom.Center.exe""; DestDir: ""{app}""; Flags: replacesameversion",
                installer);

            Assert.Contains(
                @"Source: ""..\src\MTS3.Ascom.Center\bin\Release\net48\MTS3.Ascom.Center.exe""; DestDir: ""{app}""",
                installer);

            Assert.Contains(
                @"Source: ""..\src\MTS3.Ascom.Center\bin\Release\net48\MTS3.Ascom.Center.exe.config""; DestDir: ""{app}""",
                installer);

            Assert.Equal(
                1,
                CountOccurrences(
                    installer,
                    @"Source: ""..\src\MTS3.Ascom.Telescope\bin\Release\MTS3.Core.dll""; DestDir: ""{app}"""));

            Assert.DoesNotContain(
                "System.IO.Ports.dll",
                installer);

            Assert.Contains(
                "[Icons]",
                installer);

            Assert.Contains(
                @"Name: ""{autoprograms}\MTS3-ASCOM\MTS3-ASCOM Center""; Filename: ""{app}\MTS3.Ascom.Center.exe""",
                installer);

            Assert.DoesNotContain(
                "{commondesktop}",
                installer);

            Assert.DoesNotContain(
                "{userdesktop}",
                installer);

            Assert.DoesNotContain(
                "{autodesktop}",
                installer);

            string runSection =
                GetSection(
                    installer,
                    "[Run]");

            Assert.DoesNotContain(
                @"/register",
                runSection);

            Assert.DoesNotContain(
                "MTS3.Ascom.Center.exe",
                runSection);

            string uninstallRunSection =
                GetSection(
                    installer,
                    "[UninstallRun]");

            Assert.DoesNotContain(
                @"/unregister",
                uninstallRunSection);

            Assert.DoesNotContain(
                "MTS3.Ascom.Center.exe",
                uninstallRunSection);
        }

        [Fact]
        public void Installer_RegistrationFailurePropagatesToSetup()
        {
            string installer = File.ReadAllText(FindInstallerPath());

            string runSection = GetSection(installer, "[Run]");
            Assert.DoesNotContain(@"/register", runSection);

            string codeSection = GetSection(installer, "[Code]");

            Assert.Contains("CurStepChanged", codeSection);
            Assert.Contains("ssPostInstall", codeSection);
            Assert.Contains("Exec(", codeSection);
            Assert.Contains(@"/register", codeSection);
            Assert.Contains("ewWaitUntilTerminated", codeSection);
            Assert.Contains("ResultCode", codeSection);
            Assert.Contains("GetCustomSetupExitCode", codeSection);

            string uninstallSection = GetSection(installer, "[UninstallRun]");
            Assert.DoesNotContain(@"/unregister", uninstallSection);
        }

        [Fact]
        public void Installer_UnregistrationUsesCheckedUninstallHook()
        {
            string installer = File.ReadAllText(FindInstallerPath());
            string code = GetSection(installer, "[Code]");

            const string signature =
                "procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);";

            Assert.Contains(signature, code);

            int start = code.IndexOf(
                signature, StringComparison.Ordinal);

            string hook = code.Substring(start);

            Assert.Contains("usUninstall", hook);
            Assert.Contains("Exec(", hook);
            Assert.Contains("'/unregister'", hook);
            Assert.Contains("ewWaitUntilTerminated", hook);
            Assert.Contains("ResultCode = 0", hook);
            Assert.Contains("ResultCode = 2", hook);
            Assert.Contains("UninstallSilent()", hook);
            Assert.Contains("MB_ABORTRETRYIGNORE", hook);
            Assert.Contains("Abort;", hook);
        }

        [Fact]
        public void Installer_RegistrationFailure_DefaultsToFailureAndReturns1001()
        {
            string code = GetSection(
                File.ReadAllText(FindInstallerPath()), "[Code]");

            int start = code.IndexOf(
                "procedure CurStepChanged(CurStep: TSetupStep);",
                StringComparison.Ordinal);
            int end = code.IndexOf(
                "procedure CurPageChanged(CurPageID: Integer);",
                StringComparison.Ordinal);
            int exitStart = code.IndexOf(
                "function GetCustomSetupExitCode: Integer;",
                StringComparison.Ordinal);
            int exitEnd = code.IndexOf(
                "// INS-03:", StringComparison.Ordinal);

            Assert.True(start >= 0 && end > start &&
                exitStart > end && exitEnd > exitStart);

            string registration = code.Substring(start, end - start);
            string exitMapping = code.Substring(
                exitStart, exitEnd - exitStart);

            // An actual post-install attempt starts in failure state.
            Assert.Matches(
                @"(?s)if\s+CurStep\s*<>\s*ssPostInstall\s+then\s+Exit\s*;\s*RegistrationState\s*:=\s*2\s*;\s*try",
                registration);

            // Wait for /register and inspect the child exit code.
            Assert.Matches(
                @"(?s)Started\s*:=\s*Exec\s*\(.*?'/register'.*?ewWaitUntilTerminated\s*,\s*ResultCode\s*\)\s*;",
                registration);

            // Only a started process returning zero sets success.
            Assert.Matches(
                @"(?s)if\s+Started\s+then\s+begin\s+if\s+ResultCode\s*=\s*0\s+then\s+begin\s+RegistrationState\s*:=\s*1\s*;",
                registration);

            Assert.True(
                System.Text.RegularExpressions.Regex.Matches(
                    registration,
                    @"RegistrationState\s*:=\s*1\s*;").Count == 1,
                "Success state must be assigned exactly once.");

            // All states except explicit success produce setup code 1001.
            Assert.Matches(
                @"(?s)if\s+RegistrationState\s*=\s*1\s+then\s+Result\s*:=\s*0\s+else\s+Result\s*:=\s*1001\s*;",
                exitMapping);
        }

        [Fact]
        public void Installer_UnregistrationFailure_RequiresAbortOrExplicitIgnore()
        {
            string code = GetSection(
                File.ReadAllText(FindInstallerPath()), "[Code]");

            int start = code.IndexOf(
                "procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);",
                StringComparison.Ordinal);

            Assert.True(start >= 0);

            string hook = code.Substring(start);

            // The guard runs before uninstall file removal.
            Assert.Matches(
                @"(?s)if\s+CurUninstallStep\s*<>\s*usUninstall\s+then\s+Exit\s*;\s*while\s+True\s+do\s+begin",
                hook);

            // Only success and ProfileWarning exit automatically.
            Assert.Matches(
                @"(?s)if\s+ResultCode\s*=\s*0\s+then\s+begin.*?\bExit\s*;\s*end\s*;\s*if\s+ResultCode\s*=\s*2\s+then\s+begin.*?\bExit\s*;\s*end\s*;",
                hook);

            int failureCode = hook.IndexOf(
                "Unregistration returned failure code",
                StringComparison.Ordinal);
            int launchFailure = hook.IndexOf(
                "Unregistration could not start",
                StringComparison.Ordinal);
            int silentGuard = hook.IndexOf(
                "if UninstallSilent() then",
                StringComparison.Ordinal);

            Assert.True(failureCode >= 0 &&
                launchFailure > failureCode &&
                silentGuard > launchFailure);

            // Silent failure must abort rather than remove files.
            Assert.Matches(
                @"(?s)if\s+UninstallSilent\(\)\s+then\s+begin\s+Log\('INS-03: Aborting silent uninstall after unregister failure\.'\)\s*;\s*Abort\s*;\s*end\s*;\s*Choice\s*:=\s*MsgBox",
                hook);

            // Interactive file-only removal requires explicit Ignore.
            // Retry loops again; all other selections abort.
            Assert.Matches(
                @"(?s)Choice\s*:=\s*MsgBox\s*\(.*?MB_ABORTRETRYIGNORE\s*\)\s*;\s*if\s+Choice\s*=\s*IDRETRY\s+then\s+begin\s+Log\('INS-03: User requested unregister retry\.'\)\s*;\s*end\s+else\s+if\s+Choice\s*=\s*IDIGNORE\s+then\s+begin\s+Log\('INS-03: User explicitly selected file-only removal\.'\)\s*;\s*Exit\s*;\s*end\s+else\s+begin\s+Log\('INS-03: User aborted uninstallation\.'\)\s*;\s*Abort\s*;",
                hook);
        }

        [Fact]
        public void Installer_NeutralizesHistoricalUninstallRun()
        {
            string installer = File.ReadAllText(FindInstallerPath());
            string section = GetSection(installer, "[UninstallRun]");

            Assert.Contains(
                @"RunOnceId: ""MTS3-ASCOM-Unregister""",
                section);

            // A new entry must replace the historical direct command.
            Assert.DoesNotContain(@"/unregister", section);

            // Explicit harmless command with the same RunOnceId.
            Assert.Contains(
                @"Filename: ""{cmd}""",
                section);

            Assert.Contains(
                @"/D /C exit /B 0",
                section);
        }

        [Fact]
        public void Installer_UninstallLoggingEnabled()
        {
            string installer =
                File.ReadAllText(FindInstallerPath());

            string setup =
                GetSection(installer, "[Setup]");

            Assert.Contains(
                "UninstallLogging=yes",
                setup);

            Assert.Equal(
                1,
                CountOccurrences(
                    setup,
                    "UninstallLogging=yes"));
        }

        [Fact]
        public void Installer_SetupLoggingEnabled()
        {
            string installer =
                File.ReadAllText(FindInstallerPath());

            string setup = GetSection(installer, "[Setup]");

            Assert.Contains("SetupLogging=yes", setup);

            Assert.Equal(
                1,
                CountOccurrences(setup, "SetupLogging=yes"));
        }

        [Fact]
        public void Installer_PlatformVersionException_IsSilentSafe()
        {
            string code = GetSection(
                File.ReadAllText(FindInstallerPath()),
                "[Code]");

            int start = code.IndexOf(
                "function PlatformVersion(): Double;",
                StringComparison.Ordinal);

            int end = code.IndexOf(
                "function InitializeSetup(): Boolean;",
                StringComparison.Ordinal);

            Assert.True(start >= 0 && end > start);

            string platform = code.Substring(
                start, end - start);

            // Failure diagnostics must be written without
            // depending on an interactive message box.
            Assert.Contains("GetExceptionMessage", platform);
            Assert.Contains("Log(", platform);

            // The legacy exception popup must be interactive-only.
            Assert.Matches(
                @"if\s+not\s+WizardSilent\s*\(\s*\)\s+" +
                @"then\s+ShowExceptionMessage\s*;",
                platform);
        }

        [Fact]
        public void Installer_PlatformRequirementFailure_IsSilentSafe()
        {
            string code = GetSection(
                File.ReadAllText(FindInstallerPath()),
                "[Code]");

            int start = code.IndexOf(
                "function InitializeSetup(): Boolean;",
                StringComparison.Ordinal);

            int end = code.IndexOf(
                "// INS-02:",
                start,
                StringComparison.Ordinal);

            Assert.True(start >= 0 && end > start);

            string initialization = code.Substring(
                start, end - start);

            // Retain the two existing interactive error cases.
            Assert.Equal(
                2,
                System.Text.RegularExpressions.Regex.Matches(
                    initialization,
                    @"\bMsgBox\s*\("
                ).Count);

            // Each error case must have an explicit silent guard.
            Assert.Equal(
                2,
                System.Text.RegularExpressions.Regex.Matches(
                    initialization,
                    @"if\s+not\s+WizardSilent\s*\(\s*\)" +
                    @"\s+then\s+MsgBox\s*\("
                ).Count);

            // Both prerequisite failures must leave diagnostics.
            Assert.Equal(
                2,
                System.Text.RegularExpressions.Regex.Matches(
                    initialization,
                    @"\bLog\s*\("
                ).Count);

            // Preserve the prerequisite check and failure return.
            Assert.Contains(
                "PlatformVersionNumber >= REQUIRED_PLATFORM_VERSION",
                initialization);

            Assert.Contains(
                "Result := FALSE",
                initialization);
        }

        private static string FindInstallerPath()
        {
            DirectoryInfo? current =
                new DirectoryInfo(
                    AppContext.BaseDirectory);

            while (current != null)
            {
                string candidate =
                    Path.Combine(
                        current.FullName,
                        "installer",
                        "MTS3-ASCOM.iss");

                if (File.Exists(candidate))
                {
                    return candidate;
                }

                current = current.Parent;
            }

            throw new FileNotFoundException(
                "Could not locate installer\\MTS3-ASCOM.iss from the test output directory.");
        }

        private static int CountOccurrences(
            string text,
            string value)
        {
            int count = 0;
            int offset = 0;

            while (true)
            {
                int found =
                    text.IndexOf(
                        value,
                        offset,
                        StringComparison.Ordinal);

                if (found < 0)
                {
                    return count;
                }

                count++;
                offset = found + value.Length;
            }
        }

        private static string GetSection(
            string text,
            string sectionName)
        {
            int start =
                text.IndexOf(
                    sectionName,
                    StringComparison.Ordinal);

            if (start < 0)
            {
                return string.Empty;
            }

            int next =
                text.IndexOf(
                    Environment.NewLine + "[",
                    start + sectionName.Length,
                    StringComparison.Ordinal);

            if (next < 0)
            {
                return text.Substring(start);
            }

            return text.Substring(
                start,
                next - start);
        }
    }
}