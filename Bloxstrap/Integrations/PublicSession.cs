using DiscordRPC;
using System.Security.Cryptography;

namespace Bloxstrap.Integrations;

// Only public place and instance identifiers ever cross the Discord boundary.
internal readonly record struct PublicSession(long Place, Guid Job)
{
    internal string Secret => FormattableString.Invariant($"ry1:{Place}:{Job:N}");
    internal string PartyId => Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(Secret)));
    internal string Target => FormattableString.Invariant($"placeId={Place}&gameInstanceId={Job:D}");
    internal string WebLink => "https://www.roblox.com/games/start?" + Target;
    internal string PlayerLink => "roblox://experiences/start?" + Target;

    internal static PublicSession? Parse(string? secret)
    {
        if (secret is null || secret.Length > 60) return null;
        var parts = secret.Split(':');
        if (parts.Length != 3 || parts[0] != "ry1" ||
            !long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out long place) ||
            place <= 0 || !Guid.TryParseExact(parts[2], "N", out var job) || job == Guid.Empty)
            return null;
        var result = new PublicSession(place, job);
        return result.Secret == secret ? result : null;
    }

    internal static PublicSession? From(ActivityData data) =>
        data.ServerType == ServerType.Public && data.PlaceId > 0 && string.IsNullOrEmpty(data.AccessCode)
        && Guid.TryParseExact(data.JobId, "D", out var id) && id != Guid.Empty
            ? new PublicSession(data.PlaceId, id) : null;

    private sealed record Page(GameServer[] Data, string? NextPageCursor);
    // Count the actual job, never the universe total. Limit pagination on large experiences.
    internal async Task<GameServer?> FindAsync(HttpClient client, CancellationToken token)
    {
        var seen = new HashSet<string>();
        string? cursor = "";
        for (int i = 0; i < 5 && cursor != null && seen.Add(cursor); i++)
        {
            // Avoid bursts when the target moves between pages on popular experiences.
            if (i > 0) await Task.Delay(TimeSpan.FromSeconds(3), token);
            var url = $"https://games.roblox.com/v1/games/{Place}/servers/Public?limit=100&excludeFullGames=false";
            if (cursor.Length > 0) url += "&cursor=" + Uri.EscapeDataString(cursor);
            using var response = await client.GetAsync(url, token);
            response.EnsureSuccessStatusCode();
            var page = JsonSerializer.Deserialize<Page>(await response.Content.ReadAsStringAsync(token), JsonSerializerOptions.Web);
            if (page?.Data == null) return null;
            foreach (var server in page.Data)
                if (server != null && Guid.TryParseExact(server.Id, "D", out var id) && id == Job)
                    return server.Playing > 0 && server.Playing <= server.MaxPlayers ? server : null;
            cursor = string.IsNullOrWhiteSpace(page.NextPageCursor) ? null : page.NextPageCursor;
        }
        return null;
    }

    internal static void Apply(DiscordRPC.RichPresence presence, ActivityData data, GameServer? stats,
        bool sharing, bool approval, bool native)
    {
        presence.Secrets = null;
        presence.Party = null;
        var buttons = new List<Button>();
        if (From(data) is PublicSession session)
        {
            bool full = stats != null && stats.Playing >= stats.MaxPlayers;
            if (sharing && !approval && !full)
                buttons.Add(new Button { Label = "Join server", Url = session.WebLink });
            if (stats != null)
            {
                presence.Party = new Party
                {
                    ID = session.PartyId, Size = stats.Playing, Max = stats.MaxPlayers,
                    Privacy = sharing && !approval && !full ? Party.PrivacySetting.Public : Party.PrivacySetting.Private
                };
                if (native && sharing && !full)
                    presence.Secrets = new Secrets { JoinSecret = session.Secret };
            }
        }
        buttons.Add(new Button { Label = "See game page", Url = $"https://www.roblox.com/games/{data.PlaceId}" });
        // Discord rejects SET_ACTIVITY if buttons and secrets are both present.
        presence.Buttons = presence.Secrets is null ? buttons.ToArray() : null;
    }
}
