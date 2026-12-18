namespace Bloxstrap
{
    /// <summary>
    /// One-click graphics looks built only from Fast Flags on Roblox's client allowlist
    /// (https://devforum.roblox.com/t/allowlist-for-local-client-configuration-via-fast-flags/3966569).
    /// Flags outside the allowlist are ignored by the Roblox player, so nothing else is used here.
    /// </summary>
    public static class GraphicsProfiles
    {
        public record Profile(string Id, string Name, string Description, string Icon, IReadOnlyDictionary<string, string?> Flags);

        public const string QualityLevel = "DFIntDebugFRMQualityLevelOverride";
        public const string TextureOverride = "DFFlagTextureQualityOverrideEnabled";
        public const string TextureLevel = "DFIntTextureQualityOverride";
        public const string MSAA = "FIntDebugForceMSAASamples";
        public const string GrassMax = "FIntFRMMaxGrassDistance";
        public const string GrassMin = "FIntFRMMinGrassDistance";
        public const string PauseVoxelizer = "DFFlagDebugPauseVoxelizer";
        public const string LodDistance = "DFIntCSGLevelOfDetailSwitchingDistance";
        public const string LodDistanceL12 = "DFIntCSGLevelOfDetailSwitchingDistanceL12";
        public const string LodDistanceL23 = "DFIntCSGLevelOfDetailSwitchingDistanceL23";
        public const string LodDistanceL34 = "DFIntCSGLevelOfDetailSwitchingDistanceL34";

        public const string SkyGray = "FFlagDebugSkyGray";
        public const string PreferD3D11 = "FFlagDebugGraphicsPreferD3D11";
        public const string PreferVulkan = "FFlagDebugGraphicsPreferVulkan";
        public const string PreferOpenGL = "FFlagDebugGraphicsPreferOpenGL";

        /// <summary>
        /// Every flag a profile may set; applying a profile clears the ones it doesn't use
        /// </summary>
        public static readonly string[] ManagedFlags =
        {
            QualityLevel, TextureOverride, TextureLevel, MSAA, GrassMax, GrassMin, PauseVoxelizer,
            LodDistance, LodDistanceL12, LodDistanceL23, LodDistanceL34
        };

        public static readonly IReadOnlyList<Profile> All = new List<Profile>
        {
            new("default", "Roblox Default", "Let Roblox decide. Removes every graphics override.", "ArrowReset24",
                new Dictionary<string, string?>()),

            new("max", "Max Quality", "Highest quality level, sharpest textures, 4x anti-aliasing and far detail. For strong PCs.", "Sparkle24",
                new Dictionary<string, string?>
                {
                    [QualityLevel] = "21",
                    [TextureOverride] = "True",
                    [TextureLevel] = "3",
                    [MSAA] = "4",
                    [LodDistance] = "500",
                    [LodDistanceL12] = "1000",
                    [LodDistanceL23] = "1500",
                    [LodDistanceL34] = "2000"
                }),

            new("balanced", "Balanced", "Good looks with steady frame rates on most PCs.", "Scales24",
                new Dictionary<string, string?>
                {
                    [QualityLevel] = "12",
                    [MSAA] = "2"
                }),

            new("competitive", "Competitive", "Low detail and no grass so players stand out and frame rates stay high.", "Target24",
                new Dictionary<string, string?>
                {
                    [QualityLevel] = "4",
                    [GrassMax] = "0",
                    [GrassMin] = "0"
                }),

            new("potato", "Potato PC", "Everything turned down for old or low-end PCs and laptops.", "Battery224",
                new Dictionary<string, string?>
                {
                    [QualityLevel] = "1",
                    [TextureOverride] = "True",
                    [TextureLevel] = "0",
                    [GrassMax] = "0",
                    [GrassMin] = "0",
                    [PauseVoxelizer] = "True",
                    [LodDistance] = "50",
                    [LodDistanceL12] = "100",
                    [LodDistanceL23] = "150",
                    [LodDistanceL34] = "200"
                })
        };

        // Local presets capture only controls owned by the Graphics page.
        internal static readonly string[] PresetKeys = ManagedFlags.Concat(new[]
        {
            SkyGray, PreferD3D11, PreferVulkan, PreferOpenGL
        }).ToArray();

        public sealed record Preset(string Name, int FramerateCap, Dictionary<string, string?> Values)
        {
            public static Preset Capture(string name) => new(name, App.Settings.Prop.FramerateCap,
                PresetKeys.ToDictionary(key => key, key => App.FastFlags.GetValue(key)));

            public void Apply()
            {
                if (Values is null || !RobloxFramerate.Steps.Contains(FramerateCap))
                    throw new InvalidDataException("This preset has an invalid frame rate or no settings.");

                foreach (string key in PresetKeys)
                    App.FastFlags.SetValue(key, Values.GetValueOrDefault(key));

                App.Settings.Prop.FramerateCap = FramerateCap;
            }
        }

        public static void Apply(Profile profile)
        {
            foreach (string flag in ManagedFlags)
                App.FastFlags.SetValue(flag, profile.Flags.TryGetValue(flag, out string? value) ? value : null);
        }

        /// <summary>
        /// The profile matching the current flags, or null if they've been customised
        /// </summary>
        public static Profile? GetActive()
        {
            return All.FirstOrDefault(profile => ManagedFlags.All(flag =>
            {
                profile.Flags.TryGetValue(flag, out string? expected);
                return String.Equals(App.FastFlags.GetValue(flag), expected, StringComparison.OrdinalIgnoreCase);
            }));
        }
    }
}
