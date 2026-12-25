# Metamorph — Windows 10 ricing like on Linux

**Русский:** [README.md](README.md)

[![CI](https://github.com/SeN1Npay/metamorph/actions/workflows/ci.yml/badge.svg)](https://github.com/SeN1Npay/metamorph/actions/workflows/ci.yml) [![Release](https://img.shields.io/github/v/release/SeN1Npay/metamorph)](https://github.com/SeN1Npay/metamorph/releases/latest)

Metamorph restyles the whole of Windows 10 the way people "rice" Linux desktops (r/unixporn). One theme sets the
palette, the wallpaper (image, GIF or video), a polybar-style bar, a macOS-style dock, a Dynamic-Island-style
"island" with music, the taskbar, window borders, tiling, cursors, sounds and the colours of Windows Terminal,
VS Code and oh-my-posh. A chibi mascot, **Meta-chan**, lives on the desktop: you can talk to her by voice, in chat
or from Telegram.

Everything is reversible: the original look is saved before the first change, and **"Restore original look"** brings
it back. No administrator rights are needed (HKCU and Win32/DWM APIs only).

The interface is in Russian and English ("Settings" → "Interface language").

## What's new in 1.9

* **Full redesign, "Stage"**: four places at the top instead of the side menu, a window backdrop painted in the theme's colours with Meta-chan standing on it. Click the bar or the dock on the stage to turn it on or off.
* **Themes, wallpapers, gallery**: a strip of posters and large tiles. Settings has an index on the left and one section on the right.
* **Player**: a stage with the cover and Meta on the left, music on the right. The mini player and full screen match.
* **Games, chat, launcher, dialogs**: a full-window games menu, a stage in the chat header, a new heading font.

## What's new in 1.8.1

* **New main window**: side navigation instead of a row of tabs, a switchboard on Home, a theme list painted in each theme's own colours.
* **The bar no longer covers windows**: its space is reserved even when Metamorph's own tray is on.
* **Dock**: window previews no longer crash on quick mouse moves and show the window instead of a dark rectangle.
* **The launcher** opens again after Alt+F4.
* Text is easier to read in light themes.

## What's new in 1.8

* **Track radio**: “🌊 Track radio” in the track and queue menus and a 🌊 button in the player bar, endless similar music.
* **Artist page**: popular tracks, albums, singles, similar artists, “♥ Artist”; the album name under a track opens the album.
* **Queue**: drag and drop, “Remove”, “Save as playlist”.
* **Island and theme**: a karaoke line and the accent from the track cover (opt-in).
* **Power saver**: turns on by itself on battery and pauses effects, live wallpapers and visualizers.
* **Move your setup** in one `.mmsetup` file without tokens, your own wallpaper on each monitor, search in Settings,
  crash reports with personal data hidden, theme previews in the gallery.
* Fixed the black Music window from 1.7.7.

Full history: [CHANGELOG.md](CHANGELOG.md) (in Russian) and [releases](https://github.com/SeN1Npay/metamorph/releases).

## Features

**Themes.** 20 built-in themes (Catppuccin Mocha/Latte, Dracula, Gruvbox Dark/Light, Nord, Tokyo Night, Rosé Pine,
Everforest, Solarized Light, One Dark, Kanagawa, Synthwave '84, Aurora, Sakura, Matrix, Cyberpunk, Ember, Deep Space,
Autumn), "Surprise me", your own JSON themes, a visual editor, a palette from an image (like pywal), base16 import and
export, `.mmtheme` packages (theme + wallpaper + cursors + sounds), an online gallery and a day/night schedule.

**Bar (polybar style).** Modules: launcher, window title, clock with calendar, CPU, RAM, disk, battery, keyboard layout,
uptime, tray, virtual desktops, media (any player via SMTC), volume, network, Bluetooth, power menu, weather
(Open-Meteo, no key), `cava` mini visualizer, GPU, microphone, timer/pomodoro, screenshot, wallpaper, and your own
`script:name` modules. Styles: solid, islands, powerline.

**Dock.** Pinned and running apps, magnification, four behaviours (always visible, auto-hide, dodge windows, on top),
blur, live window previews, folder stacks, recent files, progress badges, drag and drop, multi-monitor.

**Wallpapers.** Images, GIFs and videos (MP4/WebM/MOV/WMV) behind the desktop icons on every monitor, played in a
separate thread and paused under fullscreen windows and on battery. Slideshows, time-of-day wallpapers and video
wallpapers from Wallpaper Engine.

**Island.** A pill at the top of the screen: a clock when idle; cover, title and bouncing bars when music plays; full
controls on hover. Short "activities" for volume, layout, Caps Lock, charging, theme changes, microphone and camera use,
network changes, clipboard, timer and pomodoro.

**Meta-chan.** A desktop mascot with her own vector rig and spring physics. She walks, sits, sleeps, dances to music,
reacts to new themes and hides in games and fullscreen video. Chat (`Ctrl+Alt+A`) understands commands in Russian and
English without the internet; with an OpenAI-compatible model (Ollama, LM Studio locally, or OpenRouter/OpenAI) she can
talk freely and run safe actions. Voice output uses Windows speech synthesis. A Telegram bot answers only its paired
owner.

**Music player.** A built-in Yandex Music player: My Wave, library, search, queue, synced lyrics, mini player,
fullscreen mode, music from your computer (MP3/FLAC/M4A/WAV/OGG/OPUS), clickable artists and artist pages. It registers
in SMTC, so the island, the bar, media keys and the visualizer work with it.

**Desktop.** Glass cards (clock, calendar, weather, player, CPU/RAM/GPU rings, pomodoro, notes, to-do, quote of the
day), effects behind icons (particles, music visualizer, parallax), Fences-style shelves, hot corners, games with
Meta-chan (runner, Tetris, platformer), scenes (rules like "app/time/power → theme/bar/dock/wallpaper"),
Do Not Disturb and Quiet mode.

**Tools.** MetaCleaner (junk files and startup items) and the "Protection" tab: file scanning through Microsoft
Defender or, when it is off, a local YARA engine with YARA Forge rules. Nothing is uploaded.

**Native taskbar.** Normal/auto-hide/hidden, centred icons, transparency, blur, acrylic, tint, hiding search,
Task View, Cortana and News and Interests.

**Theme everywhere.** Windows Terminal, VS Code, oh-my-posh, cursors generated in the palette colours, sound schemes.

**Reliability.** Safe mode after two crashes in a row (or `--safe`), "Collect report" (a zip with the log and
settings, keys and tokens hidden), automatic updates from GitHub Releases with SHA-256 checks.

## Install

1. Download `Metamorph-Setup-<version>.exe` from the [latest release](https://github.com/SeN1Npay/metamorph/releases/latest).
   .NET is not required. A portable `Metamorph-<version>-standalone-win-x64.zip` is also available.
2. Run Metamorph, pick a theme and click **"Apply theme"**.
3. If the taskbar or window borders did not change, click **"Restart Explorer"**.
4. To undo everything, use **"Restore original look"** in the window or the tray menu.

Requirements: Windows 10 1809+ (x64).

The executables are not code-signed yet, so SmartScreen may warn on first launch.

## Build from source

The sources in `src/` were recovered from build 1.3 by decompilation and manual clean-up. The original XAML was lost,
so the interface is built in C#; compiled BAML lives in `src/Metamorph.App/Baml/`.

```
dotnet build src\Metamorph.App\Metamorph.App.csproj -p:Edition=Public
dotnet test tests\Metamorph.Tests\Metamorph.Tests.csproj
dotnet test tests\Metamorph.UiTests\Metamorph.UiTests.csproj
```

* `tests/Metamorph.Tests`: core tests (xUnit), including Yandex Music API contract tests on fixtures, no network.
* `tests/Metamorph.UiTests`: UI smoke tests (runtime XAML templates and player elements, no windows shown), Windows only.

The public repository builds the **Public** edition. Releases are built by GitHub Actions from a `v*.*.*` tag;
`tools\check-versions.ps1` makes sure the version is the same in every file.

## User files

`%AppData%\Metamorph\`: your themes, wallpapers, backups of the original settings, `settings.json`, `state.json`,
music settings and the log. Uninstalling Metamorph does not remove them.

## License

MIT. Third-party components are listed in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).
