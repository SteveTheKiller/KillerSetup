# Changelog

## [2.1.0] - Unreleased

2.1.0 connects KillerMCP to each of your AI apps, on Windows and Linux, and speaks Dutch and Thai.

### Fixed

- On Windows, when the graphics driver hangs as KillerSetup starts, KillerSetup starts again without the graphics card instead of staying invisible and keeping the processor busy.
- A window that opens maximized shows the right mark on its button at once.
- On Windows, Chinese, Japanese, Korean, Arabic, Hebrew, Persian, Hindi, Bengali and Thai no longer look oversized in the footer, in every theme but 98SE.

### Changed

- In every theme but 98SE, app tiles, buttons and fields look cut from paper by hand, corners are square, and headings and the current step stand on a highlighter stroke. In Trash Polka that makes them easy to read over the artwork.
- A ticked app's whole tile has the color of what is selected, in every theme but 98SE.
- The page with its open step, the tiles and the buttons stand out with a light edge at the top and left and a dark one at the bottom and right, and the four buttons at the foot of the sidebar have the Killer icons, in every theme but 98SE.
- The shortcuts card shows its keys as cut paper and its groups on strokes in their colors, in every theme but 98SE.
- Menus grow with the app size.
- The theme menu has no check box for the Killer icons any more, because it changed nothing in KillerSetup.

### Added

- With KillerMCP 2.1.0 or later, its tile has an AI apps button. The page behind it shows which AI apps have KillerMCP and connects or disconnects each one, on Windows and Linux.
- Dutch and Thai, for 30 languages in all.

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
