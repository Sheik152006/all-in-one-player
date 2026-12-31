# All-in-One Player

One Windows app for videos, music, photos, radio, TV, DJ mixing and photo editing. It is written in C# and WPF and plays through [libmpv](https://mpv.io). It installs for one user without administrator rights and has no account of its own, no adverts and no tracking.

![The TV guide, shown with test channels](docs/tv-guide.png)

**[Download the latest release](https://github.com/Sheik152006/all-in-one-player/releases/latest)** · [Install](#install) · [Features](#features) · [Shortcuts](#keyboard-shortcuts) · [PowerShell](#edit-photos-from-powershell) · [Build](#build-it-yourself) · [Limits](#limits) · [Licence](#licence)

## Install

You need 64-bit Windows 10 or 11 with .NET Framework 4.8, which Windows 11 already has. The streaming sites also need Microsoft's WebView2 Runtime, which is part of Windows 11.

1. Download `All-in-One-Player-1.0.0-windows-x64.zip` from the [latest release](https://github.com/Sheik152006/all-in-one-player/releases/latest).
2. Right-click the zip, choose **Extract All**, and open the extracted folder.
3. Run `Install.cmd`. Or start `All-in-One Player.exe` directly to use the player without installing it.

The app is not code-signed, so Windows SmartScreen may warn you the first time. The very first start can take about 8 seconds; later starts are quicker.

Installing copies the app to `%LOCALAPPDATA%\Programs\All-in-One Player`, adds Start menu and desktop shortcuts, and lists the app under **Open with**. It does not change your default apps. To remove it, use **Settings > Apps > Installed apps**. Your photos, videos, music, screenshots, recorded mixes and playlists stay.

## Features

### Video

- Hardware decoding through Direct3D 11 or DXVA2, HDR fitted to normal screens, deinterlacing, and smooth motion.
- Small pictures above the seek bar, and a scene list so you can jump from scene to scene.
- Subtitles from the file or beside it, with your own font, size, colour and delay.
- Speed control that keeps voices natural, frame stepping, loops, chapters and screenshots.
- 120 built-in colour looks (LUTs) in 12 groups, your own `.cube` files, and picture controls.
- Picture in picture, a sleep timer, and playback that continues where you stopped.

### Music

- A library read from your folders: songs, albums, artists, genres, playlists, favourites, and most played.
- Gapless playback, ReplayGain, and lyrics from the song or a `.lrc` file.
- An equaliser with presets, plus bass, treble, balance, stereo width, pitch, echo, headphone comfort and night mode.
- YouTube, YouTube Music, Spotify and Apple Music open inside the player as their own websites. You sign in with your own account.

### Radio and TV

- Internet radio from the open [Radio Browser](https://www.radio-browser.info) directory: by popularity, city, country, language or style, with ready-made lists of Indian radio.
- A tuning dial that finds stations by FM or AM frequency.
- TV from your own M3U playlists or provider account, with a programme guide (XMLTV), channel logos and favourites.
- Catch-up, winding back live TV, recording, planned recordings and reminders.

### DJ mixer

- Two decks with beat sync, loops, cues, effects, and headphone listening on a second sound device.
- A drum machine and sound pads. All drums and effects are computed; no recordings are used.
- Auto DJ plans a whole set from your songs by tempo and key, mixes it by itself, and can record it.
- Kinds of set: Full night, Party, Warm-up, Club peak, Workout and Chill.

### Photos and photo editor

- A fast viewer with slideshow and zoom. It also opens camera raw files.
- Layers, groups, masks, blend modes, layer styles, text and shapes.
- 73 filters, tone curves, a colour mixer, ready-made looks and LUTs.
- Selections (rectangle, ellipse, lasso, magic wand, find the subject), object removal, healing and clone brushes, warping, and perspective correction.
- Join several photos: for light, focus, a cleaner picture, or light trails.
- Saves JPG, PNG, TIFF, BMP, GIF, PDF and layered PSD, plus its own project files. The editor saves copies, so your original stays as it is.

### File types

| Kind | Types |
| --- | --- |
| Video | MP4, MKV, MOV, AVI, WebM, WMV, FLV, MPG, TS, M2TS, VOB, OGV, 3GP, MXF and more |
| Audio | MP3, M4A, AAC, FLAC, WAV, OGG, Opus, WMA, AIFF, AC3, DTS, APE, WavPack, DSF and more |
| Photos | JPG, PNG, GIF, WebP, HEIC, AVIF, TIFF, JPEG XL, JPEG 2000, PSD, EXR, HDR, TGA and more |
| Camera raw | DNG, CR2, CR3, NEF, ARW, RAF, ORF, RW2, PEF and more |
| Subtitles and lyrics | SRT, ASS, SSA, VTT, SUB, SUP, LRC |
| Playlists | M3U, M3U8 |

## Keyboard shortcuts

You can change these under **Settings > Shortcuts**.

| Keys | What they do |
| --- | --- |
| Space | Play or pause; start a slideshow |
| Left, Right | Skip back or forward (with Shift: a long skip) |
| Up, Down, M | Volume up, volume down, mute |
| Page Up, Page Down | Previous or next file |
| `[` `]` Backspace | Slower, faster, normal speed |
| `,` `.` | Back or forward one frame |
| B, N, C | Previous scene, next scene, scene list |
| S, V, A | Next subtitles, show or hide subtitles, next audio track |
| L | Set the start of a loop, then its end, then clear it |
| F, W | Full screen, picture in picture |
| P, E, I | Playlist, picture and sound panel, file details |
| Ctrl+S, Ctrl+E | Save a screenshot, edit this photo |
| Ctrl+O, Ctrl+U | Open files, open a stream link |
| Ctrl+L, Ctrl+M, Ctrl+Y | Library, music, YouTube |
| Ctrl+R, Ctrl+G, Ctrl+D | Radio and TV, TV guide, DJ mixer |
| Ctrl+Shift+R, Shift+End | Record radio or TV, back to live |

## Edit photos from PowerShell

Installing also adds a module for Windows PowerShell 5.1 that runs the same photo editor.

```powershell
# Correct the light, cut to 16:9 and make it at most 1920 pixels long
Edit-Photo photo.png -Auto -Crop 16:9 -Longest 1920 -Output small.jpg

# Several steps in order
Edit-Photo photo.png 'look "Golden hour"', 'text "Sunset" x=50% y=90% size=60' -Output sunset.png

# The same look for every photo in a folder, saved in the folder "out"
Get-ChildItem *.png | Edit-Photo -Lut "Blockbuster" -Format jpg -Output out
```

`Get-PhotoEditStep` lists all 36 steps with examples, `Get-PhotoLut` lists the LUTs, and `Get-PhotoInfo` shows a photo's details.

## Your data and the internet

Settings, history, thumbnails and sign-ins stay on your PC in `%LOCALAPPDATA%\All-in-One Player`. The player goes online only for features that need it:

| Feature | Connects to |
| --- | --- |
| Radio | Radio Browser and the stations you play |
| Radio by city | Radio Browser and Open-Meteo's place search |
| TV | The playlists, guides, logos and channels you add |
| YouTube, Spotify, Apple Music | Those websites, under their own terms and privacy rules |

## Build it yourself

You need Windows with .NET Framework 4.8. The compiler is already part of Windows, so there is nothing else to install.

1. Download `mpv-dev-x86_64-20261210-git-afd386480c` from [this release](https://github.com/shinchiro/mpv-winbuild-cmake/releases/tag/20261210) and put `libmpv-2.dll` in the top folder, beside this file.
2. Download [Microsoft.Web.WebView2 1.0.4443.33](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.4443.33). A NuGet package is a zip file. Put these three files in the top folder too: `Microsoft.Web.WebView2.Core.dll` and `Microsoft.Web.WebView2.Wpf.dll` (from the .NET Framework folder in `lib`), and `WebView2Loader.dll` (x64).
3. Run `source\build.cmd module`. It makes `PhotoEdit.dll`, the PowerShell module.
4. Run `source\build.cmd`. It makes `All-in-One Player.exe` in the top folder.
5. To install it for your user account, run `"All-in-One Player.exe" --install`.

`libmpv-2.dll` is not in the source code because it is larger than GitHub's file size limit.

### How the source is organised

| Files in `source` | What they hold |
| --- | --- |
| `App`, `Library`, `Controls`, `Extras`, `SettingsPage` | The main window, playback, folder view, shortcuts and settings |
| `Mpv`, `Previews`, `Imaging`, `Luts` | The playback engine, seek pictures and scenes, photo decoding, colour looks |
| `Music`, `Sites`, `YouTube` | The music library and the streaming sites |
| `Radio`, `Dial`, `Nets`, `Tv`, `TvPage` | Radio, the tuning dial, TV, guide and recording |
| `Dj`, `DjEngine`, `AutoDj`, `DjSet`, `Beats` | The DJ page, its sound engine, Auto DJ and drums |
| `Edit*`, `Editor*`, `Psd`, `PhotoCmd` | The photo editor, PSD files and the PowerShell module |
| `Settings`, `Install` | Saved settings, file types, installing and removing |
| `Tests*` | Tests that drive the real window |

### Tests

`source\build.cmd <path>\tests.exe` builds the test program. Copy the DLL files and `Licences.txt` beside it, then run `tests.exe <group> <sample folder> <output folder>`. The sample files are not included, so tests that need a missing file fail.

## Limits

- No TV channels or music are included. Add only playlists you are allowed to use, and record only what you are allowed to keep.
- TV guide and catch-up work only where the provider offers them.
- Recordings and reminders need the player to be open.
- A TV account's password is saved on the PC as part of the playlist link.
- PSD files open with their layers, but text and adjustment layers in them cannot be edited.
- The PowerShell module is for Windows PowerShell 5.1.

## Licence

Copyright (C) 2026 Sheik152006

All-in-One Player is free software under the [GNU General Public License, version 3](LICENSE). You may use, study, change and share it. If you share it or a changed version, you must do so under the same licence and make the source code available. It comes with no warranty.

## Other people's work

The player uses libmpv, which includes FFmpeg and is under the GNU General Public License, and Microsoft Edge WebView2. Station data comes from Radio Browser, and place search from Open-Meteo and GeoNames. Details and licence texts are in [Licences.txt](Licences.txt).

YouTube, Spotify and Apple Music are trademarks of their owners. This project is not connected with them.
