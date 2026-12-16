using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Animation;

namespace Bloxstrap.UI.Elements.Dialogs
{
    /// <summary>
    /// Short "Ryven by Soax Labs" typing intro shown when the menu or settings open. Click to skip.
    /// </summary>
    public partial class SplashWindow
    {
        private const int IntroMs = 2300;

        private static bool _shown;

        private bool _closing;

        public SplashWindow()
        {
            InitializeComponent();
            Loaded += async (_, _) => await Play();
        }

        // once per process, so going from the launch menu to settings doesn't replay it
        public static void ShowOnce()
        {
            if (_shown)
                return;

            _shown = true;
            new SplashWindow().ShowDialog();
        }

        private static DoubleAnimation Animate(double to, int ms, IEasingFunction? ease = null, int delayMs = 0) =>
            new(to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = ease, BeginTime = TimeSpan.FromMilliseconds(delayMs) };

        private async Task Play()
        {
            var easeOut = new CubicEase { EasingMode = EasingMode.EaseOut };

            BeginAnimation(OpacityProperty, Animate(1, 200));

            // the mark pops in with a soft glow, then the name types out beside it
            Mark.BeginAnimation(OpacityProperty, Animate(1, 350, easeOut, 100));
            var pop = Animate(1, 550, new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.4 }, 100);
            MarkScale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleXProperty, pop);
            MarkScale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty, pop);
            MarkGlow.BeginAnimation(System.Windows.Media.Effects.DropShadowEffect.OpacityProperty, Animate(0.85, 700, easeOut, 250));

            double trackWidth = ((FrameworkElement)Progress.Parent).ActualWidth - Progress.Margin.Left - Progress.Margin.Right;
            Progress.BeginAnimation(WidthProperty, Animate(trackWidth, IntroMs, new QuadraticEase { EasingMode = EasingMode.EaseInOut }));

            await Task.Delay(450);
            await Type(TitleText, "Ryven", 85);
            await Task.Delay(140);
            await Type(SubtitleText, "by Soax Labs", 40);

            Caret.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(380)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever });
            await Task.Delay(750);

            FadeOut();
        }

        private async Task Type(System.Windows.Controls.TextBlock target, string text, int msPerChar)
        {
            foreach (char c in text)
            {
                if (_closing)
                    return;

                target.Text += c;
                await Task.Delay(msPerChar);
            }
        }

        private void FadeOut()
        {
            if (_closing)
                return;

            _closing = true;

            var fade = Animate(0, 260, new CubicEase { EasingMode = EasingMode.EaseIn });
            fade.Completed += (_, _) => Close();
            BeginAnimation(OpacityProperty, fade);
        }

        private void Skip(object sender, MouseButtonEventArgs e) => FadeOut();
    }
}
