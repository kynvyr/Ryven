using System.Collections.ObjectModel;

namespace Bloxstrap.Models.Persistable
{
    public class Settings
    {
        // bloxstrap configuration
        public BootstrapperStyle BootstrapperStyle { get; set; } = BootstrapperStyle.FluentDialog;
        public BootstrapperIcon BootstrapperIcon { get; set; } = BootstrapperIcon.IconBloxstrap;
        public string BootstrapperTitle { get; set; } = App.ProjectName;
        public string BootstrapperIconCustomLocation { get; set; } = "";
        public Theme Theme { get; set; } = Theme.Default;
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool DeveloperMode { get; set; } = false;
        public bool CheckForUpdates { get; set; } = true;
        public bool ConfirmLaunches { get; set; } = false;
        public string Locale { get; set; } = "nil";
        public bool UseFastFlagManager { get; set; } = true;
        public bool WPFSoftwareRender { get; set; } = false;
        public bool EnableAnalytics { get; set; } = true;
        public bool BackgroundUpdatesEnabled { get; set; } = false;
        public bool DebugDisableVersionPackageCleanup { get; set; } = false;
        public string? SelectedCustomTheme { get; set; } = null;
        public WebEnvironment WebEnvironment { get; set; } = WebEnvironment.Production;
        public bool ShowNewsfeed { get; set; } = true;

        // integration configuration
        public bool EnableActivityTracking { get; set; } = true;
        public bool UseDiscordRichPresence { get; set; } = true;
        public bool DiscordNativeInvites { get; set; } = true;
        public bool DiscordAskToJoin { get; set; }
        public bool HideRPCButtons { get; set; } = true;
        public bool ShowAccountOnRichPresence { get; set; } = false;
        public bool ShowServerDetails { get; set; } = false;
        public ObservableCollection<CustomIntegration> CustomIntegrations { get; set; } = new();

        // mod preset configuration
        public bool UseDisableAppPatch { get; set; } = false;

        // Ryven
        private HashSet<string> _libraryFavorites = new();
        public HashSet<string> LibraryFavorites
        {
            get => _libraryFavorites;
            set
            {
                _libraryFavorites = value ?? new();
                _libraryFavorites.RemoveWhere(key => key?.StartsWith("skyboxes/", StringComparison.Ordinal) == true);
            }
        }

        /// <summary>Launcher colour theme from the Library, stored whole so it works offline. Null is Ryven purple.</summary>
        public Bloxstrap.Models.APIs.Library.LibraryTheme? LauncherTheme { get; set; } = null;

        /// <summary>Roblox frame rate cap written before each launch. 0 leaves Roblox's own setting alone.</summary>
        public int FramerateCap { get; set; } = 0;

        private ObservableCollection<GameProfile> _games = new();
        public ObservableCollection<GameProfile> Games
        {
            get => _games;
            set => _games = new((value ?? new()).Where(g => g != null && g.PlaceId > 0)
                .DistinctBy(g => g.PlaceId));
        }

        public int Landscape { get; set; }
        public int InterfaceFont { get; set; }
        public bool ReduceMotion { get; set; }

        private ObservableCollection<GraphicsProfiles.Preset> _graphicsPresets = new();
        public ObservableCollection<GraphicsProfiles.Preset> GraphicsPresets
        {
            get => _graphicsPresets;
            set => _graphicsPresets = new((value ?? new()).Where(p => p != null && !String.IsNullOrWhiteSpace(p.Name)));
        }

        /// <summary>Offer to rejoin the last server (or switch account) after Roblox closes.</summary>
        public bool ShowRejoinPrompt { get; set; } = true;

        /// <summary>The one-time "join the Ryven Discord" prompt has been shown</summary>
        public bool ShownDiscordInvite { get; set; } = false;
    }
}
