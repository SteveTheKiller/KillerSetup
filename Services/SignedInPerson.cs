using System.Runtime.InteropServices;
using System.Security.Principal;
using KillerFamily.Deployment;

namespace KillerSetup.Services;

/// <summary>Whose apps are shown: those of the person who is signed in to Windows here. With another person's administrator
/// password, this program runs as that other person.</summary>
/// <param name="IsSomeoneElse">It isn't the account this program runs as, or that can't be told.</param>
/// <param name="Sid">The other account, or null when it can't be told. Only the apps for everyone are known then.</param>
internal sealed record SignedInPerson(bool IsSomeoneElse, string? Sid = null)
{
    /// <summary>Without administrator rights, this program can only look at its own account and work for that one.</summary>
    internal static SignedInPerson Here => Known.Value;
    private static readonly Lazy<SignedInPerson> Known = new(() =>
    {
        if (!InstallerExitCodes.IsElevated()) return new(false);
        using var self = WindowsIdentity.GetCurrent();
        return Find(NameOfSession(), self.Name, self.User!.Value, SidOf);
    });

    /// <param name="signedIn">Windows' name for the person, empty where nobody is signed in, or null when it didn't say.</param>
    /// <param name="sidOf">The account behind a name, or null when Windows doesn't know it.</param>
    internal static SignedInPerson Find(string? signedIn, string ownName, string ownSid, Func<string, string?> sidOf)
    {
        if (signedIn is null) return new(true);
        if (signedIn.Length == 0 || string.Equals(signedIn, ownName, StringComparison.OrdinalIgnoreCase)) return new(false);
        string? sid = sidOf(signedIn);
        return sid == ownSid ? new(false) : new(true, sid);
    }

    /// <summary>The version of an installed app, for everyone or for this person.</summary>
    /// <param name="own">What Windows lists for everyone, and for this program's own account.</param>
    /// <param name="of">What it lists for the account of a Sid.</param>
    internal string? DisplayVersion(string app, bool everyone, Func<string, bool, string?> own, Func<string, string, string?> of) =>
        everyone || !IsSomeoneElse ? own(app, everyone) : Sid is null ? null : of(app, Sid);

    private static string? NameOfSession()
    {
        const int userName = 5, domainName = 7;
        if (Ask(userName) is not { } user) return null;
        if (user.Length == 0) return "";
        return Ask(domainName) is { } domain ? domain.Length == 0 ? user : domain + "\\" + user : null;
    }

    private static string? Ask(int what)
    {
        if (!WTSQuerySessionInformation(IntPtr.Zero, -1 /* WTS_CURRENT_SESSION */, what, out var text, out _)) return null;
        try { return Marshal.PtrToStringUni(text); }
        finally { WTSFreeMemory(text); }
    }

    private static string? SidOf(string name)
    {
        try { return new NTAccount(name).Translate(typeof(SecurityIdentifier)).Value; }
        catch (SystemException) { return null; }   // Windows doesn't know the name, or its domain can't be reached
    }

    [DllImport("wtsapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "WTSQuerySessionInformationW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WTSQuerySessionInformation(IntPtr server, int session, int what, out IntPtr text, out int length);

    [DllImport("wtsapi32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern void WTSFreeMemory(IntPtr memory);
}
