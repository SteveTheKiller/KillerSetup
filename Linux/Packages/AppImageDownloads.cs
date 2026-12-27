using System.Text;
using KillerSetup.Features.Install;
using KillerSetup.Services;

namespace KillerSetup.Packages;

/// <summary>Fetches an AppImage from its release. The release's checksum list has to be signed with the Killer Tools package
/// key and has to be that very version's.</summary>
/// <param name="handler">Stands in for the network in tests.</param>
/// <param name="signed">Stands in for the check of the signature in tests.</param>
public sealed class AppImageDownloads(string folder, HttpMessageHandler? handler = null, Func<byte[], byte[], bool>? signed = null) : CheckedFiles(folder, handler)
{
    private readonly Func<byte[], byte[], bool> _signed = signed ?? ((list, signature) => ReleaseSignature.Verify(list, signature));

    public Task<ReadyFile> AppAsync(AppJob job, Action<long, long?>? progress, CancellationToken cancel) => Explained(async () =>
    {
        byte[] list = await ListAsync(Release(job) + "SHA256SUMS.txt", cancel).ConfigureAwait(false);
        byte[] signature = await ListAsync(Release(job) + "SHA256SUMS.txt.sig", cancel).ConfigureAwait(false);
        string sums = Encoding.UTF8.GetString(list);
        if (!_signed(list, signature) || !LinuxUpdateRules.SignedReleaseIsNewer(sums, job.Tag, new Version(0, 0))
            || UpdateService.ChecksumFor(sums, job.App.Installer) is not { } hash)
            throw new InstallException(Problem.NotVerified);
        return await FileAsync(new Uri(Release(job) + job.App.Installer), job.App.Installer, hash, job.Version, _ => true, progress, cancel).ConfigureAwait(false);
    }, cancel);
}
