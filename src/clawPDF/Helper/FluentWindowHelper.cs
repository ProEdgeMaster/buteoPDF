using System.Linq;
using System.Windows;
using clawSoft.clawPDF.Shared.Helper;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;
using Wpf.Ui.Markup;

namespace clawSoft.clawPDF.Helper
{
    /// <summary>
    ///     Shared setup for windows that use the WPF UI (Fluent) look. The WPF UI resource dictionaries are merged
    ///     into each window's own resources, so windows that are not migrated keep the existing theme.
    /// </summary>
    internal static class FluentWindowHelper
    {
        /// <summary>
        ///     True if the application theme setting selects the dark theme (System follows Windows).
        /// </summary>
        public static bool IsDarkThemeSelected()
        {
            switch (ThemeHelper.CurrentTheme)
            {
                case Core.Settings.Enums.Theme.Dark:
                    return true;
                case Core.Settings.Enums.Theme.System:
                    return ThemeHelper.GetCurrentWindowsTheme() == ThemeHelper.WindowsTheme.Dark;
                default:
                    return false;
            }
        }

        public static ApplicationTheme CurrentFluentTheme => IsDarkThemeSelected() ? ApplicationTheme.Dark : ApplicationTheme.Light;

        /// <summary>
        ///     Adds the WPF UI dictionaries to a window that has not loaded its XAML yet.
        /// </summary>
        public static ApplicationTheme AddResources(Window window)
        {
            var theme = CurrentFluentTheme;
            window.Resources.MergedDictionaries.Add(new ThemesDictionary { Theme = theme });
            window.Resources.MergedDictionaries.Add(new ControlsDictionary());
            return theme;
        }

        /// <summary>
        ///     For windows that declare ui:ThemesDictionary and ui:ControlsDictionary in their XAML: selects the
        ///     light or dark colours. Call after InitializeComponent.
        /// </summary>
        public static ApplicationTheme ApplyTheme(Window window)
        {
            var theme = CurrentFluentTheme;
            var themes = window.Resources.MergedDictionaries.OfType<ThemesDictionary>().FirstOrDefault();
            if (themes != null)
                themes.Theme = theme;
            return theme;
        }

        /// <summary>
        ///     Applies the Mica backdrop and the matching light/dark title bar. Call from the Loaded event.
        /// </summary>
        public static void ApplyBackdrop(Window window, ApplicationTheme theme)
        {
            WindowBackgroundManager.UpdateBackground(window, theme, WindowBackdropType.Mica);
        }
    }
}
