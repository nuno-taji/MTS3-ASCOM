using System;
using System.Globalization;
using System.Reflection;
using System.Threading;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class LocalServerRegistrationCultureTests
    {
        private static readonly Type ServerType =
            typeof(ASCOM.MtsMTS3Telescope.Telescope.Telescope)
                .Assembly.GetType("ASCOM.LocalServer.Server", true)!;

        [Theory]
        [InlineData("ja-JP")]
        [InlineData("en-US")]
        [InlineData("tr-TR")]
        public void RegistrationCommands_AreCultureIndependent(string culture)
        {
            MethodInfo method = ServerType.GetMethod(
                "IsRegistrationOrUnregistrationCommand",
                BindingFlags.Static | BindingFlags.NonPublic,
                null,
                new[] { typeof(string[]) },
                null)!;

            Assert.NotNull(method);

            string[] commands =
            {
                "/register", "-register", "/regserver", "-regserver",
                "/unregister", "-unregister", "/unregserver", "-unregserver"
            };

            CultureInfo original = Thread.CurrentThread.CurrentCulture;

            try
            {
                Thread.CurrentThread.CurrentCulture =
                    CultureInfo.GetCultureInfo(culture);

                foreach (string command in commands)
                {
                    foreach (string variant in new[]
                    {
                        command,
                        command.ToUpperInvariant(),
                        MixCase(command)
                    })
                    {
                        bool result = (bool)method.Invoke(
                            null,
                            new object[] { new[] { variant } })!;

                        Assert.True(result, $"Not recognized: {culture}, {variant}");
                    }
                }
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = original;
            }
        }

        private static string ReadProcessArgumentsSource()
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

                    Assert.True(start >= 0, "ProcessArguments not found.");

                    int end = source.IndexOf(
                        "#endregion",
                        start,
                        StringComparison.Ordinal);

                    Assert.True(end > start, "Method region end not found.");

                    return source.Substring(start, end - start);
                }

                dir = dir.Parent;
            }

            throw new InvalidOperationException(
                "Repository source not found.");
        }

        private static bool UsesInvariantSwitch(string source)
        {
            return System.Text.RegularExpressions.Regex.IsMatch(
                source,
                @"\bswitch\s*\(\s*args\s*\[\s*0\s*\]\s*\.\s*ToLowerInvariant\s*\(\s*\)\s*\)");
        }

        [Fact]
        public void ProcessArguments_SwitchUsesInvariantLowercase()
        {
            Assert.True(
                UsesInvariantSwitch(ReadProcessArgumentsSource()),
                "ProcessArguments must switch on args[0].ToLowerInvariant().");
        }

        [Fact]
        public void ProcessArguments_RejectsCultureSensitiveSwitch()
        {
            string source = ReadProcessArgumentsSource();
            Assert.True(UsesInvariantSwitch(source));

            string broken = source.Replace(
                "switch (args[0].ToLowerInvariant())",
                "switch (args[0].ToLower())");

            Assert.NotEqual(source, broken);
            Assert.False(UsesInvariantSwitch(broken));
        }

        [Fact]
        public void ProcessArguments_RejectsDiscardedInvariantResult()
        {
            string source = ReadProcessArgumentsSource();
            Assert.True(UsesInvariantSwitch(source));

            string broken = source.Replace(
                "switch (args[0].ToLowerInvariant())",
                "args[0].ToLowerInvariant(); switch (args[0].ToLower())");

            Assert.NotEqual(source, broken);
            Assert.False(UsesInvariantSwitch(broken));
        }
        private static string MixCase(string value)
        {
            char[] chars = value.ToCharArray();

            for (int i = 0; i < chars.Length; i++)
            {
                if (i % 2 == 0)
                    chars[i] = char.ToUpperInvariant(chars[i]);
            }

            return new string(chars);
        }
    }
}
