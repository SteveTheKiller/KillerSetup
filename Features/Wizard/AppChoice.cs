using System.ComponentModel;
using KillerSetup.Features.Catalog;

namespace KillerSetup.Features.Wizard;

/// <summary>One row on the Choose apps page: the app, the version that is here, the latest one, and its tick. A cell
/// holds either a version or the string key of the words that stand in for it, never both.</summary>
public sealed class AppChoice(KillerApp app) : INotifyPropertyChanged
{
    private bool _isChosen, _failed;
    private Version? _installed;

    public KillerApp App { get; } = app;
    public string Name => App.Name;
    public string DescriptionKey => App.DescriptionKey;

    /// <summary>Every installed copy. An app can be here for all users and for this account at once.</summary>
    public IReadOnlyList<InstalledCopy> Copies { get; private set; } = [];
    public Version? Latest { get; private set; }

    public string? InstalledText => _installed?.ToString(3);
    public string? InstalledKey => _installed is null ? "Str_Choose_NotInstalled" : null;
    public string? LatestText => Latest?.ToString(3);
    public string? LatestKey => Latest is not null ? null : _failed ? "Str_Choose_Unknown" : "Str_Choose_Checking";

    /// <summary>There is something to do: a known release that is not here yet.</summary>
    public bool CanChoose => Latest is not null && (_installed is null || _installed < Latest);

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

    internal void Found(IReadOnlyList<InstalledCopy> copies)
    {
        Copies = copies;
        _installed = copies.Min(copy => copy.Version);
        _failed = false;
        Changed();
    }

    internal void Answered(ReleaseAnswer answer)
    {
        Latest = answer.Version;
        _failed = answer.Version is null;
        Changed();
        // An update is ticked for the user. A new app is theirs to pick.
        IsChosen = CanChoose && _installed is not null;
    }

    private void Changed() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));

    public event PropertyChangedEventHandler? PropertyChanged;
}
