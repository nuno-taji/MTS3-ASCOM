using System;
using System.Collections.Generic;
using MTS3.Ascom.Telescope.Tests.Infrastructure;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class Finding6LocalServerStartupTests
    {
        [Fact]
        public void AllRegistrationsAndResumeSucceed_ReturnsSuccessWithoutRollback()
        {
            var first = new InMemoryRegistration("first");
            var second = new InMemoryRegistration("second");
            var harness = new StartupHarness(first, second);

            bool result = harness.ExecuteStartup();

            Assert.True(result);
            Assert.Equal(1, first.RegisterCallCount);
            Assert.Equal(1, second.RegisterCallCount);
            Assert.Equal(1, harness.ResumeCallCount);
            Assert.Equal(0, harness.RollbackCallCount);
            Assert.Equal(0, harness.SuspendCallCount);
            Assert.Equal(0, first.NativeRevokeCallCount);
            Assert.Equal(0, second.NativeRevokeCallCount);
            Assert.True(first.Active);
            Assert.True(second.Active);
        }

        [Fact]
        public void SecondRegistrationFails_RollsBackFirstAndDoesNotResume()
        {
            var first = new InMemoryRegistration("first");
            var second = new InMemoryRegistration("second")
            {
                RegisterSucceeds = false
            };
            var harness = new StartupHarness(first, second);

            bool result = harness.ExecuteStartup();

            Assert.False(result);
            Assert.Equal(1, first.RegisterCallCount);
            Assert.Equal(1, second.RegisterCallCount);
            Assert.Equal(0, harness.ResumeCallCount);
            Assert.Equal(1, harness.RollbackCallCount);
            Assert.Equal(1, harness.SuspendCallCount);
            Assert.Equal(1, first.NativeRevokeCallCount);
            Assert.Equal(0, second.NativeRevokeCallCount);
            Assert.False(first.Active);
            Assert.False(second.Active);
            Assert.Equal(0u, first.Cookie);
            Assert.Equal(0u, second.Cookie);
            Assert.Empty(harness.OwnedRegistrations);
        }

        [Fact]
        public void ResumeFailure_RollsBackEverySuccessfulRegistration()
        {
            var first = new InMemoryRegistration("first");
            var second = new InMemoryRegistration("second");
            var harness = new StartupHarness(first, second)
            {
                ResumeSucceeds = false
            };

            bool result = harness.ExecuteStartup();

            Assert.False(result);
            Assert.Equal(1, harness.ResumeCallCount);
            Assert.Equal(1, harness.RollbackCallCount);
            Assert.Equal(1, harness.SuspendCallCount);
            Assert.Equal(1, first.NativeRevokeCallCount);
            Assert.Equal(1, second.NativeRevokeCallCount);
            Assert.False(first.Active);
            Assert.False(second.Active);
            Assert.Empty(harness.OwnedRegistrations);
        }

        [Fact]
        public void RegistrationException_RollsBackPreviousSuccessfulRegistration()
        {
            var registrationException = new InvalidOperationException("registration failed");
            var first = new InMemoryRegistration("first");
            var second = new InMemoryRegistration("second")
            {
                RegistrationException = registrationException
            };
            var harness = new StartupHarness(first, second);

            InvalidOperationException actual = Assert.Throws<InvalidOperationException>(
                () => harness.ExecuteStartup());

            Assert.Same(registrationException, actual);
            Assert.Equal(0, harness.ResumeCallCount);
            Assert.Equal(1, harness.RollbackCallCount);
            Assert.Equal(1, first.NativeRevokeCallCount);
            Assert.Equal(0, second.NativeRevokeCallCount);
            Assert.False(first.Active);
            Assert.False(second.Active);
            Assert.Empty(harness.OwnedRegistrations);
        }

        [Fact]
        public void ResumeException_RollsBackEverySuccessfulRegistration()
        {
            var resumeException = new InvalidOperationException("resume failed");
            var first = new InMemoryRegistration("first");
            var second = new InMemoryRegistration("second");
            var harness = new StartupHarness(first, second)
            {
                ResumeException = resumeException
            };

            InvalidOperationException actual = Assert.Throws<InvalidOperationException>(
                () => harness.ExecuteStartup());

            Assert.Same(resumeException, actual);
            Assert.Equal(1, harness.ResumeCallCount);
            Assert.Equal(1, harness.RollbackCallCount);
            Assert.Equal(1, first.NativeRevokeCallCount);
            Assert.Equal(1, second.NativeRevokeCallCount);
            Assert.False(first.Active);
            Assert.False(second.Active);
            Assert.Empty(harness.OwnedRegistrations);
        }

        [Fact]
        public void StartupExceptionAndRollbackException_ThrowsFatalCleanupAndPreservesStartup()
        {
            DriverReflection reflection = DriverReflection.Load();
            var startupException = new InvalidOperationException("startup failed");
            var rollbackException = new ApplicationException("rollback failed");
            object[] registrations = { new object() };

            InvalidOperationException actual = Assert.Throws<InvalidOperationException>(
                () => reflection.InvokeClassFactoryStartupTransaction(
                    registrations,
                    _ => throw startupException,
                    () => true,
                    () => throw rollbackException));

            Assert.NotSame(rollbackException, actual);
            Assert.Contains("Fatal class factory cleanup failure", actual.Message);
            Assert.Contains("rollback", actual.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Contains(rollbackException.ToString(), actual.Message);
            Assert.Same(startupException, actual.InnerException);

            InvalidOperationException falseResultActual = Assert.Throws<InvalidOperationException>(
                () => reflection.InvokeClassFactoryStartupTransaction(
                    registrations,
                    _ => false,
                    () => true,
                    () => throw rollbackException));

            Assert.Same(rollbackException, falseResultActual.InnerException);
        }

        [Fact]
        public void Cleanup_IsIdempotentAndDoesNotRevokeClearedCookieTwice()
        {
            var registration = new InMemoryRegistration("only")
            {
                Active = true,
                Cookie = 42
            };
            var harness = new StartupHarness(registration);

            Assert.True(harness.ExecuteRollback());
            Assert.True(harness.ExecuteRollback());

            Assert.Equal(2, harness.RollbackCallCount);
            Assert.Equal(2, harness.SuspendCallCount);
            Assert.Equal(1, registration.NativeRevokeCallCount);
            Assert.False(registration.Active);
            Assert.Equal(0u, registration.Cookie);
            Assert.Empty(harness.OwnedRegistrations);
        }

        [Fact]
        public void RevokeFailure_DoesNotCreateFalseCleanState()
        {
            var first = new InMemoryRegistration("first")
            {
                RevokeSucceeds = false
            };
            var second = new InMemoryRegistration("second");
            var harness = new StartupHarness(first, second)
            {
                ResumeSucceeds = false
            };

            InvalidOperationException actual = Assert.Throws<InvalidOperationException>(
                () => harness.ExecuteStartup());

            Assert.Contains("rollback could not revoke every active registration", actual.Message);
            Assert.Equal(1, harness.RollbackCallCount);
            Assert.Equal(1, first.NativeRevokeCallCount);
            Assert.Equal(1, second.NativeRevokeCallCount);
            Assert.True(first.Active);
            Assert.NotEqual(0u, first.Cookie);
            Assert.False(second.Active);
            Assert.Equal(0u, second.Cookie);
            Assert.Equal(2, harness.OwnedRegistrations.Count);
            Assert.Equal(0, harness.ClearCallCount);
        }

        private sealed class StartupHarness
        {
            private readonly DriverReflection reflection = DriverReflection.Load();
            private uint nextCookie = 1;

            internal StartupHarness(params InMemoryRegistration[] registrations)
            {
                OwnedRegistrations = new List<InMemoryRegistration>(registrations);
            }

            internal List<InMemoryRegistration> OwnedRegistrations { get; }

            internal bool ResumeSucceeds { get; set; } = true;

            internal Exception? ResumeException { get; set; }

            internal int ResumeCallCount { get; private set; }

            internal int RollbackCallCount { get; private set; }

            internal int SuspendCallCount { get; private set; }

            internal int ClearCallCount { get; private set; }

            internal bool ExecuteStartup()
            {
                return reflection.InvokeClassFactoryStartupTransaction(
                    OwnedRegistrations,
                    Register,
                    Resume,
                    ExecuteRollback);
            }

            internal bool ExecuteRollback()
            {
                RollbackCallCount++;

                return reflection.InvokeClassFactoryRollback(
                    OwnedRegistrations,
                    Suspend,
                    Revoke,
                    Clear);
            }

            private bool Register(object registrationValue)
            {
                var registration = (InMemoryRegistration)registrationValue;
                registration.RegisterCallCount++;

                if (registration.RegistrationException != null)
                {
                    throw registration.RegistrationException;
                }

                if (!registration.RegisterSucceeds) return false;

                registration.Cookie = nextCookie++;
                registration.Active = true;
                return true;
            }

            private bool Resume()
            {
                ResumeCallCount++;
                if (ResumeException != null) throw ResumeException;
                return ResumeSucceeds;
            }

            private bool Suspend()
            {
                SuspendCallCount++;
                return true;
            }

            private bool Revoke(object registrationValue)
            {
                var registration = (InMemoryRegistration)registrationValue;
                if (!registration.Active) return true;

                registration.NativeRevokeCallCount++;
                if (!registration.RevokeSucceeds) return false;

                registration.Active = false;
                registration.Cookie = 0;
                return true;
            }

            private void Clear()
            {
                ClearCallCount++;
                OwnedRegistrations.Clear();
            }
        }

        private sealed class InMemoryRegistration
        {
            internal InMemoryRegistration(string name)
            {
                Name = name;
            }

            internal string Name { get; }

            internal bool RegisterSucceeds { get; set; } = true;

            internal Exception? RegistrationException { get; set; }

            internal bool RevokeSucceeds { get; set; } = true;

            internal bool Active { get; set; }

            internal uint Cookie { get; set; }

            internal int RegisterCallCount { get; set; }

            internal int NativeRevokeCallCount { get; set; }
        }
    }
}
