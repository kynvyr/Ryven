using System.Windows;

using Bloxstrap.Models.Entities;

namespace Bloxstrap.UI.Elements.Dialogs
{
    /// <summary>
    /// Shown after Roblox closes: rejoin the last server, or switch account first and rejoin with that one
    /// </summary>
    public partial class RejoinDialog
    {
        private readonly ActivityData _game;

        // after switching accounts the join has to go through roblox.com, which uses the account signed in there
        private bool _joinThroughWebsite;

        public RejoinDialog(ActivityData game)
        {
            _game = game;

            InitializeComponent();

            string? name = game.UniverseDetails?.Data?.Name;
            GameText.Text = String.IsNullOrEmpty(name)
                ? "Jump back into the server you just left, or switch to another account first."
                : $"Jump back into your {name} server, or switch to another account first.";
        }

        private void Rejoin_Click(object sender, RoutedEventArgs e)
        {
            if (_joinThroughWebsite && _game.ServerType != Enums.ServerType.Private)
                Utilities.ShellExecute($"https://www.roblox.com/games/start?placeId={_game.PlaceId}&gameInstanceId={_game.JobId}");
            else
                // through Ryven itself, so mods, the frame rate cap and this prompt all apply again
                Process.Start(Paths.Process, $"\"{_game.GetInviteDeeplink(false)}\"");

            Finish();
        }

        private void SwitchAccount_Click(object sender, RoutedEventArgs e)
        {
            // Ryven never handles Roblox logins; switching happens on Roblox's own site
            Utilities.ShellExecute("https://www.roblox.com/login");

            _joinThroughWebsite = true;
            RejoinButton.Content = "Rejoin with that account";
            GameText.Text = "Switch account on roblox.com, then come back and rejoin.";
        }

        private void Close_Click(object sender, RoutedEventArgs e) => Finish();

        private void Finish()
        {
            if (DontAskCheckBox.IsChecked == true)
            {
                App.Settings.Prop.ShowRejoinPrompt = false;
                App.Settings.Save();
            }

            Close();
        }
    }
}
