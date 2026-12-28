# KillerSetup

One installer for every [Killer Tools](https://killertools.net) app on Windows and Linux: KillerPDF, KillerNotes, KillerScan, KillerShell, Killendar, KillerBench, KillerShot, and KillerMCP.

It shows which of them you have and which have an update. Pick the ones you want, and it installs them one after another. The apps that need an update are already ticked. It's free, open source, needs no account, and has no telemetry. It only goes online for the version lists and for the files you asked for.

Get it at [killertools.net/setup](https://killertools.net/setup), or with the links below.

## What it does

- Installs the newest release of each app, and updates the ones you already have. Portable copies are left alone.
- Checks every download before it runs. A file that fails is deleted.
- Never closes an open app unasked. You close it yourself, let KillerSetup ask it to close, or skip it.
- Says why when an app wasn't installed, right beside that app.
- Has a Select all button, 28 languages, and the fourteen Killer themes. F1 shows the keyboard shortcuts.

## Windows

[Download KillerSetup.exe](https://github.com/SteveTheKiller/KillerSetup/releases/latest/download/KillerSetup.exe) and run it. It's one file, and it doesn't install itself. It needs Windows 11, or Windows 10 version 1903 or newer, on a 64-bit PC.

- **The apps' own installers.** KillerSetup downloads each app's installer from its GitHub release and checks the checksum, signature, publisher, and version. What you get is the same app you would get from its own site.
- **.NET 10.** KillerPDF, KillerBench, KillerShot, and KillerMCP need the .NET 10 Desktop Runtime. When it's missing, KillerSetup gets it from Microsoft.
- **For you or for everyone.** A new app is installed for your account, or for everyone on the PC if you tick that. An update keeps the kind of copy you have. KillerMCP is always for one account.
- **Permission.** Windows asks once in a run, and only for .NET 10 and for apps that are installed for everyone.
- **Installed twice.** An app that is there for everyone and for your account too says so. **Keep one** updates the copy for everyone, removes the other one, and keeps your settings.

KillerSetup doesn't update itself on Windows. To get a newer one, download it again.

### Starting with an app ticked

The name of the file decides what is ticked when KillerSetup opens. `KillerSetup-KillerPDF.exe` opens with KillerPDF ticked, and `KillerSetup-All.exe` with every app. Each release has the same program under those names, and you can rename the file yourself.

A switch does the same:

```powershell
.\KillerSetup.exe --app KillerPDF
.\KillerSetup.exe --app All
```

Neither one installs anything by itself. You still press Install.

## Linux

64-bit only, for Ubuntu 22.04, Debian 12, Fedora, openSUSE Leap 16, and newer. No .NET install needed.

Download the [.deb](https://github.com/SteveTheKiller/KillerSetup/releases/latest/download/KillerSetup-linux-amd64.deb) for Ubuntu and Debian, or the [.rpm](https://github.com/SteveTheKiller/KillerSetup/releases/latest/download/KillerSetup-linux-x86_64.rpm) for Fedora and openSUSE. Open it with your system's software app, or install it from the folder you saved it in.

On Ubuntu and Debian:

```sh
sudo apt install ./KillerSetup-linux-amd64.deb
```

On Fedora:

```sh
sudo dnf install ./KillerSetup-linux-x86_64.rpm
```

On openSUSE:

```sh
sudo zypper install --allow-unsigned-rpm ./KillerSetup-linux-x86_64.rpm
```

The package sets up the signed Killer Tools repository. KillerSetup then has apt, dnf, or zypper install the apps you pick, and your system asks for a password once in a run. After that, KillerSetup and the apps update with the rest of your system. Removing KillerSetup leaves the apps and the repository.

The package file itself isn't signed, so your system says that it comes from a third party. Its checksum is in the release's `SHA256SUMS.txt`, and that list is signed. Everything that comes from the repository afterwards is checked against its signed list.

Without apt, dnf, or zypper, or when the base system is read-only, use [KillerSetup-x86_64.AppImage](https://github.com/SteveTheKiller/KillerSetup/releases/latest/download/KillerSetup-x86_64.AppImage). Make it executable with `chmod +x KillerSetup-x86_64.AppImage` and start it. It installs the apps as AppImages for your account, checks each one against its signed release, and adds it to your menu. On a system that has a package manager, the AppImage installs the right package in its place.

An app with no Linux version stays in the list in gray and says so. KillerMCP has no AppImage, so it needs apt, dnf, or zypper. After KillerMCP is installed, KillerSetup connects it to the AI apps in your account.

## Command line

KillerSetup installs any of the apps without its window. The case of a name doesn't matter, and a wrong name installs nothing. Downloads get the same checks as in the window.

On Windows, in the folder with `KillerSetup.exe`:

```powershell
.\KillerSetup.exe install KillerPDF KillerScan | Out-Host
.\KillerSetup.exe install all --everyone --quiet | Out-Host
.\KillerSetup.exe update | Out-Host
.\KillerSetup.exe list | Out-Host
```

`| Out-Host` makes PowerShell wait until it's done and sets `$LASTEXITCODE`. This waits too, and gives the exit code itself:

```powershell
(Start-Process .\KillerSetup.exe 'install all --quiet' -Wait -PassThru).ExitCode
```

A batch file waits without either.

On Linux:

```sh
killersetup install KillerPDF KillerScan
sudo killersetup install all --quiet
killersetup update
killersetup list
```

With the AppImage, use its file name in place of `killersetup`.

- `install` also updates an app that is there already. `update` leaves out what you don't have. An update keeps the kind of copy you have.
- `--everyone` is for Windows and installs new apps for everyone on the PC. The terminal has to be opened as administrator. KillerMCP is always for one account, so install it from a normal terminal.
- `--quiet` never asks for permission and prints only the results. What would need permission fails and says so.
- Without `--quiet`, Windows asks only when .NET 10 is missing, and Linux asks for a password as it does with the window.
- An open app is never closed. One that can't be updated while it's open is skipped.
- With `sudo`, a new KillerMCP isn't connected to your AI apps yet, because it only connects them from your own account. Run `killermcp-configure register` without `sudo` afterwards.

Each app gets one line that says what became of it. The exit codes are:

| Code | Meaning |
| --- | --- |
| 0 | Everything you asked for is installed |
| 1 | Nothing was installed |
| 2 | The command wasn't understood, and nothing was changed |
| 3 | Some apps were installed and some failed |
| 5 | It needs administrator rights |
| 130 | You stopped it |

## Build from source

On Windows, with the .NET 10 SDK:

```powershell
git clone https://github.com/SteveTheKiller/KillerSetup.git
cd KillerSetup
dotnet build KillerSetup.csproj -c Release
dotnet test tests\KillerSetup.Tests\KillerSetup.Tests.csproj
```

The Linux version shares most of its code and uses Avalonia for the window. It needs the .NET 10 SDK and Python 3, which translates the window's layout first:

```sh
python3 Linux/translate.py
dotnet build Linux/KillerSetup.Linux.csproj
dotnet test tests/KillerSetup.Linux.Tests/KillerSetup.Linux.Tests.csproj
```

`Linux/Package/build-packages.sh` makes the `.deb`, the `.rpm`, and the AppImage on 64-bit Linux. `test-packages.sh` beside it checks them without installing anything.

## License

KillerSetup is licensed under the [GNU General Public License Version 3](LICENSE).

The .NET logo is copyright of the .NET authors and isn't covered by that license. It comes unchanged from [dotnet/brand](https://github.com/dotnet/brand).
