namespace KillerSetup.Features.Install;

/// <summary>Why something in a run didn't work. Each has its words in Str_Problem_ and the name.</summary>
public enum Problem
{
    /// <summary>GitHub or Microsoft can't be reached.</summary>
    Offline,
    /// <summary>The download broke off or isn't there.</summary>
    Download,
    /// <summary>The file isn't provably the right one, so it was not run.</summary>
    NotVerified,
    DiskFull,
    /// <summary>The user said no when Windows asked for permission.</summary>
    NoPermission,
    /// <summary>Only on Linux: this KillerSetup came without the part that installs packages.</summary>
    NoHelper,
    /// <summary>The app is open.</summary>
    AppOpen,
    /// <summary>Another installation is running.</summary>
    Busy,
    /// <summary>It needs .NET 10, and that didn't install.</summary>
    NoNet10,
    /// <summary>It is for one account, and KillerSetup has administrator rights it can't put down.</summary>
    RunsAsAdministrator,
    /// <summary>A copy was removed and its settings did not all come back. They are in a file, which the step names.</summary>
    SettingsSaved,
    /// <summary>The user stopped the run before this one began.</summary>
    Stopped,
    /// <summary>The user stopped the run when the copy for everyone was updated and the other one still there.</summary>
    StoppedUpdated,
    /// <summary>Only .NET 10: every app that needs it has failed already.</summary>
    NotNeeded,
    /// <summary>The installer failed, or said it was done and wasn't.</summary>
    Failed,
}

public sealed class InstallException(Problem problem, Exception? cause = null) : Exception(problem.ToString(), cause)
{
    public Problem Problem { get; } = problem;
}
