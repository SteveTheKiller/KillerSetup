# KillerSetup

One installer for every [Killer Tools](https://killertools.net) app on Windows and Linux.

> **KillerSetup is in development, and there is no release yet.**

- It installs the apps you pick, and updates the ones you already have. Portable copies are left alone, and an open app is never closed unasked.
- On Windows, each app comes with its own installer from its GitHub release. The checksum, signature and version of every download are checked before it runs, and .NET 10 comes from Microsoft when an app needs it.
- On Linux, KillerSetup's `.deb` or `.rpm` sets up the Killer Tools package repository, and apt, dnf, or zypper installs the apps from it. The repository stays when you remove KillerSetup. On other systems, KillerSetup is an AppImage and so are the apps. Where there is apt, dnf, or zypper, the AppImage installs the right package in its place.
- It speaks 28 languages.

## Installing on Linux

Open the downloaded `.deb` or `.rpm` with your system's software app, or use the package manager in the folder you saved it in:

```bash
sudo apt install ./KillerSetup-linux-amd64.deb
sudo dnf install ./KillerSetup-linux-x86_64.rpm
sudo zypper install --allow-unsigned-rpm ./KillerSetup-linux-x86_64.rpm
```

The packages themselves aren't signed, so your system says that this one comes from a third party. The release's `SHA256SUMS.txt` is signed and has the checksum of each file. Apps and updates that come from the repository afterwards are checked against its signed list. The packages need glibc 2.34 or newer.

## Building

On Windows, KillerSetup runs on .NET Framework 4.8, which Windows 11 and Windows 10 from version 1903 already have. Building it needs the .NET 10 SDK on Windows.

```powershell
dotnet build KillerSetup.csproj
dotnet test tests\KillerSetup.Tests\KillerSetup.Tests.csproj
```

The Linux version shares most of its code and uses Avalonia for the window. Building it needs the .NET 10 SDK and Python 3, which translates the window's layout first.

```bash
python3 Linux/translate.py
dotnet build Linux/KillerSetup.Linux.csproj
dotnet test tests/KillerSetup.Linux.Tests/KillerSetup.Linux.Tests.csproj
```

`Linux/Package/build-packages.sh` makes the `.deb`, the `.rpm` and the AppImage on 64-bit Linux, and `test-packages.sh` beside it checks them without installing anything.

## License

KillerSetup is licensed under the [GNU General Public License Version 3](LICENSE).
