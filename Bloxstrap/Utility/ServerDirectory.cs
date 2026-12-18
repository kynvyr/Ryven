using System.Security.Cryptography;

namespace Bloxstrap.Utility;

public sealed class ServerDirectory(long placeId)
{
    private sealed record Page(GameServer[] Data, string? NextPageCursor);
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    private readonly Dictionary<Guid, GameServer> _servers = new();
    private readonly HashSet<string> _requested = new(StringComparer.Ordinal);
    private string? _cursor = "";
    public long PlaceId { get; } = placeId > 0 ? placeId : throw new ArgumentOutOfRangeException(nameof(placeId));
    public bool HasMore => _cursor != null;
    public int Count => _servers.Count;

    public async Task LoadNextAsync(HttpClient client, CancellationToken token)
    {
        if (_cursor is not string cursor)
            return;

        string url = $"https://games.roblox.com/v1/games/{PlaceId}/servers/Public?limit=100&excludeFullGames=true";
        if (cursor.Length > 0)
            url += "&cursor=" + Uri.EscapeDataString(cursor);

        using var response = await client.GetAsync(url, token);
        response.EnsureSuccessStatusCode();
        var page = JsonSerializer.Deserialize<Page>(await response.Content.ReadAsStringAsync(token), Options);
        token.ThrowIfCancellationRequested();
        if (page?.Data == null)
            throw new JsonException("Missing server list.");

        foreach (var server in page.Data)
        {
            if (server == null || !Guid.TryParseExact(server.Id, "D", out var id) || id == Guid.Empty)
                continue;

            if (server.Playing < 0 || server.Playing >= server.MaxPlayers)
            {
                _servers.Remove(id);
                continue;
            }

            if (server.Ping is <= 0)
                server.Ping = null;
            _servers[id] = server;
        }

        _requested.Add(cursor);
        _cursor = !string.IsNullOrWhiteSpace(page.NextPageCursor) && !_requested.Contains(page.NextPageCursor)
            ? page.NextPageCursor : null;
    }

    public IEnumerable<GameServer> Ranked(int? maxPing, int seats)
    {
        return _servers.Values
            .Where(s => s.MaxPlayers - s.Playing >= seats && (maxPing == null || s.Ping <= maxPing))
            .OrderBy(s => s.Ping ?? int.MaxValue)
            .ThenByDescending(s => s.MaxPlayers - s.Playing)
            .ThenBy(s => s.Id, StringComparer.Ordinal);
    }
}

// Only reuse a confirmed public session's existing region estimate. Never persist IPs or raw job IDs.
internal static class ServerRegions
{
    internal static string FileName => Path.Combine(Paths.Base, "Cache", "ServerRegions.json");
    internal sealed record Observation(string Location, DateTimeOffset Seen);
    internal static string Key(long place, Guid id) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{place}:{id:D}")));

    internal static Dictionary<string, Observation> Read()
    {
        if (!App.Settings.Prop.ShowServerDetails || !App.Settings.Prop.EnableActivityTracking || !Paths.Initialized)
            return new();
        try
        {
            if (File.Exists(FileName))
            {
                var data = JsonSerializer.Deserialize<Dictionary<string, Observation>>(File.ReadAllText(FileName));
                var now = DateTimeOffset.UtcNow;
                if (data != null)
                    return data.Where(x => x.Value is { Location.Length: > 0 } && x.Value.Seen <= now &&
                        x.Value.Seen > now.AddHours(-6)).OrderByDescending(x => x.Value.Seen).Take(100)
                        .ToDictionary(x => x.Key, x => x.Value);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            App.Logger.WriteException(nameof(ServerRegions), ex);
        }
        return new();
    }

    internal static async Task ObserveAsync(ActivityData activity)
    {
        if (!App.Settings.Prop.ShowServerDetails || !App.Settings.Prop.EnableActivityTracking ||
            !activity.MachineAddressValid || activity.ServerType != ServerType.Public ||
            !Guid.TryParse(activity.JobId, out var id) || id == Guid.Empty || activity.PlaceId <= 0)
            return;
        try
        {
            string? location = await activity.QueryServerLocation();
            if (string.IsNullOrWhiteSpace(location) || !Paths.Initialized)
                return;
            var entries = Read();
            if (entries.Count >= 100)
                entries.Remove(entries.MinBy(pair => pair.Value.Seen).Key);
            entries[Key(activity.PlaceId, id)] = new(location, DateTimeOffset.UtcNow);
            AtomicJson.Write(FileName, JsonSerializer.Serialize(entries), null);
        }
        catch (Exception ex)
        {
            App.Logger.WriteException(nameof(ServerRegions), ex);
        }
    }
}
