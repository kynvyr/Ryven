using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Bitmap = System.Drawing.Bitmap;

namespace Bloxstrap.UI.Elements.Dialogs
{
    public partial class CursorEditorDialog
    {
        private readonly CursorKind _kind;
        private readonly CursorFrames _frames;
        private readonly System.Windows.Threading.DispatcherTimer _timer = new();
        private bool _advance;
        internal Bitmap SelectedImage => _frames.Images[(int)FrameSlider.Value];
        private double _x = .5, _y = .5;

        internal string CursorName => String.IsNullOrWhiteSpace(CursorTitle.Text) ? "Custom cursor" : CursorTitle.Text.Trim();

        internal RyvenLibrary.CursorOptions Options => new((int)Side.Value, _x, _y, Sharp.IsChecked == true,
            (Tint.SelectedItem as ComboBoxItem)?.Tag is string hex ? Convert.ToInt32(hex, 16) : null);

        internal CursorEditorDialog(CursorKind kind, CursorFrames frames, string name)
        {
            InitializeComponent();
            CursorTitle.Text = name.Length > 40 ? name[..40] : name;
            _kind = kind;
            _frames = frames;
            var source = frames.Images[0];
            bool centered = kind == RyvenLibrary.ShiftLockCursor;
            Heading.Text = centered ? "Shift lock cursor" : "Choose the click point";
            Guide.Text = centered ? "Shift lock stays centered. Adjust the size below."
                : "Click the image or use the arrow keys. The ring marks where a click lands.";
            if (centered)
            {
                Presets.Visibility = Visibility.Collapsed;
                Editor.IsHitTestVisible = Editor.Focusable = false;
            }

            double scale = 148.0 / Math.Max(source.Width, source.Height);
            Picture.Width = source.Width * scale;
            Picture.Height = source.Height * scale;
            Picture.Source = ToImage(source);
            Side.Maximum = Side.Value = kind.MaxSide;
            Side.ValueChanged += (_, _) => UpdatePreview();
            Tint.SelectionChanged += (_, _) => UpdatePreview();
            Sharp.Click += (_, _) => UpdatePreview();
            Editor.SizeChanged += (_, _) => UpdatePreview();
            if (frames.Images.Count > 1)
            {
                Timeline.Visibility = Visibility.Visible;
                FrameSlider.Maximum = frames.Images.Count - 1;
                FrameSlider.ValueChanged += (_, _) =>
                {
                    if (!_advance)
                        SetPlayback(false);
                    UpdateFrame();
                };
                FrameSlider.PreviewMouseDown += (_, _) => SetPlayback(false);
                _timer.Tick += (_, _) =>
                {
                    _advance = true;
                    FrameSlider.Value = ((int)FrameSlider.Value + 1) % frames.Images.Count;
                    _advance = false;
                };
                Closed += (_, _) => _timer.Stop();
                UpdateFrame();
                SetPlayback(SystemParameters.ClientAreaAnimation && !App.Settings.Prop.ReduceMotion);
            }
            UpdatePreview();
        }

        private void TogglePlayback(object sender, RoutedEventArgs e) => SetPlayback(!_timer.IsEnabled);

        private void SetPlayback(bool playing)
        {
            _timer.IsEnabled = playing;
            Playback.Content = playing ? "Pause" : "Play";
        }

        private void UpdateFrame()
        {
            int index = (int)FrameSlider.Value;
            _timer.Interval = TimeSpan.FromMilliseconds(_frames.Delays[index]);
            Counter.Text = $"{index + 1} / {_frames.Images.Count}";
            Picture.Source = ToImage(SelectedImage);
            UpdatePreview();
        }

        private static BitmapImage ToImage(Bitmap image)
        {
            using var stream = new MemoryStream();
            image.Save(stream, System.Drawing.Imaging.ImageFormat.Png);
            stream.Position = 0;
            var result = new BitmapImage();
            result.BeginInit();
            result.CacheOption = BitmapCacheOption.OnLoad;
            result.StreamSource = stream;
            result.EndInit();
            result.Freeze();
            return result;
        }

        private void SetPoint(double x, double y)
        {
            _x = Math.Clamp(x, 0, 1);
            _y = Math.Clamp(y, 0, 1);
            UpdatePreview();
        }

        private void Tip(object sender, RoutedEventArgs e) => SetPoint(0, 0);
        private void Center(object sender, RoutedEventArgs e) => SetPoint(.5, .5);

        private void PickPoint(object sender, MouseButtonEventArgs e)
        {
            Editor.Focus();
            var p = e.GetPosition(Picture);
            SetPoint(p.X / Picture.Width, p.Y / Picture.Height);
        }

        private void MovePoint(object sender, KeyEventArgs e)
        {
            double step = 1.0 / Side.Value;
            switch (e.Key)
            {
                case Key.Left: SetPoint(_x - step, _y); break;
                case Key.Right: SetPoint(_x + step, _y); break;
                case Key.Up: SetPoint(_x, _y - step); break;
                case Key.Down: SetPoint(_x, _y + step); break;
                default: return;
            }
            e.Handled = true;
        }

        private void UpdatePreview()
        {
            Canvas.SetLeft(Marker, Editor.ActualWidth / 2 + (_x - .5) * Picture.Width - Marker.Width / 2);
            Canvas.SetTop(Marker, Editor.ActualHeight / 2 + (_y - .5) * Picture.Height - Marker.Height / 2);
            Dimensions.Text = $"{Side.Value:0} px";
            using var cursor = RyvenLibrary.RenderCursor(_kind, SelectedImage, Options);
            Dark.Source = Light.Source = ToImage(cursor);
        }

        private void Accept(object sender, RoutedEventArgs e)
        {
            _timer.Stop();
            if (_frames.Images.Count > 1)
            {
                SetPlayback(false);
                using var visible = RyvenLibrary.Trim(SelectedImage);
                if (visible == null)
                {
                    Frontend.ShowMessageBox("This frame is transparent. Choose a visible frame.", MessageBoxImage.Information);
                    return;
                }
            }
            DialogResult = true;
        }
    }
}
