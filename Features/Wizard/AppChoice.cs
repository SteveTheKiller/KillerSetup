using System.ComponentModel;

namespace KillerSetup.Features.Wizard;

/// <summary>One row on the Choose apps page: the app's name, the string key that says what it does, and its tick.</summary>
public sealed class AppChoice(string name, string descriptionKey) : INotifyPropertyChanged
{
    private bool _isChosen;

    public string Name { get; } = name;
    public string DescriptionKey { get; } = descriptionKey;

    public bool IsChosen
    {
        get => _isChosen;
        set
        {
            if (_isChosen == value) return;
            _isChosen = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsChosen)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}
