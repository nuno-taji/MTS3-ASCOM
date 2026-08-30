using System;

namespace MTS3.Ascom.Center
{
    internal static class CenterThemeResources
    {
        internal static string GetResourceSource(
            CenterTheme theme)
        {
            switch (theme)
            {
                case CenterTheme.Dark:
                    return "Themes/Dark.xaml";

                case CenterTheme.Night:
                    return "Themes/Night.xaml";

                case CenterTheme.DeepTeal:
                    return "Themes/DeepTeal.xaml";

                case CenterTheme.Light:
                default:
                    return "Themes/Light.xaml";
            }
        }

        internal static bool IsThemeResourceSource(
            string source)
        {
            if (string.IsNullOrWhiteSpace(source))
            {
                return false;
            }

            string normalized =
                source.Replace(
                    '\\',
                    '/');

            return
                string.Equals(
                    normalized,
                    "Themes/Light.xaml",
                    StringComparison.OrdinalIgnoreCase) ||
                string.Equals(
                    normalized,
                    "Themes/Dark.xaml",
                    StringComparison.OrdinalIgnoreCase) ||
                string.Equals(
                    normalized,
                    "Themes/Night.xaml",
                    StringComparison.OrdinalIgnoreCase) ||
                string.Equals(
                    normalized,
                    "Themes/DeepTeal.xaml",
                    StringComparison.OrdinalIgnoreCase);
        }
    }
}