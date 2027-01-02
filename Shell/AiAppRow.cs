using System.ComponentModel;
using KillerSetup.Features.AiApps;
using KillerSetup.Services;

namespace KillerSetup.Shell;

/// <summary>One line of the AI apps page: an app, whether KillerMCP is in it, the button that changes it, and what the user has to do
/// where KillerMCP can't.</summary>
public sealed class AiAppRow : INotifyPropertyChanged
{
    private string? _reason;
    private AiStep? _step;
    private bool _open;
    private bool _unchanged;
    private Func<string>? _told;

    internal AiAppRow(AiApp app) => Known = Take(app);

    /// <summary>The app as KillerMCP last described it. A step from a change that was refused isn't part of it.</summary>
    internal AiApp Known { get; private set; }
    internal AiAppState State => Known.State;

    public string Name => Known.Name;
    public bool IsConnected => State == AiAppState.Connected && !HasStep;
    public bool IsMissing => State == AiAppState.NotInstalled;
    internal bool OpensDetails => State == AiAppState.NeedsAttention && !HasStep;
    public bool CanConnect => State == AiAppState.NotConnected && !HasStep;
    public bool HasPlainButton => HasStep || State is AiAppState.Connected or AiAppState.NeedsAttention;
    public bool CanRetry => OpensDetails && _open;
    public bool IsOpen => _open && !HasStep;

    public bool HasStep => _step is not null;
    public bool HasEntry => Entry is not null;
    /// <summary>The colored button is Copy, or this one when there is nothing to copy.</summary>
    public bool OpensAfterCopy => Settings is not null && HasEntry;
    public bool OpensFirst => Settings is not null && !HasEntry;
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
    public string Told => _told?.Invoke() ?? "";

    public string StateText => LocaleManager.Loc(HasStep ? "Str_Ai_State_NeedsStep" : "Str_Ai_State_" + State);
    public string ButtonText => LocaleManager.Loc(HasStep ? "Str_Ai_CheckAgain" : State switch { AiAppState.Connected => "Str_Ai_Disconnect", AiAppState.NeedsAttention => "Str_Ai_Details", _ => "Str_Ai_Connect" });
    public string ButtonName => Name + ": " + ButtonText;
    public string RetryName => Name + ": " + LocaleManager.Loc("Str_Ai_Connect");
    public string EntryLabel => Name + ": " + StepText;
    public string CopyName => Name + ": " + LocaleManager.Loc("Str_Ctx_Copy");
    public string OpenName => Name + ": " + LocaleManager.Loc("Str_Ai_OpenFile");

    /// <summary>Why the app needs a look, why the last change didn't work, or that it changed nothing.</summary>
    public string Message => _unchanged ? LocaleManager.Loc("Str_Ai_NotYet") : Said(_reason);

    /// <summary>KillerMCP's own words, which are English and read from the left in every language, or that it said none.</summary>
    internal static string Said(string? reason) => BidiText.LeftToRight(reason) ?? LocaleManager.Loc("Str_Ai_NoAnswer");

    internal void ShowDetails() { _open = !_open; Say(); }
    internal void Now(AiApp app) { Known = Take(app); Say(); }
    internal void Failed(AiAppsException failure) { (_reason, _step, _told, _open) = (failure.Reason, failure.Step, null, failure.Step is null); Say(); }

    /// <summary>A change is over. The row shows what the app's settings say, whatever KillerMCP said about the change.</summary>
    internal void Ended(AiApp now, AiAppState wanted, AiAppsException? failure)
    {
        Known = Take(now);
        if (State != wanted && failure is not null) { Failed(failure); return; }
        if (State != wanted && !IsMissing) (_open, _unchanged) = (true, State != AiAppState.NeedsAttention);
        Say();
    }

    /// <summary>The user hasn't done the step yet. Whether a command was run can't be seen, so nothing is said about that.</summary>
    internal void StillNeedsStep() => Tell(_step?.Kind == AiStepKind.Run ? null : "Str_Ai_NotYet");

    /// <param name="key">The text's key, or null to take the last one away.</param>
    internal void Tell(string? key) { _told = key is null ? null : () => LocaleManager.Loc(key); Say(); }

    /// <summary>KillerMCP couldn't look. The step stays.</summary>
    internal void TellReason(string? reason) { _told = () => Said(reason); Say(); }

    /// <summary>Says it again, for a new language too.</summary>
    internal void Say() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));

    private AiApp Take(AiApp app)
    {
        (_reason, _step, _told, _open, _unchanged) = (app.Note, app.Step, null, false, false);
        return app;
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}
