using System.Xml.Linq;

namespace Bloxstrap.Models;

internal sealed record NewsItem(string Title, string DateString, string PostURL, string Highlights)
{
    public bool Expanded { get; set; }

    public static List<NewsItem> Parse(string atom)
    {
        XNamespace ns = "http://www.w3.org/2005/Atom";
        var items = new List<NewsItem>();
        foreach (var entry in XDocument.Parse(atom).Root!.Elements(ns + "entry").Take(5))
        {
            string? title = (string?)entry.Element(ns + "title");
            string? url = (string?)entry.Element(ns + "link")?.Attribute("href");
            if (string.IsNullOrWhiteSpace(title) || url == null ||
                !url.StartsWith(StaticContent.NewsURL + "/tag/", StringComparison.OrdinalIgnoreCase))
                continue;

            string date = DateTimeOffset.TryParse((string?)entry.Element(ns + "updated"), out var stamp)
                ? stamp.ToString("d MMMM yyyy") : "";
            string content = (string?)entry.Element(ns + "content") ?? (string?)entry.Element(ns + "summary") ?? "";
            items.Add(new NewsItem(title, date, url, Summarize(content)) { Expanded = items.Count == 0 });
        }
        return items;
    }

    private static string Summarize(string html)
    {
        // Keep the release author's lead phrases. Never render remote HTML in the launcher.
        string text = Regex.Split(html[..Math.Min(html.Length, 40000)],
            @"(?i)<h[23][^>]*>\s*(?:installation|downloads?|checksums?|assets|contributors)")[0];
        text = Regex.Replace(text, @"(?is)<h[1-6]\b[^>]*>.*?</h[1-6]>", "\n");
        text = Regex.Replace(text, @"(?i)</?(?:p|li|br)\b[^>]*>", "\n");
        var changes = new List<string>();
        foreach (string line in text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var lead = Regex.Match(line, @"(?i)^<strong>([^<]{8,90}[.!?])</strong>");
            string plain = WebUtility.HtmlDecode(Regex.Replace(lead.Success ? lead.Groups[1].Value : line, @"<[^>]+>", ""));
            plain = Regex.Replace(plain, @"\s+", " ").Trim();
            if (plain.Length < 6 || plain.StartsWith("Full changelog", StringComparison.OrdinalIgnoreCase))
                continue;
            if (plain.Length > 100)
                plain = plain[..100].TrimEnd() + "…";
            if (!changes.Contains(plain))
                changes.Add(plain);
            if (changes.Count == 3)
                break;
        }
        return changes.Count == 0 ? "Open the full notes for this release." : "•  " + String.Join("\n•  ", changes);
    }
}
