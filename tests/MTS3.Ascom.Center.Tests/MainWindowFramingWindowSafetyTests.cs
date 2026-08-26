using System;
using System.Collections.Generic;
using System.Reflection;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class MainWindowFramingWindowSafetyTests
    {
        [Fact]
        public void WindowSafetyContract_RequiresPolicyAndWindowOverrides()
        {
            var failures =
                new List<string>();

            const BindingFlags staticFlags =
                BindingFlags.Static |
                BindingFlags.Public |
                BindingFlags.NonPublic;

            const BindingFlags overrideFlags =
                BindingFlags.Instance |
                BindingFlags.NonPublic |
                BindingFlags.DeclaredOnly;

            MethodInfo policy =
                typeof(MainWindow).GetMethod(
                    "ShouldEndFramingPressForWindowSafety",
                    staticFlags,
                    null,
                    new[]
                    {
                        typeof(bool),
                        typeof(bool)
                    },
                    null);

            if (policy == null)
            {
                failures.Add(
                    "Missing pure window-safety policy seam.");
            }
            else
            {
                AssertPolicy(
                    policy,
                    false,
                    false,
                    false);

                AssertPolicy(
                    policy,
                    true,
                    false,
                    true);

                AssertPolicy(
                    policy,
                    false,
                    true,
                    true);

                AssertPolicy(
                    policy,
                    true,
                    true,
                    true);
            }

            MethodInfo onDeactivated =
                typeof(MainWindow).GetMethod(
                    "OnDeactivated",
                    overrideFlags,
                    null,
                    new[]
                    {
                        typeof(EventArgs)
                    },
                    null);

            if (onDeactivated == null)
            {
                failures.Add(
                    "MainWindow does not override OnDeactivated(EventArgs).");
            }

            MethodInfo onStateChanged =
                typeof(MainWindow).GetMethod(
                    "OnStateChanged",
                    overrideFlags,
                    null,
                    new[]
                    {
                        typeof(EventArgs)
                    },
                    null);

            if (onStateChanged == null)
            {
                failures.Add(
                    "MainWindow does not override OnStateChanged(EventArgs).");
            }

            Assert.True(
                failures.Count == 0,
                string.Join(
                    Environment.NewLine,
                    failures));
        }

        private static void AssertPolicy(
            MethodInfo policy,
            bool deactivated,
            bool minimized,
            bool expected)
        {
            object result =
                policy.Invoke(
                    null,
                    new object[]
                    {
                        deactivated,
                        minimized
                    });

            Assert.IsType<bool>(
                result);

            Assert.Equal(
                expected,
                (bool)result);
        }
    }
}
