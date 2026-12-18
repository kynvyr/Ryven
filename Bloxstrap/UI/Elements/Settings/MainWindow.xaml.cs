using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;

using Wpf.Ui.Controls.Interfaces;
using Wpf.Ui.Mvvm.Contracts;

using Bloxstrap.UI.ViewModels.Settings;

namespace Bloxstrap.UI.Elements.Settings
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : INavigationWindow
    {
        private void TileHover(object sender, System.Windows.Input.MouseEventArgs e) => Bloxstrap.UI.Utility.Motion.Hover(sender, e);

        private Models.Persistable.WindowState _state => App.State.Prop.SettingsWindow;

        private GameProfile[] _savedGames = App.Settings.Prop.Games.ToArray();
        private (int, int) _savedLook = (App.Settings.Prop.Landscape, App.Settings.Prop.InterfaceFont);
        private bool _savedMotion = App.Settings.Prop.ReduceMotion;
        internal bool GameChangesPending => !_savedGames.SequenceEqual(App.Settings.Prop.Games)
            || !_savedPresets.SequenceEqual(App.Settings.Prop.GraphicsPresets);

        private int _savedCap = App.Settings.Prop.FramerateCap;
        private GraphicsProfiles.Preset[] _savedPresets = App.Settings.Prop.GraphicsPresets.ToArray();
        private readonly HashSet<string> _savedFavorites = new(App.Settings.Prop.LibraryFavorites);

        public MainWindow(bool showAlreadyRunningWarning)
        {
            var viewModel = new MainWindowViewModel();

            viewModel.RequestSaveNoticeEvent += (_, _) =>
            {
                _savedGames = App.Settings.Prop.Games.ToArray();
                _savedLook = (App.Settings.Prop.Landscape, App.Settings.Prop.InterfaceFont);
                _savedMotion = App.Settings.Prop.ReduceMotion;
                _savedCap = App.Settings.Prop.FramerateCap;
                _savedPresets = App.Settings.Prop.GraphicsPresets.ToArray();
                _savedFavorites.Clear();
                _savedFavorites.UnionWith(App.Settings.Prop.LibraryFavorites);
                SettingsSavedSnackbar.Show();
            };
            viewModel.RequestCloseWindowEvent += (_, _) => Close();

            DataContext = viewModel;
            
            InitializeComponent();

            RootNavigation.Navigated += delegate
            {
                PageSearch.Clear();
                Bloxstrap.UI.Utility.Motion.Reveal(RootFrame, true);
            };

            App.Logger.WriteLine("MainWindow", "Initializing settings window");

            if (showAlreadyRunningWarning)
                ShowAlreadyRunningSnackbar();

            LoadState();
        }

        private IEnumerable<Wpf.Ui.Controls.NavigationItem> SidebarPages =>
            RootNavigation.Items.Concat(RootNavigation.Footer).OfType<Wpf.Ui.Controls.NavigationItem>()
                .Where(item => item.PageType != typeof(Pages.FastFlagEditorPage));

        private static string SearchTerms(Type? page) => page switch
        {
            _ when page == typeof(Pages.HomePage) => "games launch play dashboard server",
            _ when page == typeof(Pages.DiagnosticsPage) => "repair reinstall logs backups health rollback downgrade version previous build",
            _ when page == typeof(Pages.GraphicsPage) => "fps frame rate renderer quality presets performance",
            _ when page == typeof(Pages.LibraryPage) => "cursor crosshair fonts themes shift lock",
            _ when page == typeof(Pages.FastFlagsPage) => "fast flags fflags editor",
            _ when page == typeof(Pages.IntegrationsPage) => "discord rich presence tracking",
            _ => ""
        };

        private void FilterPages(object sender, TextChangedEventArgs e)
        {
            if (RootNavigation is null)
                return;

            string query = PageSearch.Text.Trim();
            bool found = false;
            foreach (var item in SidebarPages)
            {
                bool match = item.Content?.ToString()?.Contains(query, StringComparison.CurrentCultureIgnoreCase) == true
                    || item.Tag?.ToString()?.Contains(query, StringComparison.OrdinalIgnoreCase) == true
                    || SearchTerms(item.PageType).Contains(query, StringComparison.OrdinalIgnoreCase);
                item.Visibility = match ? Visibility.Visible : Visibility.Collapsed;
                found |= match;
            }
            NoPages.Visibility = found ? Visibility.Collapsed : Visibility.Visible;
        }

        private void WindowKeyDown(object sender, KeyEventArgs e)
        {
            if (Keyboard.Modifiers == ModifierKeys.Alt && e.SystemKey >= Key.D0 && e.SystemKey <= Key.D9)
            {
                int index = ((int)e.SystemKey - (int)Key.D0 + 9) % 10;
                var target = SidebarPages.ElementAtOrDefault(index);
                if (target?.PageType == null || e.IsRepeat)
                    return;
                e.Handled = true;
                PageSearch.Clear();
                Navigate(target.PageType);
                RootFrame.Focus();
            }
            else if (e.Key == Key.S && Keyboard.Modifiers == ModifierKeys.Control)
            {
                e.Handled = true;
                if (!e.IsRepeat && SaveButton.IsEnabled && SaveButton.Focus())
                    SaveButton.Command?.Execute(null);
            }
            else if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control && RootFrame.Content is Pages.LibraryPage library)
            {
                library.FocusSearch();
                e.Handled = true;
            }
            else if (e.Key == Key.K && Keyboard.Modifiers == ModifierKeys.Control)
            {
                PageSearch.Focus();
                PageSearch.SelectAll();
                e.Handled = true;
            }
            else if (RootGrid.IsKeyboardFocusWithin && e.Key == Key.Escape)
            {
                PageSearch.Clear();
                RootFrame.Focus();
                e.Handled = true;
            }
            else if (PageSearch.IsKeyboardFocusWithin && e.Key is Key.Enter or Key.Down or Key.Up)
            {
                e.Handled = true;
                var matches = SidebarPages.Where(item => item.Visibility == Visibility.Visible);
                var target = e.Key == Key.Up ? matches.LastOrDefault() : matches.FirstOrDefault();
                if (target is null)
                    return;

                if (e.Key != Key.Enter)
                {
                    target.Focus();
                    return;
                }

                if (string.IsNullOrWhiteSpace(PageSearch.Text))
                    return;

                PageSearch.Clear();
                RootFrame.Focus();
                if (target.Command?.CanExecute(null) == true)
                    target.Command.Execute(null);
                else if (target.PageType != null)
                    Navigate(target.PageType);
            }
        }

        public void LoadState()
        {
            if (_state.Left > SystemParameters.VirtualScreenWidth)
                _state.Left = 0;

            if (_state.Top > SystemParameters.VirtualScreenHeight)
                _state.Top = 0;

            if (_state.Width > 0)
                this.Width = _state.Width;

            if (_state.Height > 0)
                this.Height = _state.Height;

            if (_state.Left > 0 && _state.Top > 0)
            {
                this.WindowStartupLocation = WindowStartupLocation.Manual;
                this.Left = _state.Left;
                this.Top = _state.Top;
            }
        }

        private async void ShowAlreadyRunningSnackbar()
        {
            await Task.Delay(500); // wait for everything to finish loading
            AlreadyRunningSnackbar.Show();
        }

        #region INavigationWindow methods

        public Frame GetFrame() => RootFrame;

        public INavigation GetNavigation() => RootNavigation;

        public bool Navigate(Type pageType) => RootNavigation.Navigate(pageType);

        public void SetPageService(IPageService pageService) => RootNavigation.PageService = pageService;

        public void ShowWindow() => Show();

        public void CloseWindow() => Close();

        #endregion INavigationWindow methods

        private void WpfUiWindow_Closing(object sender, CancelEventArgs e)
        {
            if (App.FastFlags.Changed || App.PendingSettingTasks.Any()
                || _savedCap != App.Settings.Prop.FramerateCap
                || _savedLook != (App.Settings.Prop.Landscape, App.Settings.Prop.InterfaceFont)
                || GameChangesPending || _savedMotion != App.Settings.Prop.ReduceMotion
                || !_savedFavorites.SetEquals(App.Settings.Prop.LibraryFavorites))
            {
                var result = Frontend.ShowMessageBox(Strings.Menu_UnsavedChanges, MessageBoxImage.Warning, MessageBoxButton.YesNo);

                if (result != MessageBoxResult.Yes)
                    e.Cancel = true;
            }
            
            _state.Width = this.Width;
            _state.Height = this.Height;

            _state.Top = this.Top;
            _state.Left = this.Left;

            App.State.Save();
        }

        private void WpfUiWindow_Closed(object sender, EventArgs e)
        {
            if (App.LaunchSettings.TestModeFlag.Active)
                LaunchHandler.LaunchRoblox(LaunchMode.Player);
            else
                App.SoftTerminate();
        }
    }
}
