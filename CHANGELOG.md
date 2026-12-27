# Changelog

## [0.1.0] - Unreleased

A setup wizard that installs the Killer Tools you pick and updates the ones you have.

### Added

- Installs and updates the ticked apps with their own installers. A new app is installed for your account, or on Windows for everyone on the computer if you tick that, and an update keeps the kind of copy you have. The Working page has a progress bar for each app and one for the whole run, and the Done page says why an app wasn't installed.
- Each download's checksum, signature, publisher and version are checked before it runs. A file that fails is deleted.
- Windows asks for permission once, and only for .NET 10 and apps that are installed for everyone.
- .NET 10 comes from Microsoft when a ticked app needs it and it's missing.
- An open app is never closed unasked. You can close it yourself, let KillerSetup ask it to close, or skip it. An app that KillerSetup can't close says so, and so does one whose old version still runs after the update.
- Select all ticks every app there is something to do for, and then becomes Clear. Ctrl+A does the same.
- On Windows, KillerSetup can open with one app or all of them already ticked: from its file name, such as `KillerSetup-KillerPDF.exe` or `KillerSetup-All.exe`, or with `--app KillerPDF` or `--app All`.
- An app that is installed both for everyone and for your account says so. Keep one updates the copy for everyone, removes the other one, and keeps your settings.
- An app that needs an administrator says so and can't be ticked. Where your account always has administrator rights, new apps are installed for everyone.
- Four steps: Welcome, Choose apps, Working and Done, with Back, Next and Cancel. Choosing needs at least one app, and the ticks stay when you go back.
- Choose apps has a tile for each app with its icon, its wordmark in its own color, and whether it's missing, up to date or has an update on GitHub. Apps with an update are ticked for you, and apps that are current can't be ticked.
- An open box beside the list. Each app you tick drops into it on top of the ones before, and the ones above fall down when you take one out. Below it is the size of the download, whether .NET 10 is needed, and whether Windows will ask for permission.
- The window opens large enough for all eight apps and can't be made smaller than that, also on a small laptop screen.
- On Linux, the same window shows which Killer Tools have a Linux version and which of yours have an update. With apt, dnf, or zypper it offers the version in the Killer Tools package repository, and says so when GitHub has another one.
- On Linux, the package manager installs the apps from that repository after your system has asked for permission once. Without one of the three, each app is an AppImage from its signed GitHub release, in your Applications folder and in the menu. An open app can stay open. KillerMCP is connected to the AI apps in your account.
- For Linux, a `.deb` and an `.rpm` that set up the Killer Tools package repository with its key, and an AppImage for systems without apt, dnf, or zypper. Started where there is one of them, the AppImage installs the right package in its place. Removing KillerSetup leaves the apps and the repository.
- An app icon: the open box.
- A message and a Try again button when GitHub can't be reached or doesn't answer.
- The fourteen Killer themes with their accents. It opens in Light with Green.
- A language menu, the keyboard shortcut card on F1, and an About card with the version and the program's SHA-256.
- Alt+Right and Alt+Left move between the steps.
