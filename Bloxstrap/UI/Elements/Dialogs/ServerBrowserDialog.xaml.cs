using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Bloxstrap.UI.Elements.Dialogs;

public partial class ServerBrowserDialog
{
    public record Row(long Place, Guid Job, string Ping, Brush Color, string Location, string Details);
    private ServerDirectory? _directory;
    private readonly CancellationTokenSource _closed = new();
    private bool _busy;

    public ServerBrowserDialog(long? placeId = null)
    {
        InitializeComponent();
        RegionHint.Text = App.Settings.Prop.ShowServerDetails && App.Settings.Prop.EnableActivityTracking
            ? "Location estimates come from public servers you joined in the last 6 hours. Roblox does not list regions."
            : "For estimates on servers you’ve joined, turn on Enable activity tracking and Query server location in Integrations.";
        Loaded += async (_, _) =>
        {
            GameInput.Focus();
            if (placeId is > 0)
            {
                GameInput.Text = placeId.Value.ToString();
                await SearchAsync(false);
            }
        };
        Closed += (_, _) =>
        {
            _closed.Cancel();
            _closed.Dispose();
        };
    }

    public static long? ParsePlaceId(string input)
    {
        long id = GameProfiles.ParsePlace(input);
        return id > 0 ? id : null;
    }

    private async void GameInput_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && !e.IsRepeat)
        {
            e.Handled = true;
            await SearchAsync(false);
        }
    }

    private async void Search_Click(object sender, RoutedEventArgs e) => await SearchAsync(false);
    private async void More_Click(object sender, RoutedEventArgs e) => await SearchAsync(true);

    private void InputChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        if (_directory == null || ParsePlaceId(GameInput.Text) == _directory.PlaceId)
            return;
        _directory = null;
        ServerList.ItemsSource = null;
        More.Visibility = Visibility.Collapsed;
        SearchButton.Content = "Find";
        StatusText.Text = "";
    }

    private async Task SearchAsync(bool more)
    {
        if (_busy)
            return;
        if (ParsePlaceId(GameInput.Text) is not long place)
        {
            StatusText.Text = "Enter a positive place ID or the game’s roblox.com/games link.";
            return;
        }

        if (!more || _directory == null || _directory.PlaceId != place)
        {
            _directory = new ServerDirectory(place);
            ServerList.ItemsSource = null;
            More.Visibility = Visibility.Collapsed;
        }
        _busy = true;
        GameInput.IsReadOnly = true;
        SearchButton.IsEnabled = More.IsEnabled = ServerList.IsEnabled = Filters.IsEnabled = false;
        StatusText.Text = "Checking open servers on Roblox…";
        try
        {
            await _directory.LoadNextAsync(App.HttpClient, _closed.Token);
            if (_closed.IsCancellationRequested)
                return;
            Present();
            SearchButton.Content = "Refresh";
            More.Visibility = _directory.HasMore ? Visibility.Visible : Visibility.Collapsed;
        }
        catch (OperationCanceledException)
        {
            StatusText.Text = "The request timed out. Try again.";
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.TooManyRequests)
        {
            StatusText.Text = "Roblox is limiting requests. Wait a minute before trying again.";
        }
        catch (HttpRequestException ex) when (ex.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.NotFound)
        {
            StatusText.Text = "Roblox rejected the request. Check the place ID or refresh the list.";
        }
        catch (Exception ex)
        {
            App.Logger.WriteException(nameof(ServerBrowserDialog), ex);
            StatusText.Text = "Could not read the public server list. Check your connection and retry.";
        }
        finally
        {
            _busy = false;
            GameInput.IsReadOnly = false;
            SearchButton.IsEnabled = More.IsEnabled = ServerList.IsEnabled = Filters.IsEnabled = true;
        }
    }

    private void FilterChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!_busy && _directory != null)
            Present();
    }

    private void Present()
    {
        if (_directory is not { } directory)
            return;
        int? cap = PingLimit.SelectedIndex switch { 1 => 50, 2 => 100, 3 => 150, _ => null };
        int seats = FreeSlots.SelectedIndex switch { 1 => 2, 2 => 4, 3 => 8, _ => 1 };
        var regions = ServerRegions.Read();
        var rows = directory.Ranked(cap, seats).Select(s =>
        {
            var id = Guid.Parse(s.Id);
            string? location = regions.Count == 0 ? null : regions.GetValueOrDefault(ServerRegions.Key(directory.PlaceId, id))?.Location;
            string stats = $"{s.Playing}/{s.MaxPlayers} players   ·   {s.MaxPlayers - s.Playing} free";
            if (s.Fps is > 0)
                stats += $"   ·   {s.Fps:0} FPS";
            return new Row(directory.PlaceId, id, s.Ping is int ms ? $"{ms} ms" : "No ping",
                s.Ping switch { null => Brushes.Gray, < 80 => Brushes.MediumSeaGreen, < 150 => Brushes.DarkGoldenrod, _ => Brushes.IndianRed },
                location == null ? $"Server {s.Id[..6]}   ·   Region unknown" : $"Near {location}", stats);
        }).ToList();
        ServerList.ItemsSource = rows;
        StatusText.Text = directory.Count == 0 ? "No open public servers on this page."
            : rows.Count == 0 ? "No matches. Relax the filters or check more servers."
            : $"{rows.Count} of {directory.Count} servers   ·   Lowest reported ping first";
    }

    private void Join_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || sender is not FrameworkElement { DataContext: Row row } || _directory?.PlaceId != row.Place)
            return;
        try
        {
            Process.Start(Paths.Process, $"roblox://experiences/start?placeId={row.Place}&gameInstanceId={row.Job:D}");
            DialogResult = true;
        }
        catch (Exception ex)
        {
            App.Logger.WriteException(nameof(ServerBrowserDialog), ex);
            StatusText.Text = "Ryven could not start the game. Refresh and try again.";
        }
    }
}
