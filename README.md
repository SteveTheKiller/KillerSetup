# KillerSetup

A setup wizard for the [Killer Tools](https://killertools.net): one window to pick the apps you want on your computer.

KillerSetup is in early development. This version shows the steps with a sample list. It doesn't download, install or change anything yet.

## Building

KillerSetup needs the .NET 10 SDK on Windows.

```powershell
dotnet build KillerSetup.csproj
dotnet test tests\KillerSetup.Tests\KillerSetup.Tests.csproj
```
