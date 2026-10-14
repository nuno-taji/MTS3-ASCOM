using System;
using System.IO;
using System.Linq;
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

        internal static bool TryGetRegistrationBranch(
            string main,
            out string branch,
            out string normalStartup,
            out int bodyStart)
        {
            branch = "";
            normalStartup = "";
            bodyStart = -1;

            // Preserve offsets while ignoring comments and the string forms
            // used in the current Main.
            string code = Regex.Replace(
                main,
                @"//[^\r\n]*|/\*[\s\S]*?\*/|@""(?:""""|[^""])*""|""(?:\\.|[^""\\])*""",
                match => new string(' ', match.Length));

            Match header = Regex.Match(
                code,
                @"\A\s*static\s+void\s+Main\s*\(\s*string\[\]\s+args\s*\)\s*\{" +
                @"\s*registrationOrUnregistrationCommand\s*=\s*" +
                @"IsRegistrationOrUnregistrationCommand\s*\(\s*args\s*\)\s*;" +
                @"\s*if\s*\(\s*registrationOrUnregistrationCommand\s*\)\s*\{");

            if (!header.Success)
                return false;

            int open = header.Index + header.Length - 1;
            int close = FindClosingBrace(code, open);
            if (close < 0)
                return false;

            bodyStart = open + 1;
            branch = code.Substring(bodyStart, close - bodyStart);
            normalStartup = code.Substring(close + 1);
            return true;
        }

        internal static int FindClosingBrace(string code, int open)
        {
            int depth = 0;

            for (int i = open; i < code.Length; i++)
            {
                if (code[i] == '{')
                    depth++;
                else if (code[i] == '}' && --depth == 0)
                    return i;
            }

            return -1;
        }

        private static bool HasGuardedHardwareRead(string main)
        {
            if (!TryGetRegistrationBranch(
                main, out string branch, out string normalStartup, out _))
            {
                return false;
            }

            return !Regex.IsMatch(
                       branch,
                       @"\b(?:TelescopeHardware|ApplyLoggingLevelToLocalServer)\b")
                   && HasRegistrationEarlyReturn(main)
                   && HasNormalGuardedHardwareRead(normalStartup);
        }

        private static bool HasNormalGuardedHardwareRead(string main)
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
            if (!TryGetRegistrationBranch(
                main, out string branch, out _, out _))
            {
                return false;
            }

            Match tryHeader = Regex.Match(
                branch,
                @"\A\s*Environment\.ExitCode\s*=\s*1\s*;\s*try\s*\{");

            if (!tryHeader.Success)
                return false;

            int open = tryHeader.Index + tryHeader.Length - 1;
            int close = FindClosingBrace(branch, open);
            if (close < 0)
                return false;

            string tryBody = branch.Substring(open + 1, close - open - 1);

            return Regex.Matches(
                       tryBody,
                       @"\bProcessArguments\s*\(\s*args\s*\)").Count == 1
                   && Regex.IsMatch(
                       tryBody,
                       @"\bProcessArguments\s*\(\s*args\s*\)\s*;\s*\z")
                   && Regex.IsMatch(
                       branch,
                       @"\bfinally\s*\{\s*" +
                       @"TryDisposeRegistrationLogger\s*\(\s*\(\s*\)\s*=>\s*" +
                       @"TL\s*\?\.\s*Dispose\s*\(\s*\)\s*\)\s*;" +
                       @"\s*\}\s*return\s*;\s*\z");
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

            // Cover both the registration branch and the
            // normal-startup hardware guard.
            string[] patterns =
            {
                @"if\s*\(\s*registrationOrUnregistrationCommand\s*\)\s*\{",
                @"if\s*\(\s*!IsRegistrationOrUnregistrationCommand\(args\)\s*\)\s*\{"
            };

            foreach (string pattern in patterns)
            {
                var guard = new Regex(pattern);
                Assert.Single(guard.Matches(main).Cast<Match>());

                string broken = guard.Replace(
                    main,
                    match => match.Value.Substring(
                        0, match.Value.Length - 1) + ";{",
                    1);

                Assert.NotEqual(main, broken);
                Assert.False(
                    HasGuardedHardwareRead(broken),
                    "A stray semicolon must invalidate either guard.");
            }
        }

        [Fact]
        public void Main_DispatchRejectsMissingEarlyReturn()
        {
            string main = ReadMain();
            Assert.True(HasRegistrationEarlyReturn(main));

            Assert.True(TryGetRegistrationBranch(
                main, out string branch, out string normalBefore,
                out int bodyStart));

            Match finalReturn = Regex.Match(branch, @"\breturn\s*;\s*\z");
            Assert.True(finalReturn.Success);

            // Remove only the registration branch's terminal return.
            string broken = main.Remove(
                bodyStart + finalReturn.Index,
                finalReturn.Length);

            Assert.NotEqual(main, broken);

            Assert.True(TryGetRegistrationBranch(
                broken, out _, out string normalAfter, out _));
            Assert.Equal(normalBefore, normalAfter);

            Assert.False(
                HasRegistrationEarlyReturn(broken),
                "Removing the registration branch's terminal return " +
                "must be detected even when normal startup is unchanged.");
        }
    }
}
