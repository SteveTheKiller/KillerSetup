using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using KillerSetup.Services;
using Microsoft.Win32;
using Xunit;

namespace KillerSetup.Tests;

/// <summary>An app's settings outlive an uninstaller that deletes them. These use a key and a folder of their own.</summary>
public sealed class SavedSettingsTests : IDisposable
{
    private readonly string _path = @"Software\KillerSetup.Tests-" + Guid.NewGuid().ToString("N");
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "KillerSetup.Tests-" + Guid.NewGuid().ToString("N"));

    public SavedSettingsTests()
    {
        using var key = Registry.CurrentUser.CreateSubKey(_path)!;
        key.SetValue("Theme", "Dark");
        key.SetValue("", "standard");
        key.SetValue("Count", 7);
        key.SetValue("Ticks", 1234567890123L, RegistryValueKind.QWord);
        key.SetValue("Folder", @"%TEMP%\x", RegistryValueKind.ExpandString);
        key.SetValue("Recent", new[] { @"C:\a ""b""", "ö" }, RegistryValueKind.MultiString);
        key.SetValue("Blob", new byte[] { 0, 1, 255 });
        key.SetValue("InstallPath", @"C:\old\App.exe");
        using var sub = key.CreateSubKey(@"Settings\Window")!;
        sub.SetValue("Left", "10");
    }

    public void Dispose()
    {
        Registry.CurrentUser.DeleteSubKeyTree(_path, throwOnMissingSubKey: false);
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    private SavedSettings Save() => SavedSettings.Save(_path, _folder, "KillerPDF");
    private string[] Files() => Directory.Exists(_folder) ? Directory.GetFiles(_folder) : [];

    [Fact]
    public void Deleted_settings_come_back_as_they_were_without_the_marks_of_the_removed_copy()
    {
        var saved = Save();
        Assert.Single(Files());
        Registry.CurrentUser.DeleteSubKeyTree(_path);

        Assert.Null(saved.PutBack());

        using var key = Registry.CurrentUser.OpenSubKey(_path)!;
        Assert.Equal("Dark", key.GetValue("Theme"));
        Assert.Equal("standard", key.GetValue(""));
        Assert.Equal(7, key.GetValue("Count"));
        Assert.Equal(1234567890123L, key.GetValue("Ticks"));
        Assert.Equal(@"%TEMP%\x", key.GetValue("Folder", null, RegistryValueOptions.DoNotExpandEnvironmentNames));
        Assert.Equal(RegistryValueKind.ExpandString, key.GetValueKind("Folder"));
        Assert.Equal(new[] { @"C:\a ""b""", "ö" }, key.GetValue("Recent"));
        Assert.Equal(new byte[] { 0, 1, 255 }, key.GetValue("Blob"));
        Assert.Null(key.GetValue("InstallPath"));
        using var sub = key.OpenSubKey(@"Settings\Window")!;
        Assert.Equal("10", sub.GetValue("Left"));
        Assert.Empty(Files());
    }

    [Fact]
    public void The_file_is_one_that_Windows_can_import()
    {
        Save();

        string[] lines = File.ReadAllLines(Assert.Single(Files()));
        Assert.Equal("Windows Registry Editor Version 5.00", lines[0]);
        Assert.Contains($@"[HKEY_CURRENT_USER\{_path}\Settings\Window]", lines);
        Assert.Contains("\"Left\"=hex(1):31,00,30,00,00,00", lines);
        Assert.Contains("\"Count\"=hex(4):07,00,00,00", lines);
        Assert.Contains("\"Blob\"=hex(3):00,01,ff", lines);
        Assert.Contains(lines, line => line.StartsWith("@=hex(1):"));
        Assert.DoesNotContain(lines, line => line.Contains("InstallPath"));
    }

    [Fact]
    public void Settings_that_cannot_be_put_back_stay_in_the_file_and_it_is_named()
    {
        var saved = Save();
        Registry.CurrentUser.DeleteSubKeyTree(_path);
        using var refused = Registry.CurrentUser.CreateSubKey(_path)!;
        using var me = WindowsIdentity.GetCurrent();
        var rights = refused.GetAccessControl();
        var no = new RegistryAccessRule(me.User!, RegistryRights.SetValue | RegistryRights.CreateSubKey, AccessControlType.Deny);
        rights.AddAccessRule(no);
        refused.SetAccessControl(rights);

        string? file = saved.PutBack();

        rights.RemoveAccessRule(no);
        refused.SetAccessControl(rights);

        Assert.Equal(Assert.Single(Files()), file);
    }

    [Fact]
    public void An_app_without_settings_needs_no_file()
    {
        Registry.CurrentUser.DeleteSubKeyTree(_path);

        Assert.Null(Save().PutBack());
        Assert.Empty(Files());
        Assert.Null(Registry.CurrentUser.OpenSubKey(_path));
    }

    [Theory]
    [InlineData("\"C:\\Users\\a b\\KillerPDF.exe\" /uninstall-silent", @"C:\Users\a b\KillerPDF.exe", "/uninstall-silent")]
    [InlineData("\"C:\\x\\Setup.exe\" /silent /uninstall", @"C:\x\Setup.exe", "/silent /uninstall")]
    [InlineData("C:\\x\\Setup.exe /S", null, null)]
    [InlineData("\"powershell.exe\" -File x", null, null)]
    [InlineData("\"C:\\x\\Setup.exe", null, null)]
    [InlineData(null, null, null)]
    public void Only_a_command_with_a_whole_path_in_quotes_is_run(string? command, string? program, string? arguments)
    {
        var found = UninstallEntries.Split(command);

        Assert.Equal(program, found?.Program);
        Assert.Equal(arguments, found?.Arguments);
    }
}
