using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class CenterThemeFoundationContractTests
    {
        private static readonly string[] ThemeNames =
        {
            "Light",
            "Dark",
            "Night",
            "DeepTeal"
        };

        private static readonly string[] RequiredResourceKeys =
        {
            "CenterWindowBackgroundBrush",
            "CenterSurfaceBrush",
            "CenterSurfaceAltBrush",
            "CenterBorderBrush",
            "CenterTextPrimaryBrush",
            "CenterTextSecondaryBrush",
            "CenterAccentBrush",
            "CenterButtonBackgroundBrush",
            "CenterButtonHoverBrush",
            "CenterButtonPressedBrush",
            "CenterStatusNormalBrush",
            "CenterStatusWarningBrush",
            "CenterStatusErrorBrush"
        };

        [Fact]
        public void
            Center_HasFourThemeResourceDictionariesWithSharedContract()
        {
            string themesDirectory =
                FindRepositoryPath(
                    "src",
                    "MTS3.Ascom.Center",
                    "Themes");

            foreach (string themeName in ThemeNames)
            {
                string path =
                    Path.Combine(
                        themesDirectory,
                        themeName + ".xaml");

                Assert.True(
                    File.Exists(path),
                    "GUI-2B RED: missing theme resource: " +
                    path);

                XDocument document =
                    XDocument.Load(path);

                XNamespace x =
                    "http://schemas.microsoft.com/winfx/2006/xaml";

                string[] keys =
                    document
                        .Descendants()
                        .Select(
                            element =>
                                (string?)element.Attribute(
                                    x + "Key"))
                        .Where(
                            key =>
                                !string.IsNullOrWhiteSpace(key))
                        .Cast<string>()
                        .ToArray();

                foreach (string requiredKey
                         in RequiredResourceKeys)
                {
                    Assert.Contains(
                        requiredKey,
                        keys);
                }
            }
        }

        [Fact]
        public void
            App_HasLightThemeAsSafeStartupResource()
        {
            string appXaml =
                FindRepositoryPath(
                    "src",
                    "MTS3.Ascom.Center",
                    "App.xaml");

            XDocument document =
                XDocument.Load(appXaml);

            string[] sources =
                document
                    .Descendants()
                    .Where(
                        element =>
                            element.Name.LocalName ==
                            "ResourceDictionary")
                    .Select(
                        element =>
                            (string?)element.Attribute(
                                "Source"))
                    .Where(
                        source =>
                            !string.IsNullOrWhiteSpace(source))
                    .Cast<string>()
                    .ToArray();

            Assert.Contains(
                "Themes/Light.xaml",
                sources);
        }

        [Fact]
        public void
            ThemeModel_HasExactlyFourPublishedThemeNames()
        {
            Assembly assembly =
                typeof(MainWindow).Assembly;

            Type? themeType =
                assembly.GetType(
                    "MTS3.Ascom.Center.CenterTheme",
                    false);

            Assert.True(
                themeType != null,
                "GUI-2B RED: CenterTheme does not exist.");

            Assert.True(
                themeType!.IsEnum,
                "CenterTheme must be an enum.");

            Assert.Equal(
                ThemeNames,
                Enum.GetNames(themeType));
        }

        [Fact]
        public void
            ThemePreferences_PersistAndFallbackSafely()
        {
            Assembly assembly =
                typeof(MainWindow).Assembly;

            Type? themeType =
                assembly.GetType(
                    "MTS3.Ascom.Center.CenterTheme",
                    false);

            Type? preferencesType =
                assembly.GetType(
                    "MTS3.Ascom.Center.CenterThemePreferences",
                    false);

            Assert.True(
                themeType != null,
                "GUI-2B RED: CenterTheme does not exist.");

            Assert.True(
                preferencesType != null,
                "GUI-2B RED: CenterThemePreferences does not exist.");

            ConstructorInfo? constructor =
                preferencesType!.GetConstructor(
                    BindingFlags.Instance |
                    BindingFlags.Public |
                    BindingFlags.NonPublic,
                    binder: null,
                    types: new[]
                    {
                        typeof(string)
                    },
                    modifiers: null);

            Assert.True(
                constructor != null,
                "CenterThemePreferences(string path) is required.");

            MethodInfo? load =
                preferencesType.GetMethod(
                    "Load",
                    BindingFlags.Instance |
                    BindingFlags.Public |
                    BindingFlags.NonPublic);

            MethodInfo? save =
                preferencesType.GetMethod(
                    "Save",
                    BindingFlags.Instance |
                    BindingFlags.Public |
                    BindingFlags.NonPublic);

            MethodInfo? parse =
                preferencesType.GetMethod(
                    "ParseThemeOrDefault",
                    BindingFlags.Static |
                    BindingFlags.Public |
                    BindingFlags.NonPublic);

            Assert.NotNull(load);
            Assert.NotNull(save);
            Assert.NotNull(parse);

            object light =
                Enum.Parse(
                    themeType!,
                    "Light");

            object night =
                Enum.Parse(
                    themeType!,
                    "Night");

            object deepTeal =
                Enum.Parse(
                    themeType!,
                    "DeepTeal");

            string directory =
                Path.Combine(
                    Path.GetTempPath(),
                    "MTS3-ASCOM-THEME-TEST-" +
                    Guid.NewGuid().ToString("N"));

            string settingsPath =
                Path.Combine(
                    directory,
                    "settings.txt");

            try
            {
                object preferences =
                    constructor!.Invoke(
                        new object[]
                        {
                            settingsPath
                        });

                // Missing settings file -> Light.
                Assert.Equal(
                    light,
                    load!.Invoke(
                        preferences,
                        Array.Empty<object>()));

                Directory.CreateDirectory(directory);

                // Save and restore a real value.
                save!.Invoke(
                    preferences,
                    new[]
                    {
                        night
                    });

                Assert.Equal(
                    night,
                    load.Invoke(
                        preferences,
                        Array.Empty<object>()));

                // Unknown persisted value -> Light.
                File.WriteAllText(
                    settingsPath,
                    "Theme=NotATheme");

                Assert.Equal(
                    light,
                    load.Invoke(
                        preferences,
                        Array.Empty<object>()));

                // Parsing is case-insensitive.
                Assert.Equal(
                    night,
                    parse!.Invoke(
                        null,
                        new object?[]
                        {
                            "night"
                        }));

                Assert.Equal(
                    deepTeal,
                    parse.Invoke(
                        null,
                        new object?[]
                        {
                            "DeepTeal"
                        }));

                // Empty / null values are safe.
                Assert.Equal(
                    light,
                    parse.Invoke(
                        null,
                        new object?[]
                        {
                            ""
                        }));

                Assert.Equal(
                    light,
                    parse.Invoke(
                        null,
                        new object?[]
                        {
                            null
                        }));
            }
            finally
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(
                        directory,
                        true);
                }
            }
        }

        private static string FindRepositoryPath(
            params string[] parts)
        {
            string? found =
                TryFindFrom(
                    Directory.GetCurrentDirectory(),
                    parts);

            if (found != null)
            {
                return found;
            }

            found =
                TryFindFrom(
                    AppContext.BaseDirectory,
                    parts);

            if (found != null)
            {
                return found;
            }

            throw new InvalidOperationException(
                "Repository root could not be located.");
        }

        private static string? TryFindFrom(
            string start,
            string[] parts)
        {
            var directory =
                new DirectoryInfo(start);

            while (directory != null)
            {
                string marker =
                    Path.Combine(
                        directory.FullName,
                        "src",
                        "MTS3.Ascom.Center",
                        "MTS3.Ascom.Center.csproj");

                if (File.Exists(marker))
                {
                    string path =
                        directory.FullName;

                    foreach (string part in parts)
                    {
                        path =
                            Path.Combine(
                                path,
                                part);
                    }

                    return path;
                }

                directory =
                    directory.Parent;
            }

            return null;
        }
    }
}