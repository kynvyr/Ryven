using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Bloxstrap.UI.Utility;

internal static class Motion
{
    private static bool Enabled => SystemParameters.ClientAreaAnimation && !App.Settings.Prop.ReduceMotion;

    private static DoubleAnimation Ease(double from, double to, int ms) =>
        new(from, to, TimeSpan.FromMilliseconds(ms))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.Stop
        };

    internal static void Reveal(UIElement element, bool slide = false)
    {
        if (!Enabled)
            return;
        element.BeginAnimation(UIElement.OpacityProperty, Ease(.25, 1, 210));
        if (slide)
        {
            var move = new TranslateTransform();
            element.RenderTransform = move;
            move.BeginAnimation(TranslateTransform.YProperty, Ease(12, 0, 270));
        }
    }

    internal static void Hover(object sender, System.Windows.Input.MouseEventArgs args)
    {
        if (sender is not FrameworkElement element)
            return;
        if (element.ReadLocalValue(UIElement.RenderTransformProperty) == DependencyProperty.UnsetValue)
            element.RenderTransform = new TranslateTransform();
        if (element.RenderTransform is not TranslateTransform offset)
            return;
        bool rail = element is Wpf.Ui.Controls.NavigationItem;
        var property = rail ? TranslateTransform.XProperty : TranslateTransform.YProperty;
        double start = (double)offset.GetValue(property);
        double end = Enabled && element.IsMouseOver ? (rail ? 3 : -3) : 0;
        offset.BeginAnimation(property, null);
        offset.SetValue(property, end);
        if (Enabled)
            offset.BeginAnimation(property, Ease(start, end, 160));
    }

    internal static void Press(object sender, RoutedEventArgs args)
    {
        if (!Enabled || args.OriginalSource is not Wpf.Ui.Controls.Button button ||
            !button.RenderTransform.Value.IsIdentity || button.HasAnimatedProperties ||
            button.ReadLocalValue(UIElement.RenderTransformProperty) != DependencyProperty.UnsetValue)
            return;
        var scale = new ScaleTransform(1, 1, button.ActualWidth / 2, button.ActualHeight / 2);
        var bounce = Ease(.96, 1, 175);
        bounce.Completed += (_, _) =>
        {
            if (button.RenderTransform == scale)
                button.ClearValue(UIElement.RenderTransformProperty);
        };
        button.RenderTransform = scale;
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, bounce);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, bounce);
    }
}
