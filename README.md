<p align="center">
  <a href="https://killertools.net/setup"><picture>
    <source media="(prefers-color-scheme: light)" srcset="docs/wordmark-light.png">
    <img src="docs/wordmark.png" height="180" alt="KillerSetup: One Installer for Every Killer App">
  </picture></a>
</p>

KillerSetup installs and updates the [Killer Tools](https://killertools.net) apps on Windows and Linux. Tick the ones you want, press Install, and it does the rest. It's free and open source, with no account and no telemetry.

- Shows every Killer app, which ones you have, and which have an update.
- Checks every download before it runs, and deletes one that fails.
- Never closes an open app without asking.
- Gets .NET 10 from Microsoft when an app needs it.

## Windows

[Download KillerSetup.exe](https://github.com/SteveTheKiller/KillerSetup/releases/latest/download/KillerSetup.exe) and run it. It's one file that needs no install, for 64-bit Windows 11, or Windows 10 version 1903 and newer.

## Linux

For 64-bit Ubuntu 22.04, Debian 12, Fedora, openSUSE Leap 16, and newer. Download the file for your system, then run its command in the folder you saved it in:

| System | Download | Install |
| --- | --- | --- |
| Ubuntu, Debian | [.deb](https://github.com/SteveTheKiller/KillerSetup/releases/latest/download/KillerSetup-linux-amd64.deb) | `sudo apt install ./KillerSetup-linux-amd64.deb` |
| Fedora | [.rpm](https://github.com/SteveTheKiller/KillerSetup/releases/latest/download/KillerSetup-linux-x86_64.rpm) | `sudo dnf install ./KillerSetup-linux-x86_64.rpm` |
| openSUSE | [.rpm](https://github.com/SteveTheKiller/KillerSetup/releases/latest/download/KillerSetup-linux-x86_64.rpm) | `sudo zypper install --allow-unsigned-rpm ./KillerSetup-linux-x86_64.rpm` |
| Others | [AppImage](https://github.com/SteveTheKiller/KillerSetup/releases/latest/download/KillerSetup-x86_64.AppImage) | `chmod +x KillerSetup-x86_64.AppImage`, then open it |

The `.deb` and `.rpm` also add the signed Killer Tools repository, so your apps update with the rest of your system. The package file itself isn't signed. Its checksum is in the release's signed `SHA256SUMS.txt`.

## Command line

It works without its window too. On Linux, type `killersetup` in place of `.\KillerSetup.exe`.

```powershell
.\KillerSetup.exe install KillerPDF KillerScan
.\KillerSetup.exe update
.\KillerSetup.exe help
```

## License

[GNU General Public License Version 3](LICENSE). The .NET logo is copyright of the .NET authors, isn't covered by that license, and comes unchanged from [dotnet/brand](https://github.com/dotnet/brand).
