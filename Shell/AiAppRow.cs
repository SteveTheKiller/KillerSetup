using System.ComponentModel;
using KillerSetup.Features.AiApps;
using KillerSetup.Services;

namespace KillerSetup.Shell;

/// <summary>One line of the AI apps page: an app, whether KillerMCP is in it, and the button that changes it.</summary>
public sealed class AiAppRow(AiApp app) : INotifyPropertyChanged
{
    private string? _reason = app.Note;

    internal AiAppState State { get; private set; } = app.State;

    public string Name => app.Name;
    public bool IsConnected => State == AiAppState.Connected;
    public bool IsMissing => State == AiAppState.NotInstalled;
    public bool CanConnect => State == AiAppState.NotConnected;
    public bool HasPlainButton => State is AiAppState.Connected or AiAppState.NeedsAttention;
    public bool CanRetry => State == AiAppState.NeedsAttention && IsOpen;
    public bool IsOpen { get; private set; }

    public string StateText => LocaleManager.Loc("Str_Ai_State_" + State);
    public string ButtonText => LocaleManager.Loc(State switch { AiAppState.Connected => "Str_Ai_Disconnect", AiAppState.NeedsAttention => "Str_Ai_Details", _ => "Str_Ai_Connect" });
    public string ButtonName => Name + ": " + ButtonText;
    public string RetryName => Name + ": " + LocaleManager.Loc("Str_Ai_Connect");

    /// <summary>Why the app needs a look, or why the last change didn't work.</summary>
    public string Message => Said(_reason);

    /// <summary>KillerMCP's own words, which are English and read from the left in every language, or that it said none.</summary>
    internal static string Said(string? reason) => BidiText.LeftToRight(reason) ?? LocaleManager.Loc("Str_Ai_NoAnswer");

    internal void ShowDetails() { IsOpen = !IsOpen; Say(); }
    internal void Now(AiAppState state) { (State, IsOpen) = (state, false); Say(); }
    internal void Failed(string? reason) { (_reason, IsOpen) = (reason, true); Say(); }

    /// <summary>Says it again, for a new language too.</summary>
    internal void Say() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));

    public event PropertyChangedEventHandler? PropertyChanged;
}
