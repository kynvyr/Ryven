using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Bloxstrap.UI.Elements.Controls;

/// <summary>Scalable twilight landscape shared by Home and the quick launcher.</summary>
public sealed class Horizon : FrameworkElement
{
    private static readonly Dictionary<int, DrawingGroup> Scenes = new();
    private readonly TranslateTransform _meteor = new();
    private readonly TranslateTransform _drift = new();
    private readonly SolidColorBrush _stars = new(Colors.White) { Opacity = .65 };
    private readonly SolidColorBrush _sparkle = new(Color.FromRgb(255, 235, 200)) { Opacity = .45 };

    public double CornerRadius { get; set; } = 18;

    public Horizon()
    {
        Loaded += (_, _) => Refresh();
        Unloaded += (_, _) => Stop();
    }

    private void Stop()
    {
        _stars.BeginAnimation(Brush.OpacityProperty, null);
        _sparkle.BeginAnimation(Brush.OpacityProperty, null);
        _meteor.BeginAnimation(TranslateTransform.XProperty, null);
        _drift.BeginAnimation(TranslateTransform.XProperty, null);
    }

    public void Refresh()
    {
        Stop();
        InvalidateVisual();
        if (!SystemParameters.ClientAreaAnimation || App.Settings.Prop.ReduceMotion || !IsLoaded)
            return;
        static DoubleAnimation Breathe(double a, double b, double seconds) =>
            new(a, b, TimeSpan.FromSeconds(seconds))
            {
                AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
            };
        _stars.BeginAnimation(Brush.OpacityProperty, Breathe(.12, .98, 2.4));
        _sparkle.BeginAnimation(Brush.OpacityProperty, Breathe(.18, .78, 1.7));
        _drift.BeginAnimation(TranslateTransform.XProperty, Breathe(-8, 9, 6));
        var sweep = new DoubleAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever };
        sweep.KeyFrames.Add(new LinearDoubleKeyFrame(0, TimeSpan.FromSeconds(.4)));
        sweep.KeyFrames.Add(new LinearDoubleKeyFrame(-450, TimeSpan.FromSeconds(1.95)));
        sweep.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, TimeSpan.FromSeconds(1.96)));
        sweep.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, TimeSpan.FromSeconds(11)));
        _meteor.BeginAnimation(TranslateTransform.XProperty, sweep);
    }

    private static Color ColorOf(string hex) => (Color)ColorConverter.ConvertFromString("#" + hex);
    private static SolidColorBrush Ink(string hex) => new(ColorOf(hex));


    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        dc.PushClip(new RectangleGeometry(new Rect(RenderSize), CornerRadius, CornerRadius));
        double scale = ActualHeight / 224;
        // Extend the dark left edge on ultrawide windows. Keep the sun and lake in frame.
        dc.DrawRectangle(Ink("100F26"), null, new Rect(RenderSize));
        if (scale <= 0)
        {
            dc.Pop();
            return;
        }
        double width = Math.Max(ActualWidth, 800 * scale);
        // Cache a bounded set of aspect ratios instead of rebuilding the forest on every resize.
        int aspect = (int)Math.Clamp(Math.Round(width / (800 * scale) * 12), 12, 36);
        double origin = ActualWidth - width;
        dc.PushTransform(new TranslateTransform(origin, 0));
        dc.PushTransform(new ScaleTransform(width / 800, scale));
        int palette = Math.Clamp(App.Settings.Prop.Landscape, 0, 4);
        int key = palette * 100 + aspect;
        if (!Scenes.TryGetValue(key, out var scene))
        {
            if (Scenes.Count >= 12)
                Scenes.Clear();
            Scenes[key] = scene = DrawScene(palette, aspect / 12d);
        }
        dc.PushClip(new RectangleGeometry(new Rect(0, 0, 800, 224)));
        dc.DrawDrawing(scene);
        dc.Pop();
        foreach (var p in new[] { new Point(463, 33), new Point(521, 56), new Point(717, 38), new Point(762, 63), new Point(572, 22) })
        {
            dc.DrawEllipse(_stars, null, p, .65, 3.6);
            dc.DrawEllipse(_stars, null, p, 2.8 * 12 / aspect, .6);
        }
        dc.PushTransform(_drift);
        var haze = new RadialGradientBrush(ColorOf("38FFE2FE"), ColorOf("00FFE2FE"));
        dc.DrawEllipse(haze, null, new Point(518, 85), 95, 6);
        dc.DrawEllipse(haze, null, new Point(725, 65), 74, 4);
        for (int i = 0; i < 17; i++)
            dc.DrawEllipse(_sparkle, null, new Point(619 + 11 * Math.Sin(i * 3.7), 155 + i * 1.65), 2 + i % 5, .55);
        dc.Pop();
        dc.PushTransform(new RotateTransform(-21, 820, -10));
        dc.PushTransform(_meteor);
        dc.DrawLine(new Pen(new LinearGradientBrush(Colors.White, Colors.Transparent, 0), 1.3),
            new Point(820, -10), new Point(897, -10));
        dc.Pop();
        dc.Pop();
        dc.Pop();
        dc.Pop();
        if (origin < 0)
        {
            var shadow = new LinearGradientBrush(ColorOf("ED100F26"), ColorOf("00100F26"), 0);
            shadow.GradientStops.Add(new GradientStop(ColorOf("A3100F26"), .36));
            dc.DrawRectangle(shadow, null, new Rect(0, 0, ActualWidth * .7, ActualHeight));
        }
        dc.Pop();
    }

    private static DrawingGroup DrawScene(int palette, double aspect)
    {
        Color Tone(string hex)
        {
            Color c = ColorOf(hex);
            if (palette == 0 || hex.Length != 6 || hex == "100F26")
                return c;
            var (r, g, b) = ((double)c.R, (double)c.G, (double)c.B);
            return palette switch
            {
                1 => Color.FromRgb((byte)g, (byte)(b * .88 + g * .12), (byte)(b * .66 + r * .34)),
                2 => Color.FromRgb((byte)(r * .47 + b * .53), (byte)(g * .85 + r * .15), (byte)(g * .5 + r * .5)),
                3 => Color.FromRgb((byte)(r * .3 + g * .7), (byte)(g * .55 + b * .45), (byte)b),
                _ => Color.FromRgb((byte)(r * .61 + b * .39), (byte)g, (byte)(b * .78 + r * .22))
            };
        }
        LinearGradientBrush Fade(string a, string b) => new(Tone(a), Tone(b), 90);

        var scene = new DrawingGroup();
        var random = new Random(77);
        using (var dc = scene.Open())
        {
            var sky = Fade("100E33", "FA739B");
            sky.GradientStops.Add(new GradientStop(Tone("6237AB"), .36));
            sky.GradientStops.Add(new GradientStop(Tone("FF9496"), .68));
            dc.DrawRectangle(sky, null, new Rect(0, 0, 800, 224));
            dc.DrawEllipse(new RadialGradientBrush(ColorOf("FFFFBF91"), Colors.Transparent),
                null, new Point(619, 119), 191, 148);
            for (int i = 0; i < 165; i++)
            {
                double x = random.Next(280, 800), y = random.Next(110);
                double r = random.NextDouble() * .8 + .18;
                dc.DrawEllipse(Ink(i % 4 == 0 ? "EEEEFF" : "80FFE7FE"), null, new Point(x, y), r, r);
            }

            dc.DrawEllipse(Fade("FFFDEC", "FFCD9A"), null, new Point(619, 88), 43 / aspect, 43);
            for (int i = 0; i < 26; i++)
            {
                int x = random.Next(370, 800), y = random.Next(80, 131);
                dc.DrawEllipse(Ink("36FFB4CF"), null, new Point(x, y), random.Next(10, 70), random.NextDouble() * 1.6);
            }

            void Ridge(string top, string bottom, int trees, params int[] points)
            {
                var geometry = new StreamGeometry { FillRule = FillRule.Nonzero };
                using (var pen = geometry.Open())
                {
                    pen.BeginFigure(new Point(0, 230), true, true);
                    double noise = 0;
                    for (int x = 0; x <= 800; x += 2)
                    {
                        double step = (points.Length - 1) * x / 800d;
                        int k = Math.Min(points.Length - 2, (int)step);
                        noise = noise * .8 + random.NextDouble() * 3 - 1.5;
                        double y = points[k] + (points[k + 1] - points[k]) * (step - k) + noise;
                        pen.LineTo(new Point(x, y), false, false);
                        if (trees == 0 || random.Next(3) != 0)
                            continue;
                        double h = random.Next(4, trees);
                        for (int side = -1; side <= 1; side += 2)
                        {
                            for (int i = 0; i < 3; i++)
                            {
                                int level = side < 0 ? i : 2 - i;
                                double w = side * h * (.17 - level * .035) / aspect;
                                double t = y - h * (.04 + level * .23);
                                if (side > 0)
                                    pen.LineTo(new Point(x + w * .42, t - .29 * h), false, false);
                                pen.LineTo(new Point(x + w, t), false, false);
                                if (side < 0)
                                    pen.LineTo(new Point(x + w * .42, t - .29 * h), false, false);
                            }
                            if (side < 0)
                                pen.LineTo(new Point(x, y - h), false, false);
                        }
                        pen.LineTo(new Point(x + 1, y), false, false);
                    }
                    pen.LineTo(new Point(800, 230), false, false);
                }
                dc.DrawGeometry(Fade(top, bottom), null, geometry);
            }

            Ridge("A45ABA", "FFA19B", 0, 110,109,106,95,103,91,80,101,71,95,108,119,101,115,84,93,65);
            Ridge("5B3998", "BE6FBC", 0, 106,107,122,78,89,95,101,108,97,117,126,142,128,124,104,79,103);
            Ridge("35236F", "8952B0", 9, 100,105,90,120,123,131,110,124,111,128,139,150,158,149,139,117,112);

            dc.DrawRectangle(Fade("FFA4A7", "372268"), null, new Rect(0, 153, 800, 71));
            for (int i = 0; i < 230; i++)
            {
                double y = random.Next(154, 224);
                double x = i % 2 == 0 ? random.Next(400, 800) : 619 + (random.NextDouble() - .5) * (y - 128);
                dc.DrawEllipse(Ink(Math.Abs(x - 619) < 31 ? "99FFDBB8" : "55A364B6"), null,
                    new Point(x, y), random.Next(2, 15), random.NextDouble() * .8);
            }
            Ridge("35205F", "231A4A", 22, 80,85,85,100,95,120,145,147,155,161,170,185,206,191,163,149,133);
            Ridge("191333", "0D0B21", 48, 80,90,94,120,130,145,161,174,188,199,221,246,260,240,215,194,164);
            var shade = new LinearGradientBrush(ColorOf("100F26"), ColorOf("00100F26"), 0);
            shade.GradientStops.Add(new GradientStop(ColorOf("FF100F26"), .15));
            shade.GradientStops.Add(new GradientStop(ColorOf("9A21173B"), .49));
            shade.GradientStops.Add(new GradientStop(ColorOf("00100F26"), .71));
            dc.DrawRectangle(shade, null, new Rect(0, 0, 800, 224));
        }
        scene.Freeze();
        return scene;
    }
}
