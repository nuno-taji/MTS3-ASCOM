using System;
using System.Reflection;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class LocalServerRegistrationModeTests
    {
        private const string MethodName =
            "IsRegistrationOrUnregistrationCommand";

        private static MethodInfo RequireMethod()
        {
            Type serverType = typeof(
                ASCOM.MtsMTS3Telescope.Telescope.Telescope)
                .Assembly.GetType(
                    "ASCOM.LocalServer.Server",
                    true);

            MethodInfo method = serverType.GetMethod(
                MethodName,
                BindingFlags.Static | BindingFlags.NonPublic,
                null,
                new[] { typeof(string[]) },
                null);

            Assert.NotNull(method);
            Assert.Equal(typeof(bool), method.ReturnType);

            return method;
        }

        [Theory]
        [InlineData("/register")]
        [InlineData("-register")]
        [InlineData("/regserver")]
        [InlineData("-regserver")]
        [InlineData("/unregister")]
        [InlineData("-unregister")]
        [InlineData("/unregserver")]
        [InlineData("-unregserver")]
        [InlineData("/REGISTER")]
        [InlineData("/UNREGISTER")]
        public void RegistrationCommands_AreRecognized(string argument)
        {
            MethodInfo method = RequireMethod();

            bool result = (bool)method.Invoke(
                null,
                new object[] { new[] { argument } });

            Assert.True(result);
        }

        [Fact]
        public void NormalStartup_IsNotRegistration()
        {
            MethodInfo method = RequireMethod();

            string[][] cases =
            {
                Array.Empty<string>(),
                new[] { "-embedding" },
                new[] { "/unknown" }
            };

            foreach (string[] args in cases)
            {
                bool result = (bool)method.Invoke(
                    null,
                    new object[] { args });

                Assert.False(result);
            }
        }
    }
}
