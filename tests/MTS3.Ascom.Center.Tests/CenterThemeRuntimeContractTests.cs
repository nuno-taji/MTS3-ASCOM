using System;
using System.IO;
using System.Reflection;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class CenterThemeRuntimeContractTests
    {
        [Theory]
        [InlineData("Light", "Themes/Light.xaml")]
        [InlineData("Dark", "Themes/Dark.xaml")]
        [InlineData("Night", "Themes/Night.xaml")]
        [InlineData("DeepTeal", "Themes/DeepTeal.xaml")]
        public void
            ThemeResources_MapEveryThemeToItsDictionary(
                string themeName,
                string expectedSource)
        {
            Assembly assembly =
                typeof(MainWindow).Assembly;

            Type? themeType =
                assembly.GetType(
                    "MTS3.Ascom.Center.CenterTheme",
                    false);

            Type? resourcesType =
                assembly.GetType(
                    "MTS3.Ascom.Center.CenterThemeResources",
                    false);

            Assert.NotNull(themeType);

            Assert.True(
                resourcesType != null,
                "GUI-2C RED: CenterThemeResources does not exist.");

            MethodInfo? getResourceSource =
                resourcesType!.GetMethod(
                    "GetResourceSource",
                    BindingFlags.Static |
                    BindingFlags.Public |
                    BindingFlags.NonPublic);

            Assert.True(
                getResourceSource != null,
                "CenterThemeResources.GetResourceSource is required.");

            object theme =
                Enum.Parse(
                    themeType!,
                    themeName);

            string? actual =
                getResourceSource!.Invoke(
                    null,
                    new[]
                    {
                        theme
                    }) as string;

            Assert.Equal(
                expectedSource,
                actual);
        }

        [Fact]
        public void
            ThemePreferences_HasDefaultPerUserCenterSettingsPath()
        {
            Assembly assembly =
                typeof(MainWindow).Assembly;

            Type? preferencesType =
                assembly.GetType(
                    "MTS3.Ascom.Center.CenterThemePreferences",
                    false);

            Assert.NotNull(preferencesType);

            MethodInfo? getDefaultSettingsPath =
                preferencesType!.GetMethod(
                    "GetDefaultSettingsPath",
                    BindingFlags.Static |
                    BindingFlags.Public |
                    BindingFlags.NonPublic);

            Assert.True(
                getDefaultSettingsPath != null,
                "GUI-2C RED: GetDefaultSettingsPath does not exist.");

            string? path =
                getDefaultSettingsPath!.Invoke(
                    null,
                    Array.Empty<object>()) as string;

            Assert.False(
                string.IsNullOrWhiteSpace(path));

            string localAppData =
                Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData);

            string expected =
                Path.Combine(
                    localAppData,
                    "MTS3-ASCOM",
                    "Center",
                    "settings.txt");

            Assert.Equal(
                Path.GetFullPath(expected),
                Path.GetFullPath(path!));
        }

        [Fact]
        public void
            App_ExposesRuntimeThemeApplicationWithoutMainWindowDependency()
        {
            Assembly assembly =
                typeof(MainWindow).Assembly;

            Type appType =
                typeof(App);

            MethodInfo? applyTheme =
                appType.GetMethod(
                    "ApplyTheme",
                    BindingFlags.Instance |
                    BindingFlags.Public |
                    BindingFlags.NonPublic);

            Assert.True(
                applyTheme != null,
                "GUI-2C RED: App.ApplyTheme does not exist.");

            ParameterInfo[] parameters =
                applyTheme!.GetParameters();

            Assert.Single(parameters);

            Assert.Equal(
                "MTS3.Ascom.Center.CenterTheme",
                parameters[0].ParameterType.FullName);

            Assert.Equal(
                typeof(void),
                applyTheme.ReturnType);

            string mainWindowPath =
                FindRepositoryPath(
                    "src",
                    "MTS3.Ascom.Center",
                    "MainWindow.xaml.cs");

            string mainWindowSource =
                File.ReadAllText(mainWindowPath);

            Assert.DoesNotContain(
                "CenterThemeResources",
                mainWindowSource);

            Assert.DoesNotContain(
                "CenterThemePreferences",
                mainWindowSource);
        }

        [Fact]
        public void
            AppStartup_LoadsSavedThemeBeforeNormalUse()
        {
            string appCode =
                FindRepositoryPath(
                    "src",
                    "MTS3.Ascom.Center",
                    "App.xaml.cs");

            string source =
                File.ReadAllText(appCode);

            Assert.Contains(
                "CenterThemePreferences",
                source);

            Assert.Contains(
                "GetDefaultSettingsPath",
                source);

            Assert.Contains(
                ".Load()",
                source);

            Assert.Contains(
                "CenterThemeResources",
                source);

            Assert.Contains(
                "OnStartup",
                source);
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