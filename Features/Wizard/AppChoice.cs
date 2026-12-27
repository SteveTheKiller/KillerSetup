using System.ComponentModel;
using KillerSetup.Features.Catalog;

namespace KillerSetup.Features.Wizard;

/// <summary>What a tile says about its app. Each has its words in Str_State_ and the name.</summary>
public enum AppState { New, NewChecking, NewUnknown, Current, Update, InstalledChecking, InstalledUnknown }

/// <summary>One tile on the Choose apps page: the app, the version that is here, the latest one, and its tick.</summary>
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

    /// <summary>The installer's size in bytes, when GitHub named it.</summary>
    public long? Size { get; private set; }

    public string? InstalledText => _installed?.ToString(3);
    public string? LatestText => Latest?.ToString(3);

    public AppState State => (_installed, Latest) switch
    {
        (null, null) => _failed ? AppState.NewUnknown : AppState.NewChecking,
        (null, _) => AppState.New,
        (_, null) => _failed ? AppState.InstalledUnknown : AppState.InstalledChecking,
        _ => _installed < Latest ? AppState.Update : AppState.Current,
    };

    /// <summary>There is something to do: a known release that is not here yet.</summary>
    public bool CanChoose => State is AppState.New or AppState.Update;

    /// <summary>The tick. It stays off while there is nothing to do.</summary>
    public bool IsChosen
    {
        get => _isChosen;
        set
        {
            if (_isChosen == value || value && !CanChoose) return;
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
        Size = answer.Size;
        _failed = answer.Version is null;
        Changed();
        // An update is ticked for the user. A new app is theirs to pick.
        IsChosen = CanChoose && _installed is not null;
    }

    private void Changed() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));

    public event PropertyChangedEventHandler? PropertyChanged;
}
