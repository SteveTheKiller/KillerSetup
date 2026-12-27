# KillerSetup

One installer for every [Killer Tools](https://killertools.net) app on Windows and Linux.

> **KillerSetup is in development, and there is no release yet.** This version runs on Windows, and its installing part hasn't been tried on a real computer yet.

- It installs the apps you pick, each with its own installer from its GitHub release, and updates the ones you already have. Portable copies are left alone.
- It checks every download's checksum, signature and version before it runs.
- It gets .NET 10 from Microsoft when an app needs it.
- Still to come: setting up the package repository for you on Linux.

## Building

KillerSetup runs on .NET Framework 4.8, which Windows 11 and Windows 10 from version 1903 already have. Building it needs the .NET 10 SDK on Windows.

```powershell
dotnet build KillerSetup.csproj
dotnet test tests\KillerSetup.Tests\KillerSetup.Tests.csproj
```

## License

KillerSetup is licensed under the [GNU General Public License Version 3](LICENSE).
