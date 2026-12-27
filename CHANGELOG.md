# Changelog

## [2.0.0] - Unreleased

A setup wizard that installs the Killer Tools you pick and updates the ones you have, on Windows and Linux.

### Added

- Choose apps shows every Killer app, whether you have it, and whether GitHub has an update. Apps with an update are ticked for you, and one press of Install does the rest.
- The first page lists the Killer apps on your computer, with their versions and the updates that wait.
- From a terminal, `install`, `update` and `list` do the same without a window, for one app, several or all. `--quiet` never asks anything, and the exit code says whether everything worked.
- Every download's checksum, signature, publisher and version are checked before it runs. A file that fails is deleted.
- An open app is never closed unasked. You close it yourself, let KillerSetup ask it to close, or skip it.
- Windows asks for permission once, and only for .NET 10 and apps that are installed for everyone. A new app is installed for your account, or for everyone if you tick that. An update keeps the kind of copy you have.
- On Linux with apt, dnf, or zypper, KillerSetup's `.deb` or `.rpm` sets up the signed Killer Tools package repository, and your package manager installs the apps from it. Removing KillerSetup leaves the apps and the repository.
- On other Linux systems, KillerSetup and the apps are AppImages, checked against their signed releases and added to your menu.
- .NET 10 comes from Microsoft when a ticked app needs it and it's missing.
- An app that is installed twice, for everyone and for your account, says so. Keep one updates the copy for everyone, removes the other one and keeps your settings.
- Each app has a progress bar, the whole run has one, and the last page says why an app wasn't installed.
- On Linux, KillerMCP is connected to the AI apps in your account right after it is installed.
- On Windows, KillerSetup opens with one app or all of them ticked when its file is named that way, such as `KillerSetup-KillerPDF.exe` or `KillerSetup-All.exe`, or with `--app KillerPDF` or `--app All`.
- 28 languages, the fourteen Killer themes with their accents, and a card with the keyboard shortcuts on F1.
- An open box that fills up with the apps you tick.
