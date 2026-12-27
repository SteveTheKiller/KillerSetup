using System.Buffers.Binary;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;

namespace KillerSetup.Controls;

/// <summary>An app's own icon. The icon file has a drawing for each size, so this shows the one made for the pixels it
/// covers, and follows the screen's scale and the window's zoom. Controls/AppPicture.cs is the Windows one.</summary>
public sealed class AppPicture : Avalonia.Controls.Control
{
    public static readonly StyledProperty<string?> AppProperty = AvaloniaProperty.Register<AppPicture, string?>(nameof(App));

    public string? App { get => GetValue(AppProperty); set => SetValue(AppProperty, value); }

    private static readonly Dictionary<string, IReadOnlyList<Bitmap>> Icons = [];

    static AppPicture() => AffectsRender<AppPicture>(AppProperty);

    public AppPicture() => RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.HighQuality);

    /// <summary>A picture is never mirrored.</summary>
    protected override bool BypassFlowDirectionPolicies => true;

    public override void Render(Avalonia.Media.DrawingContext context)
    {
        if (App is not { Length: > 0 } app || Bounds.Height <= 0) return;
        var top = TopLevel.GetTopLevel(this);
        // A tilted icon is no taller than its own square for this, so the zoom is read from its height alone.
        double zoom = top is not null && Avalonia.VisualExtensions.TransformToVisual(this, top) is { } to ? Math.Sqrt(to.M21 * to.M21 + to.M22 * to.M22) : 1;
        int pixels = (int)Math.Round(Bounds.Height * zoom * (top?.RenderScaling ?? 1));
        var sizes = Load(app);
        var picture = sizes.FirstOrDefault(frame => frame.PixelSize.Height >= pixels) ?? sizes[^1];
        context.DrawImage(picture, new Rect(picture.Size), new Rect(Bounds.Size));
    }

    private static IReadOnlyList<Bitmap> Load(string app)
    {
        if (Icons.TryGetValue(app, out var sizes)) return sizes;
        using var file = Avalonia.Platform.AssetLoader.Open(new Uri($"avares://KillerSetup/Assets/Apps/{app}.ico"));
        var all = new MemoryStream();
        file.CopyTo(all);
        byte[] icon = all.ToArray();
        var frames = new List<Bitmap>();
        for (int i = 0, count = BinaryPrimitives.ReadUInt16LittleEndian(icon.AsSpan(4)); i < count; i++)
        {
            var entry = icon.AsSpan(6 + i * 16, 16);
            frames.Add(new Bitmap(new MemoryStream(icon, BinaryPrimitives.ReadInt32LittleEndian(entry[12..]), BinaryPrimitives.ReadInt32LittleEndian(entry[8..]))));
        }
        return Icons[app] = [.. frames.OrderBy(frame => frame.PixelSize.Height)];
    }
}
