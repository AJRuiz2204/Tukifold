using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Tukifold.Core.Layout;

namespace Tukifold.App.Panel;

/// <summary>
/// Opening animation (F4): the content grows and fades in from the folder's corner of the panel. Started right after
/// the window is shown, so it never delays the first frame (RNF-01): that frame is the first step of the animation.
/// </summary>
internal static class PanelAnimator
{
    /// <summary>
    /// Whether Windows wants animations: Settings → Accessibility → Visual effects → "Animation effects"
    /// (<c>SPI_GETCLIENTAREAANIMATION</c>). WPF refreshes it on <c>WM_SETTINGCHANGE</c>, so no polling.
    /// </summary>
    public static bool AnimationsEnabled => SystemParameters.ClientAreaAnimation;

    /// <remarks>
    /// When it ends, drop the transform: an identity transform left in place would still cost a render pass, and
    /// nothing may keep running at rest (RNF-03).
    /// </remarks>
    public static void PlayOpening(FrameworkElement content, (double X, double Y) origin)
    {
        if (!AnimationsEnabled)
        {
            return;
        }

        ScaleTransform scale = new(PanelOpening.InitialScale, PanelOpening.InitialScale);
        content.RenderTransformOrigin = new Point(origin.X, origin.Y);
        content.RenderTransform = scale;

        CubicEase ease = new() { EasingMode = EasingMode.EaseOut };
        ease.Freeze();
        Duration duration = new(PanelOpening.Duration);

        DoubleAnimation grow = new(PanelOpening.InitialScale, 1, duration) { EasingFunction = ease };
        DoubleAnimation fade = new(0, 1, duration) { EasingFunction = ease };

        fade.Completed += (_, _) =>
        {
            content.BeginAnimation(UIElement.OpacityProperty, null);
            content.RenderTransform = Transform.Identity;
        };

        scale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
        content.BeginAnimation(UIElement.OpacityProperty, fade);
    }
}
