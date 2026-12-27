# KillerSetup

One installer for every [Killer Tools](https://killertools.net) app on Windows and Linux.

> **KillerSetup is in development, and there is no release yet.** This version is the wizard's window for Windows with a sample list. It doesn't download, install, update or change anything.

What it is being built to do:

- Show the latest version of each app.
- Install the ones you pick.
- Update the ones you already have.
- Set up the package repository for you on Linux.

## Building

The window needs the .NET 10 SDK on Windows.

```powershell
dotnet build KillerSetup.csproj
dotnet test tests\KillerSetup.Tests\KillerSetup.Tests.csproj
```

## License

KillerSetup is licensed under the [GNU General Public License Version 3](LICENSE).
