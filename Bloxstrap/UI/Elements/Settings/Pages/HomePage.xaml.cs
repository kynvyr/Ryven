using System.Windows;
using Bloxstrap.UI.Elements.Dialogs;

namespace Bloxstrap.UI.Elements.Settings.Pages;

public partial class HomePage
{
    private void TileHover(object sender, System.Windows.Input.MouseEventArgs e) => Bloxstrap.UI.Utility.Motion.Hover(sender, e);

    public HomePage() => InitializeComponent();

    private MainWindow OwnerWindow => (MainWindow)Window.GetWindow(this);

    private void Refresh(object sender, RoutedEventArgs e)
    {
        var settings = App.Settings.Prop;
        Games.ItemsSource = settings.Games;
        Presets.ItemsSource = settings.GraphicsPresets;
        if (Presets.SelectedIndex < 0)
            Presets.SelectedIndex = 0;
        Motion.IsChecked = settings.ReduceMotion;
        var fps = settings.FramerateCap switch
        {
            0 => "Roblox frame rate",
            RobloxFramerate.NoLimit => "Display refresh rate",
            var value => $"{value} FPS"
        };
        Summary.Text = $"{(settings.UseFastFlagManager ? GraphicsProfiles.GetActive()?.Name ?? "Custom" : "Graphics overrides off")}   ·   {fps}";
        UpdateGames();
    }

    private void UpdateGames()
    {
        var settings = App.Settings.Prop;
        bool presets = settings.GraphicsPresets.Count > 0;
        bool empty = settings.Games.Count == 0;
        Form.Visibility = Hint.Visibility = Visibility.Collapsed;
        Empty.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        Add.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        First.Content = presets ? "+  Add game" : "Create preset";
        EmptyTip.Text = presets ? "Add a game and choose its graphics preset for one-click play."
            : "Save a graphics preset, then link it to a game for one-click play.";
    }

    private void Notice(string text)
    {
        Hint.Text = text;
        Hint.Visibility = Visibility.Visible;
    }

    private void Cancel(object sender, RoutedEventArgs e) => UpdateGames();

    private void AddGame(object sender, RoutedEventArgs e)
    {
        if (App.Settings.Prop.GraphicsPresets.Count == 0)
        {
            Graphics(sender, e);
            return;
        }
        Empty.Visibility = Add.Visibility = Hint.Visibility = Visibility.Collapsed;
        Form.Visibility = Visibility.Visible;
        if (!App.Settings.Prop.UseFastFlagManager)
            Notice("Enable Fast Flag management in Engine Settings to apply graphics overrides.");
        Bloxstrap.UI.Utility.Motion.Reveal(Form, true);
        Place.Focus();
    }

    private void MotionChanged(object sender, RoutedEventArgs e)
    {
        App.Settings.Prop.ReduceMotion = Motion.IsChecked == true;
        LandscapeView.Refresh();
    }
    private void Graphics(object sender, RoutedEventArgs e) => OwnerWindow.Navigate(typeof(GraphicsPage));
    private void Library(object sender, RoutedEventArgs e) => OwnerWindow.Navigate(typeof(LibraryPage));
    private void Diagnostics(object sender, RoutedEventArgs e) => OwnerWindow.Navigate(typeof(DiagnosticsPage));
    private void Servers(object sender, RoutedEventArgs e) => new ServerBrowserDialog { Owner = OwnerWindow }.ShowDialog();

    private void Launch(string args)
    {
        try { Process.Start(Paths.Process, args); }
        catch (Exception ex) { Notice($"Could not launch. {ex.Message}"); }
    }

    private void Play(object sender, RoutedEventArgs e) => Launch("-player");
    private void Studio(object sender, RoutedEventArgs e) => Launch("-studio");
    private void GameServers(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is GameProfile game)
            new ServerBrowserDialog(game.PlaceId) { Owner = OwnerWindow }.ShowDialog();
    }

    private void Join(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is GameProfile game)
        {
            var saved = GameProfiles.Resolve(App.Settings.Prop, game.PlaceId.ToString());
            if (saved == null || OwnerWindow.GameChangesPending)
            {
                Notice("Check the linked preset and save your changes before playing.");
                return;
            }
            Launch($"roblox://experiences/start?placeId={game.PlaceId}");
        }
    }

    private void Unlink(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is GameProfile game)
        {
            App.Settings.Prop.Games.Remove(game);
            UpdateGames();
            Notice("Save to remove this shortcut. Your graphics preset will stay available.");
        }
    }

    private void Link(object sender, RoutedEventArgs e)
    {
        long id = GameProfiles.ParsePlace(Place.Text);
        if (id == 0 || Presets.SelectedItem is not GraphicsProfiles.Preset preset)
        {
            Notice("Enter a Roblox game URL or a positive place ID and choose a preset.");
            return;
        }
        var games = App.Settings.Prop.Games;
        var old = games.FirstOrDefault(g => g.PlaceId == id);
        string label = LabelBox.Text.Trim();
        var item = new GameProfile(id, label.Length == 0 ? old?.Label ?? $"Place {id}" : label, preset.Name);
        if (old == null)
            games.Add(item);
        else
            games[games.IndexOf(old)] = item;
        Place.Clear();
        LabelBox.Clear();
        UpdateGames();
        Notice($"Save to use {preset.Name} for {item.Label}.");
    }
}
