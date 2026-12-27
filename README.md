# KillerSetup

One installer for every [Killer Tools](https://killertools.net) app on Windows and Linux.

> **KillerSetup is in development, and there is no release yet.** This version runs on Windows and shows the installed and the latest version of each app, which it reads from GitHub. It doesn't download, install, update or change anything.

What it is being built to do:

- Install the apps you pick, each with its own installer. Portable copies are left alone.
- Update the ones you already have.
- Set up the package repository for you on Linux.

## Building

KillerSetup runs on .NET Framework 4.8, which Windows 11 and Windows 10 from version 1903 already have. Building it needs the .NET 10 SDK on Windows.

```powershell
dotnet build KillerSetup.csproj
dotnet test tests\KillerSetup.Tests\KillerSetup.Tests.csproj
```

## License

KillerSetup is licensed under the [GNU General Public License Version 3](LICENSE).
