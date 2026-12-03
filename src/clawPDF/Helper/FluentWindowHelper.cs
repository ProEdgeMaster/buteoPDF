using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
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
            ApplyAccentColors(window, theme);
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
            ApplyAccentColors(window, theme);
            return theme;
        }

        /// <summary>
        ///     The WPF UI theme dictionaries define the primary (accent) button as transparent with black text and expect
        ///     the application to supply the accent colours. This sets the accent button palette on the window, derived
        ///     from the Windows accent colour and adjusted so that the text keeps a contrast of at least 4.5:1
        ///     (light theme: dark accent with white text; dark theme: light accent with black text).
        /// </summary>
        private static void ApplyAccentColors(Window window, ApplicationTheme theme)
        {
            var accent = ApplicationAccentColorManager.GetColorizationColor();
            if (accent.A == 0 || (accent.R == 0 && accent.G == 0 && accent.B == 0))
                accent = Color.FromRgb(0x00, 0x78, 0xD4);
            accent.A = 255;

            var dark = theme == ApplicationTheme.Dark;
            var text = dark ? Colors.Black : Colors.White;

            var normal = Adjust(accent, text, dark);
            var hover = Blend(normal, dark ? Colors.White : Colors.Black, 0.12);
            var pressed = Blend(normal, dark ? Colors.White : Colors.Black, 0.22);
            var pressedText = Blend(text, normal, 0.25);

            SetBrush(window, "AccentButtonBackground", normal);
            SetBrush(window, "AccentButtonBackgroundPointerOver", hover);
            SetBrush(window, "AccentButtonBackgroundPressed", pressed);
            SetBrush(window, "AccentButtonBorderBrush", normal);
            SetBrush(window, "AccentButtonBorderBrushPointerOver", hover);
            SetBrush(window, "AccentButtonBorderBrushPressed", pressed);
            SetBrush(window, "AccentButtonForeground", text);
            SetBrush(window, "AccentButtonForegroundPointerOver", text);
            SetBrush(window, "AccentButtonForegroundPressed", pressedText);

            // WCAG 1.4.11: the WPF UI default borders of text boxes, combo boxes and buttons are near-transparent
            // gradients (about 1.2:1). Solid borders with at least 3:1 against the window and the control fill.
            var border = dark ? Color.FromRgb(0x7D, 0x7D, 0x7D) : Color.FromRgb(0x76, 0x76, 0x76);
            SetBrush(window, "ControlElevationBorderBrush", border);
            SetBrush(window, "TextControlElevationBorderBrush", border);

            // Text colour for links: accent colour moved until it has at least 4.5:1 on the window background.
            var background = dark ? Color.FromRgb(0x20, 0x20, 0x20) : Color.FromRgb(0xFA, 0xFA, 0xFA);
            SetBrush(window, "ClawLinkForeground", AdjustAgainst(accent, background, dark));

            // Black line art (logo) needs a light surface in the dark theme.
            SetBrush(window, "ClawLogoBackground", dark ? Color.FromRgb(0xF2, 0xF2, 0xF2) : Color.FromArgb(0, 255, 255, 255));
        }

        private static Color AdjustAgainst(Color accent, Color background, bool towardsWhite)
        {
            var target = towardsWhite ? Colors.White : Colors.Black;
            var color = accent;
            for (var i = 0; i <= 20 && Contrast(color, background) < 4.5; i++)
                color = Blend(accent, target, i * 0.05);
            return color;
        }

        private static void SetBrush(Window window, string key, Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            window.Resources[key] = brush;
        }

        /// <summary>
        ///     Moves the colour towards white (dark theme) or black (light theme) until the text colour has at least 4.5:1.
        /// </summary>
        private static Color Adjust(Color accent, Color text, bool towardsWhite)
        {
            var target = towardsWhite ? Colors.White : Colors.Black;
            var color = accent;
            for (var i = 0; i <= 20 && Contrast(color, text) < 4.5; i++)
                color = Blend(accent, target, i * 0.05);
            return color;
        }

        private static Color Blend(Color from, Color to, double amount)
        {
            Func<byte, byte, byte> mix = (a, b2) => (byte)Math.Round(a + (b2 - a) * amount);
            return Color.FromRgb(mix(from.R, to.R), mix(from.G, to.G), mix(from.B, to.B));
        }

        private static double Luminance(Color c)
        {
            Func<byte, double> f = v =>
            {
                var x = v / 255.0;
                return x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4);
            };
            return 0.2126 * f(c.R) + 0.7152 * f(c.G) + 0.0722 * f(c.B);
        }

        private static double Contrast(Color a, Color b)
        {
            var la = Luminance(a);
            var lb = Luminance(b);
            return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
        }

        /// <summary>
        ///     Marks the window as light or dark (title bar buttons, context menus). The window itself uses an opaque
        ///     background in the theme colour, so text and background always match; the Mica backdrop is not used because
        ///     it follows the DWM dark-mode flag of the window and showed a light surface behind light-on-dark text.
        ///     Call from the Loaded event.
        /// </summary>
        public static void ApplyBackdrop(Window window, ApplicationTheme theme)
        {
            if (theme == ApplicationTheme.Dark)
                WindowBackgroundManager.ApplyDarkThemeToWindow(window);
            else
                WindowBackgroundManager.RemoveDarkThemeFromWindow(window);
        }
    }
}
