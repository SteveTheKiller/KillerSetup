extern alias program;

using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Xunit;
using CutFace = program::KillerSetup.Controls.CutFace;
using Look = program::KillerSetup.Services;
using MainWindow = program::KillerSetup.Shell.MainWindow;

namespace KillerSetup.Tests;

/// <summary>The program's menus, looked at without opening them: the sidebar's themes and languages, and a text box's.</summary>
[Collection("The program")]
public class ThemeMenuTests
{
    // The family's: a row's fill and a color end 8 px from the card's edge, its line included.
    private const double Edge = 8;

    [Theory]
    [InlineData("_themePicker", "ThemeMenu")]
    [InlineData("_languageMenu", "LangMenu")]
    public void The_rows_reach_to_the_cards_edges_and_nothing_lights_up_behind_them(string owner, string name) => TileButtonsTests.InProgram(() =>
    {
        foreach (var theme in new[] { Look.Theme.Light, Look.Theme.SE98 })
        {
            Look.ThemeManager.Apply(theme);
            var window = new MainWindow();
            var menu = (ContextMenu)window.FindName(name);
            var builder = typeof(MainWindow).GetField(owner, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(window)!;
            builder.GetType().GetMethod("Build", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(builder, null);
            menu.ApplyTemplate();
            menu.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            menu.Arrange(new Rect(menu.DesiredSize));
            menu.UpdateLayout();

            var card = (FrameworkElement)menu.Template.FindName("MenuRoot", menu);
            var rows = TileButtonsTests.Under<RadioButton>(menu).ToList();
            Assert.NotEmpty(rows);
            for (DependencyObject? around = VisualTreeHelper.GetParent(rows[0]); around is not null && around != menu; around = VisualTreeHelper.GetParent(around))
                Assert.False(around is CutFace, $"{theme}: a row of the menu's own is behind all of it, and is filled under the pointer");

            // A name's fill is a part of its row. A color is the whole button.
            var fills = rows.Select(row => row.Template.FindName("bd", row) as FrameworkElement ?? row)
                .Select(fill => fill.TransformToAncestor(card).TransformBounds(new Rect(fill.RenderSize))).ToList();
            Assert.InRange(fills.Min(fill => fill.Left), Edge - 0.5, Edge + 0.5);
            Assert.InRange(card.ActualWidth - fills.Max(fill => fill.Right), Edge - 0.5, Edge + 0.5);
        }
    });

    [Fact]
    public void A_right_click_in_a_text_box_opens_the_programs_own_menu() => TileButtonsTests.InProgram(() =>
    {
        // Without a menu of its own, a text box opens the one that Windows draws, white and with an empty icon column.
        var box = new TextBox();
        box.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Right) { RoutedEvent = UIElement.PreviewMouseRightButtonDownEvent });
        Assert.NotNull(box.ContextMenu);

        // A text that is missing shows its key instead.
        Look.LocaleManager.Apply(Look.Locale.EnUS);
        var menu = program::KillerSetup.Controls.TextInputMenu.Fill(box.ContextMenu!, box);
        menu.ApplyTemplate();
        menu.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        menu.Arrange(new Rect(menu.DesiredSize));
        menu.UpdateLayout();
        var words = TileButtonsTests.Under<TextBlock>(menu).Select(text => text.Text).ToList();
        Assert.Contains("Undo", words);
        Assert.DoesNotContain(words, word => word.StartsWith("Str_", StringComparison.Ordinal));
    });
}
