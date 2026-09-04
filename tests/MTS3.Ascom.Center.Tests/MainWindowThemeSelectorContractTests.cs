using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;
using Xunit;

namespace MTS3.Ascom.Center.Tests
{
    public sealed class MainWindowThemeSelectorContractTests
    {
        private static readonly
            (string Name, string Content, string Tag)[] Themes =
            {
                ("ThemeLightButton", "Light", "Light"),
                ("ThemeDarkButton", "Dark", "Dark"),
                ("ThemeNightButton", "Night", "Night"),
                ("ThemeDeepTealButton", "Deep Teal", "DeepTeal")
            };

        [Fact]
        public void
            MainWindow_UsesFourSimpleThemeButtonsInsteadOfComboBox()
        {
            XDocument document =
                LoadMainWindow();

            XNamespace x =
                "http://schemas.microsoft.com/winfx/2006/xaml";

            Assert.DoesNotContain(
                document.Descendants(),
                element =>
                    element.Name.LocalName == "ComboBox" &&
                    string.Equals(
                        (string?)element.Attribute(x + "Name"),
                        "ThemeSelectorComboBox",
                        StringComparison.Ordinal));

            foreach (var expected in Themes)
            {
                XElement button =
                    RequireNamedElement(
                        document,
                        x,
                        "Button",
                        expected.Name);

                Assert.Equal(
                    expected.Content,
                    (string?)button.Attribute("Content"));

                Assert.Equal(
                    expected.Tag,
                    (string?)button.Attribute("Tag"));

                Assert.Equal(
                    "OnThemeButtonClick",
                    (string?)button.Attribute("Click"));

                Assert.Equal(
                    "{DynamicResource CenterButtonStyle}",
                    (string?)button.Attribute("Style"));
            }
        }

        [Fact]
        public void
            MainWindow_CurrentThemeValueDoesNotUseSecondaryLabelForeground()
        {
            XDocument document =
                LoadMainWindow();

            XNamespace x =
                "http://schemas.microsoft.com/winfx/2006/xaml";

            XElement currentTheme =
                RequireNamedElement(
                    document,
                    x,
                    "TextBlock",
                    "CurrentThemeTextBlock");

            XElement currentLabel =
                currentTheme
                    .ElementsBeforeSelf()
                    .Single(
                        element =>
                            element.Name.LocalName ==
                                "TextBlock" &&
                            string.Equals(
                                (string?)element.Attribute(
                                    "Text"),
                                "Current",
                                StringComparison.Ordinal));

            Assert.Equal(
                "{DynamicResource CenterTextSecondaryBrush}",
                (string?)currentLabel.Attribute(
                    "Foreground"));

            Assert.Null(
                (string?)currentTheme.Attribute(
                    "Foreground"));
        }

        [Fact]
        public void
            MainWindow_ContentScrollsFromTopWhenDetailsExpand()
        {
            XDocument document =
                LoadMainWindow();

            XElement window =
                Assert.IsType<XElement>(
                    document.Root);

            XElement scrollViewer =
                Assert.Single(
                    window
                        .Elements()
                        .Where(
                            element =>
                                element.Name.LocalName ==
                                    "ScrollViewer"));

            Assert.Equal(
                "Auto",
                (string?)scrollViewer.Attribute(
                    "VerticalScrollBarVisibility"));

            Assert.Equal(
                "Disabled",
                (string?)scrollViewer.Attribute(
                    "HorizontalScrollBarVisibility"));

            XElement contentGrid =
                Assert.Single(
                    scrollViewer
                        .Elements()
                        .Where(
                            element =>
                                element.Name.LocalName ==
                                    "Grid"));

            Assert.Equal(
                "Top",
                (string?)contentGrid.Attribute(
                    "VerticalAlignment"));
        }

        [Fact]
        public void
            App_ExposesCurrentThemeForSelectorSynchronization()
        {
            Assembly assembly =
                typeof(MainWindow).Assembly;

            Type? appType =
                assembly.GetType(
                    "MTS3.Ascom.Center.App",
                    false);

            Type? themeType =
                assembly.GetType(
                    "MTS3.Ascom.Center.CenterTheme",
                    false);

            Assert.NotNull(appType);
            Assert.NotNull(themeType);

            PropertyInfo? currentTheme =
                appType!.GetProperty(
                    "CurrentTheme",
                    BindingFlags.Instance |
                    BindingFlags.Public |
                    BindingFlags.NonPublic);

            Assert.True(
                currentTheme != null,
                "App.CurrentTheme does not exist.");

            Assert.True(
                currentTheme!.CanRead);

            Assert.Equal(
                themeType,
                currentTheme.PropertyType);
        }

        [Fact]
        public void
            MainWindow_UsesAppThemeEntryPointWithoutOwningInfrastructure()
        {
            string code =
                File.ReadAllText(
                    FindRepositoryPath(
                        "src",
                        "MTS3.Ascom.Center",
                        "MainWindow.xaml.cs"));

            Assert.Contains(
                "OnThemeButtonClick",
                code);

            Assert.Contains(
                "CurrentTheme",
                code);

            Assert.Contains(
                "ApplyTheme",
                code);

            Assert.Contains(
                "CurrentThemeTextBlock",
                code);

            Assert.DoesNotContain(
                "ThemeSelectorComboBox_SelectionChanged",
                code);

            Assert.DoesNotContain(
                "new CenterThemePreferences",
                code);

            Assert.DoesNotContain(
                "CenterThemeResources",
                code);
        }

        private static XDocument LoadMainWindow()
        {
            return XDocument.Load(
                FindRepositoryPath(
                    "src",
                    "MTS3.Ascom.Center",
                    "MainWindow.xaml"));
        }

        private static XElement RequireNamedElement(
            XDocument document,
            XNamespace x,
            string localName,
            string name)
        {
            XElement? element =
                document
                    .Descendants()
                    .SingleOrDefault(
                        candidate =>
                            candidate.Name.LocalName ==
                                localName &&
                            string.Equals(
                                (string?)candidate.Attribute(
                                    x + "Name"),
                                name,
                                StringComparison.Ordinal));

            Assert.True(
                element != null,
                "Required element missing: " +
                name);

            return element!;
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