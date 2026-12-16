using System.Windows;
using System.Windows.Media;

using Wpf.Ui.Appearance;

using Bloxstrap.Models.APIs.Library;

namespace Bloxstrap.Utility
{
    /// <summary>
    /// Applies the Ryven brand colours, or a Library launcher theme on top of them
    /// </summary>
    public static class RyvenTheme
    {
        private static readonly Color Purple = Color.FromRgb(0x7B, 0x1F, 0xE6);

        public static readonly string[] SurfaceKeys = { "background", "sidebarTop", "sidebarMid", "sidebarBottom", "footer", "divider", "chip", "chipBorder" };

        /// <summary>
        /// Parses every colour a theme needs; null if any is missing or malformed, so a bad theme falls back to purple
        /// </summary>
        public static Dictionary<string, Color>? Parse(LibraryTheme? theme)
        {
            if (theme is null)
                return null;

            var colors = new Dictionary<string, Color>();

            foreach (string key in SurfaceKeys.Concat(new[] { "accent", "accentLight", "accentText" }))
            {
                if (!theme.Colors.TryGetValue(key, out string? hex) || !System.Text.RegularExpressions.Regex.IsMatch(hex ?? "", "^#[0-9A-Fa-f]{6}$"))
                    return null;

                colors[key] = (Color)ColorConverter.ConvertFromString(hex);
            }

            return colors;
        }

        public static void Apply(ResourceDictionary dict, bool dark)
        {
            var colors = Parse(App.Settings.Prop.LauncherTheme);

            if (colors is null)
            {
                // Ryven purple; accent text gets a lighter/darker shade so it stays readable on dark/light backgrounds
                if (dark)
                    Accent.Apply(Purple, Color.FromRgb(0x9A, 0x55, 0xF2), Purple, Color.FromRgb(0xC4, 0xA1, 0xFF));
                else
                    Accent.Apply(Purple, Color.FromRgb(0x6B, 0x17, 0xD0), Purple, Color.FromRgb(0x5A, 0x10, 0xB4));
                return;
            }

            var accent = colors["accent"];

            if (!dark)
            {
                // themes are dark palettes; in light mode only the accent changes
                Accent.Apply(accent, accent, accent, accent);
                return;
            }

            Accent.Apply(accent, colors["accentLight"], accent, colors["accentText"]);

            dict["RyvenWindowBackgroundBrush"] = new SolidColorBrush(colors["background"]);
            dict["ApplicationBackgroundColor"] = colors["background"];
            dict["ApplicationBackgroundBrush"] = new SolidColorBrush(colors["background"]);
            dict["RyvenSidebarBrush"] = new LinearGradientBrush(new GradientStopCollection
            {
                new GradientStop(colors["sidebarTop"], 0),
                new GradientStop(colors["sidebarMid"], 0.55),
                new GradientStop(colors["sidebarBottom"], 1)
            }, new Point(0, 0), new Point(0.4, 1));
            dict["RyvenFooterBrush"] = new SolidColorBrush(colors["footer"]);
            dict["RyvenDividerBrush"] = new SolidColorBrush(colors["divider"]);
            dict["RyvenChipBrush"] = new SolidColorBrush(colors["chip"]);
            dict["RyvenChipBorderBrush"] = new SolidColorBrush(colors["chipBorder"]);
        }
    }
}
