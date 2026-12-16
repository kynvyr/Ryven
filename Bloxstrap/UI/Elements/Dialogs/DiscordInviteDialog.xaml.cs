using System.Windows;

namespace Bloxstrap.UI.Elements.Dialogs
{
    /// <summary>
    /// Asks once, the first time Ryven's launch window or settings open, whether to join the Ryven Discord
    /// </summary>
    public partial class DiscordInviteDialog
    {
        public const string InviteUrl = StaticContent.DiscordURL;

        public DiscordInviteDialog()
        {
            InitializeComponent();
        }

        /// <summary>
        /// Shows the invite unless it has been shown before; either button counts as seen
        /// </summary>
        public static void ShowOnce()
        {
            if (App.Settings.Prop.ShownDiscordInvite)
                return;

            App.Settings.Prop.ShownDiscordInvite = true;
            App.Settings.Save();

            new DiscordInviteDialog().ShowDialog();
        }

        private void Join_Click(object sender, RoutedEventArgs e)
        {
            Utilities.ShellExecute(InviteUrl);
            Close();
        }

        private void NotNow_Click(object sender, RoutedEventArgs e) => Close();
    }
}
