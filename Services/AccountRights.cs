using System.Security.Principal;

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
}
