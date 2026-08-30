using System;
using System.Windows;

namespace MTS3.Ascom.Center
{
    public partial class App : Application
    {
        private readonly CenterThemePreferences themePreferences =
            new CenterThemePreferences(
                CenterThemePreferences.GetDefaultSettingsPath());

        internal CenterTheme CurrentTheme { get; private set; } =
            CenterTheme.Light;

        protected override void OnStartup(
            StartupEventArgs e)
        {
            CenterTheme savedTheme =
                themePreferences.Load();

            ApplyTheme(savedTheme);

            base.OnStartup(e);
        }

        internal void ApplyTheme(
            CenterTheme theme)
        {
            CenterTheme safeTheme =
                Enum.IsDefined(
                    typeof(CenterTheme),
                    theme)
                    ? theme
                    : CenterTheme.Light;

            string resourceSource =
                CenterThemeResources.GetResourceSource(
                    safeTheme);

            var replacement =
                new ResourceDictionary
                {
                    Source =
                        new Uri(
                            resourceSource,
                            UriKind.Relative)
                };

            for (
                int index =
                    Resources.MergedDictionaries.Count - 1;
                index >= 0;
                index--)
            {
                ResourceDictionary existing =
                    Resources.MergedDictionaries[index];

                string existingSource =
                    existing.Source == null
                        ? null
                        : existing.Source.OriginalString;

                if (
                    CenterThemeResources
                        .IsThemeResourceSource(
                            existingSource))
                {
                    Resources.MergedDictionaries.RemoveAt(
                        index);
                }
            }

            Resources.MergedDictionaries.Add(
                replacement);

            CurrentTheme =
                safeTheme;

            themePreferences.Save(
                safeTheme);
        }
    }
}