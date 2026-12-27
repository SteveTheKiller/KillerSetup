using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;

namespace KillerSetup.Services;

internal static class AccountRights
{
    /// <summary>Whether Windows can ask this account for permission without another person's password. An administrator who
    /// runs without the rights still carries the group, marked as one that only denies.</summary>
    internal static bool IsAdministratorAccount()
    {
        using var identity = WindowsIdentity.GetCurrent();
        string administrators = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null).Value;
        return identity.Claims.Any(claim => claim.Value == administrators);
    }

    internal static bool IsAlwaysAdministrator()
    {
        using var self = Process.GetCurrentProcess();
        return IsAlwaysAdministrator(self.Id);
    }

    /// <summary>Whether a program has administrator rights that nobody was asked for: UAC is off, or its account is the
    /// built-in Administrator. Rights that came from a question belong to a pair of tokens, and these don't.</summary>
    internal static bool IsAlwaysAdministrator(int processId) => Token(processId) is (true, Single);

    /// <summary>Whether a program is run by an administrator, who may add programs for everyone: one Windows never asks, or
    /// one it does, whose program then holds the lesser token of the pair. A standard account has a single token without
    /// rights. A program that was itself started as administrator doesn't count: another person may have said yes to it.</summary>
    internal static bool IsAdministratorsProgram(int processId) => IsAdministrators(Token(processId));

    internal static bool IsAdministrators((bool Elevated, int Type)? token) => token is (true, Single) or (_, Lesser);

    private const int Single = 1, Lesser = 3;   // TokenElevationTypeDefault and TokenElevationTypeLimited

    private static (bool Elevated, int Type)? Token(int processId)
    {
        const int elevation = 20, elevationType = 18;
        using var process = OpenProcess(0x1000 /* PROCESS_QUERY_LIMITED_INFORMATION */, false, processId);
        if (process.IsInvalid || !OpenProcessToken(process, 8 /* TOKEN_QUERY */, out var token)) return null;
        using (token)
            return GetTokenInformation(token, elevation, out int elevated, sizeof(int), out _)
                && GetTokenInformation(token, elevationType, out int type, sizeof(int), out _) ? (elevated != 0, type) : null;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern SafeProcessHandle OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int id);

    [DllImport("advapi32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool OpenProcessToken(SafeProcessHandle process, uint access, out SafeAccessTokenHandle token);

    [DllImport("advapi32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetTokenInformation(SafeAccessTokenHandle token, int kind, out int value, int length, out int returned);
}
