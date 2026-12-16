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

        // not a cursor, but applied the same way: library files copied over Roblox's own. Only games using the default sky show it.
        public static readonly CursorKind Skybox = new("skyboxes", "LibrarySkybox",
            new[] { "sky512_bk.tex", "sky512_dn.tex", "sky512_ft.tex", "sky512_lf.tex", "sky512_rt.tex", "sky512_up.tex" },
            @"PlatformContent\pc\textures\sky", 1024, 1024);

        /// <summary>
        /// Library id for a cursor the user imported from their own picture; library entries with this id are ignored
        /// </summary>
        public const string CustomId = "custom";

        private static readonly byte[][] FontHeaders =
        {
            new byte[] { 0x00, 0x01, 0x00, 0x00 }, // ttf
            new byte[] { 0x4F, 0x54, 0x54, 0x4F }, // otf
            new byte[] { 0x74, 0x74, 0x63, 0x66 }  // ttc
        };

        private static readonly byte[] PngHeader = { 0x89, 0x50, 0x4E, 0x47 };

        private static readonly byte[] DdsHeader = { 0x44, 0x44, 0x53, 0x20 }; // "DDS ", Roblox's sky faces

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

                bool isTexture = fileName.EndsWith(".tex");

                if (!data.Take(4).SequenceEqual(isTexture ? DdsHeader : PngHeader))
                    throw new InvalidDataException($"Library item '{cursor.Id}' file {fileName} is not a {(isTexture ? "DDS texture" : "PNG")}");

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

            foreach (string dir in Directory.GetDirectories(cursorsDir))
            {
                string cached = Path.Combine(dir, kind.FileNames[0]);

                if (File.Exists(cached) && MD5Hash.FromFile(cached) == modHash)
                    return Path.GetFileName(dir);
            }

            return null;
        }

        /// <summary>
        /// Turns a picture the user picked into this kind's cursor files, cached under the custom id, and returns a preview path.
        /// Roblox clicks where the image centre is, so an arrow's tip goes on the centre and anything else is centred on it.
        /// </summary>
        public static string ImportCursor(CursorKind kind, string file, bool tipTopLeft)
        {
            if (new FileInfo(file).Length > 20 * 1024 * 1024)
                throw new InvalidDataException("That picture is too big. Pick one under 20 MB.");

            Bitmap trimmed;

            try
            {
                using var source = new Bitmap(file); // animated GIFs give their first frame
                trimmed = Trim(source) ?? throw new InvalidDataException("That picture is fully transparent.");
            }
            catch (ArgumentException)
            {
                throw new InvalidDataException("That file isn't a picture Ryven can open. Try a PNG.");
            }

            using (trimmed)
            {
                string dir = CursorDirectory(kind, CustomId);
                Directory.CreateDirectory(dir);

                for (int i = 0; i < kind.FileNames.Length; i++)
                {
                    // the second arrow file is Roblox's 'far' cursor, a dimmer copy
                    using var cursor = Render(trimmed, kind.Size, kind.Size, kind.MaxSide, tipTopLeft, i > 0);
                    cursor.Save(Path.Combine(dir, kind.FileNames[i]), ImageFormat.Png);
                }

                foreach (string old in Directory.GetFiles(dir, "preview-*.png"))
                {
                    try { File.Delete(old); } catch (IOException) { } // the page may still show it
                }

                // a new name each time, so the page doesn't show a cached copy of the last one
                string preview = Path.Combine(dir, $"preview-{DateTime.Now.Ticks}.png");
                using var image = Render(trimmed, 160, 120, 72, false, false);
                image.Save(preview, ImageFormat.Png);
                return preview;
            }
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

        public static string? GetCustomCursorPreview(CursorKind kind)
        {
            string dir = CursorDirectory(kind, CustomId);

            if (!File.Exists(Path.Combine(dir, kind.FileNames[0])))
                return null;

            return Directory.GetFiles(dir, "preview-*.png").OrderBy(x => x).LastOrDefault();
        }

        /// <summary>
        /// Crops away transparent edges, after shrinking big pictures so this stays quick
        /// </summary>
        private static Bitmap? Trim(Bitmap source)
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

        private static Bitmap Render(Bitmap image, int width, int height, int maxSide, bool tipTopLeft, bool dim)
        {
            double scale = Math.Min((double)maxSide / image.Width, (double)maxSide / image.Height);
            int w = Math.Max(1, (int)Math.Round(image.Width * scale));
            int h = Math.Max(1, (int)Math.Round(image.Height * scale));
            var dest = tipTopLeft
                ? new Rectangle(width / 2, height / 2, w, h)
                : new Rectangle((width - w) / 2, (height - h) / 2, w, h);

            var canvas = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            using var g = Graphics.FromImage(canvas);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.CompositingQuality = CompositingQuality.HighQuality;

            using var attributes = new ImageAttributes();
            attributes.SetWrapMode(WrapMode.TileFlipXY); // no faint border from resampling past the edges

            if (dim)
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
