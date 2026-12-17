using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using Bloxstrap.Resources;

namespace Bloxstrap.UI.Elements.Dialogs
{
    /// <summary>
    /// Interaction logic for AddFastFlagDialog.xaml
    /// </summary>
    public partial class AddFastFlagDialog
    {
        private Func<string, string, bool> AddSingle { get; }
        private Func<string, bool> ImportJson { get; }

        private record Choice(string Label, string Name, string Example);

        // Legacy examples come from Bloxstrap v2.9.1 FastFlagManager.PresetFlags.
        // Keep these separate from the Player allowlist and automatic graphics profiles.
        private static readonly Choice[] Legacy =
        {
            new("Legacy · Disable post-processing", "FFlagDisablePostFx", "True"),
            new("Legacy · Shadow intensity", "FIntRenderShadowIntensity", "0"),
            new("Legacy · Target frame rate", "DFIntTaskSchedulerTargetFps", "60"),
            new("Legacy · Voxel lighting", "DFFlagDebugRenderForceTechnologyVoxel", "True"),
            new("Legacy · ShadowMap lighting", "FFlagDebugForceFutureIsBrightPhase2", "True"),
            new("Legacy · Future lighting", "FFlagDebugForceFutureIsBrightPhase3", "True"),
            new("Legacy · Terrain texture size", "FIntTerrainArraySliceSize", "256"),
            new("Legacy · Font size padding", "FIntFontSizePadding", "0"),
            new("Legacy · Fullscreen title bar delay", "FIntFullscreenTitleBarTriggerDelayMillis", "1000"),
            new("Legacy · Direct3D 11 feature level 10", "FFlagDebugGraphicsPreferD3D11FL10", "True")
        };

        private static Choice PlayerChoice(string name)
        {
            string example = name switch
            {
                GraphicsProfiles.QualityLevel => "12",
                GraphicsProfiles.MSAA or GraphicsProfiles.TextureLevel => "2",
                GraphicsProfiles.LodDistance => "500",
                GraphicsProfiles.LodDistanceL12 => "1000",
                GraphicsProfiles.LodDistanceL23 => "1500",
                GraphicsProfiles.LodDistanceL34 => "2000",
                "FFlagHandleAltEnterFullscreenManually" => "False",
                _ when name.StartsWith("FInt") => "0",
                _ => "True"
            };
            return new Choice($"Player · {name}", name, example);
        }

        public AddFastFlagDialog(Func<string, string, bool> addSingle, Func<string, bool> importJson)
        {
            AddSingle = addSingle;
            ImportJson = importJson;
            InitializeComponent();
            RiskText.Text = Frontend.UnlistedFlagWarning;
            FlagPicker.ItemsSource = new[] { new Choice("Custom flag", "", "") }
                .Concat(FastFlagManager.AllowedFlags.OrderBy(name => name).Select(PlayerChoice))
                .Concat(Legacy).ToList();
            FlagPicker.SelectedIndex = 0;
        }

        private void FlagPicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (FlagPicker.SelectedItem is not Choice choice)
                return;

            FlagNameTextBox.Text = choice.Name;
            FlagValueTextBox.Text = App.FastFlags.GetValue(choice.Name) ?? choice.Example;
            UpdateHint();
        }

        private void FlagNameChanged(object sender, TextChangedEventArgs e)
        {
            if (RiskPanel is null)
                return;

            if (FlagPicker.SelectedItem is Choice choice && FlagNameTextBox.Text != choice.Name)
                FlagPicker.SelectedIndex = -1;

            UpdateHint();
        }

        private void UpdateHint()
        {
            string name = FlagNameTextBox.Text.Trim();
            bool unlisted = name.Length > 0 && !FastFlagManager.AllowedFlags.Contains(name);
            RiskPanel.Visibility = unlisted ? Visibility.Visible : Visibility.Collapsed;
            FlagHint.Text = name.Length == 0 ? "Use a full flag name and a value, or choose an example above."
                : App.FastFlags.Prop.ContainsKey(name) ? "Already configured. If you change the value, Ryven will ask before replacing it."
                : unlisted ? "Legacy and custom flags may no longer work. Check the value before adding."
                : "On the Player allowlist. Review the value before adding.";
        }

        private void ImportButton_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Filter = $"{Strings.FileTypes_JSONFiles}|*.json"
            };

            if (dialog.ShowDialog() != true)
                return;

            JsonTextBox.Text = File.ReadAllText(dialog.FileName);
        }

        private void OKButton_Click(object sender, RoutedEventArgs e)
        {
            bool accepted = Tabs.SelectedIndex == 0
                ? AddSingle(FlagNameTextBox.Text.Trim(), FlagValueTextBox.Text)
                : ImportJson(JsonTextBox.Text);

            if (accepted)
                Close();
        }
    }
}
