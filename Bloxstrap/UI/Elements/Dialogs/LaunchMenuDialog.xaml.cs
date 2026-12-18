using Bloxstrap.UI.ViewModels.Dialogs;
using Bloxstrap.UI.ViewModels.Installer;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Wpf.Ui.Mvvm.Interfaces;

namespace Bloxstrap.UI.Elements.Dialogs
{
    /// <summary>
    /// Interaction logic for LaunchMenuDialog.xaml
    /// </summary>
    public partial class LaunchMenuDialog
    {
        private void TileHover(object sender, System.Windows.Input.MouseEventArgs e) => Bloxstrap.UI.Utility.Motion.Hover(sender, e);

        public NextAction CloseAction = NextAction.Terminate;

        private LaunchMenuViewModel ViewModel = new(App.Settings.Prop.ShowNewsfeed);

        public LaunchMenuDialog()
        {
            ViewModel.CloseWindowRequest += (_, closeAction) =>
            {
                CloseAction = closeAction;
                Close();
            };


            DataContext = ViewModel;

            InitializeComponent();

            if (App.Settings.Prop.ShowNewsfeed)
                LoadNews();

            var settings = App.Settings.Prop;
            string fps = settings.FramerateCap switch
            {
                0 => "Auto FPS",
                RobloxFramerate.NoLimit => "Display refresh rate",
                var cap => $"{cap} FPS"
            };
            Profile.Text = $"{(settings.UseFastFlagManager ? GraphicsProfiles.GetActive()?.Name ?? "Custom" : "Overrides off")}   ·   {fps}";
            Linked.ItemsSource = App.Settings.Prop.Games;
            Linked.SelectedIndex = 0;
            if (Linked.Items.Count == 0)
            {
                Shortcuts.Visibility = Visibility.Collapsed;
                Empty.Visibility = Visibility.Visible;
            }
        }

        private void GameServers(object sender, RoutedEventArgs e)
        {
            if (Linked.SelectedItem is GameProfile game && new ServerBrowserDialog(game.PlaceId) { Owner = this }.ShowDialog() == true)
                Close();
        }

        private void StartGame(object sender, RoutedEventArgs e)
        {
            if (Linked.SelectedItem is not GameProfile game)
                return;

            try
            {
                Process.Start(Paths.Process, $"roblox://experiences/start?placeId={game.PlaceId}");
                Close();
            }
            catch (Exception ex)
            {
                Frontend.ShowMessageBox(ex.Message, MessageBoxImage.Warning);
            }
        }

        private void NotesVisibility(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (e.NewValue is true)
                Bloxstrap.UI.Utility.Motion.Reveal((UIElement)sender, true);
        }

        private void RetryNews(object sender, RoutedEventArgs e) => LoadNews();

        private async void LoadNews()
        {
            try
            {
                Retry.Visibility = Visibility.Collapsed;
                NewsMessage.Text = "Loading updates…";
                var items = NewsItem.Parse(await App.HttpClient.GetStringAsync(StaticContent.NewsfeedURL));
                if (items.Count == 0)
                {
                    NewsMessage.Text = "No updates available yet.";
                    Retry.Visibility = Visibility.Visible;
                    return;
                }

                NewsState.Visibility = Visibility.Collapsed;
                ViewModel.Newsfeed = items;
                ViewModel.RaiseNewsLoaded();
            }
            catch (Exception ex)
            {
                NewsMessage.Text = "Couldn’t load updates. You can still use the launcher.";
                Retry.Visibility = Visibility.Visible;
                App.Logger.WriteLine("LaunchMenuDialog::LoadNews", "Failed to fetch news");
                App.Logger.WriteException("LaunchMenuDialog::LoadNews", ex);
            }
        }
    }
}

