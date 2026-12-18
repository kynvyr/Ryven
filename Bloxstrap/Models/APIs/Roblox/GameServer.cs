namespace Bloxstrap.Models.APIs.Roblox
{
    /// <summary>
    /// One entry from games.roblox.com/v1/games/{placeId}/servers/Public
    /// </summary>
    public class GameServer
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = null!;

        [JsonPropertyName("playing")]
        public int Playing { get; set; }

        [JsonPropertyName("maxPlayers")]
        public int MaxPlayers { get; set; }

        [JsonPropertyName("fps")]
        public double? Fps { get; set; }

        // Reported by Roblox. This is not a latency measurement from this PC.
        [JsonPropertyName("ping")]
        public int? Ping { get; set; }
    }
}
