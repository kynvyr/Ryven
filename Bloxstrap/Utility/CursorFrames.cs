using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Media.Imaging;

namespace Bloxstrap.Utility;

internal sealed class CursorFrames : IDisposable
{
    internal List<Bitmap> Images { get; } = new();
    internal List<int> Delays { get; } = new();

    private static int Field(BitmapMetadata? metadata, string key, int fallback = 0)
    {
        if (metadata?.ContainsQuery(key) != true)
            return fallback;
        return Convert.ToInt32(metadata.GetQuery(key));
    }

    public CursorFrames(string path)
    {
        if (new FileInfo(path).Length > 20 * 1024 * 1024)
            throw new InvalidDataException("Choose a picture under 20 MB.");

        using var stream = File.OpenRead(path);
        Span<byte> header = stackalloc byte[10];
        stream.ReadExactly(header);
        if (!header[..3].SequenceEqual("GIF"u8))
        {
            Images.Add(RyvenLibrary.LoadCursorImage(path));
            return;
        }

        int width = BitConverter.ToUInt16(header[6..8]);
        int height = BitConverter.ToUInt16(header[8..10]);
        stream.Position = 0;
        var decoder = new GifBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnDemand);
        if (decoder.Frames.Count > 240 || width == 0 || height == 0 || (long)width * height * decoder.Frames.Count > 16000000)
            throw new InvalidDataException("Choose a smaller GIF with up to 240 frames and 16 million pixels in total.");

        using var canvas = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        try
        {
            foreach (var frame in decoder.Frames)
            {
                var meta = frame.Metadata as BitmapMetadata;
                int x = Field(meta, "/imgdesc/Left");
                int y = Field(meta, "/imgdesc/Top");
                int disposal = Field(meta, "/grctlext/Disposal");
                int ticks = Field(meta, "/grctlext/Delay", 10);
                if (x + frame.PixelWidth > width || y + frame.PixelHeight > height)
                    throw new InvalidDataException("A GIF frame extends outside its canvas.");

                // GIF frames can be small patches. Composite each one before applying its disposal rule.
                var pixels = new FormatConvertedBitmap(frame, System.Windows.Media.PixelFormats.Bgra32, null, 0);
                using var patch = new Bitmap(frame.PixelWidth, frame.PixelHeight, PixelFormat.Format32bppArgb);
                var bits = patch.LockBits(new Rectangle(0, 0, patch.Width, patch.Height),
                    ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                try { pixels.CopyPixels(System.Windows.Int32Rect.Empty, bits.Scan0, bits.Stride * patch.Height, bits.Stride); }
                finally { patch.UnlockBits(bits); }

                var composed = (Bitmap)canvas.Clone();
                Images.Add(composed);
                using (var draw = Graphics.FromImage(composed))
                    draw.DrawImageUnscaled(patch, x, y);
                Delays.Add(Math.Clamp(ticks, 4, 1000) * 10);
                if (disposal == 3)
                    continue;
                using var next = Graphics.FromImage(canvas);
                next.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                next.DrawImageUnscaled(composed, 0, 0);
                if (disposal == 2)
                    next.FillRectangle(Brushes.Transparent, x, y, patch.Width, patch.Height);
            }

            if (Images.Count == 1)
            {
                var trimmed = RyvenLibrary.Trim(Images[0]) ?? throw new InvalidDataException("That picture is fully transparent.");
                Images[0].Dispose();
                Images[0] = trimmed;
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        foreach (var frame in Images)
            frame.Dispose();
    }
}
