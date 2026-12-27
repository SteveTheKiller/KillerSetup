namespace KillerSetup.Features.Catalog;

/// <summary>Some apps run on the .NET 10 Desktop Runtime. A newer or older .NET doesn't stand in for it.</summary>
public static class DotNet
{
    /// <param name="installed">The versions Windows lists. A preview has a dash in its version and doesn't count.</param>
    public static bool Has10(IEnumerable<string> installed) =>
        installed.Any(text => Version.TryParse(text, out var version) && version is { Major: 10, Minor: 0 });
}
