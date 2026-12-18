using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

using Bloxstrap.Models.APIs.Library;

namespace Bloxstrap.Utility
{
    /// <summary>
    /// A kind of cursor the library has: where it's cached, which Roblox files it replaces, and where those go.
    /// Size is the image Roblox expects; MaxSide is the biggest an imported picture gets drawn on it.
    /// </summary>
    public sealed record CursorKind(string Folder, string TaskName, string[] FileNames, string ModFolder, int Size, int MaxSide)
    {
        public string ModPath(string fileName) => Path.Combine(Paths.Modifications, ModFolder, fileName);
    }

    /// <summary>
    /// Fonts and cursors hosted in the library/ folder of the Ryven repository
    /// </summary>
    internal static class RyvenLibrary
    {
        public const string BaseUrl = $"https://raw.githubusercontent.com/{App.ProjectRepository}/main/library/";

        public static readonly CursorKind ArrowCursor = new("cursors", "LibraryCursor", new[] { "ArrowCursor.png", "ArrowFarCursor.png" }, @"content\textures\Cursors\KeyboardMouse", 64, 32);

        public static readonly CursorKind ShiftLockCursor = new("shiftlock", "LibraryShiftLock", new[] { "MouseLockedCursor.png" }, @"content\textures", 32, 32);

        /// <summary>
        /// Library id for a cursor the user imported from their own picture; library entries with this id are ignored
        /// </summary>
        public const string CustomId = "custom";

        // Local IDs never enter a shared config or resolve to a network download.
        internal static bool IsLocal(string? id) => id == CustomId || id?.StartsWith("local-", StringComparison.Ordinal) == true;

        internal record LocalCursor(string Id, string Name, string Preview);


        private static readonly byte[][] FontHeaders =
        {
            new byte[] { 0x00, 0x01, 0x00, 0x00 }, // ttf
            new byte[] { 0x4F, 0x54, 0x54, 0x4F }, // otf
            new byte[] { 0x74, 0x74, 0x63, 0x66 }  // ttc
        };

        private static readonly byte[] PngHeader = { 0x89, 0x50, 0x4E, 0x47 };

        private static readonly Regex SafeId = new(@"^[a-z0-9][a-z0-9\-]{0,63}$");

        public static string CacheDirectory => Path.Combine(Paths.Base, "Library");

        public static string CursorDirectory(CursorKind kind, string id) => Path.Combine(CacheDirectory, kind.Folder, AssertId(id));

        public static string FontDirectory(string id) => Path.Combine(CacheDirectory, "fonts", AssertId(id));

        public static string SoundDirectory(string id) => Path.Combine(CacheDirectory, "sounds", AssertId(id));

        public static string ModSoundPath(string fileName) => Path.Combine(Paths.Modifications, @"content\sounds", fileName);

        public static string PreviewUrl(string relativePath) => BaseUrl + AssertRelativePath(relativePath);

        public static Task<LibraryIndex> GetIndex() => Http.GetJson<LibraryIndex>(BaseUrl + "index.json");

        /// <summary>
        /// Downloads a font into the library cache and returns its local path
        /// </summary>
        public static async Task<string> DownloadFont(LibraryFont font)
        {
            string fileName = Path.GetFileName(AssertRelativePath(font.File));
            string local = Path.Combine(FontDirectory(font.Id), fileName);

            if (!File.Exists(local))
            {
                byte[] data = await App.HttpClient.GetByteArrayAsync(BaseUrl + font.File);

                if (!FontHeaders.Any(header => data.Take(4).SequenceEqual(header)))
                    throw new InvalidDataException($"Library font '{font.Id}' is not a TTF/OTF/TTC file");

                Directory.CreateDirectory(Path.GetDirectoryName(local)!);
                await File.WriteAllBytesAsync(local, data);
            }

            return local;
        }

        /// <summary>
        /// Downloads a cursor's images into the library cache and returns the folder
        /// </summary>
        public static async Task<string> DownloadCursor(CursorKind kind, LibraryCursor cursor)
        {
            string dir = CursorDirectory(kind, cursor.Id);

            foreach (string fileName in kind.FileNames)
            {
                if (!cursor.Files.TryGetValue(fileName, out string? remotePath))
                    throw new InvalidDataException($"Library cursor '{cursor.Id}' is missing {fileName}");

                string local = Path.Combine(dir, fileName);

                if (File.Exists(local))
                    continue;

                byte[] data = await App.HttpClient.GetByteArrayAsync(BaseUrl + AssertRelativePath(remotePath));

                if (!data.Take(4).SequenceEqual(PngHeader))
                    throw new InvalidDataException($"Library cursor '{cursor.Id}' file {fileName} is not a PNG");

                Directory.CreateDirectory(dir);
                await File.WriteAllBytesAsync(local, data);
            }

            return dir;
        }

        /// <summary>
        /// Library id of the sound pack currently in the mods folder, if it came from the library
        /// </summary>
        public static string? GetAppliedSoundId()
        {
            string soundsDir = Path.Combine(CacheDirectory, "sounds");

            if (!Directory.Exists(soundsDir))
                return null;

            // packs can share a file, so the applied pack is the one with the most files all in place
            return Directory.GetDirectories(soundsDir)
                .Select(dir => (Id: Path.GetFileName(dir), Files: Directory.GetFiles(dir)))
                .Where(pack => pack.Files.Length > 0 && pack.Files.All(file =>
                {
                    string mod = ModSoundPath(Path.GetFileName(file));
                    return File.Exists(mod) && MD5Hash.FromFile(mod) == MD5Hash.FromFile(file);
                }))
                .OrderByDescending(pack => pack.Files.Length)
                .Select(pack => pack.Id)
                .FirstOrDefault();
        }

        /// <summary>
        /// Library id of the cursor currently in the mods folder, if it came from the library
        /// </summary>
        public static string? GetAppliedCursorId(CursorKind kind)
        {
            string modFile = kind.ModPath(kind.FileNames[0]);
            string cursorsDir = Path.Combine(CacheDirectory, kind.Folder);

            if (!File.Exists(modFile) || !Directory.Exists(cursorsDir))
                return null;

            string modHash = MD5Hash.FromFile(modFile);

            foreach (string dir in Directory.GetDirectories(cursorsDir)
                .Where(path => SafeId.IsMatch(Path.GetFileName(path)))
                .OrderByDescending(path => IsLocal(Path.GetFileName(path))))
            {
                string cached = Path.Combine(dir, kind.FileNames[0]);

                if (File.Exists(cached) && MD5Hash.FromFile(cached) == modHash
                    && kind.FileNames.Skip(1).All(name => MatchesFile(Path.Combine(dir, name), kind.ModPath(name))))
                    return Path.GetFileName(dir);
            }

            return null;
        }

        private static bool MatchesFile(string first, string second) =>
            File.Exists(first) && File.Exists(second) && MD5Hash.FromFile(first) == MD5Hash.FromFile(second);

        // Retired packs may still override the default sky. Never remove a user's replacement.
        internal static void RemoveLegacySky(string cache, string mods)
        {
            if (!Directory.Exists(cache) || !Directory.Exists(mods))
                return;

            string[] packs = Directory.GetDirectories(cache);
            foreach (string face in new[] { "bk", "dn", "ft", "lf", "rt", "up" })
            {
                string name = $"sky512_{face}.tex";
                string target = Path.Combine(mods, name);
                if (!File.Exists(target))
                    continue;

                string hash = MD5Hash.FromFile(target);
                if (packs.Select(pack => Path.Combine(pack, name)).Any(file => File.Exists(file) && MD5Hash.FromFile(file) == hash))
                {
                    Filesystem.AssertReadOnly(target);
                    File.Delete(target);
                }
            }
        }

        public static Bitmap LoadCursorImage(string file)
        {
            if (new FileInfo(file).Length > 20 * 1024 * 1024)
                throw new InvalidDataException("That picture is too big. Pick one under 20 MB.");

            try
            {
                using var source = new Bitmap(file); // animated GIFs give their first frame
                return Trim(source) ?? throw new InvalidDataException("That picture is fully transparent.");
            }
            catch (ArgumentException)
            {
                throw new InvalidDataException("That file isn't a picture Ryven can open. Try a PNG.");
            }
        }

        internal static LocalCursor ImportCursor(CursorKind kind, Bitmap source, CursorOptions options, string name)
        {
            using var normal = RenderCursor(kind, source, options);
            using var png = new MemoryStream();
            normal.Save(png, ImageFormat.Png);
            byte[] bytes = png.ToArray();
            string hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));
            string id = "local-" + hash[..32].ToLowerInvariant();
            string dir = CursorDirectory(kind, id);
            string preview = Path.Combine(dir, "preview.png");
            if (File.Exists(preview) && kind.FileNames.All(file => File.Exists(Path.Combine(dir, file))))
                return ReadLocalCursor(kind, dir, preview);

            // The preview is the completion marker. A failed import leaves existing cursors intact.
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, kind.FileNames[0]), bytes);
            foreach (string file in kind.FileNames.Skip(1))
            {
                using var dim = RenderCursor(kind, source, options, true);
                dim.Save(Path.Combine(dir, file), ImageFormat.Png);
            }
            File.WriteAllText(Path.Combine(dir, "name.txt"), name);
            using var image = Render(source, 160, 120, new CursorOptions(72, .5, .5, options.PixelArt, options.Tint), false);
            image.Save(preview, ImageFormat.Png);
            return new(id, name, preview);
        }

        private static LocalCursor ReadLocalCursor(CursorKind kind, string dir, string preview)
        {
            string path = Path.Combine(dir, "name.txt");
            string fallback = kind == ArrowCursor ? "Custom cursor" : "Custom shift lock";
            string name = File.Exists(path) && new FileInfo(path).Length <= 256 ? File.ReadAllText(path).Trim() : "";
            return new(Path.GetFileName(dir), name.Length == 0 ? fallback : name, preview);
        }

        /// <summary>
        /// Copies a font file the user picked into the cache under the custom id and returns the copy's path
        /// </summary>
        public static string ImportFont(string file)
        {
            if (new FileInfo(file).Length > 50 * 1024 * 1024)
                throw new InvalidDataException("That font file is too big.");

            byte[] data = File.ReadAllBytes(file);

            if (!FontHeaders.Any(header => data.Take(4).SequenceEqual(header)))
                throw new InvalidDataException("That isn't a TTF or OTF font file.");

            string dir = FontDirectory(CustomId);
            Directory.CreateDirectory(dir);

            foreach (string old in Directory.GetFiles(dir))
            {
                try { File.Delete(old); } catch (IOException) { } // Windows may still have the last one open for its preview
            }

            // a new name each time, so a font Windows still has open doesn't get in the way
            string local = Path.Combine(dir, $"font-{DateTime.Now.Ticks}{Path.GetExtension(file).ToLowerInvariant()}");
            File.WriteAllBytes(local, data);
            return local;
        }

        public static string? GetCustomFont() => Directory.Exists(FontDirectory(CustomId))
            ? Directory.GetFiles(FontDirectory(CustomId), "font-*").Where(x => !x.EndsWith(".png")).OrderBy(x => x).LastOrDefault() // the preview sits beside it
            : null;

        internal static IEnumerable<LocalCursor> LocalCursors(CursorKind kind)
        {
            string root = Path.Combine(CacheDirectory, kind.Folder);
            if (!Directory.Exists(root))
                yield break;

            foreach (var dir in Directory.GetDirectories(root).OrderByDescending(Directory.GetCreationTimeUtc))
            {
                string id = Path.GetFileName(dir);
                if (!IsLocal(id) || !SafeId.IsMatch(id) || !kind.FileNames.All(file => File.Exists(Path.Combine(dir, file))))
                    continue;

                string? preview = id == CustomId
                    ? Directory.GetFiles(dir, "preview-*.png").OrderBy(x => x).LastOrDefault()
                    : Path.Combine(dir, "preview.png");
                if (preview != null && File.Exists(preview))
                    yield return ReadLocalCursor(kind, dir, preview);
            }
        }

        /// <summary>
        /// Crops away transparent edges, after shrinking big pictures so this stays quick
        /// </summary>
        internal static Bitmap? Trim(Bitmap source)
        {
            double scale = Math.Min(1, 512.0 / Math.Max(source.Width, source.Height));
            using var small = new Bitmap(Math.Max(1, (int)(source.Width * scale)), Math.Max(1, (int)(source.Height * scale)), PixelFormat.Format32bppArgb);

            using (var g = Graphics.FromImage(small))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(source, 0, 0, small.Width, small.Height);
            }

            int minX = small.Width, minY = small.Height, maxX = -1, maxY = -1;

            for (int y = 0; y < small.Height; y++)
            {
                for (int x = 0; x < small.Width; x++)
                {
                    if (small.GetPixel(x, y).A <= 8)
                        continue;

                    minX = Math.Min(minX, x);
                    minY = Math.Min(minY, y);
                    maxX = Math.Max(maxX, x);
                    maxY = Math.Max(maxY, y);
                }
            }

            if (maxX < 0)
                return null;

            return small.Clone(new Rectangle(minX, minY, maxX - minX + 1, maxY - minY + 1), PixelFormat.Format32bppArgb);
        }

        internal readonly record struct CursorOptions(int Size, double X, double Y, bool PixelArt, int? Tint = null);

        // The game clicks at the canvas centre. Place the chosen pixel there.
        internal static Bitmap RenderCursor(CursorKind kind, Bitmap source, CursorOptions options, bool dim = false)
        {
            options = options with { Size = Math.Clamp(options.Size, 1, kind.MaxSide) };
            if (kind == ShiftLockCursor)
                options = options with { X = .5, Y = .5 };

            return Render(source, kind.Size, kind.Size, options, dim);
        }

        private static Bitmap Render(Bitmap image, int width, int height, CursorOptions options, bool dim)
        {
            int maxSide = options.Size;
            double scale = Math.Min((double)maxSide / image.Width, (double)maxSide / image.Height);
            int w = Math.Max(1, (int)Math.Round(image.Width * scale));
            int h = Math.Max(1, (int)Math.Round(image.Height * scale));
            int anchorX = Math.Clamp((int)(options.X * w), 0, w - 1);
            int anchorY = Math.Clamp((int)(options.Y * h), 0, h - 1);
            var dest = new Rectangle(width / 2 - anchorX, height / 2 - anchorY, w, h);

            var canvas = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            using var g = Graphics.FromImage(canvas);
            g.InterpolationMode = options.PixelArt ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.CompositingQuality = CompositingQuality.HighQuality;

            using var attributes = new ImageAttributes();
            attributes.SetWrapMode(WrapMode.TileFlipXY); // no faint border from resampling past the edges

            if (options.Tint is int rgb)
            {
                var tint = Color.FromArgb(rgb);
                float factor = (dim ? .6f : 1f) / 255f;
                attributes.SetColorMatrix(new ColorMatrix
                {
                    Matrix00 = 0, Matrix11 = 0, Matrix22 = 0,
                    Matrix40 = tint.R * factor, Matrix41 = tint.G * factor, Matrix42 = tint.B * factor
                });
            }
            else if (dim)
            {
                attributes.SetColorMatrix(new ColorMatrix(new[]
                {
                    new float[] { .6f, 0, 0, 0, 0 },
                    new float[] { 0, .6f, 0, 0, 0 },
                    new float[] { 0, 0, .6f, 0, 0 },
                    new float[] { 0, 0, 0, 1, 0 },
                    new float[] { 0, 0, 0, 0, 1 }
                }));
            }

            g.DrawImage(image, dest, 0, 0, image.Width, image.Height, GraphicsUnit.Pixel, attributes);
            return canvas;
        }

        /// <summary>
        /// Library id of the font currently set as the custom font, if it came from the library
        /// </summary>
        public static string? GetAppliedFontId()
        {
            string fontsDir = Path.Combine(CacheDirectory, "fonts");

            if (!File.Exists(Paths.CustomFont) || !Directory.Exists(fontsDir))
                return null;

            string modHash = MD5Hash.FromFile(Paths.CustomFont);

            foreach (string dir in Directory.GetDirectories(fontsDir))
            {
                if (Directory.GetFiles(dir).Any(file => MD5Hash.FromFile(file) == modHash))
                    return Path.GetFileName(dir);
            }

            return null;
        }

        // the index comes from the network, so ids and paths must not be able to escape the cache folder
        private static string AssertId(string id)
        {
            if (!SafeId.IsMatch(id))
                throw new InvalidDataException($"Invalid library id '{id}'");

            return id;
        }

        private static string AssertRelativePath(string path)
        {
            if (String.IsNullOrEmpty(path) || path.Contains("..") || path.Contains('\\') || path.Contains(':') || path.StartsWith('/'))
                throw new InvalidDataException($"Invalid library path '{path}'");

            return path;
        }
    }
}
