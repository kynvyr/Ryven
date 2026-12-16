namespace Bloxstrap.Models.APIs.Library
{
    /// <summary>
    /// library/index.json in the Ryven repository
    /// </summary>
    public class LibraryIndex
    {
        [JsonPropertyName("version")]
        public int Version { get; set; }

        [JsonPropertyName("fonts")]
        public List<LibraryFont> Fonts { get; set; } = new();

        [JsonPropertyName("cursors")]
        public List<LibraryCursor> Cursors { get; set; } = new();

        /// <summary>
        /// Shift lock cursors; each one's files has a single MouseLockedCursor.png
        /// </summary>
        [JsonPropertyName("shiftlock")]
        public List<LibraryCursor> ShiftLockCursors { get; set; } = new();

        /// <summary>
        /// Skyboxes; each one's files are Roblox's six sky faces, sky512_bk.tex to sky512_up.tex
        /// </summary>
        [JsonPropertyName("skyboxes")]
        public List<LibraryCursor> Skyboxes { get; set; } = new();

        [JsonPropertyName("themes")]
        public List<LibraryTheme> Themes { get; set; } = new();
    }

    /// <summary>
    /// A launcher colour theme. Every colour is a #RRGGBB hex string; themes only recolour Ryven's own windows.
    /// </summary>
    public class LibraryTheme
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = null!;

        [JsonPropertyName("name")]
        public string Name { get; set; } = null!;

        [JsonPropertyName("author")]
        public string Author { get; set; } = "";

        [JsonPropertyName("preview")]
        public string Preview { get; set; } = null!;

        /// <summary>accent, accentLight, accentText, background, sidebarTop, sidebarMid, sidebarBottom, footer, divider, chip, chipBorder</summary>
        [JsonPropertyName("colors")]
        public Dictionary<string, string> Colors { get; set; } = new();
    }

    public class LibraryFont
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = null!;

        [JsonPropertyName("name")]
        public string Name { get; set; } = null!;

        [JsonPropertyName("author")]
        public string Author { get; set; } = "";

        [JsonPropertyName("license")]
        public string License { get; set; } = "";

        [JsonPropertyName("file")]
        public string File { get; set; } = null!;

        [JsonPropertyName("preview")]
        public string Preview { get; set; } = null!;
    }

    public class LibraryCursor
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = null!;

        [JsonPropertyName("name")]
        public string Name { get; set; } = null!;

        [JsonPropertyName("author")]
        public string Author { get; set; } = "";

        [JsonPropertyName("preview")]
        public string Preview { get; set; } = null!;

        /// <summary>
        /// Roblox cursor file name (ArrowCursor.png, ArrowFarCursor.png, or MouseLockedCursor.png for shift lock) to library path
        /// </summary>
        [JsonPropertyName("files")]
        public Dictionary<string, string> Files { get; set; } = new();
    }
}
