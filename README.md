**English** · [العربية](README.ar.md)

<p align="center"><img src="docs/readme/en/home.png" alt="The first page of RestAura" width="860"></p>

<h1 align="center">RestAura</h1>
<p align="center"><b>Your computer as it was, after a format.</b><br>Before a format it lists what is on your computer and backs it up. Afterwards it brings back what you choose. In between it removes programs completely and cleans up.</p>

<div align="center">

[![Version](https://img.shields.io/github/v/release/Sattout-Flix/Flix-RestAura?style=for-the-badge&label=Version&color=ff7a00&labelColor=11141c)](https://github.com/Sattout-Flix/Flix-RestAura/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/Sattout-Flix/Flix-RestAura/total?style=for-the-badge&label=Downloads&color=ff7a00&labelColor=11141c)](https://github.com/Sattout-Flix/Flix-RestAura/releases)
![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011-ff7a00?style=for-the-badge&labelColor=11141c)
[![License](https://img.shields.io/badge/License-GPL--3.0-ff7a00?style=for-the-badge&labelColor=11141c)](LICENSE)

### [⬇ Download Flix-RestAura-Setup.exe](https://github.com/Sattout-Flix/Flix-RestAura/releases/latest/download/Flix-RestAura-Setup.exe)

</div>

> [!IMPORTANT]
> Download RestAura only from this repository's [Releases](https://github.com/Sattout-Flix/Flix-RestAura/releases). The setup is not signed with a paid certificate, so Windows SmartScreen may say it doesn't know it: *More info*, then *Run anyway*. Every release is built on GitHub from the code you see here, and [you can check that](#is-it-really-this-code).

> [!WARNING]
> A whole round with a real format in the middle has not been tried yet. Keep a second copy of what you can't lose, and open the backup on another computer before you format.

## What it does

### Before a format

It finds your programs, games, drivers, Windows and program settings, game saves, Wi-Fi networks, browsers and folders. Each has its own switch, its size and the drive it is on. The backup is checked afterwards, and can be locked with a password.

<p align="center"><img src="docs/readme/en/programs.png" alt="The list of programs" width="860"></p>

### After it

Open RestAura from the backup and tick what should come back. Programs are downloaded and installed by themselves where Windows' own package manager knows them; for the others you get a link or your saved installer.

### Browsers

Bookmarks, settings, site permissions and extensions of Brave, Chrome, Edge, Vivaldi, Opera and Firefox, each one your choice. Passwords and sign-ins are not saved. The home page and the search engine of Chrome and its relatives are protected by the browser and can't be carried over.

<p align="center"><img src="docs/readme/en/browser.png" alt="Choosing what to keep from each browser" width="860"></p>

### Remove completely

The bin beside a program runs its own uninstaller, then shows the folders, registry keys and shortcuts it left, and you choose what goes. *Leftovers of things removed long ago* looks for what older programs and games left behind. Folders go to the Recycle Bin, and a copy of the registry keys is kept.

### Cleaning

Temporary files, crash reports, old Windows updates and the caches of browsers and programs. It looks first and shows the size of each; nothing is deleted before you choose.

<p align="center"><img src="docs/readme/en/clean.png" alt="The cleaning page" width="860"></p>

## Install

1. Download [Flix-RestAura-Setup.exe](https://github.com/Sattout-Flix/Flix-RestAura/releases/latest/download/Flix-RestAura-Setup.exe) and open it.
2. Choose the folder and the shortcuts, then *Install*.

You need Windows 10 or 11, 64-bit, and administrator rights. RestAura speaks English and Arabic.

## Updates

When there is a new version, a bar shows up at the top of the window and fills while it downloads. Nothing is downloaded until you press it.

<p align="center"><img src="docs/readme/en/update.png" alt="The update bar at the top of the window" width="860"></p>

- **Your settings aren't touched.** They live in `%LOCALAPPDATA%\RestAura`, away from the program, and a copy is kept in `backup` before every update (the last five).
- **Only a whole file is used.** Its size and SHA-256 have to match what the release says.
- **There is a way back.** If the new version doesn't start within a minute, the old one is put back with your settings and says so.

You can switch looking for updates off in the settings.

## Privacy

No account, no ads, and nothing about you is collected. Backups go only where you put them. A backup without a password holds your Wi-Fi passwords as plain text, so lock it. RestAura goes online for new versions (github.com) and for what you ask it to install or open: Windows' package manager, Steam, Epic, the pages of the programs themselves, and a Bing search for programs it has no link to.

## Is it really this code?

Each release comes with `SHA256SUMS.txt` and a signed record of the GitHub run that built it. With the [GitHub CLI](https://cli.github.com):

```
gh attestation verify Flix-RestAura-Setup.exe -R Sattout-Flix/Flix-RestAura
```

## Build it yourself

Only the compiler that ships with Windows is needed, so the code is C# 5.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1          # Flix-RestAura-Setup.exe and RestAura.exe
powershell -ExecutionPolicy Bypass -File .github\test.ps1   # builds the test version and tests it in a folder of its own
```

| Folder | What is in it |
|---|---|
| `src/Core` | Items and backups, paths, running commands, the encrypted vault, the languages |
| `src/Scan` | Finding programs, games, drivers, settings, browsers and icons |
| `src/Work` | Backup and restore, removing, cleaning, the setup and updates |
| `src/Ui` | The window and everything that draws it |
| `src/Tests` | Self test, simulation and sandbox |
| `.github` | Tests and releases |

More for developers, in Arabic: [HANDOFF.md](HANDOFF.md).

**A new release:** `node .github/release.js version 1.2.0`, write what is new in `src/Core/news.json`, commit, then push a tag `v1.2.0`. GitHub tests it, builds it and publishes it, and every installed RestAura finds it.

## Credits

| Who | What |
|---|---|
| [Omnibus-Type](https://github.com/Omnibus-Type/Archivo) | The font Archivo (OFL-1.1) |
| [Flix Desk](https://github.com/Sattout-Flix/Flix-Desk) | The look, the setup and the updates |
| Revo Uninstaller and CCleaner | The ideas of removing with leftovers and of cleaning. None of their code or pictures are in here |

## License

[GPL-3.0](LICENSE). RestAura has no ties to Microsoft, Valve, Epic or any other maker named here.
