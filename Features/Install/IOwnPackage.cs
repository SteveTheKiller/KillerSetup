namespace KillerSetup.Features.Install;

/// <summary>KillerSetup's own package, on a Linux system that installs the apps as packages while this copy is an AppImage.</summary>
public interface IOwnPackage
{
    /// <summary>Fetches it, checks it and lets the system install it. Throws an InstallException when there is no such file.</summary>
    /// <param name="progress">Gets the bytes that are here, and how many there will be when the server says so.</param>
    /// <param name="installing">Called once the system is asked.</param>
    /// <returns>Null when it is installed, and otherwise where the checked file is.</returns>
    Task<string?> InstallAsync(Action<long, long?> progress, Action installing, CancellationToken cancel);

    /// <summary>Starts the installed KillerSetup.</summary>
    void Open();
}
