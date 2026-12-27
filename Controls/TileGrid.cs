using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace KillerSetup.Controls;

/// <summary>Equal tiles that fill the page, two across, or one in a narrow window. They grow with the page. When it is too
/// low for them, the grid keeps its height and the page scrolls.</summary>
public sealed class TileGrid : Panel
{
    private const double Gap = 4;

    public static readonly DependencyProperty MinTileWidthProperty = DependencyProperty.Register(
        nameof(MinTileWidth), typeof(double), typeof(TileGrid),
        new FrameworkPropertyMetadata(230.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public double MinTileWidth { get => GetValue(MinTileWidthProperty) is double width ? width : 230; set => SetValue(MinTileWidthProperty, value); }

    private static int Columns(int tiles, double width, double minTileWidth) =>
        tiles > 1 && width >= 2 * minTileWidth + Gap ? 2 : 1;

    private static double TileWidth(double width, int across) => Math.Max(0, (width - Gap * (across - 1)) / across);

    protected override Size MeasureOverride(Size available)
    {
        double width = double.IsInfinity(available.Width) ? MinTileWidth : available.Width;
        int columns = Columns(Children.Count, width, MinTileWidth), rows = (Children.Count + columns - 1) / columns;
        double tall = 0;
        foreach (UIElement tile in Children)
        {
            tile.Measure(new Size(TileWidth(width, columns), double.PositiveInfinity));
            tall = Math.Max(tall, tile.DesiredSize.Height);
        }
        return new Size(width, Math.Max(0, rows * (tall + Gap) - Gap));
    }

    protected override Size ArrangeOverride(Size final)
    {
        int count = Children.Count, columns = Columns(count, final.Width, MinTileWidth), rows = (count + columns - 1) / columns;
        if (count == 0) return final;
        double tall = Math.Max(0, (final.Height - Gap * (rows - 1)) / rows);
        // Rows start and end on whole pixels. Rounded one by one, their heights can add up to more than the grid's.
        double pixels = VisualTreeHelper.GetDpi(this).DpiScaleY;
        double Whole(double y) => Math.Floor(y * pixels + 0.01) / pixels;
        for (int i = 0; i < count; i++)
        {
            int row = i / columns, across = row == rows - 1 ? count - row * columns : columns;
            double wide = TileWidth(final.Width, across), top = Whole(row * (tall + Gap));
            Children[i].Arrange(new Rect(i % columns * (wide + Gap), top, wide, Math.Max(0, Whole(row * (tall + Gap) + tall) - top)));
        }
        return final;
    }
}
