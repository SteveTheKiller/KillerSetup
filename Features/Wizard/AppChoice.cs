using System.ComponentModel;
using KillerSetup.Features.Catalog;

namespace KillerSetup.Features.Wizard;

/// <summary>What a tile says about its app. Each has its words in Str_State_ and the name.</summary>
public enum AppState { New, NewChecking, NewUnknown, NewNeedsAdmin, Current, Update, UpdateNeedsAdmin, InstalledChecking, InstalledUnknown, Twice, KeepOne, RunsAsAdministrator, NoVersion, NoAppImage }

/// <summary>One tile on the Choose apps page: the app, the version that is here, the latest one, and its tick.</summary>
public sealed class AppChoice(KillerApp app) : INotifyPropertyChanged
{
    private bool _isChosen, _failed;
    private Version? _installed;
    private Computer _computer = new(HasNet10: true, CanElevate: true);

    public KillerApp App { get; } = app;
    public string Name => App.Name;
    public string DescriptionKey => App.DescriptionKey;

    /// <summary>KillerSetup was started for this app.</summary>
    public bool IsWanted { get; init; }

    /// <summary>Every installed copy. An app can be here for all users and for this account at once.</summary>
    public IReadOnlyList<InstalledCopy> Copies { get; private set; } = [];
    /// <summary>This computer was asked for it, whatever the answer.</summary>
    public bool IsFound { get; private set; }
    public Version? Latest { get; private set; }

    /// <summary>The latest release's own tag, which its files are fetched by.</summary>
    public string? Tag { get; private set; }

    /// <summary>The installer's size in bytes, when GitHub named it.</summary>
    public long? Size { get; private set; }

    public string? InstalledText => _installed?.ToString(3);
    public string? LatestText => Latest?.ToString(3);

    /// <summary>There is nothing left to ask about it.</summary>
    public bool IsAnswered => Latest is not null || _missing is not null;

    /// <summary>Why this system can't have it, once its releases were asked. A copy that is already here says otherwise.</summary>
    private MissingBuild? _missing;

    public AppState State => (_installed, Latest) switch
    {
        _ when _missing is { } missing => missing == MissingBuild.Version ? AppState.NoVersion : AppState.NoAppImage,
        // Removing one of the two copies is the user's to decide.
        _ when Copies.Count > 1 => KeepsOne ? AppState.KeepOne : AppState.Twice,
        (null, null) => _failed ? AppState.NewUnknown : AppState.NewChecking,
        (null, _) when HasTooManyRights => AppState.RunsAsAdministrator,
        (null, _) => NeedsAdmin ? AppState.NewNeedsAdmin : AppState.New,
        (_, null) => _failed ? AppState.InstalledUnknown : AppState.InstalledChecking,
        _ when _installed >= Latest => AppState.Current,
        _ when HasTooManyRights => AppState.RunsAsAdministrator,
        _ => NeedsAdmin ? AppState.UpdateNeedsAdmin : AppState.Update,
    };

    /// <summary>The words for the state, after Str_State_. Where the version comes from is said only when GitHub has another one.</summary>
    public string StateWords => State + (_differs && (State is AppState.New or AppState.Update || State == AppState.Current && _installed == Latest) ? "InRepo" : "");
    private bool _differs;

    /// <summary>It is for this account alone, and this KillerSetup has administrator rights, with which an installer would put
    /// it there for everyone. One that never does that can still run where every program has them.</summary>
    private bool HasTooManyRights => _computer.IsElevated && !ForEveryone && !(App.OneAccountOnly && _computer.CanWorkForAccount);

    /// <summary>It takes administrator rights that this account can't give.</summary>
    private bool NeedsAdmin => !_computer.CanElevate && (ForEveryone || App.NeedsNet10 && !_computer.HasNet10);

    /// <summary>What a run installs is for every account: an update of such a copy, a package, or a new app where Windows never
    /// asks or where the user wants it so.</summary>
    public bool ForEveryone => Copies.Any(copy => copy.AllUsers)
        || Copies.Count == 0 && (App.IsPackage || !App.OneAccountOnly && (_computer.AlwaysAdministrator || _wantedForEveryone && _computer.CanElevate));

    /// <summary>It is new, and the user can choose whom it is for.</summary>
    internal bool CanBeForEither => Copies.Count == 0 && CanChoose && !App.IsPackage && !App.OneAccountOnly && _computer is { CanElevate: true, AlwaysAdministrator: false, IsElevated: false };

    private bool _wantedForEveryone;

    /// <summary>The user's answer for new apps, from SetupFlow.</summary>
    internal void WantForEveryone(bool wanted)
    {
        if (_wantedForEveryone == wanted) return;
        _wantedForEveryone = wanted;
        Changed();
    }

    /// <summary>The user asked for one copy instead of two: the one for everyone, brought up to date.</summary>
    public bool KeepsOne { get; private set; }

    /// <summary>The copy that stays is current, so all there is to do is remove the other one.</summary>
    internal bool OnlyRemoves => KeepsOne && EveryoneIsCurrent;
    private bool EveryoneIsCurrent => Copies.Any(copy => copy.AllUsers && copy.Version >= Latest);

    /// <summary>It is there twice, and this account can do all it takes to keep one.</summary>
    public bool CanKeepOne => State == AppState.Twice && Latest is not null
        && _computer.CanWorkForAccount   // the other copy's uninstaller is a program of the account's own
        && (_computer.CanElevate || EveryoneIsCurrent && (_computer.HasNet10 || !App.NeedsNet10));

    /// <summary>Keeps one copy and ticks the app. Taking the tick off again leaves both.</summary>
    public void KeepOne()
    {
        if (!CanKeepOne) return;
        KeepsOne = true;
        Changed();
        IsChosen = true;
    }

    /// <summary>It is a KillerMCP that can say which AI apps it is in, for the account this program runs as.</summary>
    public bool CanConnectAiApps => Name == "KillerMCP" && _installed >= AiApps.KillerMcpApps.First && _computer.CanWorkForAccount;

    /// <summary>There is something to do: a known release that is not here yet, or two copies of which one goes.</summary>
    public bool CanChoose => State is AppState.New or AppState.Update or AppState.KeepOne;

    /// <summary>The tick. It stays off while there is nothing to do.</summary>
    public bool IsChosen
    {
        get => _isChosen;
        set
        {
            if (_isChosen == value || value && !CanChoose) return;
            _isChosen = value;
            if (!value && KeepsOne) { KeepsOne = false; Changed(); }
            else PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsChosen)));
        }
    }

    internal void Found(IReadOnlyList<InstalledCopy> copies, Computer? computer = null)
    {
        _computer = computer ?? _computer;
        Copies = copies;
        IsFound = true;
        _installed = copies.Min(copy => copy.Version);
        _failed = false;
        Changed();
    }

    internal void Answered(ReleaseAnswer answer)
    {
        Latest = answer.Version;
        Tag = answer.Tag;
        Size = answer.Size;
        _differs = answer.OnGitHub is not null;
        _missing = answer.HasNoFile && Copies.Count == 0 ? App.WithoutFile : null;
        _failed = answer.Version is null;
        Changed();
        // An update is ticked for the user. A new app is theirs to pick, unless they came here for it.
        IsChosen = CanChoose && (_installed is not null || IsWanted);
    }

    private void Changed() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));

    public event PropertyChangedEventHandler? PropertyChanged;
}
