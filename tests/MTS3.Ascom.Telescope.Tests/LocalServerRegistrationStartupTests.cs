using System;
using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace MTS3.Ascom.Telescope.Tests
{
    public sealed class LocalServerRegistrationStartupTests
    {
        private const string HardwareRead =
            "TelescopeHardware.CurrentLoggingLevel";

        private static string ReadMain()
        {
            DirectoryInfo? dir =
                new DirectoryInfo(AppContext.BaseDirectory);

            while (dir != null)
            {
                string path = Path.Combine(
                    dir.FullName,
                    "src",
                    "MTS3.Ascom.Telescope",
                    "LocalServer.cs");

                if (File.Exists(path))
                {
                    string source = File.ReadAllText(path);

                    int start = source.IndexOf(
                        "static void Main(string[] args)",
                        StringComparison.Ordinal);

                    Assert.True(start >= 0, "Main not found.");

                    int end = source.IndexOf(
                        "private static bool PopulateListOfAscomDrivers(",
                        start,
                        StringComparison.Ordinal);

                    if (end < 0)
                    {
                        end = source.Length;
                    }

                    return source.Substring(start, end - start);
                }

                dir = dir.Parent;
            }

            throw new InvalidOperationException(
                "Repository source not found.");
        }

        private static bool HasGuardedHardwareRead(string main)
        {
            // Require the opening brace to belong directly to the if.
            // A semicolon between the condition and brace is rejected.
            Match guard = Regex.Match(
                main,
                @"if\s*\(\s*!IsRegistrationOrUnregistrationCommand\(args\)\s*\)\s*\{");

            if (!guard.Success)
            {
                return false;
            }

            int open = guard.Index + guard.Length - 1;
            int depth = 0;
            int close = -1;

            for (int i = open; i < main.Length; i++)
            {
                if (main[i] == '{')
                {
                    depth++;
                }
                else if (main[i] == '}')
                {
                    depth--;
                    if (depth == 0)
                    {
                        close = i;
                        break;
                    }
                }
            }

            if (close <= open)
            {
                return false;
            }

            string body = main.Substring(open, close - open + 1);
            int dispatch = main.IndexOf(
                "ProcessArguments(args)",
                StringComparison.Ordinal);

            if (dispatch <= close)
            {
                return false;
            }

            string beforeDispatch = main.Substring(0, dispatch);
            string outsideGuard =
                beforeDispatch.Remove(guard.Index, close - guard.Index + 1);

            return body.Contains(HardwareRead) &&
                   body.Contains("ApplyLoggingLevelToLocalServer(") &&
                   !outsideGuard.Contains(HardwareRead);
        }

        private static bool HasRegistrationEarlyReturn(string main)
        {
            return Regex.IsMatch(
                main,
                @"if\s*\(\s*!ProcessArguments\(args\)\s*\)\s*return\s*;");
        }

        [Fact]
        public void Main_GuardsHardwareLoggingBeforeArgumentProcessing()
        {
            string main = ReadMain();

            Assert.True(
                HasGuardedHardwareRead(main),
                "Hardware logging must be guarded before dispatch.");
        }

        [Fact]
        public void Main_RegistrationDispatchReturnsBeforeServerStartup()
        {
            string main = ReadMain();

            Assert.True(
                HasRegistrationEarlyReturn(main),
                "Registration dispatch must return when processing ends.");
        }

        [Fact]
        public void Main_GuardRejectsStraySemicolon()
        {
            string main = ReadMain();

            Assert.True(HasGuardedHardwareRead(main));

            Regex guard = new Regex(
                @"if\s*\(\s*!IsRegistrationOrUnregistrationCommand\(args\)\s*\)\s*\{");

            string broken = guard.Replace(
                main,
                match => match.Value.Substring(0, match.Value.Length - 1) + ";{",
                1);

            Assert.NotEqual(main, broken);
            Assert.False(
                HasGuardedHardwareRead(broken),
                "A stray semicolon must invalidate the guard.");
        }

        [Fact]
        public void Main_DispatchRejectsMissingEarlyReturn()
        {
            string main = ReadMain();

            Assert.True(HasRegistrationEarlyReturn(main));

            string broken = Regex.Replace(
                main,
                @"if\s*\(\s*!ProcessArguments\(args\)\s*\)\s*return\s*;",
                "ProcessArguments(args);");

            Assert.NotEqual(main, broken);
            Assert.False(
                HasRegistrationEarlyReturn(broken),
                "Missing early return must be detected.");
        }
    }
}
