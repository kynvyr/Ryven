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

        public System.Collections.ObjectModel.ObservableCollection<GraphicsProfiles.Preset> SavedPresets => App.Settings.Prop.GraphicsPresets;

        private GraphicsProfiles.Preset? _undo;
        public bool CanUndo => _undo != null;

        private GraphicsProfiles.Preset? _selected;
        public GraphicsProfiles.Preset? Selected
        {
            get => _selected;
            set
            {
                _selected = value;
                OnPropertyChanged(nameof(Selected));
                OnPropertyChanged(nameof(HasSelection));
            }
        }

        public bool HasSelection => Selected != null;
        public string PresetName { get; set; } = "";
        public ICommand StoreCommand => new RelayCommand(Store);
        public ICommand RestoreCommand => new RelayCommand(() => Restore(Selected));
        public ICommand UndoCommand => new RelayCommand(() => Restore(_undo, undo: true));
        public ICommand DeleteCommand => new RelayCommand(Delete);

        private void Store()
        {
            string name = PresetName.Trim();
            if (name.Length == 0)
            {
                Frontend.ShowMessageBox("Give this preset a name first.", MessageBoxImage.Information);
                return;
            }

            var previous = SavedPresets.FirstOrDefault(p => String.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
            if (previous != null && Frontend.ShowMessageBox($"Replace the saved settings for {name}?",
                MessageBoxImage.Question, MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                return;

            var preset = GraphicsProfiles.Preset.Capture(name);
            if (previous == null)
                SavedPresets.Add(preset);
            else
                SavedPresets[SavedPresets.IndexOf(previous)] = preset;
            Selected = preset;
            PresetName = "";
            OnPropertyChanged(nameof(PresetName));
        }

        private void Delete()
        {
            var preset = Selected;
            if (preset != null && App.Settings.Prop.Games.Any(g => String.Equals(g.PresetName, preset.Name, StringComparison.OrdinalIgnoreCase)))
            {
                Frontend.ShowMessageBox("Change or unlink this preset on Home first.", MessageBoxImage.Information);
                return;
            }
            if (preset != null && Frontend.ShowMessageBox($"Remove {preset.Name} from your presets? Your current graphics settings will stay the same.",
                MessageBoxImage.Question, MessageBoxButton.YesNo) == MessageBoxResult.Yes)
            {
                SavedPresets.Remove(preset);
                Selected = SavedPresets.FirstOrDefault();
            }
        }

        private void Restore(GraphicsProfiles.Preset? preset, bool undo = false)
        {
            if (preset == null)
                return;

            var previous = GraphicsProfiles.Preset.Capture("");
            try
            {
                preset.Apply();
            }
            catch (InvalidDataException ex)
            {
                Frontend.ShowMessageBox(ex.Message, MessageBoxImage.Warning);
                return;
            }
            _undo = undo ? null : previous;
            RefreshActive();
        }

        public GraphicsViewModel()
        {
            Selected = SavedPresets.FirstOrDefault();
            Profiles = GraphicsProfiles.All.Select(profile => new GraphicsProfileCardViewModel
            {
                Profile = profile,
                ApplyCommand = new RelayCommand(() => ApplyProfile(profile))
            }).ToList();

            RefreshActive();
        }

        private void ApplyProfile(GraphicsProfiles.Profile profile)
        {
            _undo = GraphicsProfiles.Preset.Capture("");
            GraphicsProfiles.Apply(profile);
            RefreshActive();
        }

        private void RefreshActive()
        {
            var active = GraphicsProfiles.GetActive();

            foreach (var card in Profiles)
                card.IsActive = card.Profile == active;

            OnPropertyChanged(nameof(CanUndo));
            OnPropertyChanged(nameof(FramerateStep));
            OnPropertyChanged(nameof(FramerateText));
            OnPropertyChanged(nameof(SelectedGraphicsApi));
            OnPropertyChanged(nameof(GraySky));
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
