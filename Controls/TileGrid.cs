using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace KillerSetup.Controls;

/// <summary>Equal tiles that fill the page, two across, or one in a narrow window. They grow with the page. A tile
/// that needs more room for a button makes its own row higher. When the page is too low for them, the grid keeps its height and
/// the page scrolls.</summary>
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
            tall = Math.Max(tall, tile.DesiredSize.Height - Growth(tile));
        }
        return new Size(width, Math.Max(0, Enumerable.Range(0, rows).Sum(row => Math.Max(tall, Needs(row, columns)) + Gap) - Gap));
    }

    /// <summary>How much higher a tile is than its words alone. Only its own row grows by that.</summary>
    private static double Growth(DependencyObject part)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(part); i++)
        {
            var child = VisualTreeHelper.GetChild(part, i);
            double growth = child is AppTile tile ? tile.Growth : Growth(child);
            if (growth > 0) return growth;
        }
        return 0;
    }

    /// <summary>The height a row can't do without: that of its tiles that grew, or none.</summary>
    private double Needs(int row, int columns)
    {
        double needs = 0;
        for (int i = row * columns; i < Math.Min(Children.Count, (row + 1) * columns); i++)
            if (Growth(Children[i]) > 0) needs = Math.Max(needs, Children[i].DesiredSize.Height);
        return needs;
    }

    /// <summary>Equal heights that fill the page, but for the rows that need more than their share.</summary>
    private double[] RowHeights(double room, int rows, int columns)
    {
        var heights = new double[rows];
        double[] needs = [.. Enumerable.Range(0, rows).Select(row => Needs(row, columns))];
        double share = room / rows;
        // Each row that takes more leaves less for the others, which can make the next one take more too.
        for (int i = 0; i < rows; i++)
        {
            var more = needs.Where(need => need > share).ToList();
            if (more.Count == rows) break;
            share = (room - more.Sum()) / (rows - more.Count);
        }
        for (int row = 0; row < rows; row++) heights[row] = Math.Max(0, Math.Max(share, needs[row]));
        return heights;
    }

    protected override Size ArrangeOverride(Size final)
    {
        int count = Children.Count, columns = Columns(count, final.Width, MinTileWidth), rows = (count + columns - 1) / columns;
        if (count == 0) return final;
        var heights = RowHeights(final.Height - Gap * (rows - 1), rows, columns);
        // Rows start and end on whole pixels. Rounded one by one, their heights can add up to more than the grid's.
        double pixels = VisualTreeHelper.GetDpi(this).DpiScaleY;
        double Whole(double y) => Math.Floor(y * pixels + 0.01) / pixels;
        for (int i = 0; i < count; i++)
        {
            int row = i / columns, across = row == rows - 1 ? count - row * columns : columns;
            double wide = TileWidth(final.Width, across), start = heights.Take(row).Sum() + Gap * row, top = Whole(start);
            Children[i].Arrange(new Rect(i % columns * (wide + Gap), top, wide, Math.Max(0, Whole(start + heights[row]) - top)));
        }
        return final;
    }
}
