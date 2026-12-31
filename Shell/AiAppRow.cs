using System.ComponentModel;
using KillerSetup.Features.AiApps;
using KillerSetup.Services;

namespace KillerSetup.Shell;

/// <summary>One line of the AI apps page: an app, whether KillerMCP is in it, the button that changes it, and what the user has to do
/// where KillerMCP can't.</summary>
public sealed class AiAppRow(AiApp app) : INotifyPropertyChanged
{
    private string? _reason = app.Note, _told;
    private AiStep? _step = app.Step;
    private bool _open, _stepConnects = true;

    internal AiAppState State { get; private set; } = app.State;

    public string Name => app.Name;
    public bool IsConnected => State == AiAppState.Connected && !HasStep;
    public bool IsMissing => State == AiAppState.NotInstalled;
    /// <summary>What the button does. With a step it tries again what the step stood in the way of.</summary>
    internal bool Connects => HasStep ? _stepConnects : State == AiAppState.NotConnected;
    internal bool OpensDetails => State == AiAppState.NeedsAttention && !HasStep;
    public bool CanConnect => Connects;
    public bool HasPlainButton => !Connects && !IsMissing;
    public bool CanRetry => OpensDetails && _open;
    public bool IsOpen => _open && !HasStep;

    public bool HasStep => _step is not null;
    public bool HasEntry => Entry is not null;
    public bool HasSettings => Settings is not null;
    /// <summary>As KillerMCP wrote it, because the user pastes it.</summary>
    public string? Entry => _step?.Entry;
    internal string? Settings => _step?.Settings;

    /// <summary>What the user has to do, in one sentence.</summary>
    public string StepText
    {
        get
        {
            if (_step is null) return "";
            if (_step.Kind == AiStepKind.Edit) return Message;
            string text = string.Format(LocaleManager.Loc("Str_Ai_Step_" + _step.Kind), _step.EntryName);
            // In a text that reads from the right, a line could end between the quotation mark and the word.
            return BidiText.ReadsRightToLeft(text) == true ? text.Replace("\"mcpServers\"", "\u200E\"\u2060mcpServers\u2060\"\u200E") : text;
        }
    }

    /// <summary>What the last button did, beside the step's buttons.</summary>
    public string Told => _told is null ? "" : LocaleManager.Loc(_told);

    public string StateText => LocaleManager.Loc(HasStep ? "Str_Ai_State_NeedsStep" : "Str_Ai_State_" + State);
    public string ButtonText => LocaleManager.Loc(Connects || IsMissing ? "Str_Ai_Connect" : OpensDetails ? "Str_Ai_Details" : "Str_Ai_Disconnect");
    public string ButtonName => Name + ": " + ButtonText;
    public string RetryName => Name + ": " + LocaleManager.Loc("Str_Ai_Connect");
    public string EntryLabel => Name + ": " + StepText;
    public string CopyName => Name + ": " + LocaleManager.Loc("Str_Ctx_Copy");
    public string OpenName => Name + ": " + LocaleManager.Loc("Str_Ai_OpenFile");

    /// <summary>Why the app needs a look, or why the last change didn't work.</summary>
    public string Message => Said(_reason);

    /// <summary>KillerMCP's own words, which are English and read from the left in every language, or that it said none.</summary>
    internal static string Said(string? reason) => BidiText.LeftToRight(reason) ?? LocaleManager.Loc("Str_Ai_NoAnswer");

    internal void ShowDetails() { _open = !_open; Say(); }
    internal void Now(AiAppState state) { (State, _open, _step, _told) = (state, false, null, null); Say(); }

    /// <summary>A change didn't work. The same step as before says that the user hasn't done it yet. Whether a command was run can't be seen.</summary>
    internal void Failed(AiAppsException failure, bool connect)
    {
        _told = failure.Step is { Kind: AiStepKind.Add or AiStepKind.Replace or AiStepKind.Remove } step && step == _step ? "Str_Ai_NotYet" : null;
        (_reason, _step, _stepConnects, _open) = (failure.Reason, failure.Step, connect, failure.Step is null);
        Say();
    }

    /// <param name="key">The text's key, or null to take the last one away.</param>
    internal void Tell(string? key) { _told = key; Say(); }

    /// <summary>Says it again, for a new language too.</summary>
    internal void Say() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));

    public event PropertyChangedEventHandler? PropertyChanged;
}
