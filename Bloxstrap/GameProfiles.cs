using System.Text.RegularExpressions;
using Bloxstrap.Models.Persistable;

namespace Bloxstrap;

public sealed record GameProfile(long PlaceId, string Label, string PresetName);

public static class GameProfiles
{
    public static long ParsePlace(string? input)
    {
        if (String.IsNullOrWhiteSpace(input) || input.Length > 32768)
            return 0;

        string text = input.Trim();
        for (int i = 0; i < 2 && text.Contains('%'); i++)
            text = Uri.UnescapeDataString(text);

        var match = Regex.Match(text, @"(?:^|/games/|[?&+]placeId=)([0-9]{1,19})(?=$|[/&+#?\s])",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return long.TryParse(match.Groups[1].Value, out long id) ? id : 0;
    }

    public static GraphicsProfiles.Preset? Resolve(Settings settings, string? args)
    {
        long id = ParsePlace(args);
        if (id == 0)
            return null;
        var rule = settings.Games.FirstOrDefault(g => g.PlaceId == id);
        return rule == null ? null : settings.GraphicsPresets.FirstOrDefault(p =>
            String.Equals(rule.PresetName, p.Name, StringComparison.OrdinalIgnoreCase)
            && p.Values != null && RobloxFramerate.Steps.Contains(p.FramerateCap));
    }

    public static string Overlay(string original, GraphicsProfiles.Preset profile)
    {
        var flags = JsonSerializer.Deserialize<Dictionary<string, object>>(original)
            ?? throw new JsonException("Empty client settings");
        foreach (string key in GraphicsProfiles.PresetKeys)
        {
            if (profile.Values.GetValueOrDefault(key) is string value)
                flags[key] = value;
            else
                flags.Remove(key);
        }
        return JsonSerializer.Serialize(flags, new JsonSerializerOptions { WriteIndented = true });
    }
}
