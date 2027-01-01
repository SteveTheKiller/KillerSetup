using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace KillerSetup.Controls;

/// <summary>An app's name, what it is and its state, one under the other in the middle of the tile. Where the button in the tile's
/// lower corner would cover them, the state wraps before it, the words above move over it, and the tile gets as much higher as
/// that takes.</summary>
public sealed class TileWords : Panel
{
    // What stays free between the button and the words beside and above it.
    private const double Beside = 6, Above = 2;

    private AppTile? _tile;
    // The button's part of this panel, in its lower corner. Empty without a button.
    private Size _button;
    // How high the name and the description are together, and the state as one piece and wrapped before the button.
    private double _upper, _free;
    private Size _state, _wrapped;
    private bool _isBeside = true;
    // The height of the description's last line when it is short enough to stand beside the button.
    private double _besideButton;

    /// <summary>How much higher the button makes the tile.</summary>
    internal double Growth { get; private set; }

    private UIElement State => Children[2];

    protected override Size MeasureOverride(Size available)
    {
        double wide = 0;
        _upper = 0;
        foreach (UIElement part in Children)
        {
            part.Measure(new Size(available.Width, double.PositiveInfinity));
            wide = Math.Max(wide, part.DesiredSize.Width);
            if (!ReferenceEquals(part, State)) _upper += part.DesiredSize.Height;
        }
        _state = State.DesiredSize;
        for (DependencyObject? part = this; _tile is null && part is not null; part = VisualTreeHelper.GetParent(part)) _tile = part as AppTile;
        _button = double.IsInfinity(available.Width) || _tile is null ? default : _tile.ButtonOver(this);
        // Without the button, the tile puts the words in its middle by itself.
        VerticalAlignment = _button.Width > 0 ? VerticalAlignment.Stretch : VerticalAlignment.Center;
        double high = _upper + _state.Height;
        Growth = 0;
        if (_button.Width > 0)
        {
            _free = Math.Max(0, available.Width - _button.Width - Beside);
            State.Measure(new Size(_free, double.PositiveInfinity));
            _wrapped = State.DesiredSize;
            if (!_isBeside) State.Measure(new Size(available.Width, double.PositiveInfinity));
            _besideButton = ShortEnd((TextBlock)Children[1], available.Width, _button.Width + Beside);
            double needed = Math.Max(_upper + (_state.Width > _free ? _wrapped : _state).Height, _upper - _besideButton + Above + _button.Height);
            Growth = Math.Max(0, needed - high);
        }
        return new Size(Math.Min(wide, available.Width), high + Growth);
    }

    protected override Size ArrangeOverride(Size final)
    {
        double top = 0;
        if (_button.Width > 0)
        {
            double edge = final.Height - _button.Height - Above;   // no words that reach the button may go lower
            bool beside = _state.Width <= _free || (final.Height + _upper + _state.Height) / 2 > edge;
            if (beside != _isBeside)
            {
                _isBeside = beside;
                State.Measure(new Size(beside ? _free : final.Width, double.PositiveInfinity));
            }
            double state = _isBeside ? _wrapped.Height : _state.Height, pixels = VisualTreeHelper.GetDpi(this).DpiScaleY;
            top = Math.Round((final.Height - _upper - state) / 2 * pixels) / pixels;
            top = Math.Max(0, Math.Min(top, Math.Floor((edge - _upper + _besideButton) * pixels) / pixels));
        }
        foreach (UIElement part in Children)
        {
            part.Arrange(new Rect(0, top, _button.Width > 0 && _isBeside && ReferenceEquals(part, State) ? _free : final.Width, part.DesiredSize.Height));
            top += part.DesiredSize.Height;
        }
        return final;
    }

    /// <summary>How high the last line of a text is when it ends before the last part of its width, and 0 when it comes into it. The
    /// text's own layout says it: one more word, as wide as that part, then takes another line. The lines before are as good as full.</summary>
    private static double ShortEnd(TextBlock text, double width, double part)
    {
        Size Measured(string words, double within)
        {
            var probe = new TextBlock { Text = words, FontFamily = text.FontFamily, FontSize = text.FontSize, TextWrapping = text.TextWrapping, FlowDirection = text.FlowDirection, UseLayoutRounding = text.UseLayoutRounding };
#if NET48 || WINDOWS
            TextOptions.SetTextFormattingMode(probe, TextOptions.GetTextFormattingMode(text));
#endif
            probe.Measure(new Size(within, double.PositiveInfinity));
            return probe.DesiredSize;
        }
        const int letters = 20;
        var row = Measured(new string('i', letters), double.PositiveInfinity);
        string words = text.Text ?? "";
        if (row.Width <= 0 || words.Length == 0) return 0;
        string word = new('i', (int)Math.Ceiling(part / (row.Width / letters)));
        return Measured(words + " " + word, width).Height > Measured(words, width).Height + 1 ? 0 : row.Height;
    }
}
