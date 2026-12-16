using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Bloxstrap.UI.Elements.Dialogs
{
    /// <summary>
    /// Lists a game's public servers by ping so you can pick one before joining
    /// </summary>
    public partial class ServerBrowserDialog
    {
        public record ServerRow(string Id, string PingText, Brush PingBrush, string Details);

        private static readonly Brush Good = Frozen(0x3B, 0xC1, 0x6E);
        private static readonly Brush Okay = Frozen(0xF2, 0xB8, 0x3C);
        private static readonly Brush Bad = Frozen(0xE8, 0x4D, 0x5B);
        private static readonly Brush Unknown = Frozen(0x80, 0x80, 0x80);

        private long _placeId;

        public ServerBrowserDialog()
        {
            InitializeComponent();
            Loaded += (_, _) => GameInput.Focus();
        }

        private static Brush Frozen(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        public static long? ParsePlaceId(string input)
        {
            input = input.Trim();

            if (long.TryParse(input, out long id) && id > 0)
                return id;

            var match = Regex.Match(input, @"(?:/games/|placeId=)(\d+)", RegexOptions.IgnoreCase);

            return match.Success && long.TryParse(match.Groups[1].Value, out id) ? id : null;
        }

        private void GameInput_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
                Search_Click(sender, e);
        }

        private async void Search_Click(object sender, RoutedEventArgs e)
        {
            const string LOG_IDENT = "ServerBrowserDialog::Search";

            long? placeId = ParsePlaceId(GameInput.Text);

            if (placeId is null)
            {
                StatusText.Text = "That doesn't look like a game link. Copy it from the game's page on roblox.com.";
                return;
            }

            _placeId = placeId.Value;
            SearchButton.IsEnabled = RefreshButton.IsEnabled = false;
            StatusText.Text = "Looking for servers...";
            ServerList.ItemsSource = null;

            try
            {
                // shortcut: only the first 100 non-full servers Roblox returns, enough to find a good one in big games too
                var servers = await Http.GetJson<ApiArrayResponse<GameServer>>($"https://games.roblox.com/v1/games/{_placeId}/servers/Public?limit=100&excludeFullGames=true");

                var rows = servers.Data
                    .OrderBy(x => x.Ping ?? int.MaxValue)
                    .Select(x => new ServerRow(
                        x.Id,
                        x.Ping is int ping ? $"{ping} ms" : "Ping not known yet",
                        x.Ping switch { null => Unknown, < 80 => Good, < 150 => Okay, _ => Bad },
                        $"{x.Playing} of {x.MaxPlayers} players, {Math.Round(x.Fps)} fps"))
                    .ToList();

                ServerList.ItemsSource = rows;

                string name = await GetGameName(_placeId) ?? "this game";
                StatusText.Text = rows.Count == 0
                    ? $"No open servers in {name} right now."
                    : $"{rows.Count} open servers in {name}";
                RefreshButton.Visibility = Visibility.Visible;
            }
            catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.TooManyRequests)
            {
                StatusText.Text = "Roblox is limiting requests. Wait a few seconds and try again.";
            }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
                StatusText.Text = "Couldn't load servers. Check the link and your connection, then try again.";
            }
            finally
            {
                SearchButton.IsEnabled = RefreshButton.IsEnabled = true;
            }
        }

        private static async Task<string?> GetGameName(long placeId)
        {
            try
            {
                var universe = await Http.GetJson<UniverseIdResponse>($"https://apis.roblox.com/universes/v1/places/{placeId}/universe");
                await UniverseDetails.FetchSingle(universe.UniverseId);
                return UniverseDetails.LoadFromCache(universe.UniverseId)?.Data.Name;
            }
            catch (Exception ex)
            {
                App.Logger.WriteException("ServerBrowserDialog::GetGameName", ex);
                return null;
            }
        }

        private void Join_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not FrameworkElement { Tag: string jobId } || !Guid.TryParse(jobId, out _))
                return;

            // through Ryven itself, so mods and settings apply like a normal launch
            Process.Start(Paths.Process, $"\"roblox://experiences/start?placeId={_placeId}&gameInstanceId={jobId}\"");

            DialogResult = true;
        }
    }
}
