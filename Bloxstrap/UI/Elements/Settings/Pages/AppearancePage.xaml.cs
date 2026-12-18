using Bloxstrap.UI.ViewModels.Settings;

using System.Windows.Controls;

namespace Bloxstrap.UI.Elements.Settings.Pages
{
    /// <summary>
    /// Interaction logic for AppearancePage.xaml
    /// </summary>
    public partial class AppearancePage
    {
        public AppearancePage()
        {
            DataContext = new AppearanceViewModel(this);
            InitializeComponent();
            Scenes.ItemsSource = new[] { "Violet dusk", "Northern lights", "Amber coast", "Glacier", "Rosewood" };
            Scenes.SelectedIndex = Math.Clamp(App.Settings.Prop.Landscape, 0, Scenes.Items.Count - 1);
            Scenes.SelectionChanged += (_, _) =>
            {
                App.Settings.Prop.Landscape = Scenes.SelectedIndex;
                LandscapePreview.Refresh();
            };
            Typeface.ItemsSource = Base.WpfUiWindow.Typefaces;
            Typeface.SelectedIndex = Math.Clamp(App.Settings.Prop.InterfaceFont, 0, Typeface.Items.Count - 1);
            Typeface.SelectionChanged += (_, _) =>
            {
                App.Settings.Prop.InterfaceFont = Typeface.SelectedIndex;
                foreach (var window in System.Windows.Application.Current.Windows.OfType<Base.WpfUiWindow>())
                    window.ApplyTypeface();
            };
        }

        public void CustomThemeSelection(object sender, SelectionChangedEventArgs e)
        {
            AppearanceViewModel viewModel = (AppearanceViewModel)DataContext;

            viewModel.SelectedCustomTheme = (string)((ListBox)sender).SelectedItem;
            viewModel.SelectedCustomThemeName = viewModel.SelectedCustomTheme;

            viewModel.OnPropertyChanged(nameof(viewModel.SelectedCustomTheme));
            viewModel.OnPropertyChanged(nameof(viewModel.SelectedCustomThemeName));
        }
    }
}
