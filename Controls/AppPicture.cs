using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace KillerSetup.Controls;

/// <summary>An app's own icon. The icon file has a drawing for each size, so this shows the one made for the pixels it
/// covers, and follows the screen's scale and the window's zoom.</summary>
public sealed class AppPicture : Image
{
    public static readonly DependencyProperty AppProperty = DependencyProperty.Register(
        nameof(App), typeof(string), typeof(AppPicture), new PropertyMetadata(null, (d, _) => ((AppPicture)d).Pick(again: true)));

    public string? App { get => (string?)GetValue(AppProperty); set => SetValue(AppProperty, value); }

    private static readonly Dictionary<string, IReadOnlyList<BitmapFrame>> Icons = [];
    private int _pixels;

    public AppPicture()
    {
        Stretch = Stretch.Uniform;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        Loaded += (_, _) => { LayoutUpdated -= Moved; LayoutUpdated += Moved; Pick(again: false); };
        Unloaded += (_, _) => LayoutUpdated -= Moved;
    }

    // The zoom is a transform on a parent, which no event of this element reports.
    private void Moved(object? sender, EventArgs e) => Pick(again: false);

    private void Pick(bool again)
    {
        if (App is not { Length: > 0 } app) { Source = null; return; }
        double zoom = PresentationSource.FromVisual(this)?.RootVisual is Visual root && root.IsAncestorOf(this)
            ? TransformToAncestor(root).TransformBounds(new Rect(0, 0, 1, 1)).Height : 1;
        int pixels = (int)Math.Round((double.IsNaN(Height) ? 48 : Height) * zoom * VisualTreeHelper.GetDpi(this).DpiScaleY);
        if (pixels == _pixels && !again) return;
        _pixels = pixels;
        var sizes = Load(app);
        Source = sizes.FirstOrDefault(frame => frame.PixelHeight >= pixels) ?? sizes[^1];
    }

    private static IReadOnlyList<BitmapFrame> Load(string app)
    {
        if (Icons.TryGetValue(app, out var sizes)) return sizes;
        using var file = Application.GetResourceStream(new Uri("/KillerSetup;component/Assets/Apps/" + app + ".ico", UriKind.Relative)).Stream;
        return Icons[app] = [.. new IconBitmapDecoder(file, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames.OrderBy(frame => frame.PixelHeight)];
    }
}
