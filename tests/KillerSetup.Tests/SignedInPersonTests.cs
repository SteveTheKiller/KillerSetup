using KillerSetup.Services;
using Xunit;

namespace KillerSetup.Tests;

/// <summary>Started with another person's administrator password, KillerSetup runs as that person. The apps it shows are
/// still those of the person who is signed in.</summary>
public class SignedInPersonTests
{
    /// <summary>KillerSetup runs as PC\admin.</summary>
    private static SignedInPerson Find(string? signedIn) => SignedInPerson.Find(signedIn, @"PC\admin", "S-1-5-21-1",
        name => name switch { @"PC\admin" or "same@example.com" => "S-1-5-21-1", @"PC\user" => "S-1-5-21-2", _ => null });

    private static string? Version(SignedInPerson person, bool everyone) => person.DisplayVersion("KillerNotes", everyone,
        (_, all) => all ? "3.0.0" : "1.0.0", (_, sid) => sid == "S-1-5-21-2" ? "2.0.0" : null);

    [Fact]
    public void It_lists_the_apps_of_the_person_who_is_signed_in()
    {
        var person = Find(@"PC\user");

        Assert.True(person.IsSomeoneElse);
        Assert.Equal("2.0.0", Version(person, everyone: false));
        Assert.Equal("3.0.0", Version(person, everyone: true));
    }

    [Theory]
    [InlineData(@"PC\admin")]
    [InlineData("same@example.com")]   // another name of the same account
    [InlineData("")]                   // a service or a remote terminal, where nobody is signed in
    public void Its_own_account_is_nobody_else(string signedIn)
    {
        var person = Find(signedIn);

        Assert.False(person.IsSomeoneElse);
        Assert.Equal("1.0.0", Version(person, everyone: false));
    }

    /// <summary>A domain account's name can't always be looked up away from the office.</summary>
    [Fact]
    public void Its_own_account_is_known_by_name_when_Windows_cannot_look_it_up() =>
        Assert.False(SignedInPerson.Find(@"OFFICE\Admin", @"office\admin", "S-1-5-21-1", _ => null).IsSomeoneElse);

    [Theory]
    [InlineData(null)]
    [InlineData(@"OFFICE\user")]
    public void When_it_cannot_tell_who_it_is_only_the_apps_for_everyone_are_listed(string? signedIn)
    {
        var person = Find(signedIn);

        Assert.True(person.IsSomeoneElse);
        Assert.Null(Version(person, everyone: false));
        Assert.Equal("3.0.0", Version(person, everyone: true));
    }
}
