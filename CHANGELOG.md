# Changelog

## [2.1.0] - 2027-01-01

2.1.0 connects KillerMCP to each of your AI apps, has a new look and the Exposure theme, and speaks Dutch and Thai.

### Fixed

- On Windows, KillerSetup no longer stays invisible when the graphics driver hangs at the start. It starts again without the graphics card.
- On Windows, footer text in Chinese, Japanese, Korean, Arabic, Hindi, Thai and similar scripts is no longer oversized, in every theme but 98SE.
- When an app is installed twice, the Keep one button no longer covers part of its description. The tile grows where it has to.
- A window that opens maximized shows the Restore button right away.
- The .NET logo is no longer mirrored in Arabic, Hebrew, Persian and Urdu.

### Changed

- In every theme but 98SE, tiles, buttons and fields look cut from paper, and headings and the current step stand on a highlighter stroke.
- Bruised, Sepulchre, Mourning and Delirium are each one theme in eight colors. Bruised takes the place of Blood, Greed and Cyanotic, and Delirium that of Malaise and Ectoplasm. The one you use keeps its color.
- Mourning's lavender is a little lighter, and its seven new colors have light windows with dark pages.
- The apps' icons and names are redrawn. In 98SE, the title bar's icon and name are larger too.
- In every theme but 98SE, each key on the F1 keyboard says in a word or two what it does.
- Menus grow with the app size, and the language menu has up to three columns.

### Added

- KillerMCP 2.1.0 or later has an AI apps button on its tile, to connect or disconnect each of your AI apps. When a settings file has to be changed by hand, it shows the entry to copy and opens the file.
- Dutch and Thai, which makes 30 languages.
- Exposure, a theme that looks like a damaged strip of film, in eight dark colors.

## [2.0.0] - 2026-12-28

A setup wizard that installs the Killer Tools you pick and updates the ones you have, on Windows and Linux.

### Added

- Choose apps shows every Killer app, whether you have it, and whether GitHub has an update. Apps with an update are ticked for you, and one press of Install does the rest.
- Every download's checksum, signature, publisher, and version are checked before it runs. A file that fails is deleted.
- An open app is never closed unasked. You close it yourself, let KillerSetup ask it to close, or skip it.
- Windows asks for permission once, and only for .NET 10 and apps that are installed for everyone. A new app is installed for your account, or for everyone if you tick that. An update keeps the kind of copy you have.
- An app that is installed twice, for everyone and for your account, says so. Keep one updates the copy for everyone, removes the other one, and keeps your settings.
- .NET 10 comes from Microsoft when a ticked app needs it and it's missing. Its row has the official .NET logo.
- On Linux with apt, dnf, or zypper, KillerSetup's `.deb` or `.rpm` sets up the signed Killer Tools package repository, and your package manager installs the apps from it. Removing KillerSetup leaves the apps and the repository.
- On other Linux systems, KillerSetup and the apps are AppImages, checked against their signed releases and added to your menu.
- On Linux, the window connects KillerMCP to the AI apps in your account right after it is installed.
- From a terminal, `install`, `update`, and `list` do the same without a window, for one app, several, or all. `--quiet` never asks anything, and the exit code says whether everything worked.
- On Windows, KillerSetup opens with one app or all of them ticked when its file is named that way, such as `KillerSetup-KillerPDF.exe` or `KillerSetup-All.exe`, or with `--app KillerPDF` or `--app All`.
- The first page lists the Killer apps on your computer, with their versions and the updates that wait. While apps are installed, each one has a progress bar, and the last page says why an app wasn't installed.
- 28 languages, the fourteen Killer themes with their accents, and a card with the keyboard shortcuts on F1.
