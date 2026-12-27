using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using KillerSetup.Features.Catalog;
using KillerSetup.Services;

namespace KillerSetup.Features.Install;

/// <summary>What a program file says about itself.</summary>
/// <param name="Signed">Windows accepts its signature.</param>
/// <param name="Signer">The certificate's subject, in full.</param>
/// <param name="OriginalName">The file name it was built with.</param>
public sealed record PackageFile(bool Signed, string Signer, string OriginalName, Version Version)
{
    internal static PackageFile Read(string path)
    {
        var (valid, _, _, signer) = CodeSignature.Inspect(path);
        var info = System.Diagnostics.FileVersionInfo.GetVersionInfo(path);
        return new(valid, signer, info.OriginalFilename ?? "", new(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart, info.FilePrivatePart));
    }
}

/// <summary>The two kinds of file that may run: the release of a Killer app that was asked for, and Microsoft's installer
/// of the .NET 10 Desktop Runtime. The copy with administrator rights asks here again, on its own copy of the file.</summary>
public static class PackageRules
{
    public static bool IsRelease(PackageFile file, KillerApp app, Version version) =>
        file.Signed && Names(file.Signer, "CN", ReleaseIdentity.PublisherCommonName)
        && System.IO.Path.GetFileNameWithoutExtension(file.OriginalName) == System.IO.Path.GetFileNameWithoutExtension(app.Installer)
        && Same(file.Version, version);

    public static bool IsNet10(PackageFile file, Version version) =>
        version is { Major: 10, Minor: 0 } && file.Signed
        && Names(file.Signer, "CN", ".NET") && Names(file.Signer, "O", "Microsoft Corporation")
        && file.OriginalName == Net10Name(version) && Same(file.Version, version);

    internal static string Net10Name(Version version) => $"windowsdesktop-runtime-{version.ToString(3)}-win-x64.exe";

    private static bool Same(Version file, Version asked) => file.ToString(3) == asked.ToString(3);

    /// <summary>Whether the subject has exactly one such part, with exactly this value.</summary>
    private static bool Names(string subject, string part, string value)
    {
        string[] lines;
        try { lines = new X500DistinguishedName(subject).Decode(X500DistinguishedNameFlags.UseNewLines).Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries); }
        catch (CryptographicException) { return false; }
        var found = lines.Where(line => line.StartsWith(part + "=", StringComparison.Ordinal)).ToList();
        return found.Count == 1 && found[0] == part + "=" + value;
    }
}
