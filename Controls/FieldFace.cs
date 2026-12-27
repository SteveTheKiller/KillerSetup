using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace KillerSetup.Controls;

/// <summary>98SE's white field with its sunken edge, laid over a tile's own face. It is the text field of Controls.xaml,
/// from the same resources, and every other theme leaves it out.</summary>
public sealed class FieldFace : Grid
{
    public FieldFace()
    {
        IsHitTestVisible = false;
        this.SetResourceReference(VisibilityProperty, "FieldFaceVisibility");
        var white = new Border();
        white.SetResourceReference(Border.BackgroundProperty, "TextFieldBrush");
        Children.Add(white);
        Edge("PaneBevelDarkBrush", "InputBevelLightThickness", inner: false);
        Edge("PaneBevelLightBrush", "InputBevelDarkThickness", inner: false);
        Edge("PaneBevelDark2Brush", "InputBevel2LightThickness", inner: true);
        Edge("PaneBevelLight2Brush", "InputBevel2DarkThickness", inner: true);
    }

    private void Edge(string brush, string thickness, bool inner)
    {
        var edge = new Border();
        edge.SetResourceReference(Border.BorderBrushProperty, brush);
        edge.SetResourceReference(Border.BorderThicknessProperty, thickness);
        if (inner) edge.SetResourceReference(MarginProperty, "PaneBevelInnerMargin");
        Children.Add(edge);
    }
}
