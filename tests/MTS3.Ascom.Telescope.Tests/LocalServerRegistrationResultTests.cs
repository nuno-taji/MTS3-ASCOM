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
        public void Unregistration_ReturnsThreeStateOutcome()
        {
            MethodInfo? method = GetServerType().GetMethod(
                "UnregisterObjects",
                BindingFlags.Static | BindingFlags.NonPublic);

            Assert.NotNull(method);
            Assert.Equal(
                GetUnregistrationOutcomeType(),
                method!.ReturnType);
            Assert.Empty(method.GetParameters());
        }

        [Fact]
        public void Unregistration_RejectsZeroDriversBeforeRegistryDeletion()
        {
            string source = ReadLocalServerSource();

            int start = source.IndexOf(
                "private static UnregistrationOutcome UnregisterObjects()",
                StringComparison.Ordinal);

            Assert.True(start >= 0,
                "Three-state UnregisterObjects method missing.");

            int end = source.IndexOf(
                "internal static UnregistrationOutcome ExecuteUnregistration(",
                start,
                StringComparison.Ordinal);

            Assert.True(end > start,
                "UnregisterObjects adapter boundary missing.");

            string adapter = source.Substring(start, end - start);

            int guard = adapter.IndexOf(
                "if (driverTypes == null || driverTypes.Count == 0)",
                StringComparison.Ordinal);

            Assert.True(guard >= 0,
                "Missing zero-driver guard.");

            int failure = adapter.IndexOf(
                "return UnregistrationOutcome.Failed;",
                guard,
                StringComparison.Ordinal);

            Assert.True(failure > guard,
                "Zero-driver guard must return Failed.");

            int executorCall = adapter.IndexOf(
                "return ExecuteUnregistration(",
                StringComparison.Ordinal);

            Assert.True(executorCall > failure,
                "Executor must be called after zero-driver guard.");

            int registryDelete = adapter.IndexOf(
                "Registry.ClassesRoot.DeleteSubKey",
                StringComparison.Ordinal);

            Assert.True(
                registryDelete < 0 || registryDelete > failure,
                "No registry deletion may precede the guard.");

            Assert.DoesNotContain(
                "ElevateSelf(",
                adapter);

            Assert.DoesNotContain(
                "foreach (Type driverType in driverTypes)",
                adapter);
        }

        [Fact]
        public void Unregistration_CommandPropagatesExitCode()
        {
            string source = ReadLocalServerSource();

            int methodStart = source.IndexOf(
                "private static bool ProcessArguments(string[] args)",
                StringComparison.Ordinal);

            Assert.True(methodStart >= 0,
                "ProcessArguments method missing.");

            int methodEnd = source.IndexOf(
                "#endregion",
                methodStart,
                StringComparison.Ordinal);

            Assert.True(methodEnd > methodStart,
                "ProcessArguments boundary missing.");

            string method = source.Substring(
                methodStart, methodEnd - methodStart);

            int start = method.IndexOf(
                "case \"-unregister\":",
                StringComparison.Ordinal);

            Assert.True(start >= 0,
                "Unregistration command missing.");

            int end = method.IndexOf(
                "break;",
                start,
                StringComparison.Ordinal);

            Assert.True(end > start,
                "Unregistration command boundary missing.");

            string command = method.Substring(start, end - start);

            Assert.Contains(
                "Environment.ExitCode = (int)UnregisterObjects();",
                command);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void UnregistrationExecution_RejectsNullOrEmptyDriversWithoutSideEffects(
            bool useNull)
        {
            Type[] parameterTypes =
            {
                typeof(System.Collections.IEnumerable),
                typeof(string),
                typeof(string),
                typeof(Func<bool>),
                typeof(Func<bool>),
                typeof(Action<string>),
                typeof(Func<string, string, bool>),
                typeof(Action<string, string>),
                typeof(Action<string>)
            };

            parameterTypes[4] =
                typeof(Func<>).MakeGenericType(
                    GetUnregistrationOutcomeType());

            MethodInfo? method = GetServerType().GetMethod(
                "ExecuteUnregistration",
                BindingFlags.Static | BindingFlags.NonPublic,
                binder: null,
                types: parameterTypes,
                modifiers: null);

            Assert.NotNull(method);
            Assert.Equal(GetUnregistrationOutcomeType(), method!.ReturnType);

            int calls = 0;

            Func<bool> forbiddenBool = () =>
            {
                calls++;
                throw new InvalidOperationException("Unexpected operation.");
            };

            Action<string> forbiddenDelete = key =>
            {
                calls++;
                throw new InvalidOperationException("Unexpected COM deletion.");
            };

            Func<string, string, bool> forbiddenProfileCheck =
                (deviceType, progId) =>
                {
                    calls++;
                    throw new InvalidOperationException("Unexpected Profile check.");
                };

            Action<string, string> forbiddenProfileDelete =
                (deviceType, progId) =>
                {
                    calls++;
                    throw new InvalidOperationException("Unexpected Profile deletion.");
                };

            Action<string> forbiddenDiagnostic = message =>
            {
                calls++;
                throw new InvalidOperationException("Unexpected diagnostic operation.");
            };

            object?[] arguments =
            {
                useNull ? null : new System.Collections.ArrayList(),
                "TEST-ONLY-APPID",
                "TEST-ONLY-EXE.exe",
                forbiddenBool,
                forbiddenBool,
                forbiddenDelete,
                forbiddenProfileCheck,
                forbiddenProfileDelete,
                forbiddenDiagnostic
            };

            object? result = InvokeUnregistrationForTest(method, arguments);

            Assert.Equal(1, GetUnregistrationOutcomeCode(result));
            Assert.Equal(0, calls);
        }

        [Fact]
        public void UnregistrationExecution_ComAccessDeniedStopsFollowingOperations()
        {
            Type[] parameterTypes =
            {
                typeof(System.Collections.IEnumerable),
                typeof(string),
                typeof(string),
                typeof(Func<bool>),
                typeof(Func<bool>),
                typeof(Action<string>),
                typeof(Func<string, string, bool>),
                typeof(Action<string, string>),
                typeof(Action<string>)
            };

            parameterTypes[4] =
                typeof(Func<>).MakeGenericType(
                    GetUnregistrationOutcomeType());

            MethodInfo? method = GetServerType().GetMethod(
                "ExecuteUnregistration",
                BindingFlags.Static | BindingFlags.NonPublic,
                binder: null,
                types: parameterTypes,
                modifiers: null);

            Assert.NotNull(method);

            int administratorChecks = 0;
            int elevationCalls = 0;
            int comDeleteCalls = 0;
            int profileCheckCalls = 0;
            int profileDeleteCalls = 0;

            string? attemptedKey = null;
            var diagnostics =
                new System.Collections.Generic.List<string>();

            Func<bool> isAdministrator = () =>
            {
                administratorChecks++;
                return true;
            };

            Func<bool> elevate = () =>
            {
                elevationCalls++;
                return true;
            };

            Action<string> deleteComKey = key =>
            {
                comDeleteCalls++;
                attemptedKey = key;

                throw new UnauthorizedAccessException(
                    "Simulated COM registry access denied.");
            };

            Func<string, string, bool> isProfileRegistered =
                (deviceType, progId) =>
                {
                    profileCheckCalls++;
                    return true;
                };

            Action<string, string> deleteProfile =
                (deviceType, progId) =>
                {
                    profileDeleteCalls++;
                };

            Action<string> diagnostic = message =>
            {
                diagnostics.Add(message);
            };

            object? result = InvokeUnregistrationForTest(method!, new object?[]
            {
                new System.Collections.ArrayList
                {
                    typeof(ASCOM.MtsMTS3Telescope.Telescope.Telescope)
                },
                "TEST-ONLY-APPID",
                "TEST-ONLY-EXE.exe",
                isAdministrator,
                elevate,
                deleteComKey,
                isProfileRegistered,
                deleteProfile,
                diagnostic
            });

            Assert.Equal(1, GetUnregistrationOutcomeCode(result));

            Assert.Equal(1, administratorChecks);
            Assert.Equal(0, elevationCalls);
            Assert.Equal(1, comDeleteCalls);

            Assert.Equal(
                @"APPID\TEST-ONLY-APPID", attemptedKey);

            Assert.Equal(0, profileCheckCalls);
            Assert.Equal(0, profileDeleteCalls);

            Assert.Single(diagnostics);
            Assert.Contains(
                "Unregistration failed:", diagnostics[0]);
        }

        [Fact]
        public void UnregistrationExecution_ProfileDeletionFailureReturnsProfileWarning()
        {
            Type[] parameterTypes =
            {
                typeof(System.Collections.IEnumerable),
                typeof(string),
                typeof(string),
                typeof(Func<bool>),
                typeof(Func<bool>),
                typeof(Action<string>),
                typeof(Func<string, string, bool>),
                typeof(Action<string, string>),
                typeof(Action<string>)
            };

            parameterTypes[4] =
                typeof(Func<>).MakeGenericType(
                    GetUnregistrationOutcomeType());

            MethodInfo? method = GetServerType().GetMethod(
                "ExecuteUnregistration",
                BindingFlags.Static | BindingFlags.NonPublic,
                binder: null,
                types: parameterTypes,
                modifiers: null);

            Assert.NotNull(method);

            int administratorChecks = 0;
            int elevationCalls = 0;
            int profileCheckCalls = 0;
            int profileDeleteCalls = 0;

            string? checkedDeviceType = null;
            string? checkedProgId = null;
            string? deletedDeviceType = null;
            string? deletedProgId = null;

            var deletedComKeys =
                new System.Collections.Generic.List<string>();

            var diagnostics =
                new System.Collections.Generic.List<string>();

            Func<bool> isAdministrator = () =>
            {
                administratorChecks++;
                return true;
            };

            Func<bool> elevate = () =>
            {
                elevationCalls++;
                throw new InvalidOperationException(
                    "Elevation must not be called.");
            };

            Action<string> deleteComKey = key =>
            {
                deletedComKeys.Add(key);
            };

            Func<string, string, bool> isProfileRegistered =
                (deviceType, progId) =>
                {
                    profileCheckCalls++;
                    checkedDeviceType = deviceType;
                    checkedProgId = progId;
                    return true;
                };

            Action<string, string> deleteProfile =
                (deviceType, progId) =>
                {
                    profileDeleteCalls++;
                    deletedDeviceType = deviceType;
                    deletedProgId = progId;

                    throw new InvalidOperationException(
                        "Simulated ASCOM Profile deletion failure.");
                };

            Action<string> diagnostic = message =>
            {
                diagnostics.Add(message);
            };

            object? result = InvokeUnregistrationForTest(method!, new object?[]
            {
                new System.Collections.ArrayList
                {
                    typeof(ASCOM.MtsMTS3Telescope.Telescope.Telescope)
                },
                "TEST-ONLY-APPID",
                "TEST-ONLY-EXE.exe",
                isAdministrator,
                elevate,
                deleteComKey,
                isProfileRegistered,
                deleteProfile,
                diagnostic
            });

            Assert.Equal(2, GetUnregistrationOutcomeCode(result));

            Assert.Equal(1, administratorChecks);
            Assert.Equal(0, elevationCalls);

            // Two APPID, two ProgID and six CLSID deletions.
            Assert.True(deletedComKeys.Count == 10,
                $"Expected 10 COM deletion calls, actual {deletedComKeys.Count}.");

            Assert.Equal(
                @"APPID\TEST-ONLY-APPID", deletedComKeys[0]);
            Assert.Equal(
                @"APPID\TEST-ONLY-EXE.exe", deletedComKeys[1]);

            Assert.Equal(1, profileCheckCalls);
            Assert.Equal(1, profileDeleteCalls);

            Assert.Equal("Telescope", checkedDeviceType);
            Assert.Equal(
                "ASCOM.MtsMTS3Telescope.Telescope", checkedProgId);

            Assert.Equal(checkedDeviceType, deletedDeviceType);
            Assert.Equal(checkedProgId, deletedProgId);

            Assert.Single(diagnostics);
            Assert.Contains(
                "Simulated ASCOM Profile deletion failure.",
                diagnostics[0]);
        }

        [Fact]
        public void UnregistrationExecution_RetriesAfterProfileFailure()
        {
            Type[] parameterTypes =
            {
                typeof(System.Collections.IEnumerable),
                typeof(string),
                typeof(string),
                typeof(Func<bool>),
                typeof(Func<bool>),
                typeof(Action<string>),
                typeof(Func<string, string, bool>),
                typeof(Action<string, string>),
                typeof(Action<string>)
            };

            parameterTypes[4] =
                typeof(Func<>).MakeGenericType(
                    GetUnregistrationOutcomeType());

            MethodInfo? method = GetServerType().GetMethod(
                "ExecuteUnregistration",
                BindingFlags.Static | BindingFlags.NonPublic,
                binder: null,
                types: parameterTypes,
                modifiers: null);

            Assert.NotNull(method);

            Type driverType =
                typeof(ASCOM.MtsMTS3Telescope.Telescope.Telescope);

            string clsId = driverType.GUID.ToString("B");
            const string progId = "ASCOM.MtsMTS3Telescope.Telescope";
            const string unrelatedKey = @"CLSID\UNRELATED-TEST-KEY";

            string[] expectedKeys =
            {
                @"APPID\TEST-ONLY-APPID",
                @"APPID\TEST-ONLY-EXE.exe",
                progId + @"\CLSID",
                progId,
                @"CLSID\" + clsId +
                    @"\Implemented Categories\{62C8FE65-4EBB-45e7-B440-6E39B2CDBF29}",
                @"CLSID\" + clsId + @"\Implemented Categories",
                @"CLSID\" + clsId + @"\ProgId",
                @"CLSID\" + clsId + @"\LocalServer32",
                @"CLSID\" + clsId + @"\Programmable",
                @"CLSID\" + clsId
            };

            // Shared in-memory state across BOTH executions.
            var remainingKeys =
                new System.Collections.Generic.HashSet<string>(
                    expectedKeys, StringComparer.OrdinalIgnoreCase);

            remainingKeys.Add(unrelatedKey);

            bool profilePresent = true;
            bool failFirstProfileDeletion = true;

            int adminChecks = 0;
            int elevationCalls = 0;
            int comDeleteCalls = 0;
            int successfulComDeletes = 0;
            int missingComKeys = 0;
            int profileCheckCalls = 0;
            int profileDeleteCalls = 0;

            string? lastDeviceType = null;
            string? lastProgId = null;

            var diagnostics =
                new System.Collections.Generic.List<string>();

            Func<bool> isAdministrator = () =>
            {
                adminChecks++;
                return true;
            };

            Func<bool> elevate = () =>
            {
                elevationCalls++;
                return false;
            };

            Action<string> deleteComKey = key =>
            {
                int index = comDeleteCalls % expectedKeys.Length;
                comDeleteCalls++;

                if (!string.Equals(
                    expectedKeys[index], key,
                    StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        "Unexpected COM key or deletion order: " + key);
                }

                // Missing keys are intentionally tolerated.
                if (remainingKeys.Remove(key))
                    successfulComDeletes++;
                else
                    missingComKeys++;
            };

            Func<string, string, bool> isProfileRegistered =
                (deviceType, driverProgId) =>
                {
                    profileCheckCalls++;
                    lastDeviceType = deviceType;
                    lastProgId = driverProgId;
                    return profilePresent;
                };

            Action<string, string> unregisterProfile =
                (deviceType, driverProgId) =>
                {
                    profileDeleteCalls++;

                    if (failFirstProfileDeletion)
                    {
                        failFirstProfileDeletion = false;
                        throw new InvalidOperationException(
                            "Simulated first Profile deletion failure.");
                    }

                    profilePresent = false;
                };

            Action<string> diagnostic = message =>
            {
                diagnostics.Add(message);
            };

            Func<int> execute = () =>
            {
                object? result = InvokeUnregistrationForTest(method!, new object?[]
                {
                    new System.Collections.ArrayList { driverType },
                    "TEST-ONLY-APPID",
                    "TEST-ONLY-EXE.exe",
                    isAdministrator,
                    elevate,
                    deleteComKey,
                    isProfileRegistered,
                    unregisterProfile,
                    diagnostic
                });

                return GetUnregistrationOutcomeCode(result);
            };

            // First attempt: COM deletion succeeds, Profile fails.
            Assert.Equal(2, execute());

            Assert.Equal(10, comDeleteCalls);
            Assert.Equal(10, successfulComDeletes);
            Assert.Equal(0, missingComKeys);

            Assert.True(profilePresent);
            Assert.Equal(1, profileCheckCalls);
            Assert.Equal(1, profileDeleteCalls);

            Assert.Single(remainingKeys);
            Assert.Contains(unrelatedKey, remainingKeys);

            Assert.Single(diagnostics);
            Assert.Contains(
                "Simulated first Profile deletion failure.",
                diagnostics[0]);

            // Second attempt uses the SAME state; COM keys are gone.
            Assert.Equal(0, execute());

            Assert.Equal(20, comDeleteCalls);
            Assert.Equal(10, successfulComDeletes);
            Assert.Equal(10, missingComKeys);

            Assert.False(profilePresent);
            Assert.Equal(2, profileCheckCalls);
            Assert.Equal(2, profileDeleteCalls);

            Assert.Equal(2, adminChecks);
            Assert.Equal(0, elevationCalls);

            Assert.Equal("Telescope", lastDeviceType);
            Assert.Equal(progId, lastProgId);

            Assert.Single(remainingKeys);
            Assert.Contains(unrelatedKey, remainingKeys);

            // Successful retry must not introduce another diagnostic.
            Assert.Single(diagnostics);
        }

        [Fact]
        public void UnregistrationExecution_AlreadyAbsentRegistrationSucceeds()
        {
            Type[] parameterTypes =
            {
                typeof(System.Collections.IEnumerable),
                typeof(string),
                typeof(string),
                typeof(Func<bool>),
                typeof(Func<bool>),
                typeof(Action<string>),
                typeof(Func<string, string, bool>),
                typeof(Action<string, string>),
                typeof(Action<string>)
            };

            parameterTypes[4] =
                typeof(Func<>).MakeGenericType(
                    GetUnregistrationOutcomeType());

            MethodInfo? method = GetServerType().GetMethod(
                "ExecuteUnregistration",
                BindingFlags.Static | BindingFlags.NonPublic,
                binder: null,
                types: parameterTypes,
                modifiers: null);

            Assert.NotNull(method);

            const string unrelatedKey =
                @"CLSID\UNRELATED-TEST-KEY";

            // All target COM keys and Profile are already absent.
            // Only an unrelated key remains in the in-memory store.
            var remainingKeys =
                new System.Collections.Generic.HashSet<string>(
                    StringComparer.OrdinalIgnoreCase)
                {
                    unrelatedKey
                };

            int administratorChecks = 0;
            int elevationCalls = 0;
            int missingComKeys = 0;
            int removedComKeys = 0;
            int profileCheckCalls = 0;
            int profileDeleteCalls = 0;

            string? checkedDeviceType = null;
            string? checkedProgId = null;

            var attemptedKeys =
                new System.Collections.Generic.List<string>();

            var diagnostics =
                new System.Collections.Generic.List<string>();

            Func<bool> isAdministrator = () =>
            {
                administratorChecks++;
                return true;
            };

            Func<bool> elevate = () =>
            {
                elevationCalls++;
                return false;
            };

            Action<string> deleteComKey = key =>
            {
                attemptedKeys.Add(key);

                if (remainingKeys.Remove(key))
                    removedComKeys++;
                else
                    missingComKeys++;
            };

            Func<string, string, bool> isProfileRegistered =
                (deviceType, progId) =>
                {
                    profileCheckCalls++;
                    checkedDeviceType = deviceType;
                    checkedProgId = progId;
                    return false;
                };

            Action<string, string> unregisterProfile =
                (deviceType, progId) =>
                {
                    profileDeleteCalls++;
                };

            Action<string> diagnostic = message =>
            {
                diagnostics.Add(message);
            };

            object? result = InvokeUnregistrationForTest(method!, new object?[]
            {
                new System.Collections.ArrayList
                {
                    typeof(ASCOM.MtsMTS3Telescope.Telescope.Telescope)
                },
                "TEST-ONLY-APPID",
                "TEST-ONLY-EXE.exe",
                isAdministrator,
                elevate,
                deleteComKey,
                isProfileRegistered,
                unregisterProfile,
                diagnostic
            });

            Assert.Equal(0, GetUnregistrationOutcomeCode(result));

            Assert.Equal(1, administratorChecks);
            Assert.Equal(0, elevationCalls);

            Assert.Equal(10, attemptedKeys.Count);
            Assert.Equal(10, missingComKeys);
            Assert.Equal(0, removedComKeys);

            Assert.Equal(
                @"APPID\TEST-ONLY-APPID", attemptedKeys[0]);
            Assert.Equal(
                @"APPID\TEST-ONLY-EXE.exe", attemptedKeys[1]);

            Assert.Equal(1, profileCheckCalls);
            Assert.Equal(0, profileDeleteCalls);

            Assert.Equal("Telescope", checkedDeviceType);
            Assert.Equal(
                "ASCOM.MtsMTS3Telescope.Telescope", checkedProgId);

            Assert.Single(remainingKeys);
            Assert.Contains(unrelatedKey, remainingKeys);
            Assert.Empty(diagnostics);
        }

        [Theory]
        [InlineData(0, true, false)]
        [InlineData(1, false, false)]
        [InlineData(2, false, true)]
        public void UnregistrationExecution_ElevationResultDoesNotDeleteInParent(
            int scenario,
            bool expectedResult,
            bool expectDiagnostic)
        {
            // 0 = child success
            // 1 = child failure
            // 2 = simulated UAC cancellation

            Type[] parameterTypes =
            {
                typeof(System.Collections.IEnumerable),
                typeof(string),
                typeof(string),
                typeof(Func<bool>),
                typeof(Func<bool>),
                typeof(Action<string>),
                typeof(Func<string, string, bool>),
                typeof(Action<string, string>),
                typeof(Action<string>)
            };

            parameterTypes[4] =
                typeof(Func<>).MakeGenericType(
                    GetUnregistrationOutcomeType());

            MethodInfo? method = GetServerType().GetMethod(
                "ExecuteUnregistration",
                BindingFlags.Static | BindingFlags.NonPublic,
                binder: null,
                types: parameterTypes,
                modifiers: null);

            Assert.NotNull(method);

            int administratorChecks = 0;
            int elevationCalls = 0;
            int comDeleteCalls = 0;
            int profileCheckCalls = 0;
            int profileDeleteCalls = 0;

            var diagnostics =
                new System.Collections.Generic.List<string>();

            Func<bool> isAdministrator = () =>
            {
                administratorChecks++;
                return false;
            };

            Func<bool> elevate = () =>
            {
                elevationCalls++;

                if (scenario == 2)
                {
                    throw new System.ComponentModel.Win32Exception(
                        1223, "Simulated UAC cancellation.");
                }

                return scenario == 0;
            };

            Action<string> deleteComKey = key =>
            {
                comDeleteCalls++;
            };

            Func<string, string, bool> isProfileRegistered =
                (deviceType, progId) =>
                {
                    profileCheckCalls++;
                    return true;
                };

            Action<string, string> unregisterProfile =
                (deviceType, progId) =>
                {
                    profileDeleteCalls++;
                };

            Action<string> diagnostic = message =>
            {
                diagnostics.Add(message);
            };

            object? result = InvokeUnregistrationForTest(method!, new object?[]
            {
                new System.Collections.ArrayList
                {
                    typeof(ASCOM.MtsMTS3Telescope.Telescope.Telescope)
                },
                "TEST-ONLY-APPID",
                "TEST-ONLY-EXE.exe",
                isAdministrator,
                elevate,
                deleteComKey,
                isProfileRegistered,
                unregisterProfile,
                diagnostic
            });

            Assert.Equal(
                expectedResult ? 0 : 1, GetUnregistrationOutcomeCode(result));

            Assert.Equal(1, administratorChecks);
            Assert.Equal(1, elevationCalls);

            // The parent must never remove anything.
            Assert.Equal(0, comDeleteCalls);
            Assert.Equal(0, profileCheckCalls);
            Assert.Equal(0, profileDeleteCalls);

            if (expectDiagnostic)
            {
                Assert.Single(diagnostics);
                Assert.Contains(
                    "Unregistration failed:", diagnostics[0]);
            }
            else
            {
                Assert.Empty(diagnostics);
            }
        }

        [Fact]
        public void UnregistrationExecution_ProfileLookupFailureReturnsProfileWarning()
        {
            Type[] parameterTypes =
            {
                typeof(System.Collections.IEnumerable),
                typeof(string),
                typeof(string),
                typeof(Func<bool>),
                typeof(Func<bool>),
                typeof(Action<string>),
                typeof(Func<string, string, bool>),
                typeof(Action<string, string>),
                typeof(Action<string>)
            };

            parameterTypes[4] =
                typeof(Func<>).MakeGenericType(
                    GetUnregistrationOutcomeType());

            MethodInfo? method = GetServerType().GetMethod(
                "ExecuteUnregistration",
                BindingFlags.Static | BindingFlags.NonPublic,
                binder: null,
                types: parameterTypes,
                modifiers: null);

            Assert.NotNull(method);

            int administratorChecks = 0;
            int elevationCalls = 0;
            int profileCheckCalls = 0;
            int profileDeleteCalls = 0;

            var deletedComKeys =
                new System.Collections.Generic.List<string>();

            var diagnostics =
                new System.Collections.Generic.List<string>();

            Func<bool> isAdministrator = () =>
            {
                administratorChecks++;
                return true;
            };

            Func<bool> elevate = () =>
            {
                elevationCalls++;
                throw new InvalidOperationException(
                    "Unexpected elevation.");
            };

            Action<string> deleteComKey = key =>
            {
                deletedComKeys.Add(key);
            };

            Func<string, string, bool> isProfileRegistered =
                (deviceType, progId) =>
                {
                    profileCheckCalls++;

                    throw new InvalidOperationException(
                        "Simulated ASCOM Profile lookup failure.");
                };

            Action<string, string> unregisterProfile =
                (deviceType, progId) =>
                {
                    profileDeleteCalls++;
                    throw new InvalidOperationException(
                        "Profile deletion must not be called.");
                };

            Action<string> diagnostic = message =>
            {
                diagnostics.Add(message);
            };

            object? result = InvokeUnregistrationForTest(method!, new object?[]
            {
                new System.Collections.ArrayList
                {
                    typeof(ASCOM.MtsMTS3Telescope.Telescope.Telescope)
                },
                "TEST-ONLY-APPID",
                "TEST-ONLY-EXE.exe",
                isAdministrator,
                elevate,
                deleteComKey,
                isProfileRegistered,
                unregisterProfile,
                diagnostic
            });

            Assert.Equal(2, GetUnregistrationOutcomeCode(result));

            Assert.Equal(1, administratorChecks);
            Assert.Equal(0, elevationCalls);

            Assert.Equal(10, deletedComKeys.Count);
            Assert.Equal(
                @"APPID\TEST-ONLY-APPID", deletedComKeys[0]);
            Assert.Equal(
                @"APPID\TEST-ONLY-EXE.exe", deletedComKeys[1]);

            Assert.Equal(1, profileCheckCalls);
            Assert.Equal(0, profileDeleteCalls);

            Assert.Single(diagnostics);
            Assert.Contains(
                "Simulated ASCOM Profile lookup failure.",
                diagnostics[0]);
        }

        private static Type GetUnregistrationOutcomeType()
        {
            Type? type = GetServerType().Assembly.GetType(
                "ASCOM.LocalServer.UnregistrationOutcome",
                throwOnError: false);

            Assert.NotNull(type);
            return type!;
        }

        private static int GetUnregistrationOutcomeCode(object? value)
        {
            Assert.NotNull(value);
            Assert.Equal(GetUnregistrationOutcomeType(), value!.GetType());
            return Convert.ToInt32(value);
        }

        private static object? InvokeUnregistrationForTest(
            MethodInfo method,
            object?[] originalArguments)
        {
            Assert.Equal(9, originalArguments.Length);

            Func<bool> originalElevation =
                Assert.IsType<Func<bool>>(originalArguments[4]);

            Type outcomeType = GetUnregistrationOutcomeType();
            var arguments = (object?[])originalArguments.Clone();

            var call = System.Linq.Expressions.Expression.Invoke(
                System.Linq.Expressions.Expression.Constant(originalElevation));

            var completed = System.Linq.Expressions.Expression.Constant(
                Enum.ToObject(outcomeType, 0), outcomeType);

            var failed = System.Linq.Expressions.Expression.Constant(
                Enum.ToObject(outcomeType, 1), outcomeType);

            var body = System.Linq.Expressions.Expression.Condition(
                call, completed, failed);

            Type delegateType =
                typeof(Func<>).MakeGenericType(outcomeType);

            arguments[4] = System.Linq.Expressions.Expression.Lambda(
                delegateType, body).Compile();

            return method.Invoke(null, arguments);
        }
        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        public void UnregistrationExecution_ElevatedChildPreservesThreeStates(
            int childCode)
        {
            Type outcomeType = GetUnregistrationOutcomeType();

            MethodInfo? method = GetServerType().GetMethod(
                "ExecuteUnregistration",
                BindingFlags.Static | BindingFlags.NonPublic);

            Assert.NotNull(method);
            Assert.Equal(outcomeType, method!.ReturnType);

            int adminChecks = 0;
            int comDeletes = 0;
            int profileChecks = 0;
            int profileDeletes = 0;
            int diagnostics = 0;

            // A simulated elevated child returns a chosen enum value.
            // No real process is started.
            Type delegateType =
                typeof(Func<>).MakeGenericType(outcomeType);

            object childValue =
                Enum.ToObject(outcomeType, childCode);

            Delegate elevatedChild =
                System.Linq.Expressions.Expression.Lambda(
                    delegateType,
                    System.Linq.Expressions.Expression.Constant(
                        childValue, outcomeType)).Compile();

            object? result = method.Invoke(null, new object?[]
            {
                new System.Collections.ArrayList
                {
                    typeof(ASCOM.MtsMTS3Telescope.Telescope.Telescope)
                },
                "TEST-ONLY-APPID",
                "TEST-ONLY-EXE.exe",
                (Func<bool>)(() =>
                {
                    adminChecks++;
                    return false;
                }),
                elevatedChild,
                (Action<string>)(key => { comDeletes++; }),
                (Func<string, string, bool>)((device, progId) =>
                {
                    profileChecks++;
                    return true;
                }),
                (Action<string, string>)((device, progId) =>
                {
                    profileDeletes++;
                }),
                (Action<string>)(message => { diagnostics++; })
            });

            Assert.Equal(
                childCode, GetUnregistrationOutcomeCode(result));
            Assert.Equal(1, adminChecks);

            // The parent must not delete anything.
            Assert.Equal(0, comDeletes);
            Assert.Equal(0, profileChecks);
            Assert.Equal(0, profileDeletes);
            Assert.Equal(0, diagnostics);
        }

        [Fact]
        public void UnregistrationExecution_ProfileWarningSurvivesDiagnosticFailure()
        {
            Type outcomeType = GetUnregistrationOutcomeType();

            MethodInfo? method = GetServerType().GetMethod(
                "ExecuteUnregistration",
                BindingFlags.Static | BindingFlags.NonPublic);

            Assert.NotNull(method);

            int comDeletes = 0;
            int profileDeletes = 0;
            int diagnostics = 0;

            // The elevation delegate is supplied but never executed,
            // because this scenario simulates an administrator.
            Delegate elevatedChild =
                System.Linq.Expressions.Expression.Lambda(
                    typeof(Func<>).MakeGenericType(outcomeType),
                    System.Linq.Expressions.Expression.Constant(
                        Enum.ToObject(outcomeType, 1),
                        outcomeType)).Compile();

            object? result = method!.Invoke(null, new object?[]
            {
                new System.Collections.ArrayList
                {
                    typeof(ASCOM.MtsMTS3Telescope.Telescope.Telescope)
                },
                "TEST-ONLY-APPID",
                "TEST-ONLY-EXE.exe",
                (Func<bool>)(() => true),
                elevatedChild,
                (Action<string>)(key => { comDeletes++; }),
                (Func<string, string, bool>)((device, progId) =>
                    true),
                (Action<string, string>)((device, progId) =>
                {
                    profileDeletes++;
                    throw new InvalidOperationException(
                        "Simulated Profile deletion failure.");
                }),
                (Action<string>)(message =>
                {
                    diagnostics++;
                    throw new InvalidOperationException(
                        "Simulated diagnostic failure.");
                })
            });

            // Profile failure plus logging failure is still a warning.
            Assert.Equal(
                2, GetUnregistrationOutcomeCode(result));

            // COM deletion was completed before Profile failure.
            Assert.Equal(10, comDeletes);
            Assert.Equal(1, profileDeletes);
            Assert.Equal(1, diagnostics);
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(1, 1)]
        [InlineData(2, 2)]
        [InlineData(3, 1)]
        [InlineData(-1, 1)]
        public void UnregistrationExitCode_MapsToOutcome(
            int exitCode,
            int expectedOutcome)
        {
            MethodInfo? method = GetServerType().GetMethod(
                "DecodeUnregistrationExitCode",
                BindingFlags.Static | BindingFlags.NonPublic);

            Assert.NotNull(method);

            object? result = method!.Invoke(
                null, new object[] { exitCode });

            Assert.Equal(
                expectedOutcome,
                GetUnregistrationOutcomeCode(result));
        }

        [Fact]
        public void UnregistrationOutcome_HasThreeExplicitStates()
        {
            Type? outcomeType = GetServerType().Assembly.GetType(
                "ASCOM.LocalServer.UnregistrationOutcome",
                throwOnError: false);

            Assert.NotNull(outcomeType);
            Assert.True(outcomeType!.IsEnum);

            Assert.Equal(
                typeof(int),
                Enum.GetUnderlyingType(outcomeType));

            Assert.Equal(
                new[]
                {
                    "Completed",
                    "Failed",
                    "ProfileWarning"
                },
                Enum.GetNames(outcomeType));

            Assert.Equal(
                0,
                Convert.ToInt32(
                    Enum.Parse(outcomeType, "Completed")));

            Assert.Equal(
                1,
                Convert.ToInt32(
                    Enum.Parse(outcomeType, "Failed")));

            Assert.Equal(
                2,
                Convert.ToInt32(
                    Enum.Parse(outcomeType, "ProfileWarning")));
        }

        [Fact]
        public void Registration_RejectsZeroDiscoveredDrivers()
        {
            string source = ReadLocalServerSource();
            int start = source.IndexOf("private static bool RegisterObjects()", StringComparison.Ordinal);
            int end = source.IndexOf("private static UnregistrationOutcome UnregisterObjects()", start, StringComparison.Ordinal);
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

        [Fact]
        public void Registration_LocalServer32_QuotesExecutablePath()
        {
            string source = ReadLocalServerSource();

            int start = source.IndexOf(
                "private static bool RegisterObjects()",
                StringComparison.Ordinal);

            Assert.True(start >= 0, "RegisterObjects not found.");

            int end = source.IndexOf(
                "private static UnregistrationOutcome UnregisterObjects()",
                start, StringComparison.Ordinal);

            Assert.True(end > start, "Registration method end not found.");

            string registration = source.Substring(start, end - start);

            // The COM LocalServer32 default value must contain
            // double quotes around the complete executable path.
            const string expectedValue =
                "localServer32Key.SetValue(null, $\"\\\"{Application.ExecutablePath}\\\"\");";

            string expectedBlock =
                @"using\s*\(\s*RegistryKey\s+localServer32Key\s*=\s*" +
                @"clsIdKey\.CreateSubKey\s*\(\s*""LocalServer32""\s*\)\s*\)\s*" +
                @"\{\s*" +
                System.Text.RegularExpressions.Regex.Escape(expectedValue) +
                @"\s*\}";

            Assert.Matches(expectedBlock, registration);

            // Removing both quotes must be detected.
            string unquoted = registration.Replace(
                expectedValue,
                "localServer32Key.SetValue(null, Application.ExecutablePath);");

            Assert.NotEqual(registration, unquoted);
            Assert.DoesNotMatch(expectedBlock, unquoted);

            // Removing the opening quote must be detected.
            string missingOpeningQuote = registration.Replace(
                expectedValue,
                "localServer32Key.SetValue(null, $\"{Application.ExecutablePath}\\\"\");");

            Assert.NotEqual(registration, missingOpeningQuote);
            Assert.DoesNotMatch(expectedBlock, missingOpeningQuote);

            // Removing the closing quote must be detected.
            string missingClosingQuote = registration.Replace(
                expectedValue,
                "localServer32Key.SetValue(null, $\"\\\"{Application.ExecutablePath}\");");

            Assert.NotEqual(registration, missingClosingQuote);
            Assert.DoesNotMatch(expectedBlock, missingClosingQuote);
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
            int end = source.IndexOf("private static UnregistrationOutcome UnregisterObjects()", start, StringComparison.Ordinal);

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

            Assert.True(start >= 0, "Main not found.");

            Assert.True(
                LocalServerRegistrationStartupTests.TryGetRegistrationBranch(
                    source.Substring(start),
                    out string branch, out _, out _));

            Assert.True(HasFailClosedDiscovery(branch));

            // Mutation 1: reject a default success code.
            var initialExitCode = new System.Text.RegularExpressions.Regex(
                @"\A\s*Environment\.ExitCode\s*=\s*1\s*;");

            string successDefault = initialExitCode.Replace(
                branch, "Environment.ExitCode = 0;", 1);

            Assert.NotEqual(branch, successDefault);
            Assert.False(HasFailClosedDiscovery(successDefault));

            // Mutation 2: discovery failure must stop dispatch.
            var discoveryExit = new System.Text.RegularExpressions.Regex(
                @"\bif\s*\(\s*!PopulateListOfAscomDrivers\s*\(\s*\)\s*\)" +
                @"\s*return\s*;");

            Assert.Single(
                System.Linq.Enumerable.Cast<System.Text.RegularExpressions.Match>(
                    discoveryExit.Matches(branch)));

            string missingReturn = discoveryExit.Replace(
                branch, "if (!PopulateListOfAscomDrivers()) { }", 1);

            Assert.NotEqual(branch, missingReturn);
            Assert.False(HasFailClosedDiscovery(missingReturn));
        }

        private static bool HasFailClosedDiscovery(string branch)
        {
            var header = System.Text.RegularExpressions.Regex.Match(
                branch,
                @"\A\s*Environment\.ExitCode\s*=\s*1\s*;\s*try\s*\{");

            if (!header.Success)
                return false;

            int open = header.Index + header.Length - 1;
            int close =
                LocalServerRegistrationStartupTests.FindClosingBrace(
                    branch, open);

            if (close < 0)
                return false;

            string tryBody = branch.Substring(open + 1, close - open - 1);

            var discovery = System.Text.RegularExpressions.Regex.Match(
                tryBody,
                @"\bif\s*\(\s*!PopulateListOfAscomDrivers\s*\(\s*\)\s*\)" +
                @"\s*return\s*;");

            var dispatch = System.Text.RegularExpressions.Regex.Match(
                tryBody,
                @"\bProcessArguments\s*\(\s*args\s*\)\s*;\s*\z");

            if (!discovery.Success || !dispatch.Success ||
                discovery.Index + discovery.Length > dispatch.Index)
            {
                return false;
            }

            if (System.Text.RegularExpressions.Regex.Matches(
                    tryBody, @"\bPopulateListOfAscomDrivers\s*\(").Count != 1 ||
                System.Text.RegularExpressions.Regex.Matches(
                    tryBody, @"\bProcessArguments\s*\(").Count != 1)
            {
                return false;
            }

            string beforeDiscovery = tryBody.Substring(0, discovery.Index);

            return !System.Text.RegularExpressions.Regex.IsMatch(
                beforeDiscovery, @"\bEnvironment\s*\.\s*ExitCode\b");
        }


        [Theory]
        [InlineData(true, false)]
        [InlineData(false, true)]
        public void RegistrationFailureDialogPolicy_PreservesNormalUi(
            bool isRegistrationCommand,
            bool shouldShowDialog)
        {
            MethodInfo? policy = GetServerType().GetMethod(
                "ShouldDisplayRegistrationFailureDialog",
                BindingFlags.Static | BindingFlags.NonPublic);

            Assert.NotNull(policy);
            Assert.Equal(typeof(bool), policy!.ReturnType);
            Assert.Single(policy.GetParameters());

            object? result = policy.Invoke(
                null,
                new object[] { isRegistrationCommand });

            Assert.Equal(shouldShowDialog, Assert.IsType<bool>(result));
        }

        [Fact]
        public void RegistrationFailureHandlers_UseDialogPolicy()
        {
            string source = ReadLocalServerSource();

            int discoveryStart = source.IndexOf(
                "private static bool PopulateListOfAscomDrivers()",
                StringComparison.Ordinal);
            int discoveryEnd = source.IndexOf(
                "#endregion", discoveryStart,
                StringComparison.Ordinal);

            Assert.True(discoveryStart >= 0 && discoveryEnd > discoveryStart);

            string discovery = source.Substring(
                discoveryStart, discoveryEnd - discoveryStart);

            Assert.Contains(
                "ShouldDisplayRegistrationFailureDialog(",
                discovery);

            int registrationStart = source.IndexOf(
                "private static bool RegisterObjects()",
                StringComparison.Ordinal);
            int registrationEnd = source.IndexOf(
                "private static UnregistrationOutcome UnregisterObjects()",
                registrationStart, StringComparison.Ordinal);

            Assert.True(
                registrationStart >= 0 &&
                registrationEnd > registrationStart);

            string registration = source.Substring(
                registrationStart,
                registrationEnd - registrationStart);

            Assert.Equal(
                2,
                System.Text.RegularExpressions.Regex.Matches(
                    registration,
                    @"ShouldDisplayRegistrationFailureDialog\s*\("
                ).Count);
        }

        [Fact]
        public void RegistrationCommands_EnableDiagnosticsBeforeDiscovery()
        {
            string source = ReadLocalServerSource();

            int mainStart = source.IndexOf(
                "static void Main(string[] args)",
                StringComparison.Ordinal);
            int discoveryCall = source.IndexOf(
                "if (!PopulateListOfAscomDrivers())",
                mainStart, StringComparison.Ordinal);

            Assert.True(mainStart >= 0 && discoveryCall > mainStart);

            string startup = source.Substring(
                mainStart, discoveryCall - mainStart);

            Assert.Contains(
                "IsRegistrationOrUnregistrationCommand(args)",
                startup);

            // A command must not inherit the disabled logger default.
            Assert.DoesNotMatch(
                @"Enabled\s*=\s*false\b",
                startup);

            Assert.Matches(
                @"Enabled\s*=\s*[A-Za-z_]\w*",
                startup);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void RegistrationDiagnosticAction_HandlesFailures(
            bool throwFromDiagnostic)
        {
            MethodInfo? method = GetServerType().GetMethod(
                "TryRegistrationDiagnostic",
                BindingFlags.Static | BindingFlags.NonPublic);

            Assert.NotNull(method);
            Assert.Equal(typeof(void), method!.ReturnType);

            int calls = 0;
            Action diagnostic = () =>
            {
                calls++;
                if (throwFromDiagnostic)
                    throw new InvalidOperationException(
                        "Synthetic diagnostic failure.");
            };

            Exception? exception = Record.Exception(
                () => method.Invoke(null, new object[] { diagnostic }));

            Assert.Null(exception);
            Assert.Equal(1, calls);
        }

        [Fact]
        public void IsAdministrator_ProtectsDiagnosticWithoutChangingRoleCheck()
        {
            string source = ReadLocalServerSource();

            int start = source.IndexOf(
                "private static bool IsAdministrator",
                StringComparison.Ordinal);

            Assert.True(start >= 0, "IsAdministrator property not found.");

            int end = source.IndexOf(
                "private static bool ElevateRegistration()",
                start, StringComparison.Ordinal);

            Assert.True(end > start, "IsAdministrator property end not found.");

            string property = source.Substring(start, end - start);

            // The permission check must remain outside diagnostic protection.
            string expected =
                @"\bget\s*\{\s*" +
                @"WindowsIdentity\s+userIdentity\s*=\s*" +
                @"WindowsIdentity\.GetCurrent\s*\(\s*\)\s*;\s*" +
                @"WindowsPrincipal\s+userPrincipal\s*=\s*" +
                @"new\s+WindowsPrincipal\s*\(\s*userIdentity\s*\)\s*;\s*" +
                @"bool\s+isAdministrator\s*=\s*" +
                @"userPrincipal\.IsInRole\s*\(\s*" +
                @"WindowsBuiltInRole\.Administrator\s*\)\s*;\s*" +
                @"TryRegistrationDiagnostic\s*\(\s*\(\s*\)\s*=>\s*" +
                @"TL\s*\?\.\s*LogMessage\s*\(\s*""IsAdministrator""\s*,\s*" +
                @"isAdministrator\.ToString\s*\(\s*\)\s*\)\s*\)\s*;\s*" +
                @"return\s+isAdministrator\s*;\s*\}";

            Assert.Matches(expected, property);

            // A direct unguarded logging call must be rejected.
            string broken = System.Text.RegularExpressions.Regex.Replace(
                property,
                @"TryRegistrationDiagnostic\s*\(\s*\(\s*\)\s*=>\s*" +
                @"TL\s*\?\.\s*LogMessage\s*\(\s*""IsAdministrator""\s*,\s*" +
                @"isAdministrator\.ToString\s*\(\s*\)\s*\)\s*\)\s*;",
                "TL.LogMessage(\"IsAdministrator\", isAdministrator.ToString());");

            Assert.NotEqual(property, broken);
            Assert.DoesNotMatch(expected, broken);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void RegistrationLoggerDisposal_HandlesFailures(
            bool throwFromDispose)
        {
            MethodInfo? method = GetServerType().GetMethod(
                "TryDisposeRegistrationLogger",
                BindingFlags.Static | BindingFlags.NonPublic);

            Assert.NotNull(method);
            Assert.Equal(typeof(void), method!.ReturnType);

            int calls = 0;
            Action dispose = () =>
            {
                calls++;
                if (throwFromDispose)
                    throw new InvalidOperationException(
                        "Synthetic disposal failure.");
            };

            Exception? exception = Record.Exception(
                () => method.Invoke(null, new object[] { dispose }));

            Assert.Null(exception);
            Assert.Equal(1, calls);
        }

        [Fact]
        public void RegistrationCommands_DisposeLoggerOnExit()
        {
            string source = ReadLocalServerSource();

            int start = source.IndexOf(
                "static void Main(string[] args)",
                StringComparison.Ordinal);

            int end = source.IndexOf(
                "// Initialize variables.",
                start, StringComparison.Ordinal);

            Assert.True(start >= 0 && end > start);

            string commandStartup = source.Substring(
                start, end - start);

            Assert.Contains("finally", commandStartup);
            Assert.Contains(
                "TryDisposeRegistrationLogger(",
                commandStartup);
        }

        [Fact]
        public void RegistrationFailureHandlers_ProtectDiagnosticWrites()
        {
            string source = ReadLocalServerSource();

            int discoveryStart = source.IndexOf(
                "private static bool PopulateListOfAscomDrivers()",
                StringComparison.Ordinal);

            int discoveryEnd = source.IndexOf(
                "#endregion", discoveryStart,
                StringComparison.Ordinal);

            Assert.True(
                discoveryStart >= 0 &&
                discoveryEnd > discoveryStart);

            string discovery = source.Substring(
                discoveryStart,
                discoveryEnd - discoveryStart);

            Assert.Contains(
                "TryRegistrationDiagnostic(",
                discovery);

            int registrationStart = source.IndexOf(
                "private static bool RegisterObjects()",
                StringComparison.Ordinal);

            int registrationEnd = source.IndexOf(
                "private static UnregistrationOutcome UnregisterObjects()",
                registrationStart, StringComparison.Ordinal);

            Assert.True(
                registrationStart >= 0 &&
                registrationEnd > registrationStart);

            string registration = source.Substring(
                registrationStart,
                registrationEnd - registrationStart);

            Assert.Equal(
                2,
                System.Text.RegularExpressions.Regex.Matches(
                    registration,
                    @"TryRegistrationDiagnostic\s*\("
                ).Count);
        }
    }
}
