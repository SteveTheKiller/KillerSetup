// What KillerSetup asks of WPF beyond the family's compat layer in Kit: a motion through several moments.
global using IEasingFunction = System.Windows.Media.Animation.EasingFunctionBase;
global using static KillerSetup.InheritedNames;
using KillerSetup.Controls;

namespace System.Windows.Media.Animation
{
    public readonly record struct KeyTime(TimeSpan TimeSpan) { public static KeyTime FromTimeSpan(TimeSpan at) => new(at); }

    /// <summary>A value at a moment. The way there follows the curve, or is a straight line without one.</summary>
    public class EasingDoubleKeyFrame(double value, KeyTime at, EasingFunctionBase? ease = null)
    {
        internal double Value => value;
        internal double At => at.TimeSpan.TotalMilliseconds;
        internal virtual double Between(double before, double t) => before + (value - before) * (ease?.Ease(t) ?? t);
    }

    /// <summary>The value before it stays until its moment.</summary>
    public sealed class DiscreteDoubleKeyFrame(double value, KeyTime at) : EasingDoubleKeyFrame(value, at)
    {
        internal override double Between(double before, double t) => t < 1 ? before : Value;
    }

    public sealed class DoubleAnimationUsingKeyFrames : AnimationTimeline
    {
        public List<EasingDoubleKeyFrame> KeyFrames { get; } = [];

        // The kit's timer goes from Start to End along Ease. One unit apart, Ease can give any value at all.
        internal override double? Start => KeyFrames[0].Value;
        internal override double End => KeyFrames[0].Value + 1;
        internal override TimeSpan Span => TimeSpan.FromMilliseconds(Math.Max(1, KeyFrames[^1].At));
        internal override double Ease(double t) => ValueAt(t * Span.TotalMilliseconds) - KeyFrames[0].Value;

        internal double ValueAt(double ms)
        {
            double value = KeyFrames[0].Value, from = 0;
            foreach (var frame in KeyFrames)
            {
                if (ms < frame.At) return frame.Between(value, (ms - from) / (frame.At - from));
                (value, from) = (frame.Value, frame.At);
            }
            return value;
        }
    }

    public enum HandoffBehavior { SnapshotAndReplace, Compose }
}

namespace KillerSetup
{
    /// <summary>Properties every WPF element inherits, which the shared controls name without saying whose they are.</summary>
    internal static class InheritedNames
    {
        internal static AvaloniaProperty VisibilityProperty => KillerFamily.Compat.Wpf.VisibilityProperty;
        internal static AvaloniaProperty ToolTipProperty => Avalonia.Controls.ToolTip.TipProperty;
    }

    internal static class CompatExtensions
    {
        /// <summary>A new motion always takes over from the running one here.</summary>
        internal static void BeginAnimation(this Transform transform, AvaloniaProperty property, System.Windows.Media.Animation.AnimationTimeline motion,
            System.Windows.Media.Animation.HandoffBehavior _) => transform.BeginAnimation(property, motion);
    }
}

namespace KillerSetup.Controls
{
    /// <summary>The kit keeps a shared control's own properties as objects, which a style here can neither compare nor bind to.
    /// So the tile's style takes these in their place: two classes and a text (translate.py).</summary>
    public sealed class TileState : AvaloniaObject
    {
        public static readonly AttachedProperty<string?> TextProperty = AvaloniaProperty.RegisterAttached<TileState, AppTile, string?>("Text");
        public static string? GetText(AppTile tile) => tile.GetValue(TextProperty);
        public static void SetText(AppTile tile, string? text) => tile.SetValue(TextProperty, text);

        /// <summary>Call once, before the first tile.</summary>
        internal static void Follow()
        {
            foreach (var (property, name) in new[] { (AppTile.IsRoomyProperty, "roomy"), (AppTile.IsTightProperty, "tight") })
                property.Changed.AddClassHandler<AppTile>((tile, change) => tile.Classes.Set(name, change.NewValue is true));
            AppTile.StateTextProperty.Changed.AddClassHandler<AppTile>((tile, change) =>
            {
                SetText(tile, change.NewValue as string);
                // The two states with a mark before their words, under the names wpf2ava.py gives a trigger's values.
                var state = (tile.DataContext as Features.Wizard.AppChoice)?.State;
                tile.Classes.Set("v-Current", state == Features.Wizard.AppState.Current);
                tile.Classes.Set("v-Update", state == Features.Wizard.AppState.Update);
            });
        }
    }
}
