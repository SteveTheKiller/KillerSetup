using KillerSetup.Features.Catalog;
using KillerSetup.Features.Install;
using Xunit;

namespace KillerSetup.Tests;

/// <summary>Which files may run. The values of the good ones are what the released files say about themselves.</summary>
public class PackageRulesTests
{
    private const string Publisher = "CN=Open Source Developer Stephen Riley, O=Open Source Developer, L=Los Angeles, S=California, C=US";
    private const string DotNetSigner = "CN=.NET, O=Microsoft Corporation, L=Redmond, S=Washington, C=US";
    private static readonly KillerApp Mcp = new("KillerMCP", "KillerMCP-Setup.exe", "text");
    private static readonly Version Offered = new(2, 0, 1), Net = new(10, 0, 16);

    private static PackageFile App(bool signed = true, string signer = Publisher, string name = "KillerMCP-Setup.exe", string version = "2.0.1.0") =>
        new(signed, signer, name, new Version(version));

    private static PackageFile DotNet(bool signed = true, string signer = DotNetSigner,
        string name = "windowsdesktop-runtime-10.0.16-win-x64.exe", string version = "10.0.16.50000") => new(signed, signer, name, new Version(version));

    [Fact]
    public void The_released_installer_may_run() => Assert.True(PackageRules.IsRelease(App(), Mcp, Offered));

    /// <summary>A program made with .NET 10 keeps the name of its library there.</summary>
    [Fact]
    public void An_original_name_that_ends_in_dll_is_the_same_app() =>
        Assert.True(PackageRules.IsRelease(App(name: "KillerMCP-Setup.dll"), Mcp, Offered));

    [Fact]
    public void An_app_file_that_differs_in_anything_may_not_run()
    {
        PackageFile[] wrong =
        [
            App(signed: false),
            App(signer: "CN=Somebody Else, O=Open Source Developer Stephen Riley, C=US"),
            App(signer: "CN=\"Open Source Developer Stephen Riley, Inc\", C=US"),
            App(signer: ""),
            App(name: "KillerNotes.exe"),
            App(name: "KillerMCP.exe"),
            App(name: ""),
            App(version: "2.0.0.0"),
            App(version: "2.0.2.0"),
        ];
        Assert.All(wrong, file => Assert.False(PackageRules.IsRelease(file, Mcp, Offered), file.ToString()));
    }

    [Fact]
    public void Microsofts_installer_of_that_NET_10_may_run() => Assert.True(PackageRules.IsNet10(DotNet(), Net));

    [Fact]
    public void Another_file_signed_by_Microsoft_may_not_run_as_NET_10()
    {
        PackageFile[] wrong =
        [
            DotNet(signed: false),
            DotNet(signer: "CN=.NET, O=Somebody Else, C=US"),
            DotNet(signer: "CN=.NET, O=\"Somebody Else, O=Microsoft Corporation\", C=US"),
            DotNet(signer: "CN=Microsoft Windows, O=Microsoft Corporation, C=US"),
            DotNet(signer: Publisher),
            DotNet(name: "cmd.exe"),
            DotNet(name: "windowsdesktop-runtime-10.0.16-win-x86.exe"),
            DotNet(name: "windowsdesktop-runtime-10.0.15-win-x64.exe"),
            DotNet(version: "10.0.15.50000"),
        ];
        Assert.All(wrong, file => Assert.False(PackageRules.IsNet10(file, Net), file.ToString()));
        // Only 10.0, whatever is asked for.
        Assert.False(PackageRules.IsNet10(DotNet(name: "windowsdesktop-runtime-11.0.1-win-x64.exe", version: "11.0.1.50000"), new Version(11, 0, 1)));
    }
}
