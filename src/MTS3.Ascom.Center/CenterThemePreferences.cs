using System;
using System.IO;

namespace MTS3.Ascom.Center
{
    internal sealed class CenterThemePreferences
    {
        private const string ThemePrefix = "Theme=";

        private readonly string settingsPath;

        internal CenterThemePreferences(
            string settingsPath)
        {
            if (string.IsNullOrWhiteSpace(settingsPath))
            {
                throw new ArgumentException(
                    "A settings path is required.",
                    nameof(settingsPath));
            }

            this.settingsPath = settingsPath;
        }

        internal static string GetDefaultSettingsPath()
        {
            return Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData),
                "MTS3-ASCOM",
                "Center",
                "settings.txt");
        }

        internal CenterTheme Load()
        {
            try
            {
                if (!File.Exists(settingsPath))
                {
                    return CenterTheme.Light;
                }

                string text =
                    File.ReadAllText(settingsPath);

                if (text.StartsWith(
                    ThemePrefix,
                    StringComparison.OrdinalIgnoreCase))
                {
                    text =
                        text.Substring(
                            ThemePrefix.Length);
                }

                return ParseThemeOrDefault(text);
            }
            catch (IOException)
            {
                return CenterTheme.Light;
            }
            catch (UnauthorizedAccessException)
            {
                return CenterTheme.Light;
            }
        }

        internal void Save(
            CenterTheme theme)
        {
            try
            {
                CenterTheme safeTheme =
                    Enum.IsDefined(
                        typeof(CenterTheme),
                        theme)
                        ? theme
                        : CenterTheme.Light;

                string directory =
                    Path.GetDirectoryName(
                        settingsPath);

                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(
                        directory);
                }

                File.WriteAllText(
                    settingsPath,
                    ThemePrefix + safeTheme);
            }
            catch (IOException)
            {
                // Theme persistence is non-critical.
                // Center operation must continue.
            }
            catch (UnauthorizedAccessException)
            {
                // Theme persistence is non-critical.
                // Center operation must continue.
            }
        }

        internal static CenterTheme ParseThemeOrDefault(
            string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return CenterTheme.Light;
            }

            CenterTheme parsed;

            if (Enum.TryParse(
                    value.Trim(),
                    true,
                    out parsed) &&
                Enum.IsDefined(
                    typeof(CenterTheme),
                    parsed))
            {
                return parsed;
            }

            return CenterTheme.Light;
        }
    }
}