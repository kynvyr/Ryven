namespace Bloxstrap.Models
{
    /// <summary>
    /// A shareable .ryven config file
    /// </summary>
    public class RyvenConfig
    {
        public const string FileExtension = ".ryven";

        public const int CurrentVersion = 1;

        [JsonPropertyName("format")]
        public string Format { get; set; } = "ryven-config";

        [JsonPropertyName("version")]
        public int Version { get; set; } = CurrentVersion;

        [JsonPropertyName("name")]
        public string Name { get; set; } = "";

        [JsonPropertyName("fastFlags")]
        public Dictionary<string, string> FastFlags { get; set; } = new();

        /// <summary>Ryven library cursor id, or null for none</summary>
        [JsonPropertyName("cursor")]
        public string? Cursor { get; set; }

        /// <summary>Ryven library font id, or null for none</summary>
        [JsonPropertyName("font")]
        public string? Font { get; set; }

        /// <summary>Ryven library shift lock cursor id, or null for none</summary>
        [JsonPropertyName("shiftLockCursor")]
        public string? ShiftLockCursor { get; set; }

        /// <summary>Ryven library skybox id, or null for none</summary>
        [JsonPropertyName("skybox")]
        public string? Skybox { get; set; }

        private const int MaxFlags = 1000;

        private static readonly Regex FlagNamePattern = new(@"^(?:FFlag|DFFlag|SFFlag|FInt|DFInt|FString|DFString|FLog|DFLog)[A-Za-z0-9_]{1,200}\z");

        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            WriteIndented = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };

        public string Serialize() => JsonSerializer.Serialize(this, SerializerOptions);

        /// <summary>
        /// Parses a config someone else shared, dropping anything that isn't a well-formed flag
        /// </summary>
        public static RyvenConfig Parse(string json)
        {
            var config = JsonSerializer.Deserialize<RyvenConfig>(json, SerializerOptions)
                ?? throw new InvalidDataException("The file is empty.");

            if (config.Format != "ryven-config")
                throw new InvalidDataException("This isn't a Ryven config file.");

            if (config.Version > CurrentVersion)
                throw new InvalidDataException("This config was made with a newer version of Ryven. Update Ryven and try again.");

            if (config.FastFlags.Count > MaxFlags)
                throw new InvalidDataException($"This config has more than {MaxFlags} Fast Flags.");

            config.FastFlags = config.FastFlags
                .Where(x => FlagNamePattern.IsMatch(x.Key) && x.Value is not null && x.Value.Length <= 4096)
                .ToDictionary(x => x.Key, x => x.Value);

            return config;
        }
    }
}
