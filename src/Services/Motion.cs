using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace DoudiLauncher.Services;

/// <summary>Small motion helpers shared by the windows. They only animate what is already on screen.</summary>
public static class Motion
{
    /// <summary>Opens a context menu from the pointer, so it grows from the place that was clicked.</summary>
    public static void OpenMenuFromPointer(ContextMenu menu)
    {
        var scale = menu.RenderTransform as ScaleTransform;
        if (scale is null || scale.IsFrozen)
        {
            scale = new ScaleTransform(1, 1);
            menu.RenderTransform = scale;
        }

        var origin = new Point(0.12, 0.06);
        if (menu.ActualWidth > 0 && menu.ActualHeight > 0)
        {
            var point = Mouse.GetPosition(menu);
            if (point.X >= 0 && point.Y >= 0 && point.X <= menu.ActualWidth && point.Y <= menu.ActualHeight)
                origin = new Point(point.X / menu.ActualWidth, point.Y / menu.ActualHeight);
        }

        menu.RenderTransformOrigin = origin;

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var duration = TimeSpan.FromMilliseconds(150);
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.92, 1, duration) { EasingFunction = ease });
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.92, 1, duration) { EasingFunction = ease });
        menu.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, duration) { EasingFunction = ease });
    }
}
