using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Navigation;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;
using Wpf.Ui.Mvvm.Contracts;
using Wpf.Ui.Mvvm.Services;

namespace Bloxstrap.UI.Elements.Base
{
    public abstract class WpfUiWindow : UiWindow
    {
        private readonly IThemeService _themeService = new ThemeService();

        internal static readonly string[] Typefaces = { "System default", "Segoe UI Variable", "Calibri", "Verdana", "Trebuchet MS" };

        internal void ApplyTypeface()
        {
            int index = App.Settings.Prop.InterfaceFont;
            if (index <= 0 || index >= Typefaces.Length)
                ClearValue(FontFamilyProperty);
            else
                FontFamily = new System.Windows.Media.FontFamily(Typefaces[index]);
        }

        public WpfUiWindow()
        {
            ApplyTheme();
            ApplyTypeface();
            Loaded += (_, _) =>
            {
                if (Content is UIElement root)
                    Bloxstrap.UI.Utility.Motion.Reveal(root);
            };
            AddHandler(System.Windows.Controls.Primitives.ButtonBase.ClickEvent,
                new RoutedEventHandler(Bloxstrap.UI.Utility.Motion.Press), true);
        }

        public void ApplyTheme()
        {
            const int customThemeIndex = 2; // index for CustomTheme merged dictionary

            bool dark = App.Settings.Prop.Theme.GetFinal() == Enums.Theme.Dark;

            _themeService.SetTheme(dark ? ThemeType.Dark : ThemeType.Light);

            // there doesn't seem to be a way to query the name for merged dictionaries
            var dict = new ResourceDictionary { Source = new Uri($"pack://application:,,,/UI/Style/{Enum.GetName(App.Settings.Prop.Theme.GetFinal())}.xaml") };

            // Ryven purple, or the Library launcher theme the user picked
            Bloxstrap.Utility.RyvenTheme.Apply(dict, dark);

            Application.Current.Resources.MergedDictionaries[customThemeIndex] = dict;

#if QA_BUILD
            this.BorderBrush = System.Windows.Media.Brushes.Red;
            this.BorderThickness = new Thickness(4);
#endif
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            if (App.Settings.Prop.WPFSoftwareRender || App.LaunchSettings.NoGPUFlag.Active)
            {
                if (PresentationSource.FromVisual(this) is HwndSource hwndSource)
                    hwndSource.CompositionTarget.RenderMode = RenderMode.SoftwareOnly;
            }

            base.OnSourceInitialized(e);
        }

        protected void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
        {
            Utilities.ShellExecute(e.Uri.AbsoluteUri);
        }
    }
}
