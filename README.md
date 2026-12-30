# All-in-One Player

A media player for Windows 10 and 11 that opens photos, videos and music, and also has radio, TV, a DJ mixer and a photo editor. It is written in C# and WPF and plays through [libmpv](https://mpv.io).

![The TV guide, shown with test channels](docs/tv-guide.png)

## What it does

- **Video and music:** hardware decoding, subtitles, seek previews, scene skipping, equaliser, gapless playback, small window, 120 colour looks (LUTs).
- **Music library:** songs, albums, artists, playlists and folder import. YouTube, YouTube Music, Spotify and Apple Music open as their own websites; you sign in with your own account.
- **Radio and TV:** internet radio by popularity, city, country or a tuning dial. TV playlists (M3U) and provider accounts, programme guide (XMLTV), catch-up, recording and reminders.
- **DJ:** two decks with beat sync, loops, cues and effects, and an Auto DJ that plans and mixes its own set.
- **Photo editor:** layers, masks, groups, layer styles, filters, brushes, shapes, text and cut-outs. Saves JPG, PNG, PSD, PDF, GIF and more.
- **PowerShell:** `Edit-Photo` runs the same photo editor from the command line.

No TV channels or music are included.

## Build it

You need Windows with .NET Framework 4.8, which Windows 11 already has. Nothing else has to be installed.

1. Download `mpv-dev-x86_64-20261210-git-afd386480c` from [this release](https://github.com/shinchiro/mpv-winbuild-cmake/releases/tag/20261210) and put `libmpv-2.dll` in the top folder, beside this file.
2. Download [Microsoft.Web.WebView2 1.0.4443.33](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.4443.33). A NuGet package is a zip file. Put these three files in the top folder too: `Microsoft.Web.WebView2.Core.dll` and `Microsoft.Web.WebView2.Wpf.dll` (from the .NET Framework folder in `lib`), and `WebView2Loader.dll` (x64).
3. Run `source\build.cmd`. It makes `All-in-One Player.exe` in the top folder.
4. To install it for your user account, run `"All-in-One Player.exe" --install`.

`source\build.cmd module` builds `PhotoEdit.dll`, the PowerShell module.

`libmpv-2.dll` is not in this repository because it is larger than GitHub's file size limit.

## Limits

- TV guide and catch-up work only where the provider offers them.
- Recordings and reminders need the player to be open.
- A TV account's password is saved on the PC as part of the playlist link.
- PSD files open with their layers, but text and adjustment layers in them cannot be edited.

## Other people's work

See [Licences.txt](Licences.txt).
