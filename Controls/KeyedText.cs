using System.Windows;
using System.Windows.Controls;

namespace KillerSetup.Controls;

/// <summary>A line of text named by its string key, so a bound row follows a language switch by itself.</summary>
public sealed class KeyedText : TextBlock
{
    public static readonly DependencyProperty KeyProperty = DependencyProperty.Register(
        nameof(Key), typeof(string), typeof(KeyedText),
        new PropertyMetadata(null, (d, e) => ((KeyedText)d).SetResourceReference(TextProperty, e.NewValue ?? "")));

    public string? Key { get => (string?)GetValue(KeyProperty); set => SetValue(KeyProperty, value); }
}
