using KillerSetup.Features.Install;

namespace KillerSetup.Packages;

/// <summary>A started Linux/Package/install-packages.</summary>
public interface IHelperProcess : IDisposable
{
    TextReader Answers { get; }
    TextWriter Requests { get; }
    Task<int> ExitCodeAsync();
}

/// <summary>Asks the helper, which runs as root, for one package after the other. The end of the requests ends it.</summary>
public sealed class PackageHelper : IElevatedWork
{
    private const int NoAnswer = -1;
    private readonly IHelperProcess _process;

    private PackageHelper(IHelperProcess process) => _process = process;

    /// <summary>Waits until the system has asked for permission and got it.</summary>
    public static async Task<IElevatedWork> StartAsync(IHelperProcess process)
    {
        if (await process.Answers.ReadLineAsync().ConfigureAwait(false) == "ready") return new PackageHelper(process);
        using (process)
            // pkexec ends with these two when it doesn't get a password.
            throw new InstallException(await process.ExitCodeAsync().ConfigureAwait(false) is 126 or 127 ? Problem.NoPermission : Problem.Failed);
    }

    /// <summary>Gives the package manager's exit code. The caller looks for itself what is installed then.</summary>
    public async Task<int> InstallAsync(AppJob? job, ReadyFile file)
    {
        string package = job!.App.Name.ToLowerInvariant();
        try
        {
            await _process.Requests.WriteLineAsync(package).ConfigureAwait(false);
            await _process.Requests.FlushAsync().ConfigureAwait(false);
            return await _process.Answers.ReadLineAsync().ConfigureAwait(false) is { } answer && answer.Split(' ') is [var name, var code]
                && name == package && int.TryParse(code, out int number) ? number : NoAnswer;
        }
        catch (IOException) { return NoAnswer; }   // it is gone
    }

    public void Dispose()
    {
        try { _process.Requests.Dispose(); }
        catch (IOException) { }
        _process.Dispose();
    }
}
