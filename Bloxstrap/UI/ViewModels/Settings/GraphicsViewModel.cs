using System.Windows;
using System.Windows.Input;

using CommunityToolkit.Mvvm.Input;

namespace Bloxstrap.UI.ViewModels.Settings
{
    public enum GraphicsApi
    {
        Automatic,
        Direct3D11,
        Vulkan,
        OpenGL
    }

    public class GraphicsProfileCardViewModel : NotifyPropertyChangedViewModel
    {
        public GraphicsProfiles.Profile Profile { get; init; } = null!;

        public string Name => Profile.Name;

        public string Description => Profile.Description;

        public string Icon => Profile.Icon;

        private bool _isActive;
        public bool IsActive
        {
            get => _isActive;
            set
            {
                _isActive = value;
                OnPropertyChanged(nameof(IsActive));
            }
        }

        public ICommand ApplyCommand { get; init; } = null!;
    }

    public class GraphicsViewModel : NotifyPropertyChangedViewModel
    {
        private static readonly IReadOnlyDictionary<GraphicsApi, string?> ApiFlags = new Dictionary<GraphicsApi, string?>
        {
            [GraphicsApi.Automatic] = null,
            [GraphicsApi.Direct3D11] = GraphicsProfiles.PreferD3D11,
            [GraphicsApi.Vulkan] = GraphicsProfiles.PreferVulkan,
            [GraphicsApi.OpenGL] = GraphicsProfiles.PreferOpenGL
        };

        public List<GraphicsProfileCardViewModel> Profiles { get; }

        public string ActiveProfileText => GraphicsProfiles.GetActive()?.Name ?? "Custom";

        public Visibility FastFlagsDisabledVisibility => App.Settings.Prop.UseFastFlagManager ? Visibility.Collapsed : Visibility.Visible;

        public GraphicsViewModel()
        {
            Profiles = GraphicsProfiles.All.Select(profile => new GraphicsProfileCardViewModel
            {
                Profile = profile,
                ApplyCommand = new RelayCommand(() => ApplyProfile(profile))
            }).ToList();

            RefreshActive();
        }

        private void ApplyProfile(GraphicsProfiles.Profile profile)
        {
            GraphicsProfiles.Apply(profile);
            RefreshActive();
        }

        private void RefreshActive()
        {
            var active = GraphicsProfiles.GetActive();

            foreach (var card in Profiles)
                card.IsActive = card.Profile == active;

            OnPropertyChanged(nameof(ActiveProfileText));
            OnPropertyChanged(nameof(QualityLevel));
            OnPropertyChanged(nameof(QualityLevelText));
        }

        public IEnumerable<GraphicsApi> GraphicsApis => Enum.GetValues<GraphicsApi>();

        public GraphicsApi SelectedGraphicsApi
        {
            get => ApiFlags.FirstOrDefault(x => x.Value is not null && App.FastFlags.GetValue(x.Value) == "True").Key;
            set
            {
                // the three prefer-flags are mutually exclusive
                foreach (var flag in ApiFlags.Values.OfType<string>())
                    App.FastFlags.SetValue(flag, flag == ApiFlags[value] ? "True" : null);
            }
        }

        /// <summary>
        /// 0 means Roblox decides; 1-21 are Roblox's graphics quality levels
        /// </summary>
        public int QualityLevel
        {
            get => int.TryParse(App.FastFlags.GetValue(GraphicsProfiles.QualityLevel), out int level) ? level : 0;
            set
            {
                App.FastFlags.SetValue(GraphicsProfiles.QualityLevel, value > 0 ? value.ToString() : null);
                RefreshActive();
            }
        }

        public string QualityLevelText => QualityLevel > 0 ? $"Level {QualityLevel} of 21" : "Automatic";

        /// <summary>Slider position in RobloxFramerate.Steps</summary>
        public int FramerateStep
        {
            get => Math.Max(0, Array.IndexOf(Bloxstrap.Utility.RobloxFramerate.Steps, App.Settings.Prop.FramerateCap));
            set
            {
                App.Settings.Prop.FramerateCap = Bloxstrap.Utility.RobloxFramerate.Steps[Math.Clamp(value, 0, Bloxstrap.Utility.RobloxFramerate.Steps.Length - 1)];
                OnPropertyChanged(nameof(FramerateStep));
                OnPropertyChanged(nameof(FramerateText));
            }
        }

        public int FramerateMaxStep => Bloxstrap.Utility.RobloxFramerate.Steps.Length - 1;

        public string FramerateText => App.Settings.Prop.FramerateCap switch
        {
            <= 0 => "Roblox's setting",
            Bloxstrap.Utility.RobloxFramerate.NoLimit => $"No limit ({Bloxstrap.Utility.RobloxFramerate.GetMaxRefreshRate()} FPS)",
            int cap => $"{cap} FPS"
        };

        public bool GraySky
        {
            get => App.FastFlags.GetValue(GraphicsProfiles.SkyGray) == "True";
            set => App.FastFlags.SetValue(GraphicsProfiles.SkyGray, value ? "True" : null);
        }
    }
}
