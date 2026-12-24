**English** · [العربية](README.ar.md)

<p align="center"><img src="docs/readme/en/cover.png" alt="The window of RestAura over a drawn evening sky" width="860"></p>

<h1 align="center">RestAura</h1>
<p align="center"><b>Your computer as it was, after a format.</b><br>Before a format it finds what is on your computer and saves what you choose. Afterwards it puts it back.<br>The rest of the time it removes programs completely and cleans up.</p>

<div align="center">

| 11 sections | 8 browsers | 2 languages | 1 file to install |
|:---:|:---:|:---:|:---:|
| from programs to Wi-Fi, each with its own switch | bookmarks, settings and permissions, by choice | English and Arabic, dark and light | about 1 MB, nothing else needed |

[![Version](https://img.shields.io/github/v/release/Sattout-Flix/Flix-RestAura?style=for-the-badge&label=Version&color=ff7a00&labelColor=11141c)](https://github.com/Sattout-Flix/Flix-RestAura/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/Sattout-Flix/Flix-RestAura/total?style=for-the-badge&label=Downloads&color=ff7a00&labelColor=11141c)](https://github.com/Sattout-Flix/Flix-RestAura/releases)
![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011-ff7a00?style=for-the-badge&labelColor=11141c)
[![License](https://img.shields.io/badge/License-GPL--3.0-ff7a00?style=for-the-badge&labelColor=11141c)](LICENSE)

### [⬇ Download Flix-RestAura-Setup.exe](https://github.com/Sattout-Flix/Flix-RestAura/releases/latest/download/Flix-RestAura-Setup.exe)

[Before a format](#before-a-format) · [After it](#after-the-format) · [Browsers](#browsers) · [Remove](#remove-completely) · [Clean](#cleaning) · [Tools](#tools) · [Install](#install) · [Updates](#updates) · [Privacy](#privacy)

</div>

> [!IMPORTANT]
> Download RestAura only from this repository's [Releases](https://github.com/Sattout-Flix/Flix-RestAura/releases). The setup is not signed with a paid certificate, so Windows SmartScreen may say it doesn't know it: *More info*, then *Run anyway*. Every release is built on GitHub from the code you see here, and [you can check that](#is-it-really-this-code).

> [!WARNING]
> A whole round with a real format in the middle has not been tried yet. Keep a second copy of what you can't lose, and open the backup on another computer before you format.

## In short

| When | What you do | What RestAura does |
|---|---|---|
| **Before the format** | Tick what you want and press *Make the backup* | Copies it to a USB stick or another drive, then checks every file |
| **The format** | Install Windows as usual | Nothing: your backup waits on the other drive |
| **After the format** | Press *After the format* and choose the backup | Installs the programs again and puts files and settings back |
| **Any day** | *Cleaning*, or the bin beside a program | Frees space, and removes programs with what they leave behind |

Not sure where to begin? *Step by step* asks you where you are and goes with you.

<p align="center"><img src="docs/readme/en/wizard.png" alt="Step by step: have you formatted yet or not?" width="860"></p>

## Before a format

RestAura looks through the computer by itself and sorts what it finds:

| Section | What is saved |
|---|---|
| **Programs** | The name and version of each, and its installer if you want |
| **Games** | The list of your Steam and Epic games, which download again afterwards |
| **Drivers** | The drivers themselves, so they come back without internet |
| **Windows settings** | Theme, taskbar, mouse, keyboard, wallpaper, power plan, printers |
| **Program settings** | The settings folders of your programs, without their caches |
| **Game saves** | From the places where games are known to keep them |
| **My files** | Your folders, and any other folder you add |
| **Wi-Fi** | The networks and their passwords |
| **Browser** | See [Browsers](#browsers) |
| **Other things** | Developer tools, scheduled tasks, network drives, default programs |
| **Your accounts** | A reminder of where you have to sign in again |

Everything has its own switch, its size and the drive it is on. Search in one section or in all of them, sort by size, name or drive, and mark what matters most with a star. *Browse* opens a folder so that you can choose inside it.

<p align="center"><img src="docs/readme/en/programs.png" alt="The programs, each with its size, its drive and a switch" width="860"></p>

**With a password, or without.** Switch on *Lock with a password* and the backup is encrypted. RestAura can't open it without that password either, so write it down.

<p align="center"><img src="docs/readme/en/password.png" alt="Choosing a password for the backup" width="860"></p>

**Then it is checked.** After copying, RestAura reads the backup again and compares it. Only when everything you ticked is in there does it say that you can format. It also warns you when the backup lies on the drive that you are about to erase.

## After the format

1. Install RestAura on the new Windows, or open the copy that lies in the backup.
2. Press *After the format* and choose the backup folder.
3. Tick what should come back and press *Restore selected*.

Programs marked *Automatic* are downloaded and installed by themselves through Windows' own package manager. For the *Manual* ones you get a button that looks them up, or the installer you saved. A newer file on the computer is never overwritten by an older one from the backup, and what fails can be tried again with one press.

<p align="center"><img src="docs/readme/en/restore.png" alt="Restoring: finished programs are marked as installed" width="860"></p>

## Browsers

Brave, Chrome, Edge, Vivaldi, Opera, Opera GX, Chromium and Firefox. For each one you choose separately:

- **Bookmarks**, as a file that any browser can open
- **Settings**: the look, buttons, shortcuts, language and other options
- **Site permissions**: which sites may send notifications or use the camera
- **Extensions**, as a list with a link to each

<p align="center"><img src="docs/readme/en/browser.png" alt="Bookmarks, settings and permissions of each browser, with a switch for each" width="860"></p>

Passwords and sign-ins are **not** saved: Windows encrypts them for one installation only. Switch on your browser's sync before you format. The home page and the search engine of Chrome and its relatives are locked by the browser itself and can't be carried over.

## Remove completely

Windows often removes a program and leaves half of it behind. Press the bin beside any program or game. Point at it first, and it says exactly what it will do, for a Wi-Fi network, a printer or a folder too:

<p align="center"><img src="docs/readme/en/remove.png" alt="Asking before a program is removed" width="860"></p>

First its own uninstaller runs. Then RestAura looks for the folders, registry keys and shortcuts it left, and shows them to you. Only what stays ticked is deleted.

<p align="center"><img src="docs/readme/en/leftovers.png" alt="What a program left behind, with a tick for each" width="860"></p>

**Removed something long ago?** *Leftovers of things removed long ago*, on the cleaning page, looks for folders, keys and shortcuts that belong to nothing on your computer any more, and lists them on a page of their own, with where each one is, how big it is and when it last changed. *Open the folder* shows you what is inside before you decide. It is a guess from the names, so only broken shortcuts are ticked. The rest is up to you.

<p align="center"><img src="docs/readme/en/old.png" alt="Leftovers of programs and games that were removed long ago" width="860"></p>

**There is a way back.** Folders go to the Recycle Bin, and a copy of the registry keys, drivers and tasks is kept in `%LOCALAPPDATA%\RestAura\removed`. Windows' own folders and the drivers of your disks can't be removed at all.

## Cleaning

Press *Look* and RestAura shows what can go, and how big it is:

- Temporary files of programs and of Windows, older than a day
- Downloaded Windows updates, older than a week
- Crash reports
- The caches of your browsers, Discord, VS Code, Spotify and others
- The cache of the graphics card and the Recycle Bin, which are off until you switch them on

<p align="center"><img src="docs/readme/en/clean.png" alt="The cleaning page with the size of each kind" width="860"></p>

*Open the folder* beside each kind takes you to its files. Looking deletes nothing. Your sign-ins, bookmarks, passwords and downloaded songs stay, and the cache of a program that is open is left alone.

## Tools

Small helpers for before and after: a checklist with your Windows key, the largest and the duplicate files, a USB stick prepared for the format, the network driver on that stick, a backup split over several sticks, comparing two backups, a preview of the restore, and more.

<p align="center"><img src="docs/readme/en/tools.png" alt="The page with the tools" width="860"></p>

## Your colors, your language

Six colors or any color of your own, dark or light, English or Arabic, any font on your computer and three text sizes.

<p align="center"><img src="docs/readme/en/colors.png" alt="The window in its six colors and one of your own" width="860"></p>
<p align="center"><img src="docs/readme/en/light.png" alt="The light look" width="860"></p>
<p align="center"><img src="docs/readme/en/settings.png" alt="The settings page" width="860"></p>

## Install

1. Download [Flix-RestAura-Setup.exe](https://github.com/Sattout-Flix/Flix-RestAura/releases/latest/download/Flix-RestAura-Setup.exe) and open it.
2. Choose the folder and the shortcuts, then *Install*.
3. Press *Open RestAura*.

<p align="center"><img src="docs/readme/en/setup.png" alt="The setup: choosing the folder, and done" width="860"></p>

You need Windows 10 or 11, 64-bit, and administrator rights. To remove RestAura, use *Installed apps* in Windows. It asks whether your settings should go too, and never touches your backups.

## Updates

When there is a new version, a bar shows up at the top of the window. Press *Update now* and it fills while the update downloads. Then RestAura closes and comes back as the new version.

<p align="center"><img src="docs/readme/en/update-steps.png" alt="The update bar: a new version, downloading, installing" width="860"></p>

- **Your settings aren't touched.** They live in `%LOCALAPPDATA%\RestAura`, away from the program, and a copy is kept in `backup` before every update (the last five).
- **Only a whole file is used.** Its size and SHA-256 have to match what the release says.
- **There is a way back.** If the new version doesn't start within a minute, the old one is put back with your settings and says so.

You can switch looking for updates off on the *Settings* page.

## Privacy

No account, no ads, and nothing about you is collected. Backups go only where you put them.

> [!NOTE]
> A backup without a password holds your Wi-Fi passwords as plain text. Lock it, or keep it somewhere safe.

RestAura only goes online for what you use:

| For | Goes to |
|---|---|
| New versions | github.com |
| Installing and updating programs | Windows' package manager (winget), the Microsoft Store and the makers of the programs |
| Getting your games back | Steam and Epic, through their own programs |
| Looking up a program or an extension, when you press the button | Bing, the Chrome Web Store, Edge Add-ons |

## Questions

<details>
<summary><b>Do I need it before the format, or only after?</b></summary>

Before. After a format there is nothing left to find. Without a backup RestAura can still remove programs and clean.
</details>

<details>
<summary><b>Where should the backup go?</b></summary>

On a USB stick or another drive, never on the one you are about to erase. RestAura warns you about that.
</details>

<details>
<summary><b>Do my games come back with everything?</b></summary>

The list comes back and Steam or Epic downloads the games again. Saves come back from the places RestAura knows. A game that keeps its saves in its own folder needs its cloud saves switched on.
</details>

<details>
<summary><b>Can cleaning break something?</b></summary>

It deletes only files that programs make again by themselves. The first start of a browser or a game can be a little slower.
</details>

## Is it really this code?

Each release comes with `SHA256SUMS.txt` and a signed record of the GitHub run that built it. With the [GitHub CLI](https://cli.github.com):

```
gh attestation verify Flix-RestAura-Setup.exe -R Sattout-Flix/Flix-RestAura
```

## Build it yourself

Only the compiler that ships with Windows is needed, so the code is C# 5.

```powershell
git clone https://github.com/Sattout-Flix/Flix-RestAura.git
cd Flix-RestAura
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
| [Flix Desk](https://github.com/Sattout-Flix/Flix-Desk) | The look, the setup and the updates |
| [Omnibus-Type](https://github.com/Omnibus-Type/Archivo) | The font Archivo (OFL-1.1) |
| Revo Uninstaller and CCleaner | The ideas of removing with leftovers and of cleaning. None of their code or pictures are in here |

Something doesn't work, or you have an idea? [Tell us](https://github.com/Sattout-Flix/Flix-RestAura/issues).

## License

[GPL-3.0](LICENSE). RestAura has no ties to Microsoft, Valve, Epic, Piriform, VS Revo Group or any other maker named here. The pictures show RestAura's own pages with made-up contents over a drawn wallpaper.
